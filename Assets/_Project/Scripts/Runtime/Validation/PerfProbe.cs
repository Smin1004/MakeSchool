using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MakeSchool.Player;
using Unity.Profiling;
using UnityEngine;

namespace MakeSchool.Validation
{
    /// <summary>
    /// 성능 기준선 측정. 빌드를 "-perfprobe 결과파일.md"로 실행했을 때만 동작한다.
    /// 정해진 시점마다 1080p로 프레임 시간과 렌더 카운터를 재고 파일에 쓴 뒤 종료. 얻지 못한 값은 "측정 못 함"으로 쓴다.
    /// </summary>
    public class PerfProbe : MonoBehaviour
    {
        /// <summary>현재 파이프라인 렌더러들의 SSAO 기능을 켜고 끈다(런타임 어셈블리가 URP를 참조하지 않아 리플렉션). 바꾼 기능 수.</summary>
        static int NoSsao() { MakeSchool.Lighting.SsaoGate.forceOff = true; return MakeSchool.Lighting.SsaoGate.Set(false); }

        const float Warmup = 2f, Measure = 5f;
        string _out;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "-perfprobe");
            if (i < 0 || i + 1 >= a.Length) return;
            new GameObject("PerfProbe").AddComponent<PerfProbe>()._out = a[i + 1];
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            var fp = FindFirstObjectByType<FirstPersonController>();
            var cam = Camera.main;
            if (fp != null) fp.enabled = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            cam.transform.SetParent(null, true);
            // -interiors가 있으면 내부 씬을 모두 로드한 상태로, 없으면 스트리밍을 끈 채로 잰다
            bool interiors = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-interiors") >= 0;
            var streamer = FindFirstObjectByType<MakeSchool.Interiors.InteriorStreamer>();
            if (streamer != null) { if (interiors) streamer.LoadAllNow(); else streamer.enabled = false; }
            // -hide 이름1,이름2: 그 이름의 오브젝트를 꺼서 비용을 가늠한다(예: Trees,Forests)
            var hideArgs = System.Environment.GetCommandLineArgs(); int hi = System.Array.IndexOf(hideArgs, "-hide"); string hidden = "";
            if (hi >= 0 && hi + 1 < hideArgs.Length)
            {
                var names = new HashSet<string>(hideArgs[hi + 1].Split(','));
                foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (names.Contains(t.name)) t.gameObject.SetActive(false);
                hidden = hideArgs[hi + 1];
            }
            // -nossao: URP 렌더러의 SSAO(ScreenSpaceAmbientOcclusion) 기능을 꺼서 비용을 가늠한다(25단계)
            string ssao = System.Array.IndexOf(hideArgs, "-nossao") >= 0 ? $"SSAO 끔({NoSsao()}개)" : "";
            yield return new WaitForSecondsRealtime(3f);

            var views = new List<(string name, Vector3 pos, Vector3 euler)>
            {
                ("정문 → 남쪽", Eye(1.6f, 80.5f), new Vector3(0, 180, 0)),
                ("운동장 남쪽 → 북쪽", Eye(0f, -20f), new Vector3(0, 20, 0)),
                ("운동장 중심 → 남서쪽", Eye(24f, 8f), new Vector3(0, 215, 0)),
                ("도서관 북측 → 남쪽", Eye(0f, -76f), new Vector3(-5, 180, 0)),
                ("북서 상공 (캠퍼스 전체)", new Vector3(-150, 90, 140), new Vector3(25, 135, 0)),
            };
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.StartsWith("PerfView_")).OrderBy(t => t.name, System.StringComparer.Ordinal))
                views.Add((t.name.Substring("PerfView_".Length), t.position, t.eulerAngles));
            // -view <이름 일부>: 그 시점만 잰다
            var args = System.Environment.GetCommandLineArgs(); int vi = System.Array.IndexOf(args, "-view");
            if (vi >= 0 && vi + 1 < args.Length) views = views.Where(v => v.name.Contains(args[vi + 1])).ToList();
            var sb = new StringBuilder("# P1 성능 기준선 (자동 생성)\n\n");
            sb.Append($"- GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}), CPU: {SystemInfo.processorType}\n");
            sb.Append($"- 실제 렌더 크기: {Screen.width}×{Screen.height} (창 모드), 품질: {QualitySettings.names[QualitySettings.GetQualityLevel()]}, 개발 빌드: {Debug.isDebugBuild}, vSync 끔\n");
            sb.Append($"- 시점마다 {Warmup:0}초 예열 뒤 {Measure:0}초 측정\n");
            sb.Append($"- 내부 씬: {(interiors ? "모두 로드함" : "로드 안 함")}{(hidden != "" ? $", 끈 오브젝트: {hidden}" : "")}{(ssao != "" ? ", " + ssao : "")}\n\n");
            sb.Append("| 시점 | 평균 fps | 하위 1% fps | 평균 ms | Draw Calls | Batches | SetPass | 삼각형 |\n|---|---|---|---|---|---|---|---|\n");
            foreach (var v in views)
            {
                cam.transform.SetPositionAndRotation(v.pos, Quaternion.Euler(v.euler));
                yield return new WaitForSecondsRealtime(Warmup);
                // -hudshot <파일>: 첫 시점에서 HUD(OnGUI)까지 든 화면을 한 장 저장(32단계, 측정 전)
                int hs = System.Array.IndexOf(args, "-hudshot");
                if (hs >= 0 && hs + 1 < args.Length && v.name == views[0].name)
                {
                    ScreenCapture.CaptureScreenshot(args[hs + 1]);
                    for (int k = 0; k < 3; k++) yield return new WaitForEndOfFrame();
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                var rec = new[] { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count" }
                    .Select(n => ProfilerRecorder.StartNew(ProfilerCategory.Render, n, 1)).ToArray();
                var sums = new double[rec.Length]; var counts = new int[rec.Length]; var ms = new List<float>();
                float end = Time.realtimeSinceStartup + Measure;
                yield return null;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    ms.Add(Time.unscaledDeltaTime * 1000f);
                    for (int i = 0; i < rec.Length; i++)
                        if (rec[i].Valid && rec[i].LastValue > 0) { sums[i] += rec[i].LastValue; counts[i]++; }
                }
                foreach (var r in rec) r.Dispose();
                ms.Sort();
                float avg = ms.Average();
                float low = ms.Skip((int)(ms.Count * 0.99f)).DefaultIfEmpty(ms[ms.Count - 1]).Average();
                var ci = CultureInfo.InvariantCulture;
                string C(int i) => counts[i] > 0 ? (sums[i] / counts[i]).ToString("0", ci) : "측정 못 함";
                sb.Append($"| {v.name} | {(1000f / avg).ToString("0", ci)} | {(1000f / low).ToString("0", ci)} | {avg.ToString("0.00", ci)} | {C(0)} | {C(1)} | {C(2)} | {C(3)} |\n");
            }
            // VRAM 가늠: 로드된 텍스처 메모리(릴리스 빌드에서도 잼). 그래픽 드라이버 할당량은 개발 빌드에서만 값이 나옴
            var ci2 = CultureInfo.InvariantCulture;
            long drv = UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver();
            sb.Append($"\n- 텍스처 메모리(Texture.currentTextureMemory): {(Texture.currentTextureMemory / 1048576.0).ToString("0.0", ci2)} MB, 텍스처 수 {Resources.FindObjectsOfTypeAll<Texture2D>().Length}");
            sb.Append($", 그래픽 드라이버 할당: {(drv > 0 ? (drv / 1048576.0).ToString("0.0", ci2) + " MB" : "릴리스 빌드라 못 잼")}, GPU 전용 메모리(SystemInfo): {SystemInfo.graphicsMemorySize} MB\n");
            File.WriteAllText(_out, sb.ToString(), new UTF8Encoding(false));
            Application.Quit(0);
        }

        static Vector3 Eye(float x, float z)
        {
            foreach (var h in Physics.RaycastAll(new Vector3(x, 200, z), Vector3.down, 400f).OrderBy(h => h.distance)) return h.point + Vector3.up * 1.6f;
            return new Vector3(x, 20, z);
        }
    }
}
