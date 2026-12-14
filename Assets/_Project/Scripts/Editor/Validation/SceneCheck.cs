using System.Collections.Generic;
using System.Linq;
using System.Text;
using MakeSchool.Data;
using MakeSchool.EditorTools.Generation;
using MakeSchool.Geo;
using UnityEngine;

namespace MakeSchool.EditorTools.Validation
{
    /// <summary>
    /// 열린 Campus_Main 씬의 실제 충돌체를 레이캐스트해 확인한다 (데이터끼리 비교하는 순환 검증을 피하기 위함).
    ///  - 평면: 위에서 0.5 m 간격으로 내리쏜 광선이 맞은 건물 영역 vs 데이터 외곽선 영역
    ///  - 지면: 보행 표면에 구멍이 없는지, 정문에서 걸어서 이어지는지 (1 m 격자, 0.1 m마다 높이차 0.35 m 이하, 1 m당 1 m 이하, 반지름 0.25 m)
    /// 보행 검사는 격자 근사이며 CharacterController 실제 주행을 대신하지 않는다.
    /// </summary>
    public static class SceneCheck
    {
        /// <summary>진단용: 환경변수 MAKESCHOOL_WALK_DUMP에 경로가 있으면 칸별 (x, z, 모델 Y, 실제 Y)를 CSV로 남긴다.</summary>
        static string DumpPath => System.Environment.GetEnvironmentVariable("MAKESCHOOL_WALK_DUMP");

        public static void Append(StringBuilder sb, CampusModel m, TerrainModel t)
        {
            sb.AppendLine("## 5. 씬 충돌체 검사 (레이캐스트)");
            sb.AppendLine();
            var bRoot = GameObject.Find("[Buildings]"); var eRoot = GameObject.Find("[Environment]");
            if (bRoot == null || eRoot == null) { sb.AppendLine("Campus_Main 씬이 열려 있지 않아 생략."); sb.AppendLine(); return; }
            Physics.SyncTransforms();
            Plan(sb, m, bRoot.transform);
            Walk(sb, m, t, bRoot.transform, eRoot.transform);
        }

        static void Plan(StringBuilder sb, CampusModel m, Transform bRoot)
        {
            sb.AppendLine("| 건물 | 데이터 블록 영역 ㎡ | 씬에서 맞은 영역 ㎡ | 데이터만 ㎡ | 씬만 ㎡ | 보정안과 다른 ㎡ | 최고 Y 씬 / 데이터 |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            const float s = 0.5f;
            foreach (var b in m.buildings)
            {
                var root = bRoot.Find(b.code + "_Exterior");
                var polys = b.blocks.Select(k => Polygon2D.Clean(k.Outline())).Where(p => p.Count >= 3).ToList();
                if (root == null || polys.Count == 0) { sb.AppendLine($"| {b.code} | – | – | – | – | – | 매스 없음 |"); continue; }
                Rect r = Polygon2D.Bounds(polys.SelectMany(p => p).Concat(b.footprintCorrected).ToList());
                int data = 0, hit = 0, onlyData = 0, onlyScene = 0, corr = 0; float top = float.MinValue;
                for (float x = r.xMin - 3.13f; x < r.xMax + 3; x += s)
                    for (float z = r.yMin - 3.13f; z < r.yMax + 3; z += s)
                    {
                        var p = new Vector2(x, z);
                        bool inData = polys.Any(q => Polygon2D.Contains(q, p));
                        bool inScene = false;
                        foreach (var h in Physics.RaycastAll(new Vector3(x, 300, z), Vector3.down, 400f))
                            if (h.collider.transform.IsChildOf(root)) { inScene = true; top = Mathf.Max(top, h.point.y); }
                        if (inData) data++;
                        if (inScene) hit++;
                        if (inData && !inScene) onlyData++;
                        if (inScene && !inData) onlyScene++;
                        if (b.footprintCorrected.Count >= 3 && Polygon2D.Contains(b.footprintCorrected, p) != inScene) corr++;
                    }
                float a = s * s;
                string corrText = b.footprintCorrected.Count >= 3 ? (corr * a).ToString("0.0") : "–";
                sb.AppendLine($"| {b.code} | {data * a:0} | {hit * a:0} | {onlyData * a:0.0} | {onlyScene * a:0.0} | {corrText} | {top:0.00} / {b.blocks.Max(k => k.TopY):0.00} |");
            }
            sb.AppendLine();
        }

        static float Ground(Transform eRoot, float x, float z)
        {
            float g = float.MinValue;
            foreach (var q in Physics.RaycastAll(new Vector3(x, 200, z), Vector3.down, 300f))
                if (q.collider.transform.IsChildOf(eRoot) || q.collider.name.StartsWith("Approach_")) g = Mathf.Max(g, q.point.y); // 28단계 규칙 e: 건물 아래 문 앞 계단(Approach_)도 걷는 면. 빼면 참 옆 지면에서 참으로 바로 오르는 경로가 생김
            return g;
        }

        static void Walk(StringBuilder sb, CampusModel m, TerrainModel t, Transform bRoot, Transform eRoot)
        {
            var campus = m.areas.Find(a => a.role == "campus_boundary");
            var gate = m.Find("B10_MainGate");
            if (campus == null || gate == null || float.IsNaN(gate.marker.x)) { sb.AppendLine("보행 검사 생략: 경계 또는 정문 없음"); return; }
            Rect r = Polygon2D.Bounds(campus.footprint);
            var outdoor = eRoot.Find("Campus_Outdoor");
            int x0 = Mathf.FloorToInt(r.xMin) - 25, z0 = Mathf.FloorToInt(r.yMin) - 25;
            int nx = Mathf.CeilToInt(r.width) + 50, nz = Mathf.CeilToInt(r.height) + 50;
            Vector2 At(int i) => new Vector2(x0 + i % nx + 0.5f, z0 + i / nx + 0.5f);

            var h = new float[nx * nz];
            var dump = string.IsNullOrEmpty(DumpPath) ? null : new StringBuilder();
            int holes = 0, edge = 0; var holeAt = new List<string>();
            for (int i = 0; i < h.Length; i++)
            {
                h[i] = float.NaN;
                Vector2 p = At(i);
                float y = t.SurfaceHeight(p.x, p.y), ground = Ground(eRoot, p.x, p.y);
                if (dump != null) dump.AppendLine($"{p.x:0.0},{p.y:0.0},{y:0.00},{(ground < -1000 ? -999 : ground):0.00}");
                if (!t.extent.Contains(p)) continue; // 지형을 만들지 않는 범위 밖
                if (t.InCut(p)) continue; // 실내가 있는 건물 안 (지형을 비운 곳, 실내 씬이 바닥)
                // 단 경계 1.5 m 안은 1 m 격자 절토면·덮개 모서리라 모델과 다를 수 있음 → 따로 센다
                bool nearEdge = ground > -1000 && t.platforms.Any(q => Polygon2D.DistanceToEdges(q.poly, p) < 1.5f);
                // 급경사에서 1 m 격자 메시는 모델 곡면보다 낮을 수 있으므로, 단 밖에서는 둘러싼 격자 꼭짓점 4개의 최저값을 기준으로 본다
                float limit = y - 0.3f;
                if (!t.TryPlatform(p, out _))
                {
                    float gx = Mathf.Floor(p.x), gz = Mathf.Floor(p.y);
                    limit = Mathf.Min(limit, Mathf.Min(Mathf.Min(t.Height(gx, gz), t.Height(gx + 1, gz)), Mathf.Min(t.Height(gx, gz + 1), t.Height(gx + 1, gz + 1))) - 0.1f);
                }
                if (ground < limit && nearEdge) edge++;
                else if (ground < limit)
                {
                    holes++;
                    if (holeAt.Count < 8) holeAt.Add($"({p.x:0.0}, {p.y:0.0})");
                    if (ground < -1000) continue;
                }
                // 지면 높이에 건물 몸통이 있으면 제외 (안쪽 + 벽 접촉)
                bool block = m.buildings.Any(b => b.blocks.Any(k => !SupportCheck.IsElevated(b, k)
                        && k.TopY > ground + 0.4f && k.BottomY < ground + 1.75f && Polygon2D.Contains(k.Outline(), p)))
                    || Physics.OverlapCapsule(new Vector3(p.x, ground + 0.65f, p.y), new Vector3(p.x, ground + 1.5f, p.y), 0.25f)
                        .Any(c => c.transform.IsChildOf(bRoot) || c.name.StartsWith("Stairs_") || (outdoor != null && c.transform.IsChildOf(outdoor)) || IsRail(c)); // 계단 옆면·펜스·옹벽·난간(32단계)에 몸이 닿는 칸도 제외
                if (!block) h[i] = ground;
            }

            if (dump != null) System.IO.File.WriteAllText(DumpPath, dump.ToString());
            var seen = new bool[h.Length]; var from = new int[h.Length]; var queue = new Queue<int>();
            var routes = new WalkRoutes();
            int g0 = Mathf.FloorToInt(gate.marker.y - z0) * nx + Mathf.FloorToInt(gate.marker.x - x0);
            if (!float.IsNaN(h[g0])) { seen[g0] = true; from[g0] = -1; queue.Enqueue(g0); }
            while (queue.Count > 0)
            {
                int c = queue.Dequeue(), cx = c % nx;
                foreach (int a in new[] { c + 1, c - 1, c + nx, c - nx })
                {
                    if (a < 0 || a >= h.Length || Mathf.Abs(a % nx - cx) > 1 || seen[a] || float.IsNaN(h[a])) continue;
                    if (!Steppable(eRoot, At(c), At(a), h[c], h[a], outdoor)) continue;
                    seen[a] = true; from[a] = c; queue.Enqueue(a);
                }
            }

            int inside = 0, reach = 0;
            for (int i = 0; i < h.Length; i++)
            {
                if (float.IsNaN(h[i]) || !Polygon2D.Contains(campus.footprint, At(i))) continue;
                inside++;
                if (seen[i]) reach++;
            }
            string where = holes > 0 ? " — " + string.Join(", ", holeAt) : "";
            float pct = inside > 0 ? 100f * reach / inside : 0f;
            sb.AppendLine($"보행 격자: 표면 구멍 {holes}칸{where} (단 경계 1.5 m 안에서 모델보다 0.3 m 넘게 낮은 칸 {edge}칸은 절토면·모서리 격자 차이로 별도 집계). 캠퍼스 경계 안 보행 가능 {inside} ㎡ 중 정문에서 이어진 면적 {reach} ㎡ (**{pct:0}%**).");
            sb.AppendLine();
            sb.AppendLine("| 지점 | (x, z) | 정문에서 도달한 가장 가까운 칸까지 m |");
            sb.AppendLine("|---|---|---|");
            var unreached = new List<string>();
            void Row(string name, Vector2 p)
            {
                float best = float.MaxValue; int bi = -1;
                for (int i = 0; i < seen.Length; i++)
                    if (seen[i] && (At(i) - p).magnitude < best) { best = (At(i) - p).magnitude; bi = i; }
                if (bi >= 0) routes.routes.Add(MakeRoute(name, best, bi, from, At));
                if (best > UnreachGap) unreached.Add($"{name} ({p.x:0.0}, {p.y:0.0}): 가장 가까운 도달 칸까지 {(best > 1e6f ? "–" : best.ToString("0.0"))} m");
                sb.AppendLine($"| {name} | ({p.x:0.0}, {p.y:0.0}) | {(best > 1e6f ? "–" : best.ToString("0.0"))} |");
            }
            // 28단계 규칙 e: door_*(P0 문 점)가 있으면 출입구 점(건물 안일 수 있음) 대신 문 점까지
            foreach (var b in m.buildings) foreach (var e in b.entrances) if (!e.IsCandidate) Row("출입구 " + b.code, e.HasDoor ? e.DoorPoint : e.pos);
            foreach (var s in m.spots) Row(s.name, s.pos);
            // 28단계: 거리뷰 높이차 연결의 위 끝(P0 outdoor_stairs). 정문 진입로·보행 경사로·대계단·누리관 옆 계단을 실제로 걸어 오르는지
            var osPath = System.IO.Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data + "/outdoor_stairs.json");
            if (System.IO.File.Exists(osPath))
                foreach (Newtonsoft.Json.Linq.JObject o in (Newtonsoft.Json.Linq.JArray)Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(osPath))["items"])
                {
                    string id = (string)o["id"]; if (!new[] { "sv/1_driveway", "sv/1_side_ramp", "stairs/grand", "sv/4_nuri_side_stairs", "sv/3_pilotis_stairs" }.Contains(id)) continue;
                    var pts = ((Newtonsoft.Json.Linq.JArray)o["points"]).Select(q => (p: new Vector2((float)q["x"], (float)q["z"]), y: (float)q["y"])).ToList();
                    var hi = pts[^1].y < 0 || pts[^1].y >= pts[0].y ? pts[^1] : pts[0]; // y -1 = 미확보(보통 위 끝)
                    Row($"높이차 위 끝 {id}", hi.p);
                }
            // 28단계 규칙 e: 각 단(평탄 단·위 단) 안쪽 한 점까지. 단 가운데가 외곽선 밖이면 삼각분할 첫 조각의 중심
            foreach (var pl in t.platforms)
            {
                var c = Polygon2D.Centroid(pl.poly);
                if (!Polygon2D.Contains(pl.poly, c)) { var tri = Polygon2D.Triangulate(pl.poly); if (tri.Count >= 3) c = (pl.poly[tri[0]] + pl.poly[tri[1]] + pl.poly[tri[2]]) / 3; }
                Row($"단 {pl.id}", c);
            }
            sb.AppendLine();
            sb.AppendLine(unreached.Count == 0 ? $"정문에서 도달 못 한 곳(가장 가까운 도달 칸이 {UnreachGap} m 넘게 떨어짐, 규칙 e): 없음"
                : $"정문에서 도달 못 한 곳(가장 가까운 도달 칸이 {UnreachGap} m 넘게 떨어짐, 규칙 e) {unreached.Count}곳:\n" + string.Join("\n", unreached.Select(u => "- " + u)));
            Unreached.Clear(); Unreached.AddRange(unreached);
            sb.AppendLine();
            System.IO.File.WriteAllText(System.IO.Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.WalkRoutes), JsonUtility.ToJson(routes, true) + "\n");
        }

        /// <summary>28단계 규칙 e: 목적지에서 가장 가까운 도달 칸이 이만큼 넘게 떨어지면 "도달 못 함"(출입구 점이 건물 안 실내 칸에 있어 약 2 m는 보통, 추정).</summary>
        public const float UnreachGap = 3f;
        public static readonly List<string> Unreached = new();

        /// <summary>정문 → 목적지 칸 경로. 방향이 바뀌는 점만 남긴다. 실제 보도가 아니라 격자 최단 경로다.</summary>
        static WalkRoutes.Route MakeRoute(string name, float gap, int end, int[] from, System.Func<int, Vector2> at)
        {
            var cells = new List<Vector2>();
            for (int i = end; i >= 0; i = from[i]) cells.Add(at(i));
            cells.Reverse();
            var r = new WalkRoutes.Route { name = name, gapToTarget = gap };
            for (int i = 0; i < cells.Count; i++)
                if (i == 0 || i == cells.Count - 1 || (cells[i] - cells[i - 1]) != (cells[i + 1] - cells[i])) r.points.Add(cells[i]);
            return r;
        }

        /// <summary>32단계: 난간 충돌체(FacadeModule kind railing). 난간이 막게 된 뒤 격자 경로도 난간을 넘지 않게.</summary>
        static bool IsRail(Collider c) => c.GetComponent<MakeSchool.Buildings.FacadeModule>() is { kind: "railing" };

        /// <summary>두 칸 사이를 0.1 m로 나눠 실제 지면을 쏘아 확인.</summary>
        static bool Steppable(Transform eRoot, Vector2 a, Vector2 b, float h0, float h1, Transform outdoor)
        {
            if (Mathf.Abs(h1 - h0) > 1f) return false;
            // 칸 사이에 펜스·옹벽처럼 얇은 장애물이 있으면 몸 높이(지면 + 0.9 m)에서 막힘
            if (Physics.Linecast(new Vector3(a.x, h0 + 0.9f, a.y), new Vector3(b.x, h1 + 0.9f, b.y), out var hit) && (outdoor != null && hit.collider.transform.IsChildOf(outdoor) || IsRail(hit.collider))) return false;
            float prev = h0; var gs = new float[11]; gs[0] = h0;
            for (int s = 1; s <= 10; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / 10f);
                float g = Ground(eRoot, p.x, p.y);
                if (Mathf.Abs(g - prev) > 0.35f) return false;
                prev = g; gs[s] = g;
                // 29단계: 0.5 m 안에 0.45 m 넘게 오르내리면(약 42°, FirstPersonController slopeLimit 45°보다 조금 엄격) 막힘. 계단(디딤판 0.3·챌판 0.17)은 0.5 m에 약 0.3
                if (s >= 5 && Mathf.Abs(g - gs[s - 5]) > 0.45f * (a - b).magnitude) return false;
            }
            return true;
        }
    }
}
