using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MakeSchool.Data;
using MakeSchool.Geo;
using MakeSchool.Interiors;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// P6 내부 B 등급 시범 (세종관). 층 바닥 = 외관 main 블록의 층 레벨.
    /// 사실: 층별 시설 목록(interiors.json), 외관 외곽선·층 레벨, 출입구 위치, 옥탑 계단실 블록 위치.
    /// 가정(보고서에 명시): 계단실이 옥탑 아래로 이어짐, 장축 중앙 복도, 복도 양쪽 같은 폭의 실, 왕복 계단, 1층 출입구 쪽 실을 로비로 엶,
    /// 시설을 실에 배정한 것. 치수는 interior_defaults.json의 추정(임시).
    /// </summary>
    public static class InteriorGenerator
    {
        public static string ScenePath(string code) => $"{ProjectPaths.Scenes}/Interiors/Interior_{code}.unity";
        public static string Prefab(string code) => $"{ProjectPaths.Buildings}/{code}/Prefabs/{code}_Interior.prefab";
        public static string Meshes(string code) => $"{ProjectPaths.Buildings}/{code}/Models/{code}_Interior_Generated.asset";
        public static string RoutePath(string code) => $"{ProjectPaths.Data}/interior_route_{code}.json";
        /// <summary>interiors.json에 층별 시설이 있고 외관 main 블록이 있는 건물.</summary>
        public static string[] Codes
        {
            get
            {
                string p = Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data, "interiors.json");
                if (!File.Exists(p)) return new string[0];
                return JObject.Parse(File.ReadAllText(p))["buildings"].Where(b => (b["floors"] as JArray)?.Count > 0).Select(b => (string)b["code"]).ToArray();
            }
        }

        public class Cfg
        {
            public float lightSpacing, lightRange, lightIntensity, panelEmission, windowEmission;
            public float lining, partition, corridor, roomW, doorW, doorH, entranceW, entranceH, lobbyW, lane, landing, riser, slab, coreDoorW, loadRadius, unloadMargin;
            public static Cfg Load()
            {
                var o = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data, "interior_defaults.json")));
                float F(string k) => (float)o[k];
                return new Cfg
                {
                    lining = F("exterior_wall_inner_m"), partition = F("partition_m"), corridor = F("corridor_width_m"), roomW = F("room_width_m"),
                    doorW = F("door_width_m"), doorH = F("door_height_m"), entranceW = F("entrance_width_m"), entranceH = F("entrance_height_m"), lobbyW = F("lobby_width_m"),
                    lane = F("stair_lane_width_m"), landing = F("stair_landing_m"), riser = F("stair_riser_max_m"), slab = F("slab_m"), coreDoorW = F("core_door_width_m"),
                    loadRadius = F("load_radius_m"), unloadMargin = F("unload_margin_m"),
                    lightSpacing = F("light_spacing_m"), lightRange = F("light_range_m"), lightIntensity = F("light_intensity"), panelEmission = F("ceiling_panel_emission"), windowEmission = F("window_emission"),
                };
            }
        }

        /// <summary>층 하나의 배치 결과 (검사·보고용).</summary>
        public class Layout
        {
            public string code; public BlockSpec main; public List<Vector2> outline, inner;
            public Vector2 u, v; public float vc, uStart, uEnd;
            public List<float> levels = new(); public List<string> floorNames = new();
            public List<Core> cores = new();
            public Dictionary<int, List<float>> boundaries = new(); // side(+1/−1) → 실 경계 u
            public List<(int floor, Vector2 a, Vector2 b)> walls = new();   // 칸막이·계단실 벽 (평면 선분)
            public List<string> notes = new(), signs = new();
            public int trimmed, dropped, bermedWindows; public List<(int floor, Vector2 a, Vector2 b, float y, float h)> doors = new(); public Vector2 entrance, entranceOut, outer; public string via; public float entranceGround; public int entranceSide; public int lobbyFloor = -1;
            public List<(Vector2 a, Vector2 b, float s0, float s1, float y0, float y1)> windows = new();
            public Vector2 W(float uu, float vv) => u * uu + v * vv;
            public float U(Vector2 p) => Vector2.Dot(p, u);
            public float V(Vector2 p) => Vector2.Dot(p, v);
        }

        public class Core { public string id; public float near, far, v0, v1, doorV; public int dir; public float L0 => v0 + 0.05f; }

        // ---------------------------------------------------------------- 배치

        public static Layout Plan(CampusModel m, string code, Cfg c, JObject interiors, FacadePlan facades)
        {
            var b = m.Find(code); var L = new Layout { code = code };
            L.main = b.blocks.Where(k => k.kind == "main").OrderByDescending(k => Polygon2D.Area(k.Outline())).First();
            L.outline = Polygon2D.Clean(L.main.Outline());
            L.inner = Polygon2D.Offset(L.outline, -c.lining);
            // 장축 = 가장 긴 변 방향 (가정)
            int le = Enumerable.Range(0, L.outline.Count).OrderByDescending(i => (L.outline[(i + 1) % L.outline.Count] - L.outline[i]).magnitude).First();
            L.u = (L.outline[(le + 1) % L.outline.Count] - L.outline[le]).normalized; L.v = new Vector2(-L.u.y, L.u.x);
            var lv = L.main.FloorLevels(); lv.Add(L.main.RoofSlabY);
            L.levels = lv;
            for (int i = 0; i < lv.Count - 1; i++) { int f = i - L.main.floorsBelow; L.floorNames.Add(f < 0 ? "B" + (-f) : (f + 1).ToString()); }

            // 계단실 단서: interiors.json의 cores 좌표를 감싸는 블록(옥탑·계단실), 없으면 이 건물의 stair_core 블록. 아래로 이어진다는 것은 가정
            float bu0 = L.outline.Min(L.U), bu1 = L.outline.Max(L.U), mid = (bu0 + bu1) / 2;
            var data = interiors?["buildings"]?.FirstOrDefault(x => (string)x["code"] == code);
            var coreBlocks = new List<BlockSpec>();
            foreach (var cj in data?["cores"] ?? new JArray())
            {
                var p = new Vector2((float)cj["x"], (float)cj["z"]);
                var k = b.blocks.Concat(b.heldBlocks).Where(x => x != L.main && x.Outline().Count >= 3 && Polygon2D.Contains(x.Outline(), p)).OrderBy(x => Polygon2D.Area(x.Outline())).FirstOrDefault();
                if (k == null) L.notes.Add($"계단실 단서 ({p.x:0.0}, {p.y:0.0})를 감싸는 블록이 없음 → 사용 안 함");
                else if (!coreBlocks.Contains(k)) coreBlocks.Add(k);
            }
            if (coreBlocks.Count == 0) coreBlocks.AddRange(b.blocks.Where(k => k.kind == "stair_core"));
            foreach (var k in coreBlocks)
            {
                var o = k.Outline(); float cu0 = o.Min(L.U), cu1 = o.Max(L.U), cv0 = o.Min(L.V), cv1 = o.Max(L.V);
                var cen = Polygon2D.Centroid(o);
                if (!Polygon2D.Contains(L.inner, cen)) { L.notes.Add($"계단실 {k.id}: 중심이 주 블록({L.main.id}) 안쪽이 아님 → 사용 안 함"); continue; }
                var core = new Core { id = k.id };
                bool south = (cu0 + cu1) / 2 < mid; core.near = south ? cu1 : cu0; core.dir = south ? -1 : 1;
                if (!FitCore(L, c, core, cv0, cv1, core.dir > 0 ? cu1 : cu0)) { L.notes.Add($"경고: 계단실 {k.id}: 폭이나 길이가 모자라 계단을 만들지 않음"); continue; }
                L.cores.Add(core);
            }
            // 쓸 수 있는 계단실 단서가 없으면 추정 계단실: 복도 축 위, 출입구에서 가까운 자리부터 들어가는 곳 (출입구 쪽을 문으로)
            if (L.cores.Count == 0)
            {
                float need = 2 * c.landing + 3.5f, half = 2 * c.lane + 0.3f;
                var ent0 = b.entrances.Where(e => Polygon2D.DistanceToEdges(L.outline, e.pos) <= 2.5f && (!e.IsCandidate || FloorIndex(L, e.floor) >= 0)).OrderBy(e => e.IsCandidate).FirstOrDefault();
                float eu = ent0 != null ? L.U(ent0.pos) : mid;
                var tries = new List<(float near, int dir)>();
                for (float u0 = bu0 + c.lining; u0 + need <= bu1 - c.lining; u0 += 0.5f)
                {
                    int dir = (u0 + need / 2) >= eu ? 1 : -1;
                    tries.Add((dir > 0 ? u0 : u0 + need, dir));
                }
                foreach (var (near, dir) in tries.OrderBy(x => Mathf.Abs(x.near - eu - x.dir * c.lobbyW / 2)))
                {
                    var (a0, a1) = Span(L, near + dir * need / 2); float vcm = (a0 + a1) / 2;
                    var core = new Core { id = "추정 계단실", near = near, dir = dir };
                    if (FitCore(L, c, core, vcm - half / 2 - 0.3f, vcm + half / 2 + 0.3f, near + dir * need) && Mathf.Abs(core.far - core.near) >= need - 0.3f)
                    { L.cores.Add(core); L.notes.Add($"**쓸 수 있는 계단실 단서가 없어 계단 위치는 추정**: 출입구 가까운 복도 축 위(u {Mathf.Min(near, core.far):0.0}~{Mathf.Max(near, core.far):0.0})"); break; }
                }
                if (L.cores.Count == 0) L.notes.Add("경고: 추정 계단실도 들어갈 자리가 없음 → 계단 없음");
            }
            // 복도: 계단실 문 사이 장축 중앙 (가정). 계단실이 있으면 그 v 범위의 겹침 가운데
            if (L.cores.Count > 0) { float a = L.cores.Max(q => q.v0), z = L.cores.Min(q => q.v1); L.vc = a < z ? (a + z) / 2 : L.cores.Average(q => (q.v0 + q.v1) / 2); }
            else { var (a0, a1) = Span(L, mid); L.vc = (a0 + a1) / 2; }
            foreach (var q in L.cores) q.doorV = Mathf.Clamp(L.vc, q.v0 + c.coreDoorW / 2 + 0.1f, q.v1 - c.coreDoorW / 2 - 0.1f);
            var sCore = L.cores.Where(q => q.dir < 0).ToList(); var nCore = L.cores.Where(q => q.dir > 0).ToList();
            L.uStart = sCore.Count > 0 ? sCore.Max(q => q.near) : bu0 + c.lining; L.uEnd = nCore.Count > 0 ? nCore.Min(q => q.near) : bu1 - c.lining;

            // 출입구: 주 블록 외곽선 2.5 m 안. 데이터에 문 층(floor)이 있으면 그 층, 없으면 지면과 가장 가까운 층이 로비 층.
            // 한 단(0.35 m) 안으로 이어지는 것 > 후보가 아닌 것 > 차가 작은 것 순으로 고른다. 후보(candidate)는 문 층이 있을 때만 쓴다.
            // 주 블록에서 2.5 m 넘게 떨어진 출입구는, 같은 1층 바닥의 다른 블록(원통·별동 등) 벽에 있고 거기서 주 블록 가장 가까운 점까지 곧은 길이
            // 그 블록과 주 블록 안으로만 지나가면 "연결 통로(가정)"로 잇는다. 통로 폭은 복도 폭.
            var cands = new List<(EntranceSpec e, int f, float d, float g, Vector2 door, BlockSpec via)>();
            foreach (var e in b.entrances.Where(e => !e.IsCandidate || FloorIndex(L, e.floor) >= 0))
            {
                Vector2 door = e.pos; BlockSpec via = null;
                if (Polygon2D.DistanceToEdges(L.outline, e.pos) > 2.5f)
                {
                    door = ClosestOnEdges(L.outline, e.pos, c.entranceW / 2 + c.lining + 0.3f); // 모서리에서 문 폭만큼 떨어지게
                    via = b.blocks.Where(k => k != L.main && k.floorsAbove > 0 && Mathf.Abs(k.groundFloorY - L.main.groundFloorY) < 0.35f && k.Outline().Count >= 3)
                        .Where(k => { var ko = Polygon2D.Clean(k.Outline()); return (Polygon2D.Contains(ko, e.pos) || Polygon2D.DistanceToEdges(ko, e.pos) < 1f)
                            && Enumerable.Range(1, 19).Select(i => Vector2.Lerp(e.pos, door, i / 20f)).All(s => Polygon2D.Contains(ko, s) || Polygon2D.DistanceToEdges(ko, s) < 0.3f || Polygon2D.Contains(L.outline, s) || Polygon2D.DistanceToEdges(L.outline, s) < 0.3f); })
                        .OrderBy(k => Polygon2D.DistanceToEdges(k.Outline(), e.pos)).FirstOrDefault();
                    if (via == null)
                    {
                        var crossed = Enumerable.Range(0, 21).Select(i => Vector2.Lerp(e.pos, door, i / 20f))
                            .SelectMany(s => b.blocks.Concat(b.heldBlocks).Where(k => k != L.main && k.Outline().Count >= 3 && Polygon2D.Contains(k.Outline(), s)).Select(k => k.id + (k.massStatus == "hold" ? $"({k.kind}, 보류)" : $"({k.kind})")))
                            .Distinct().ToList();
                        L.notes.Add($"출입구 ({e.pos.x:0.0}, {e.pos.y:0.0})는 주 블록 {L.main.id}에서 {Polygon2D.DistanceToEdges(L.outline, e.pos):0.0} m 떨어져 있고, 주 블록까지 곧은 길이 한 블록 안으로 이어지지 않아 쓰지 않음"
                            + (crossed.Count > 0 ? $" (지나는 블록: {string.Join(" → ", crossed)}; 실내는 주 블록만 생성)" : " (블록 밖을 지남)"));
                        continue;
                    }
                }
                int f = FloorIndex(L, e.floor);
                if (f < 0)
                {
                    if (float.IsNaN(e.groundY)) continue;
                    f = Enumerable.Range(0, L.levels.Count - 1).OrderBy(i => Mathf.Abs(e.groundY - L.levels[i])).First();
                }
                float g = float.IsNaN(e.groundY) ? L.levels[f] : e.groundY;
                cands.Add((e, f, Mathf.Abs(g - L.levels[f]), g, door, via));
            }
            var best = cands.OrderBy(x => x.d > 0.35f).ThenBy(x => x.e.IsCandidate).ThenBy(x => x.via != null).ThenBy(x => x.d).FirstOrDefault();
            if (best.e != null)
            {
                L.entrance = best.door; L.entranceGround = best.g; L.lobbyFloor = best.f;
                if (best.via != null) { L.outer = best.e.pos; L.via = best.via.id; L.notes.Add($"**연결 통로(가정)**: 출입구 ({best.e.pos.x:0.0}, {best.e.pos.y:0.0})는 {best.via.id}({best.via.kind}) 벽에 있음 → 주 블록 벽 ({best.door.x:0.0}, {best.door.y:0.0})까지 {(best.door - best.e.pos).magnitude:0.0} m 통로(폭 {c.corridor} m)를 {L.floorNames[best.f]}층 바닥 높이로 둠"); }
                int ei = Enumerable.Range(0, L.outline.Count).OrderBy(i => Polygon2D.DistanceToSegment(L.entrance, L.outline[i], L.outline[(i + 1) % L.outline.Count])).First();
                L.entranceOut = Polygon2D.OutwardNormal(L.outline[ei], L.outline[(ei + 1) % L.outline.Count]);
                L.entranceSide = Mathf.Abs(Vector2.Dot(L.entranceOut, L.v)) > 0.7f ? (Vector2.Dot(L.entranceOut, L.v) > 0 ? 1 : -1) : 0; // 0 = 장축 끝
                L.notes.Add($"출입구 ({best.e.pos.x:0.0}, {best.e.pos.y:0.0}) → {L.floorNames[best.f]}층" + (FloorIndex(L, best.e.floor) >= 0 ? $" (데이터의 문 층 {best.e.floor}, {best.e.floorConf})" : " (지면과 가장 가까운 층)") + (best.e.IsCandidate ? " — **후보(candidate) 출입구**" : "") + (float.IsNaN(best.e.groundY) ? " — 지면값 없음" : ""));
                if (best.d > 0.35f) L.notes.Add($"출입구 지면 {best.g:0.00}과 그 층({L.floorNames[best.f]}) 바닥 {L.levels[best.f]:0.00}의 차 {best.d:0.00} m (확인 필요)");
            }
            else L.notes.Add("출입구 미확보 → 진입 장치·보행 테스트 없음");

            // 관측 입면의 창 (같은 FacadeBuilder로 계산)
            if (facades != null)
            {
                var mb = new MeshBuilder(2);
                foreach (var w in facades.walls.Where(w => w.blockId == L.main.id))
                {
                    int ei = FacadePlan.Resolve(w, L.main, L.outline, out _); if (ei < 0) continue;
                    var fb = new FacadeBuilder(mb, 0, 1);
                    fb.Wall(L.main, w, L.outline[ei], L.outline[(ei + 1) % L.outline.Count], _ => 0, new List<string>());
                    Vector2 ea = L.outline[ei], eb = L.outline[(ei + 1) % L.outline.Count];
                    var berm = L.main.bermed.FirstOrDefault(x => Mathf.Abs(Vector2.Dot((eb - ea).normalized, (x.b - x.a).normalized)) > 0.99f && Polygon2D.DistanceToSegment((ea + eb) / 2, x.a, x.b) < 1.5f);
                    foreach (var s in fb.spans)
                    {
                        if (berm != null)
                        {
                            float gtop = L.main.groundFloorY + berm.aboveFloorMax;
                            if (s.y1 <= gtop + 0.01f) { L.bermedWindows++; continue; }
                            if (s.y0 < gtop) { L.windows.Add((s.a, s.b, s.s0, s.s1, gtop, s.y1)); L.bermedWindows++; continue; }
                        }
                        L.windows.Add(s);
                    }
                }
            }

            // 실 경계: 같은 폭으로 나누고, 그 쪽 바깥벽의 창 위에 오면 가장 가까운 창 사이로 옮김
            float len = L.uEnd - L.uStart; int n = Mathf.Max(1, Mathf.RoundToInt(len / c.roomW));
            foreach (int side in new[] { 1, -1 })
            {
                var spans = L.windows.Where(w => Mathf.Sign(L.V((w.a + w.b) / 2) - L.vc) == side)
                    .Select(w => { float ua = L.U(w.a + (w.b - w.a).normalized * w.s0), ub = L.U(w.a + (w.b - w.a).normalized * w.s1); return (Mathf.Min(ua, ub), Mathf.Max(ua, ub)); }).Distinct().OrderBy(s => s.Item1).ToList();
                var list = new List<float>();
                for (int i = 1; i < n; i++)
                {
                    float x = L.uStart + len * i / n, orig = x;
                    var hit = spans.FirstOrDefault(s => x > s.Item1 - c.partition && x < s.Item2 + c.partition);
                    if (hit != default)
                    {
                        // 창 사이(이웃 창과의 가운데) 후보 중 가장 가까운 곳
                        var gaps = new List<float>();
                        for (int j = 0; j + 1 < spans.Count; j++) if (spans[j + 1].Item1 > spans[j].Item2) gaps.Add((spans[j].Item2 + spans[j + 1].Item1) / 2);
                        var g2 = gaps.Where(g => Mathf.Abs(g - orig) < c.roomW / 2).OrderBy(g => Mathf.Abs(g - orig)).ToList();
                        if (g2.Count > 0) { x = g2[0]; L.notes.Add($"{(side > 0 ? "+v" : "−v")}쪽 실 경계 u {orig:0.0} → {x:0.0} (창을 피해 옮김)"); }
                        else { L.notes.Add($"{(side > 0 ? "+v" : "−v")}쪽 실 경계 u {orig:0.0}: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침"); continue; }
                    }
                    list.Add(x);
                }
                L.boundaries[side] = list.Distinct().OrderBy(x => x).ToList();
            }
            return L;
        }

        /// <summary>계단실 v 범위를 안쪽 외곽선에 맞추고, 두 차선이 다 들어가는 먼 끝(far)을 찾는다.</summary>
        static bool FitCore(Layout L, Cfg c, Core core, float cv0, float cv1, float limit)
        {
            var (iv0, iv1) = Span(L, core.near + core.dir * 0.3f);
            core.v0 = Mathf.Max(cv0, iv0 + 0.02f); core.v1 = Mathf.Min(cv1, iv1 - 0.02f);
            float far = core.near;
            for (float uu = core.near; core.dir * (limit - uu) > 0; uu += core.dir * 0.05f)
            {
                var (a0, a1) = Span(L, uu);
                if (a0 > core.v0 - 0.01f || a1 < core.L0 + 2 * c.lane + 0.05f) break;
                far = uu;
            }
            core.far = far;
            return Mathf.Abs(core.far - core.near) >= 2 * c.landing + 1.5f && core.v1 - core.v0 >= 2 * c.lane + 0.1f;
        }

        /// <summary>u 위치에서 안쪽 외곽선이 덮는 v 범위 (가장 넓은 구간).</summary>
        static (float, float) Span(Layout L, float uu)
        {
            var hits = new List<float>(); var p = L.inner;
            for (int i = 0; i < p.Count; i++)
            {
                float a = L.U(p[i]), b2 = L.U(p[(i + 1) % p.Count]);
                if ((a <= uu) == (b2 <= uu)) continue;
                hits.Add(Mathf.Lerp(L.V(p[i]), L.V(p[(i + 1) % p.Count]), (uu - a) / (b2 - a)));
            }
            hits.Sort();
            float best0 = 0, best1 = 0;
            for (int i = 0; i + 1 < hits.Count; i += 2) if (hits[i + 1] - hits[i] > best1 - best0) { best0 = hits[i]; best1 = hits[i + 1]; }
            return (best0, best1);
        }

        /// <summary>선분 a→b 중 안쪽 외곽선 안이고 계단실 밖인 구간들.</summary>
        static List<(Vector2, Vector2)> Runs(Layout L, Vector2 a, Vector2 b, bool avoidCores = true)
        {
            var res = new List<(Vector2, Vector2)>(); float len = (b - a).magnitude; int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.05f));
            int start = -1;
            for (int i = 0; i <= n; i++)
            {
                var p = Vector2.Lerp(a, b, (float)i / n);
                bool ok = Polygon2D.Contains(L.inner, p) && (!avoidCores || !L.cores.Any(q => InCore(L, q, p, 0.05f)));
                if (ok && start < 0) start = i;
                if ((!ok || i == n) && start >= 0) { int end = ok ? i : i - 1; if (end > start) res.Add((Vector2.Lerp(a, b, (float)start / n), Vector2.Lerp(a, b, (float)end / n))); start = -1; }
            }
            return res;
        }

        /// <summary>외곽선 위 가장 가까운 점. 각 변의 양 끝 margin 안쪽으로만 (모서리에 문이 걸리지 않게).</summary>
        static Vector2 ClosestOnEdges(IList<Vector2> poly, Vector2 p, float margin = 0)
        {
            Vector2 best = poly[0]; float bd = float.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count], d = b - a;
                float len = d.magnitude; if (len < 2 * margin + 0.01f) continue;
                float t = Mathf.Clamp(Vector2.Dot(p - a, d) / d.sqrMagnitude, margin / len, 1 - margin / len);
                var q = a + d * t; float dd = (q - p).sqrMagnitude;
                if (dd < bd) { bd = dd; best = q; }
            }
            return best;
        }

        /// <summary>연결 통로: 바깥 출입구(L.outer)에서 주 블록 벽(L.entrance)까지 바닥·양 옆 벽·천장. 주 블록 벽 안쪽(lining)까지 늘린다.</summary>
        /// <summary>연결 통로 바닥 사각형 (지형도 이 안은 비운다).</summary>
        public static List<Vector2> PassageRect(Layout L, Cfg c)
        {
            Vector2 dir = (L.entrance - L.outer).normalized, per = new Vector2(-dir.y, dir.x);
            Vector2 a = L.outer - dir * 0.3f, z = L.entrance + dir * (c.lining + 0.3f); float w = c.corridor / 2;
            var rect = new List<Vector2> { a - per * w, z - per * w, z + per * w, a + per * w };
            if (Polygon2D.SignedArea(rect) < 0) rect.Reverse();
            return rect;
        }

        static void Passage(Transform root, Layout L, Cfg c, Material[] mats, List<Mesh> meshes)
        {
            Vector2 dir = (L.entrance - L.outer).normalized;
            float y = L.levels[L.lobbyFloor], top = y + c.entranceH + 0.4f;
            var rect = PassageRect(L, c);
            var mb = new MeshBuilder(mats.Length);
            Slab(mb, 1, rect, new List<List<Vector2>>(), y, y - c.slab);
            Slab(mb, 0, rect, new List<List<Vector2>>(), top + c.slab, top, onlyDown: true);
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = rect[i], q = rect[(i + 1) % 4];
                if (Mathf.Abs(Vector2.Dot((q - p).normalized, dir)) > 0.9f) InwardWall(mb, 0, p, q, y, top, -1, 0, 0);
            }
            var mesh = mb.ToMesh($"{L.code}_Interior_Passage"); meshes.Add(mesh);
            var go = new GameObject("Passage"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        /// <summary>"1F"→ "1"층, "B1"→ "B1"층의 층 번호(levels 인덱스). 없거나 "미확인"이면 −1.</summary>
        static int FloorIndex(Layout L, string floor)
        {
            if (string.IsNullOrEmpty(floor)) return -1;
            string n = floor.EndsWith("F") ? floor.Substring(0, floor.Length - 1) : floor;
            return L.floorNames.IndexOf(n);
        }

        /// <summary>로비 중심 u: 출입구 u를 복도 구간 안으로 당긴 값.</summary>
        public static float LobbyU(Layout L, Cfg c) => Mathf.Clamp(L.U(L.entrance), L.uStart + c.lobbyW / 2, L.uEnd - c.lobbyW / 2);

        /// <summary>실내 벽 끝이 관측 입면의 창(같은 층 높이) 앞 0.6 m 안에 닿으면 그 끝을 창에서 0.65 m 떨어지게 줄인다(가정: 창 앞은 벽을 띄움).</summary>
        static (Vector2, Vector2) Trim(Layout L, (Vector2 a, Vector2 b) s, float y0, float y1, Cfg c)
        {
            Vector2 a = s.a, b = s.b; float lim = c.lining + 0.65f;
            foreach (var w in L.windows)
            {
                if (w.y1 <= y0 || w.y0 >= y1) continue;
                Vector2 d = (w.b - w.a).normalized;
                Vector2 Fix(Vector2 p, Vector2 other)
                {
                    float sp = Vector2.Dot(p - w.a, d), dist = Polygon2D.DistanceToSegment(p, w.a, w.b);
                    if (dist >= lim - 0.01f || sp <= w.s0 || sp >= w.s1) return p;
                    float dOther = Polygon2D.DistanceToSegment(other, w.a, w.b);
                    if (dOther <= dist + 1e-3f) return p; // 벽이 창과 나란하면 줄이지 않음
                    float t = (lim - dist) / (dOther - dist);
                    if (t >= 1) return p;
                    L.trimmed++;
                    return Vector2.Lerp(p, other, t);
                }
                a = Fix(a, b); b = Fix(b, a);
                // 두 끝이 모두 창 앞에 있으면(창과 거의 나란한 벽) 이 층에서는 그 벽을 만들지 않음
                bool Near(Vector2 p) { float sp = Vector2.Dot(p - w.a, d); return Polygon2D.DistanceToSegment(p, w.a, w.b) < lim - 0.01f && sp > w.s0 && sp < w.s1; }
                if (Near(a) || Near(b)) { L.dropped++; return (a, a); }
            }
            return (a, b);
        }

        static bool InCore(Layout L, Core q, Vector2 p, float pad)
        {
            float uu = L.U(p), vv = L.V(p), u0 = Mathf.Min(q.near, q.far), u1 = Mathf.Max(q.near, q.far);
            return uu > u0 - pad && uu < u1 + pad && vv > q.v0 - pad && vv < q.v1 + pad;
        }

        // ---------------------------------------------------------------- 생성

        /// <summary>배치만 계산한다 (씬 조립·성능 시점용). 자료가 없으면 null.</summary>
        public static Layout TryPlan(CampusModel m, string code)
        {
            string ip = Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data, "interiors.json");
            if (!File.Exists(ip) || m.Find(code) == null || !m.Find(code).blocks.Any(k => k.kind == "main")) return null;
            return Plan(m, code, Cfg.Load(), JObject.Parse(File.ReadAllText(ip)), FacadePlan.Load());
        }

        public static List<string> GenerateAll(CampusModel m)
        {
            var log = new List<string>();
            string ip = Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data, "interiors.json");
            if (!File.Exists(ip)) return log;
            var interiors = JObject.Parse(File.ReadAllText(ip)); var facades = FacadePlan.Load(); var c = Cfg.Load();
            foreach (var code in Codes) log.AddRange(Generate(m, code, c, interiors, facades));
            return log;
        }

        public static List<string> Generate(CampusModel m, string code, Cfg c, JObject interiors, FacadePlan facades)
        {
            var L = Plan(m, code, c, interiors, facades); var log = new List<string>();
            var data = interiors["buildings"].FirstOrDefault(x => (string)x["code"] == code);
            var bundle = BuildingGenerator.LoadOrCreateBundle(Meshes(code));
            var root = new GameObject(code + "_Interior");
            var meshes = new List<Mesh>();
            var mats = new[] { GreyboxMaterials.Get("InteriorWall", new Color(0.86f, 0.86f, 0.83f)), GreyboxMaterials.Get("InteriorFloor", new Color(0.56f, 0.56f, 0.53f)),
                GreyboxMaterials.Get("Door", new Color(0.45f, 0.36f, 0.27f)), GreyboxMaterials.Stairs,
                Emissive("InteriorCeilingLight", new Color(1f, 0.97f, 0.9f), c.panelEmission), Emissive("InteriorWindow", new Color(0.62f, 0.74f, 0.82f), c.windowEmission) };
            const int SW = 0, SF = 1, SD = 2, SS = 3, SP = 4, SG = 5;
            int floors = L.levels.Count - 1;
            var facil = new Dictionary<string, List<string>>();
            foreach (var f in data?["floors"] ?? new JArray()) facil[(string)f["floor"]] = f["facilities"].Select(x => (string)x["name"]).ToList();

            for (int fi = 0; fi < floors; fi++)
            {
                float y0 = L.levels[fi], y1 = L.levels[fi + 1], top = y1; // 벽은 다음 층 바닥까지(슬래브 두께만큼 틈이 생기지 않게)
                var mb = new MeshBuilder(6);
                // 바닥 슬래브 (계단 구멍 제외, 맨 아래층은 구멍 없음) + 아래층 천장
                var holes = fi == 0 ? new List<List<Vector2>>() : L.cores.Select(q => Rect(L, q.near + q.dir * c.landing, q.far, q.v0, q.v1)).ToList();
                Slab(mb, SF, L.inner, holes, y0, y0 - c.slab);
                if (fi == floors - 1) Slab(mb, SW, L.inner, new List<List<Vector2>>(), y1 + 0.01f, y1 - c.slab, onlyDown: true);
                // 바깥벽 안쪽면 (1층 출입구에 문 구멍)
                for (int i = 0; i < L.inner.Count; i++)
                {
                    Vector2 a = L.inner[i], b2 = L.inner[(i + 1) % L.inner.Count];
                    float gapS = -1;
                    if (fi == L.lobbyFloor && L.entrance != default)
                    {
                        float s = Vector2.Dot(L.entrance - a, (b2 - a).normalized);
                        if (s > 0 && s < (b2 - a).magnitude && Polygon2D.DistanceToSegment(L.entrance, a, b2) < c.lining + 1.5f) gapS = s;
                    }
                    InwardWall(mb, SW, a, b2, y0, top, gapS, c.entranceW, y0 + c.entranceH);
                }
                // 복도 벽과 실 칸막이
                bool lobbyHere = fi == L.lobbyFloor;
                var names = facil.TryGetValue(L.floorNames[fi], out var fl) ? new List<string>(fl) : new List<string>();
                var rooms = new List<(int side, float u0, float u1)>();
                foreach (int side in new[] { 1, -1 })
                {
                    var bnd = new List<float> { L.uStart }; bnd.AddRange(L.boundaries[side]); bnd.Add(L.uEnd);
                    float vw = L.vc + side * c.corridor / 2;
                    for (int r = 0; r + 1 < bnd.Count; r++)
                    {
                        float r0 = bnd[r], r1 = bnd[r + 1];
                        bool lobby = lobbyHere && (side == L.entranceSide || L.entranceSide == 0) && r1 > LobbyU(L, c) - c.lobbyW / 2 && r0 < LobbyU(L, c) + c.lobbyW / 2;
                        if (!lobby)
                        {
                            float dc = (r0 + r1) / 2;
                            foreach (var (p, q) in Runs(L, L.W(r0, vw), L.W(r1, vw)).Select(s => Trim(L, s, y0, y1, c)).Where(s => (s.Item2 - s.Item1).magnitude > 0.05f))
                                PartitionWithDoor(mb, SW, SD, p, q, y0, top, L.W(dc, vw), c, L, fi);
                            rooms.Add((side, r0, r1));
                            // 문 옆 표지 (시설 배정은 추정)
                            if (names.Count > 0)
                            {
                                string nm = names[0]; names.RemoveAt(0);
                                var signPos = L.W(dc + c.doorW, vw - side * (c.partition / 2 + 0.02f));
                                Sign(root.transform, nm, new Vector3(signPos.x, y0 + 1.6f, signPos.y), -side * L.v, $"F{L.floorNames[fi]}_{side}_{r}");
                                L.signs.Add($"{L.floorNames[fi]}층 {(side > 0 ? "+v" : "−v")}쪽 {r + 1}번째 실: {nm}");
                            }
                        }
                        // 실 사이 칸막이 (로비 안은 없음)
                        if (r + 1 < bnd.Count - 1)
                        {
                            bool lobbyNext = lobbyHere && (side == L.entranceSide || L.entranceSide == 0) && bnd[r + 2] > LobbyU(L, c) - c.lobbyW / 2 && r1 < LobbyU(L, c) + c.lobbyW / 2;
                            if (lobby && lobbyNext) continue;
                            foreach (var (p, q) in Runs(L, L.W(r1, vw), L.W(r1, vw + side * 30)).Select(s => Trim(L, s, y0, y1, c)).Where(s => (s.Item2 - s.Item1).magnitude > 0.05f))
                            { Partition(mb, SW, p, q, y0, top, c); L.walls.Add((fi, p, q)); }
                        }
                    }
                }
                foreach (var nm in names) L.notes.Add($"{L.floorNames[fi]}층 시설 \"{nm}\"은 남는 실이 없어 표지를 붙이지 못함");
                // 계단실 벽과 계단
                foreach (var q in L.cores)
                {
                    float u0 = Mathf.Min(q.near, q.far), u1 = Mathf.Max(q.near, q.far);
                    var edges = new[] { (L.W(q.near, q.v0), L.W(q.near, q.v1), true), (L.W(q.far, q.v0), L.W(q.far, q.v1), false), (L.W(u0, q.v0), L.W(u1, q.v0), false), (L.W(u0, q.v1), L.W(u1, q.v1), false) };
                    foreach (var (a, b2, door) in edges)
                        foreach (var (p, r) in Runs(L, a, b2, avoidCores: false).Select(s => Trim(L, s, y0, y1, c)).Where(s => (s.Item2 - s.Item1).magnitude > 0.05f))
                        {
                            if (door) PartitionWithDoor(mb, SW, -1, p, r, y0, top, L.W(q.near, q.doorV), c, L, fi, c.coreDoorW, 2.3f);
                            else Partition(mb, SW, p, r, y0, top, c);
                            L.walls.Add((fi, p, r));
                        }
                    if (fi < floors - 1) Flights(mb, SS, L, q, y0, y1, c);
                }
                // 실내 쪽 창: 외관 입면의 창 위치를 바깥벽 안쪽면에 유리 면으로 (관측 면만, placeholder 면은 없음)
                foreach (var w in L.windows)
                {
                    if (w.y1 <= y0 || w.y0 >= y1) continue;
                    Vector2 d = (w.b - w.a).normalized, inN = -Polygon2D.OutwardNormal(w.a, w.b);
                    Vector2 p0 = w.a + d * w.s0 + inN * (c.lining + 0.01f), p1 = w.a + d * w.s1 + inN * (c.lining + 0.01f);
                    float ya = Mathf.Max(w.y0, y0), yb = Mathf.Min(w.y1, top - c.slab);
                    if (yb > ya + 0.1f) mb.Quad(SG, V3(p0, ya), V3(p1, ya), V3(p1, yb), V3(p0, yb), new Vector3(inN.x, 0, inN.y), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
                // 복도 천장 조명: 발광판 + 저비용 점광원 (Forward+, 그림자 없음). 닫힌 실 안은 보이지 않아 넣지 않음
                float ceil = top - c.slab - 0.02f;
                int nl = Mathf.Max(1, Mathf.RoundToInt((L.uEnd - L.uStart) / c.lightSpacing));
                for (int k = 0; k < nl; k++)
                {
                    float uu = L.uStart + (L.uEnd - L.uStart) * (k + 0.5f) / nl;
                    var cp = L.W(uu, L.vc);
                    if (!Polygon2D.Contains(L.inner, cp)) continue;
                    var pr = Rect(L, uu - 0.6f, uu + 0.6f, L.vc - 0.3f, L.vc + 0.3f);
                    mb.Quad(SP, V3(pr[0], ceil), V3(pr[1], ceil), V3(pr[2], ceil), V3(pr[3], ceil), Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    var lg = new GameObject($"Light_F{L.floorNames[fi]}_{k}"); lg.transform.SetParent(root.transform, false);
                    lg.transform.position = V3(cp, ceil - 0.3f);
                    var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.range = c.lightRange; li.intensity = c.lightIntensity; li.shadows = LightShadows.None; li.color = new Color(1f, 0.96f, 0.9f);
                    li.lightmapBakeType = LightmapBakeType.Realtime;
                }
                if (mb.TriangleCount == 0) continue;
                var mesh = mb.ToMesh($"{code}_Interior_F{L.floorNames[fi]}"); meshes.Add(mesh);
                var go = new GameObject("Floor_" + L.floorNames[fi]); go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }

            Doors(root.transform, L, c, mats[SD], meshes);
            if (L.via != null) Passage(root.transform, L, c, mats, meshes);

            // 진입 장치
            var portal = root.AddComponent<InteriorPortal>();
            portal.displayName = m.Find(code).name; portal.levels = L.levels.Take(L.levels.Count - 1).ToList(); portal.floorNames = new List<string>(L.floorNames);
            portal.exteriorName = code + "_Exterior"; portal.inner = new List<Vector2>(L.inner); portal.bottomY = L.levels[0]; portal.topY = L.levels[^1];
            if (L.entrance != default)
            {
                float ly = L.levels[L.lobbyFloor];
                portal.entranceCenter = new Vector3(L.entrance.x, ly + 1.2f, L.entrance.y); portal.entranceSize = new Vector3(4, 3, 4);
                if (L.via != null) // 통로 전체와 바깥 출발점까지 덮는 상자
                {
                    Vector2 o2 = L.outer + (L.outer - L.entrance).normalized * 2.5f;
                    var bb = Polygon2D.Bounds(new List<Vector2> { o2, L.entrance }); bb.min -= Vector2.one * 2f; bb.max += Vector2.one * 2f;
                    portal.entranceCenter = new Vector3(bb.center.x, ly + 1.2f, bb.center.y); portal.entranceSize = new Vector3(bb.width, 3, bb.height);
                }
            }

            BuildingGenerator.ReplaceMeshes(bundle, meshes, root);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, Prefab(code));
            Object.DestroyImmediate(root);
            SaveScene(code);
            WriteRoute(L, c);
            Last[code] = L;
            log.Add($"내부 {code}: {floors}개 층, 계단실 {L.cores.Count}개, 표지 {L.signs.Count}개, 막힌 창 {CheckWindows(L, c).Count}개");
            foreach (var n in L.notes) log.Add($"  내부 {code} {n}");
            return log;
        }

        public static readonly Dictionary<string, Layout> Last = new();

        static Material Emissive(string name, Color col, float e)
        {
            var m = GreyboxMaterials.Get(name, col, 0.3f);
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", col * e);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        static List<Vector2> Rect(Layout L, float ua, float ub, float v0, float v1)
        {
            float u0 = Mathf.Min(ua, ub), u1 = Mathf.Max(ua, ub);
            var r = new List<Vector2> { L.W(u0, v0), L.W(u1, v0), L.W(u1, v1), L.W(u0, v1) };
            if (Polygon2D.SignedArea(r) < 0) r.Reverse();
            return r;
        }

        /// <summary>다각형을 삼각분할하고 구멍(볼록)들을 빼서 윗면(y)과 아랫면(yb)을 만든다.</summary>
        static void Slab(MeshBuilder mb, int s, List<Vector2> poly, List<List<Vector2>> holes, float y, float yb, bool onlyDown = false)
        {
            var tri = Polygon2D.Triangulate(poly);
            for (int i = 0; i + 2 < tri.Count; i += 3)
            {
                var pieces = new List<List<Vector2>> { new() { poly[tri[i]], poly[tri[i + 1]], poly[tri[i + 2]] } };
                foreach (var h in holes)
                {
                    var next = new List<List<Vector2>>();
                    foreach (var p in pieces)
                    {
                        var rest = p;
                        for (int e = 0; e < h.Count && rest.Count >= 3; e++)
                        {
                            Vector2 a = h[e], b = h[(e + 1) % h.Count];
                            var outside = Half(rest, a, b, false); if (outside.Count >= 3) next.Add(outside);
                            rest = Half(rest, a, b, true);
                        }
                    }
                    pieces = next;
                }
                foreach (var p in pieces)
                    for (int j = 1; j + 1 < p.Count; j++)
                    {
                        if (Mathf.Abs(Polygon2D.Cross(p[j] - p[0], p[j + 1] - p[0])) < 1e-5f) continue;
                        if (!onlyDown) mb.Tri(s, V3(p[0], y), V3(p[j], y), V3(p[j + 1], y), Vector3.up, p[0], p[j], p[j + 1]);
                        mb.Tri(s, V3(p[0], yb), V3(p[j], yb), V3(p[j + 1], yb), Vector3.down, p[0], p[j], p[j + 1]);
                    }
            }
        }

        /// <summary>변 a→b의 왼쪽(CCW 다각형의 안쪽)을 남기면 inside=true.</summary>
        static List<Vector2> Half(List<Vector2> poly, Vector2 a, Vector2 b, bool inside)
        {
            var o = new List<Vector2>(); Vector2 d = b - a;
            for (int j = 0; j < poly.Count; j++)
            {
                Vector2 p = poly[j], q = poly[(j + 1) % poly.Count];
                float sp = Polygon2D.Cross(d, p - a) * (inside ? 1 : -1), sq = Polygon2D.Cross(d, q - a) * (inside ? 1 : -1);
                if (sp >= 0) o.Add(p);
                if ((sp >= 0) != (sq >= 0)) o.Add(Vector2.Lerp(p, q, sp / (sp - sq)));
            }
            return o;
        }

        static Vector3 V3(Vector2 p, float y) => new(p.x, y, p.y);

        static void InwardWall(MeshBuilder mb, int s, Vector2 a, Vector2 b, float y0, float y1, float gapS, float gapW, float gapTop)
        {
            Vector2 d = (b - a).normalized; Vector2 inN = -Polygon2D.OutwardNormal(a, b); var n = new Vector3(inN.x, 0, inN.y);
            void Q(Vector2 p, Vector2 q, float ya, float yb) { if ((q - p).magnitude > 0.01f && yb > ya + 0.01f) mb.Quad(s, V3(p, ya), V3(q, ya), V3(q, yb), V3(p, yb), n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up); }
            if (gapS < 0) { Q(a, b, y0, y1); return; }
            Vector2 g0 = a + d * (gapS - gapW / 2), g1 = a + d * (gapS + gapW / 2);
            Q(a, g0, y0, y1); Q(g1, b, y0, y1); Q(g0, g1, gapTop, y1);
        }

        static void Partition(MeshBuilder mb, int s, Vector2 a, Vector2 b, float y0, float y1, Cfg c)
        {
            Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x) * (c.partition / 2);
            foreach (float k in new[] { 1f, -1f })
            {
                var nn = new Vector3(n.x, 0, n.y) * k;
                mb.Quad(s, V3(a + n * k, y0), V3(b + n * k, y0), V3(b + n * k, y1), V3(a + n * k, y1), nn, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
            mb.Quad(s, V3(a + n, y1), V3(b + n, y1), V3(b - n, y1), V3(a - n, y1), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        /// <summary>문 구멍이 있는 칸막이. doorSub ≥ 0이면 구멍에 닫힌 문짝(B 등급)을 넣는다.</summary>
        static void PartitionWithDoor(MeshBuilder mb, int s, int doorSub, Vector2 a, Vector2 b, float y0, float y1, Vector2 doorAt, Cfg c, Layout L, int fi, float w = -1, float h = -1)
        {
            if (w < 0) w = c.doorW; if (h < 0) h = c.doorH;
            Vector2 d = (b - a).normalized; float len = (b - a).magnitude, s0 = Vector2.Dot(doorAt - a, d);
            if (s0 - w / 2 < 0.1f || s0 + w / 2 > len - 0.1f || Polygon2D.DistanceToSegment(doorAt, a, b) > 0.05f) { Partition(mb, s, a, b, y0, y1, c); L.walls.Add((fi, a, b)); return; }
            Vector2 g0 = a + d * (s0 - w / 2), g1 = a + d * (s0 + w / 2);
            Partition(mb, s, a, g0, y0, y1, c); Partition(mb, s, g1, b, y0, y1, c); Partition(mb, s, g0, g1, y0 + h, y1, c);
            L.walls.Add((fi, a, g0)); L.walls.Add((fi, g1, b));
            if (doorSub >= 0) L.doors.Add((fi, g0, g1, y0, h));
        }

        const float SignCull = 0.05f, DoorCull = 0.04f;

        /// <summary>여닫는 문: 경첩(g0)에 놓인 상자. 실 쪽으로 열리게 각도 부호를 정한다. 같은 크기는 메시 하나를 같이 쓴다.</summary>
        static void Doors(Transform root, Layout L, Cfg c, Material mat, List<Mesh> meshes)
        {
            var parent = new GameObject("Doors").transform; parent.SetParent(root, false);
            var shared = new Dictionary<string, Mesh>();
            int i = 0;
            foreach (var d in L.doors)
            {
                float w = (d.b - d.a).magnitude; string key = $"{w:0.00}x{d.h:0.00}";
                if (!shared.TryGetValue(key, out var mesh))
                {
                    var mb = new MeshBuilder(1); float t = 0.05f;
                    var box = new List<Vector2> { new(0, -t / 2), new(w, -t / 2), new(w, t / 2), new(0, t / 2) };
                    mb.Walls(0, box, 0, d.h); mb.Cap(0, box, d.h, up: true); mb.Cap(0, box, 0, up: false);
                    mesh = mb.ToMesh($"{L.code}_Door_{key}"); shared[key] = mesh; meshes.Add(mesh);
                }
                var go = new GameObject($"Door_F{L.floorNames[d.floor]}_{i++}"); go.transform.SetParent(parent, false);
                Vector2 dir = (d.b - d.a) / w; var d3 = new Vector3(dir.x, 0, dir.y);
                go.transform.SetPositionAndRotation(new Vector3(d.a.x, d.y, d.a.y), Quaternion.LookRotation(Vector3.Cross(d3, Vector3.up)));
                // 로컬 +X = 문 폭 방향(d.a→d.b), 메시는 로컬 (x, z) = 월드 x, z 로 만들었으므로 회전을 맞춘 자식에 붙임
                var panel = new GameObject("Panel"); panel.transform.SetParent(go.transform, false);
                panel.transform.localRotation = Quaternion.Euler(-90, 0, 0) * Quaternion.identity;
                panel.transform.localRotation = Quaternion.identity;
                var mf = panel.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
                var mr = panel.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                var bc = panel.AddComponent<BoxCollider>(); bc.center = new Vector3(w / 2, d.h / 2, 0); bc.size = new Vector3(w, d.h, 0.05f);
                var door = go.AddComponent<InteriorDoor>();
                // 실 쪽(복도에서 먼 쪽)으로 열리게: 복도 중심선에서 문까지의 방향
                Vector2 mid = (d.a + d.b) / 2; float side = Mathf.Sign(L.V(mid) - L.vc);
                var room = new Vector3(L.v.x, 0, L.v.y) * side;
                door.openAngle = Vector3.Dot(room, go.transform.forward) < 0 ? 90f : -90f;
                var lg = go.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(DoorCull, new Renderer[] { mr }) }); lg.RecalculateBounds();
            }
        }

        static void Sign(Transform parent, string text, Vector3 at, Vector2 facing, string name)
        {
            var go = new GameObject("Sign_" + name); go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(-facing.x, 0, -facing.y)));
            var lg = go.AddComponent<LODGroup>(); // 멀면 그리지 않음 (표지마다 draw call 1회)
            var tm = go.AddComponent<TextMesh>(); tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material; tm.text = text; tm.characterSize = 0.05f; tm.fontSize = 48; tm.anchor = TextAnchor.MiddleCenter; tm.color = Color.black;
            lg.SetLODs(new[] { new LOD(SignCull, new Renderer[] { go.GetComponent<MeshRenderer>() }) }); lg.size = 1f; lg.localReferencePoint = Vector3.zero;
        }

        /// <summary>왕복 계단: 가까운 끝 → 먼 끝 중간참(층고의 절반) → 가까운 끝 다음 층. 0번 차선은 올라가고 1번 차선은 돌아온다.</summary>
        static void Flights(MeshBuilder mb, int s, Layout L, Core q, float y0, float y1, Cfg c)
        {
            float half = (y1 - y0) / 2; int n = Mathf.CeilToInt(half / c.riser - 1e-3f);
            float a0 = q.near + q.dir * c.landing, a1 = q.far - q.dir * c.landing;
            float lane0 = q.L0, lane1 = q.L0 + c.lane;
            Run(a0, a1, lane0, y0, y0 + half); Run(a1, a0, lane1, y0 + half, y1);
            // 중간참
            var r = Rect(L, a1, q.far, q.v0, q.v1);
            mb.Quad(s, V3(r[0], y0 + half), V3(r[1], y0 + half), V3(r[2], y0 + half), V3(r[3], y0 + half), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            void Run(float ua, float ub, float lv, float ya, float yb)
            {
                for (int i = 0; i < n; i++)
                {
                    float u0 = Mathf.Lerp(ua, ub, (float)i / n), u1 = Mathf.Lerp(ua, ub, (float)(i + 1) / n), y = Mathf.Lerp(ya, yb, (float)(i + 1) / n), yp = Mathf.Lerp(ya, yb, (float)i / n);
                    var t = Rect(L, u0, u1, lv, lv + c.lane);
                    mb.Quad(s, V3(t[0], y), V3(t[1], y), V3(t[2], y), V3(t[3], y), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    Vector2 f0 = L.W(u0, lv), f1 = L.W(u0, lv + c.lane); var back = L.u * -Mathf.Sign(ub - ua);
                    mb.Quad(s, V3(f0, yp), V3(f1, yp), V3(f1, y), V3(f0, y), new Vector3(back.x, 0, back.y), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
            }
        }

        // ---------------------------------------------------------------- 씬·경로·검사

        static void SaveScene(string code)
        {
            string path = ScenePath(code);
            ProjectPaths.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var active = EditorSceneManager.GetActiveScene();
            var scene = File.Exists(Path.Combine(ProjectPaths.RepoRoot, path)) ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive) : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab(code));
            GameObject inst = scene.GetRootGameObjects().FirstOrDefault(g => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == Prefab(code));
            foreach (var g in scene.GetRootGameObjects()) if (g != inst) Object.DestroyImmediate(g);
            if (inst == null) { inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene); }
            else PrefabUtility.RevertPrefabInstance(inst, InteractionMode.AutomatedAction);
            EditorSceneManager.SaveScene(scene, path);
            if (!EditorBuildSettings.scenes.Any(s => s.path == path))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(path, true)).ToArray();
            if (active.IsValid() && active != scene) EditorSceneManager.CloseScene(scene, true);
        }

        /// <summary>보행 테스트 경로: 출입구 밖 → 로비 → 복도 → 북쪽(없으면 첫) 계단실 → 맨 위층.</summary>
        static void WriteRoute(Layout L, Cfg c)
        {
            string rp = Path.Combine(ProjectPaths.RepoRoot, RoutePath(L.code));
            string why = L.entrance == default ? "출입구 미확보" : L.cores.Count == 0 ? "계단실 없음" : Mathf.Abs(L.entranceGround - L.levels[L.lobbyFloor]) > 0.35f ? $"출입구 지면({L.entranceGround:0.00})과 로비 층 바닥({L.levels[L.lobbyFloor]:0.00})의 차가 {Mathf.Abs(L.entranceGround - L.levels[L.lobbyFloor]):0.00} m로 한 단(0.35 m)보다 큼(데이터 확인 필요)" : null;
            if (why == null && L.via != null)
            {
                var inDoor = L.entrance - L.entranceOut * (c.lining + 0.3f);
                var blocked = L.cores.FirstOrDefault(q => Polygon2D.Contains(Rect(L, q.near, q.far, q.v0 - 0.3f, q.v1 + 0.3f), inDoor));
                if (blocked != null) why = $"연결 통로가 닿는 주 블록 벽 안쪽이 계단실({blocked.id}) 자리라 계단실 벽이 문 앞을 막음 — 출입구가 계단실로 바로 들어가는 구조로 보이나, 계단실 안 어느 층계참으로 들어가는지 정할 자료 없음";
            }
            if (why != null) { if (File.Exists(rp)) { File.Delete(rp); File.Delete(rp + ".meta"); } L.notes.Add("보행 테스트 없음: " + why); return; }
            var q = L.cores.FirstOrDefault(x => x.dir > 0) ?? L.cores[0];
            var pts = new List<Vector3>(); int fi = L.lobbyFloor; float y = L.levels[fi];
            Vector2 outN = L.entranceOut;
            void P(Vector2 p, float yy) => pts.Add(new Vector3(p.x, yy, p.y));
            if (L.via != null) { P(L.outer + (L.outer - L.entrance).normalized * 2f, L.entranceGround); P(L.entrance, y); }
            else P(L.entrance + outN * 2f, L.entranceGround);
            P(L.entrance - outN * (c.lining + 1.5f), y);
            P(L.W(Mathf.Clamp(L.U(L.entrance - outN * (c.lining + 1.5f)), L.uStart + 0.6f, L.uEnd - 0.6f), L.vc), y);
            P(L.W(q.near - q.dir * 1.0f, L.vc), y);
            P(L.W(q.near - q.dir * 1.0f, q.doorV), y);
            float nearC = q.near + q.dir * c.landing / 2, farC = q.far - q.dir * c.landing / 2, l0 = q.L0 + c.lane / 2, l1 = q.L0 + c.lane * 1.5f;
            P(L.W(nearC, q.doorV), y);
            for (int f = fi; f < L.levels.Count - 2; f++)
            {
                float y0 = L.levels[f], y1 = L.levels[f + 1];
                P(L.W(nearC, l0), y0); P(L.W(farC, l0), (y0 + y1) / 2); P(L.W(farC, l1), (y0 + y1) / 2); P(L.W(nearC, l1), y1);
            }
            var o = new JObject { ["code"] = L.code, ["note"] = "생성기가 만든 실내 보행 경로(계단실·복도 배치는 가정)", ["top_floor_y"] = L.levels[^2],
                ["points"] = new JArray(pts.Select(p => new JObject { ["x"] = Mathf.Round(p.x * 100) / 100, ["y"] = Mathf.Round(p.y * 100) / 100, ["z"] = Mathf.Round(p.z * 100) / 100 })) };
            File.WriteAllText(Path.Combine(ProjectPaths.RepoRoot, RoutePath(L.code)), o.ToString() + "\n", new UTF8Encoding(false));
        }

        /// <summary>관측 입면의 창 앞에 실내 벽이 닿는지: 창 구간 안에서 바깥벽에 0.6 m 이내로 다가온 실내 벽(칸막이·계단실 벽) 끝.</summary>
        public static List<string> CheckWindows(Layout L, Cfg c)
        {
            var res = new List<string>();
            foreach (var w in L.windows)
            {
                Vector2 d = (w.b - w.a).normalized;
                for (int fi = 0; fi < L.levels.Count - 1; fi++)
                {
                    if (L.levels[fi + 1] <= w.y0 || L.levels[fi] >= w.y1) continue;
                    foreach (var (f, a, b) in L.walls.Where(x => x.floor == fi))
                        foreach (var p in new[] { a, b })
                        {
                            float s = Vector2.Dot(p - w.a, d), dist = Polygon2D.DistanceToSegment(p, w.a, w.b);
                            if (dist < c.lining + 0.6f && s > w.s0 && s < w.s1) res.Add($"{L.floorNames[fi]}층: 창({w.s0:0.0}~{w.s1:0.0} m, 변 {w.a}→{w.b})에 실내 벽 끝 ({p.x:0.0}, {p.y:0.0})이 닿음");
                        }
                }
            }
            return res.Distinct().ToList();
        }

        public static void Append(StringBuilder sb, CampusModel m)
        {
            sb.AppendLine("## 9. 내부 (P6, B 등급 시범)");
            sb.AppendLine();
            if (Last.Count == 0) { sb.AppendLine("이번 실행에서 생성하지 않아 표 없음(전체 재생성 때 채워짐)."); sb.AppendLine(); return; }
            var c = Cfg.Load();
            foreach (var L in Last.Values)
            {
                sb.AppendLine($"### {L.code}");
                sb.AppendLine();
                sb.AppendLine("- **사실(데이터)**: 외곽선과 층 바닥 Y(외관 main 블록과 같음), 1층 출입구 위치, 층별 시설 이름(interiors.json, 학교 층별 안내).");
                sb.AppendLine("- **가정**:");
                sb.AppendLine("  - 계단실: 옥탑 블록(" + string.Join(", ", L.cores.Select(q => q.id)) + ") 아래로 이어진다고 봄. 왕복 계단(중간참)");
                sb.AppendLine("  - 장축(가장 긴 변 방향) 중앙 복도. 복도는 두 계단실 문 사이");
                sb.AppendLine("  - 복도 양쪽은 같은 폭의 실. 관측 입면의 창 위에 오는 칸막이는 창 사이로 옮김");
                sb.AppendLine("  - 1층 출입구 쪽 실을 로비로 엶");
                sb.AppendLine("  - 승강기는 위치 미확보라 만들지 않음");
                sb.AppendLine("- **시설을 특정 실에 배정한 것은 추정**입니다(표지는 문 옆에만 붙임, 실 안은 닫힌 문).");
                sb.AppendLine($"- **치수는 `interior_defaults.json`의 추정(임시)**입니다: 바깥벽 안쪽 두께 {c.lining} m, 칸막이 {c.partition} m, 복도 폭 {c.corridor} m, 실 폭 {c.roomW} m, 계단 폭 {c.lane} m, 참 {c.landing} m.");
                sb.AppendLine($"- 층 바닥 Y: {string.Join(", ", L.floorNames.Select((n, i) => $"{n} {L.levels[i]:0.00}"))}. interiors.json의 level_y(이전 높이 규칙으로 계산한 값)는 쓰지 않음.");
                var bad = CheckWindows(L, c);
                sb.AppendLine($"- 창 검사(관측 입면의 창 {L.windows.Count}개 × 층): 실내 벽에 막힌 창 **{bad.Count}개**");
                foreach (var x in bad.Take(20)) sb.AppendLine("  - " + x);
                if (L.bermedWindows > 0) sb.AppendLine($"- 흙에 묻히는 변(earth_bermed)의 창 {L.bermedWindows}개는 묻힌 높이(1층 바닥 + 데이터의 최대 지형 높이)까지 창 검사에서 제외");
                if (L.dropped > 0) sb.AppendLine($"- 창과 거의 나란해 창 앞을 막는 벽 {L.dropped}곳은 만들지 않음 (가정)");
                if (L.trimmed > 0) sb.AppendLine($"- 창 앞에서 실내 벽 끝을 띄운 곳 {L.trimmed}곳 (가정: 창이 있는 바깥벽에 칸막이가 닿지 않게 0.4 m 틈)");
                foreach (var n in L.notes) sb.AppendLine("- " + n);
                sb.AppendLine();
                sb.AppendLine("| 표지 (배정은 추정) |"); sb.AppendLine("|---|");
                foreach (var s in L.signs) sb.AppendLine($"| {s} |");
                sb.AppendLine();
            }
        }
    }
}
