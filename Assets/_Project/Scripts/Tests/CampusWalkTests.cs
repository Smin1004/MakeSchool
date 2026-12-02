#if UNITY_EDITOR
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using MakeSchool.Data;
using MakeSchool.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MakeSchool.Tests
{
    /// <summary>
    /// Campus_Main에서 실제 CharacterController로 정문 → 각 출입구·주요 지점을 걷는다.
    /// 경로는 검증 도구가 만든 격자 최단 경로(walk_routes.json)이며 실제 보도가 아니다.
    /// 결과는 Docs/P1/walk_test.md에 쓴다.
    /// </summary>
    public class CampusWalkTests
    {
        const string Scene = "Assets/_Project/Scenes/Campus_Main.unity";
        const string Routes = "Assets/_Project/Data/walk_routes.json";

        [UnityTest, Timeout(600000)]
        public IEnumerator WalksFromGateToEveryTarget()
        {
            if (!File.Exists(Routes)) Assert.Ignore("walk_routes.json 없음: MakeSchool 메뉴로 먼저 생성");
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Scene,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            var fp = Object.FindFirstObjectByType<FirstPersonController>();
            Assert.IsNotNull(fp, "씬에 Player 없음");
            fp.enabled = false;
            var cc = fp.GetComponent<CharacterController>();
            Physics.SyncTransforms();
            Vector3 spawn = fp.transform.position;

            var data = JsonUtility.FromJson<WalkRoutes>(File.ReadAllText(Routes));
            Assert.Greater(data.routes.Count, 0);
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("# P1 보행 테스트 (자동 생성)\n\n실제 CharacterController를 정문에서 각 지점까지 걷게 한 결과입니다(1.4 m/s, 1/60초). 경로는 격자 최단 경로이며 실제 보도가 아닙니다.\n\n| 목적지 | 결과 | 걸은 거리 m | 마지막 칸~목적지 m | 멈춘 곳 (x, y, z) |\n|---|---|---|---|---|\n");
            int failed = 0;
            foreach (var r in data.routes)
            {
                cc.enabled = false; fp.transform.position = spawn; cc.enabled = true;
                Physics.SyncTransforms();
                float dist = 0; bool ok = true;
                foreach (var wp in r.points)
                {
                    Vector3 start = fp.transform.position;
                    float need = new Vector2(wp.x - start.x, wp.y - start.z).magnitude, limit = need / 1.4f * 3f + 2f, t = 0;
                    while (true)
                    {
                        Vector3 p = fp.transform.position;
                        var d = new Vector2(wp.x - p.x, wp.y - p.z);
                        if (d.magnitude < 0.2f) break;
                        if (t > limit) { ok = false; break; }
                        fp.transform.rotation = Quaternion.LookRotation(new Vector3(d.x, 0, d.y));
                        fp.Step(new Vector2(0, 1), false, false, 1f / 60f);
                        dist += (fp.transform.position - p).magnitude; t += 1f / 60f;
                    }
                    if (!ok) break;
                }
                if (!ok) failed++;
                Vector3 e = fp.transform.position;
                sb.Append($"| {r.name} | {(ok ? "도달" : "**막힘**")} | {dist.ToString("0", ci)} | {r.gapToTarget.ToString("0.0", ci)} | {(ok ? "–" : e.ToString("0.0", ci))} |\n");
                yield return null;
            }
            Directory.CreateDirectory("Docs/P1");
            File.WriteAllText("Docs/P1/walk_test.md", sb.ToString(), new UTF8Encoding(false));
            Assert.AreEqual(0, failed, $"{data.routes.Count}개 경로 중 {failed}개 막힘 (Docs/P1/walk_test.md)");
        }
    }
}
#endif
