using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using MakeSchool.Player;
using MakeSchool.UI;
using UnityEngine;

namespace MakeSchool.Validation
{
    /// <summary>빌드 시작 확인. "-smoketest 결과.txt"로 실행하면 정문 스폰에서 3초 앞으로 걷고 위치·접지·화면 글·fps를 적은 뒤 종료한다.</summary>
    public class SmokeTest : MonoBehaviour
    {
        string _out;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "-smoketest");
            if (i < 0 || i + 1 >= a.Length) return;
            new GameObject("SmokeTest").AddComponent<SmokeTest>()._out = a[i + 1];
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            var sb = new StringBuilder(); var ci = CultureInfo.InvariantCulture;
            yield return new WaitForSecondsRealtime(3f);
            var fp = FindFirstObjectByType<FirstPersonController>();
            var hud = FindFirstObjectByType<ExplorationHUD>();
            sb.AppendLine($"scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
            if (fp == null) { sb.AppendLine("player=없음"); File.WriteAllText(_out, sb.ToString()); Application.Quit(2); yield break; }
            Vector3 p0 = fp.transform.position;
            sb.AppendLine($"spawn={p0.x.ToString("0.00", ci)},{p0.y.ToString("0.00", ci)},{p0.z.ToString("0.00", ci)} grounded={fp.IsGrounded}");
            fp.enabled = false;
            int frames = 0; float t = 0;
            while (t < 3f) { fp.Step(new Vector2(0, 1), false, false, Time.deltaTime); t += Time.deltaTime; frames++; yield return null; }
            Vector3 p1 = fp.transform.position;
            sb.AppendLine($"after3s={p1.x.ToString("0.00", ci)},{p1.y.ToString("0.00", ci)},{p1.z.ToString("0.00", ci)} moved={(p1 - p0).magnitude.ToString("0.00", ci)} grounded={fp.IsGrounded}");
            sb.AppendLine($"fps={(frames / t).ToString("0", ci)}");
            sb.AppendLine($"hud={(hud != null ? "있음" : "없음")} label={(hud != null ? hud.Compute(p1) : "")} minimap={(hud != null && hud.minimap != null && hud.minimap.texture != null)}");
            File.WriteAllText(_out, sb.ToString(), new UTF8Encoding(false));
            Application.Quit(0);
        }
    }
}
