#if UNITY_EDITOR
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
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

        /// <summary>environment.json의 계단 2곳을 아래에서 위로 걸어 올라간다. 건물 블록 안에 있는 끝점은 블록 0.5 m 앞까지만.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator ClimbsEveryStair()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Scene,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            foreach (var st in Object.FindObjectsByType<MakeSchool.Interiors.InteriorStreamer>(FindObjectsSortMode.None)) st.enabled = false; // 실내 씬을 불러와 다른 테스트에 남지 않게
            string D(string f) => File.ReadAllText("Assets/_Project/Data/" + f);
            var m = CampusDataLoader.Load(D("campus_local.json"), null, null, D("environment.json"));
            var fp = Object.FindFirstObjectByType<FirstPersonController>(); fp.enabled = false;
            var cc = fp.GetComponent<CharacterController>();
            var stairs = m.paths.FindAll(p => p.group == "stairs");
            Assert.AreEqual(2, stairs.Count);
            foreach (var s in stairs)
            {
                // 지형이 디딤판 위로 튀어나오지 않아야 한다
                var sc = GameObject.Find("Stairs_" + s.id.Replace('/', '_')).GetComponent<MeshCollider>();
                int samples = 0;
                for (float x = sc.bounds.min.x; x < sc.bounds.max.x; x += 0.2f)
                    for (float z = sc.bounds.min.z; z < sc.bounds.max.z; z += 0.2f)
                    {
                        var ray = new Ray(new Vector3(x, 200, z), Vector3.down);
                        if (!sc.Raycast(ray, out var top, 300f)) continue;
                        samples++;
                        foreach (var h in Physics.RaycastAll(ray, 300f))
                            if (h.collider.name.StartsWith("Terrain_")) Assert.Less(h.point.y, top.point.y, $"{s.name}: 지형이 디딤판 위로 나옴 ({x:0.0}, {z:0.0})");
                    }
                Assert.Greater(samples, 50);

                var pts = new System.Collections.Generic.List<Vector3>(s.points);
                if (pts[0].y > pts[pts.Count - 1].y) pts.Reverse();
                Vector3 d0 = pts[1] - pts[0]; d0.y = 0;
                Vector3 start = pts[0] - d0.normalized;
                // 28단계: 계단 위로 브리지가 지나갈 수 있어 계단 아래 끝 2 m 위에서 쏜다
                Assert.IsTrue(Physics.Raycast(new Vector3(start.x, pts[0].y + 2f, start.z), Vector3.down, out var hit, 10f));
                cc.enabled = false; fp.transform.position = hit.point + Vector3.up * 0.1f; cc.enabled = true;
                Physics.SyncTransforms();
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = new(pts[i].x, pts[i].z), b = new(pts[i + 1].x, pts[i + 1].z);
                    float u = 1f;
                    for (float q = 0; q <= 1f; q += 0.02f)
                    {
                        var p = Vector2.Lerp(a, b, q);
                        if (m.buildings.Exists(x => x.blocks.Exists(k => string.IsNullOrEmpty(k.supportedBy) && k.Outline().Count > 2
                            && (MakeSchool.Geo.Polygon2D.Contains(k.Outline(), p) || MakeSchool.Geo.Polygon2D.DistanceToEdges(k.Outline(), p) < 0.5f)))) { u = q; break; }
                    }
                    Vector2 t = Vector2.Lerp(a, b, u);
                    float want = Mathf.Lerp(pts[i].y, pts[i + 1].y, u), time = 0;
                    // 계단 끝이 벽 위 문(door_*) 앞이면 문 앞 외부 계단(추정)이 OSM 계단을 덮어 문 층 바닥까지 오른다.
                    // 데이터의 계단 양 끝 y는 지형에서 읽은 값(rise_conf: 계단 자체를 잰 값 아님)이라 문 층 바닥과 다를 수 있음
                    var door = m.buildings.SelectMany(x => x.entrances).FirstOrDefault(e => e.HasDoor && !float.IsNaN(e.doorFloorY) && (e.doorPos - t).magnitude < 2f);
                    if (door != null && u < 1f) want = door.doorFloorY;
                    while (new Vector2(t.x - fp.transform.position.x, t.y - fp.transform.position.z).magnitude > 0.15f && time < 30f)
                    {
                        var v = new Vector3(t.x - fp.transform.position.x, 0, t.y - fp.transform.position.z);
                        fp.transform.rotation = Quaternion.LookRotation(v);
                        fp.Step(new Vector2(0, 1), false, false, 1f / 60f); time += 1f / 60f;
                    }
                    Assert.Less(time, 30f, $"{s.name} 구간 {i}에서 막힘: {fp.transform.position}");
                    Assert.AreEqual(want, fp.transform.position.y, 0.3f, $"{s.name} 구간 {i} 끝 높이");
                    if (u < 1f) break;
                }
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator WalksFromGateToEveryTarget()
        {
            if (!File.Exists(Routes)) Assert.Ignore("walk_routes.json 없음: MakeSchool 메뉴로 먼저 생성");
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Scene,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            foreach (var st in Object.FindObjectsByType<MakeSchool.Interiors.InteriorStreamer>(FindObjectsSortMode.None)) st.enabled = false; // 실내 씬을 불러와 다른 테스트에 남지 않게
            var fp = Object.FindFirstObjectByType<FirstPersonController>();
            Assert.IsNotNull(fp, "씬에 Player 없음");
            fp.enabled = false;
            var cc = fp.GetComponent<CharacterController>();
            Physics.SyncTransforms();
            Vector3 spawn = fp.transform.position;

            var data = JsonUtility.FromJson<WalkRoutes>(File.ReadAllText(Routes));
            Assert.Greater(data.routes.Count, 0);
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("# P1 보행 테스트 (자동 생성)\n\n실제 CharacterController를 정문에서 각 지점까지 걷게 하고(정방향), 거기서 같은 경로를 거꾸로 정문까지 돌아오게 한(역방향, 32단계) 결과입니다(1.4 m/s, 1/60초). 경로는 격자 최단 경로이며 실제 보도가 아닙니다.\n\n| 목적지 | 정방향 | 역방향 | 걸은 거리 m(정/역) | 마지막 칸~목적지 m | 멈춘 곳 (x, y, z) |\n|---|---|---|---|---|---|\n");
            int failed = 0, failedBack = 0;
            // 한 방향 걷기: 점마다 몸을 돌려 앞으로. 제한 시간(직선 거리 ÷ 1.4 m/s × 3 + 2초) 안에 0.2 m 안으로 못 가면 막힘
            bool Go(System.Collections.Generic.IEnumerable<Vector2> pts, ref float dist)
            {
                foreach (var wp in pts)
                {
                    Vector3 start = fp.transform.position;
                    float need = new Vector2(wp.x - start.x, wp.y - start.z).magnitude, limit = need / 1.4f * 3f + 2f, t = 0;
                    while (true)
                    {
                        Vector3 p = fp.transform.position;
                        var d = new Vector2(wp.x - p.x, wp.y - p.z);
                        if (d.magnitude < 0.2f) break;
                        if (t > limit) return false;
                        fp.transform.rotation = Quaternion.LookRotation(new Vector3(d.x, 0, d.y));
                        fp.Step(new Vector2(0, 1), false, false, 1f / 60f);
                        dist += (fp.transform.position - p).magnitude; t += 1f / 60f;
                    }
                }
                return true;
            }
            foreach (var r in data.routes)
            {
                cc.enabled = false; fp.transform.position = spawn; cc.enabled = true;
                Physics.SyncTransforms();
                float dist = 0, distB = 0;
                bool ok = Go(r.points, ref dist), back = false;
                Vector3 e = fp.transform.position;
                if (ok)
                {
                    // 역방향: 목적지에서 같은 점들을 거꾸로 밟아 정문(시작 자리)까지
                    var rev = Enumerable.Reverse(r.points).Skip(1).Append(new Vector2(spawn.x, spawn.z));
                    back = Go(rev, ref distB);
                    if (!back) e = fp.transform.position;
                    else if (Mathf.Abs(fp.transform.position.y - spawn.y) > 0.5f) { back = false; e = fp.transform.position; } // 돌아왔는데 높이가 다르면(떨어짐 등) 실패
                }
                if (!ok) failed++; else if (!back) failedBack++;
                sb.Append($"| {r.name} | {(ok ? "도달" : "**막힘**")} | {(!ok ? "–" : back ? "도달" : "**막힘**")} | {dist.ToString("0", ci)}/{(ok ? distB.ToString("0", ci) : "–")} | {r.gapToTarget.ToString("0.0", ci)} | {(ok && back ? "–" : e.ToString("0.0", ci))} |\n");
                yield return null;
            }
            Directory.CreateDirectory("Docs/P1");
            File.WriteAllText("Docs/P1/walk_test.md", sb.ToString(), new UTF8Encoding(false));
            Assert.AreEqual(0, failed, $"{data.routes.Count}개 경로 중 정방향 {failed}개 막힘 (Docs/P1/walk_test.md)");
            Assert.AreEqual(0, failedBack, $"{data.routes.Count}개 경로 중 역방향(목적지 → 정문) {failedBack}개 막힘 (Docs/P1/walk_test.md)");
        }

        [System.Serializable] class SvPt { public float x, y, z; }
        [System.Serializable] class SvItem { public string id; public SvPt[] points; public float north_floor_y, south_floor_y; }
        [System.Serializable] class SvFile { public SvItem[] items; }

        [System.Serializable] class BridgeRoute { public string code, floor; public Vector3 corridor, door; }

        /// <summary>28단계: 호천관 4층 복도 → 브리지 문(열기) → 브리지 → 흥학관 테라스(서쪽으로 10 m). 경로 점은 InteriorGenerator.BridgeDoor가 쓴 bridge_route.json.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator WalksAcrossBridgeToTerrace()
        {
            var f = JsonUtility.FromJson<SvFile>(File.ReadAllText("Assets/_Project/Data/streetview_features.json"));
            var br = System.Array.Find(f.items, i => i.id == "feature/glass_bridge");
            if (br == null) Assert.Ignore("feature/glass_bridge 없음");
            const string RouteFile = "Assets/_Project/Data/bridge_route.json";
            Assert.IsTrue(File.Exists(RouteFile), "bridge_route.json 없음: 브리지 문이 호천관 실내에 생기지 않음(전체 재생성 로그의 브리지 문 줄 확인)");
            var r = JsonUtility.FromJson<BridgeRoute>(File.ReadAllText(RouteFile));
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Scene,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            foreach (var st in Object.FindObjectsByType<MakeSchool.Interiors.InteriorStreamer>(FindObjectsSortMode.None)) st.enabled = false;
            string isc = $"Assets/_Project/Scenes/Interiors/Interior_{r.code}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(isc, new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
            for (int k = 0; k < 120 && !UnityEngine.SceneManagement.SceneManager.GetSceneByPath(isc).isLoaded; k++) yield return null;
            yield return null;
            var fp = Object.FindFirstObjectByType<FirstPersonController>(); fp.enabled = false;
            var portal = Object.FindObjectsByType<MakeSchool.Interiors.InteriorPortal>(FindObjectsSortMode.None).First(x => x.exteriorName == r.code + "_Exterior"); portal.enabled = false;
            var cc = fp.GetComponent<CharacterController>();
            cc.enabled = false; fp.transform.position = r.corridor + Vector3.up * 0.1f; cc.enabled = true;
            Physics.SyncTransforms(); portal.Tick(fp.transform.position);
            Vector2 a = new(br.points[0].x, br.points[0].z), b = new(br.points[1].x, br.points[1].z);
            if (a.y < b.y) (a, b) = (b, a); // a = 북쪽(호천관)
            Vector2 d = (b - a).normalized, door = new(r.door.x, r.door.z);
            IEnumerator Walk(Vector2 t, string what, float expectY, float tol)
            {
                float time = 0;
                while (new Vector2(t.x - fp.transform.position.x, t.y - fp.transform.position.z).magnitude > 0.2f && time < 30f)
                {
                    fp.transform.rotation = Quaternion.LookRotation(new Vector3(t.x - fp.transform.position.x, 0, t.y - fp.transform.position.z));
                    fp.Step(new Vector2(0, 1), false, false, 1f / 60f); time += 1f / 60f; portal.Tick(fp.transform.position);
                }
                if (time >= 30f)
                {
                    var fwd = new Vector3(t.x - fp.transform.position.x, 0, t.y - fp.transform.position.z).normalized;
                    var near = Physics.OverlapSphere(fp.transform.position + Vector3.up * 0.9f + fwd * 0.45f, 0.5f).Where(c => c.transform != fp.transform).Select(c => $"{c.transform.parent?.name}/{c.name}({c.GetType().Name})");
                    Assert.Fail($"{what}에서 막힘: {fp.transform.position} → ({t.x:0.0}, {t.y:0.0}); 앞 충돌체: {string.Join(", ", near)}");
                }
                Assert.AreEqual(expectY, fp.transform.position.y, tol, $"{what} 높이: {fp.transform.position}");
                yield return null;
            }
            // 문 안쪽 1.2 m까지 → 문 열기(가까운 여닫이 두 짝) → 브리지
            var inDoor = door - d * 1.2f; // 벽 법선 ≈ 브리지 축(북→남)
            yield return Walk(inDoor, "호천관 4층 복도에서 브리지 문 앞", r.door.y, 0.3f);
            var leaves = Object.FindObjectsByType<MakeSchool.Interiors.InteriorDoor>(FindObjectsSortMode.None).Where(x => x.name.StartsWith("BridgeDoor_") && new Vector2(x.transform.position.x - door.x, x.transform.position.z - door.y).magnitude < 2f && Mathf.Abs(x.transform.position.y - r.door.y) < 0.5f).ToList();
            // 실내 씬이 첫 프레임에 스트리머로도 한 번 로드될 수 있어 같은 문이 두 벌일 수 있음 → 찾은 짝을 모두 연다
            Assert.IsTrue(leaves.Count >= 2 && leaves.Count % 2 == 0, $"브리지 문 두 짝(찾은 수 {leaves.Count})");
            foreach (var l in leaves) l.Toggle();
            for (int k = 0; k < 1200 && leaves.Any(l => l.CurrentAngle < 85f); k++) yield return null; // 다 열릴 때까지(프레임 시간에 따라 다름)
            Assert.IsTrue(leaves.All(l => l.CurrentAngle >= 85f), "브리지 문이 다 열리지 않음");
            Physics.SyncTransforms();
            yield return Walk(door + d * 1.6f, "브리지 문 밖(열린 문짝 사이로 곧장)", br.north_floor_y, 0.3f);
            // 브리지 단면(TerraceBridge 가정과 같은 규칙): 기울기 ≤ 8.3%면 경사로, 넘으면 문 앞 단 2 m + 계단 + 남은 구간 평탄(남쪽 높이)
            float bl = (b - a).magnitude, grade = Mathf.Abs(br.south_floor_y - br.north_floor_y) / bl;
            var mid = a + (b - a) * 0.7f;
            yield return Walk(mid, grade <= 0.083f ? "브리지 경사로 70%" : "브리지 계단 위 평탄 구간", grade <= 0.083f ? Mathf.Lerp(br.north_floor_y, br.south_floor_y, 0.7f) : br.south_floor_y, 0.3f);
            var p1 = b + d * 1.5f; var p2 = p1 + new Vector2(-10f, 0.9f);
            yield return Walk(p1, "브리지 남쪽 끝 너머 테라스", br.south_floor_y, 0.4f);
            yield return Walk(p2, "테라스 서쪽", br.south_floor_y, 0.4f);
        }

        /// <summary>
        /// 32단계(일방통행 수정 확인): 호천관 4층 복도 ↔ 브리지 ↔ 흥학관 테라스 ↔ 테라스 서쪽 띠 끝 계단 ↔ 운동장 ↔ 운동장 중심 ↔ 정문(지상)을 갔다가 그대로 돌아온다.
        /// 테라스 위 점은 포장(TerraceBridge, 바닥 ±0.1 m)에 닿는 구간의 가운데를 광선으로 찾는다(벤치·기둥·안쪽 벽 모서리를 비켜). 운동장 → 정문은 walk_routes의 "대운동장 중심" 경로를 거꾸로.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator WalksTerraceBridgePlaygroundBothWays()
        {
            var f = JsonUtility.FromJson<SvFile>(File.ReadAllText("Assets/_Project/Data/streetview_features.json"));
            var br = System.Array.Find(f.items, i => i.id == "feature/glass_bridge");
            if (br == null) Assert.Ignore("feature/glass_bridge 없음");
            var r = JsonUtility.FromJson<BridgeRoute>(File.ReadAllText("Assets/_Project/Data/bridge_route.json"));
            var routes = JsonUtility.FromJson<WalkRoutes>(File.ReadAllText(Routes));
            var pg = routes.routes.Find(x => x.name == "대운동장 중심");
            Assert.IsNotNull(pg, "walk_routes 대운동장 중심");
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Scene,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            foreach (var st in Object.FindObjectsByType<MakeSchool.Interiors.InteriorStreamer>(FindObjectsSortMode.None)) st.enabled = false;
            string isc = $"Assets/_Project/Scenes/Interiors/Interior_{r.code}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(isc, new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
            for (int k = 0; k < 120 && !UnityEngine.SceneManagement.SceneManager.GetSceneByPath(isc).isLoaded; k++) yield return null;
            yield return null;
            var fp = Object.FindFirstObjectByType<FirstPersonController>(); fp.enabled = false;
            Vector3 spawn = fp.transform.position;
            var portal = Object.FindObjectsByType<MakeSchool.Interiors.InteriorPortal>(FindObjectsSortMode.None).First(x => x.exteriorName == r.code + "_Exterior"); portal.enabled = false;
            var cc = fp.GetComponent<CharacterController>();
            cc.enabled = false; fp.transform.position = r.corridor + Vector3.up * 0.1f; cc.enabled = true;
            Physics.SyncTransforms(); portal.Tick(fp.transform.position);
            Vector2 a = new(br.points[0].x, br.points[0].z), b = new(br.points[1].x, br.points[1].z);
            if (a.y < b.y) (a, b) = (b, a);
            Vector2 d = (b - a).normalized, door = new(r.door.x, r.door.z);
            var leaves = Object.FindObjectsByType<MakeSchool.Interiors.InteriorDoor>(FindObjectsSortMode.None).Where(x => x.name.StartsWith("BridgeDoor_") && new Vector2(x.transform.position.x - door.x, x.transform.position.z - door.y).magnitude < 3f).ToList();
            Assert.IsTrue(leaves.Count >= 2, $"브리지 문 짝(찾은 수 {leaves.Count})");
            foreach (var l in leaves) l.Toggle();
            for (int k = 0; k < 1200 && leaves.Any(l => l.CurrentAngle < 85f); k++) yield return null;
            Physics.SyncTransforms();

            float terraceY = br.south_floor_y;
            bool OnPaving(Vector2 q) => Physics.Raycast(new Vector3(q.x, terraceY + 0.75f, q.y), Vector3.down, out var h, 3f) && h.collider.name == "TerraceBridge" && Mathf.Abs(h.point.y - terraceY) < 0.12f;
            Vector2 MidZ(float x) { var zs = Enumerable.Range(0, 140).Select(i => 58f + i * 0.1f).Where(z => OnPaving(new Vector2(x, z))).ToList(); Assert.IsNotEmpty(zs, $"테라스 x {x}"); return new Vector2(x, (zs.Min() + zs.Max()) / 2); }
            Vector2 MidX(float z) { var xs = Enumerable.Range(0, 140).Select(i => 2f + i * 0.1f).Where(x => OnPaving(new Vector2(x, z))).ToList(); Assert.IsNotEmpty(xs, $"테라스 z {z}"); return new Vector2((xs.Min() + xs.Max()) / 2, z); }
            // (점, 기대 높이(NaN이면 안 봄), 이름)
            var legs = new System.Collections.Generic.List<(Vector2 p, float y, string what)>
            {
                (door - d * 1.2f, r.door.y, "호천관 4층 브리지 문 안"),
                (door + d * 1.6f, br.north_floor_y, "브리지 문 밖"),
                (a + (b - a) * 0.7f, float.NaN, "브리지 70%"),
                (b + d * 1.5f, terraceY, "브리지 남쪽 끝 너머 테라스"),
            };
            foreach (float x in new[] { 38f, 32f, 26f, 20f, 15f }) legs.Add((MidZ(x), terraceY, $"테라스 북쪽 띠 x {x}"));
            legs.Add((new Vector2(11.2f, 67.6f), terraceY, "테라스 북서 모서리"));
            foreach (float z in new[] { 63f, 60f, 57f, 54.5f }) legs.Add((MidX(z), terraceY, $"테라스 서쪽 띠 z {z}"));
            var foot = legs[^1].p; legs.Add((new Vector2(foot.x, 51.5f), float.NaN, "테라스 끝 계단 아래(운동장 단)"));
            legs.Add((new Vector2(10f, 47f), float.NaN, "운동장 북쪽 띠"));
            foreach (var q in Enumerable.Reverse(pg.points)) legs.Add((q, float.NaN, "운동장 중심 → 정문 경로"));
            legs.Add((new Vector2(spawn.x, spawn.z), spawn.y, "정문(지상)"));

            IEnumerator Walk((Vector2 p, float y, string what) leg, string dir)
            {
                var t = leg.p; Vector3 st0 = fp.transform.position;
                float time = 0, limit = new Vector2(t.x - st0.x, t.y - st0.z).magnitude / 1.4f * 3f + 4f;
                while (new Vector2(t.x - fp.transform.position.x, t.y - fp.transform.position.z).magnitude > 0.2f && time < limit)
                {
                    fp.transform.rotation = Quaternion.LookRotation(new Vector3(t.x - fp.transform.position.x, 0, t.y - fp.transform.position.z));
                    fp.Step(new Vector2(0, 1), false, false, 1f / 60f); time += 1f / 60f; portal.Tick(fp.transform.position);
                }
                if (time >= limit)
                {
                    var fwd = new Vector3(t.x - fp.transform.position.x, 0, t.y - fp.transform.position.z).normalized;
                    var near = Physics.OverlapSphere(fp.transform.position + Vector3.up * 0.9f + fwd * 0.45f, 0.5f).Where(c => c.transform != fp.transform).Select(c => $"{c.transform.parent?.name}/{c.name}");
                    Assert.Fail($"[{dir}] {leg.what}에서 막힘: {fp.transform.position} → ({t.x:0.0}, {t.y:0.0}); 앞 충돌체: {string.Join(", ", near)}");
                }
                if (!float.IsNaN(leg.y)) Assert.AreEqual(leg.y, fp.transform.position.y, 0.4f, $"[{dir}] {leg.what} 높이: {fp.transform.position}");
                yield return null;
            }
            foreach (var leg in legs) yield return Walk(leg, "가는 길: 호천관 4층 → 정문");
            var back = Enumerable.Reverse(legs).Skip(1).ToList();
            back.Add((r.corridor.x * Vector2.right + r.corridor.z * Vector2.up, r.corridor.y, "호천관 4층 복도"));
            foreach (var leg in back) yield return Walk(leg, "오는 길: 정문 → 호천관 4층");
        }
    }
}
#endif
