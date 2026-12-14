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
            public float annexRoomMin;
            /// <summary>25단계 실내 마감(추정): 색(sRGB)·표면 텍스처 종류(texture_defaults kinds), 걸레받이 높이·두께.</summary>
            public string wallColor, floorColor, ceilingColor, skirtColor, wallKind, floorKind, ceilingKind; public float skirtH, skirtT;
            public float corridorMinSpan; public float lining, partition, corridor, roomW, doorW, doorH, entranceW, entranceH, lobbyW, lane, landing, riser, slab, coreDoorW, loadRadius, unloadMargin;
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
                    annexRoomMin = F("annex_min_room_depth_m"), corridorMinSpan = F("corridor_min_span_m"),
                    lightSpacing = F("light_spacing_m"), lightRange = F("light_range_m"), lightIntensity = F("light_intensity"), panelEmission = F("ceiling_panel_emission"), windowEmission = F("window_emission"),
                    wallColor = (string)o["finish_wall_srgb"], floorColor = (string)o["finish_floor_srgb"], ceilingColor = (string)o["finish_ceiling_srgb"], skirtColor = (string)o["finish_skirting_srgb"],
                    wallKind = (string)o["finish_wall_kind"], floorKind = (string)o["finish_floor_kind"], ceilingKind = (string)o["finish_ceiling_kind"], skirtH = F("skirting_height_m"), skirtT = F("skirting_thickness_m"),
                };
            }
        }

        /// <summary>층 하나의 배치 결과 (검사·보고용).</summary>
        public class Layout
        {
            public string code; public BlockSpec main; public List<Vector2> outline, inner;
            public Vector2 u, v; public float vc, uStart, uEnd;
            public List<float> levels = new(); public List<string> floorNames = new(); public bool corridorFallback;
            public List<Core> cores = new();
            public Dictionary<int, List<float>> boundaries = new(); // side(+1/−1) → 실 경계 u
            public List<(int floor, Vector2 a, Vector2 b)> walls = new();   // 칸막이·계단실 벽 (평면 선분)
            public List<string> notes = new(), signs = new();
            public int trimmed, dropped, bermedWindows; public List<(int floor, Vector2 a, Vector2 b, float y, float h)> doors = new(); public Vector2 entrance, entranceOut, outer; public string via; public float entranceGround; public int entranceSide; public int lobbyFloor = -1;
            public List<(Vector2 a, Vector2 b, float s0, float s1, float y0, float y1)> windows = new();
            /// <summary>25단계: 외벽에 개구부를 뚫어 들인 창(BuildingGenerator.Recessed). 실내에서도 바깥벽 안쪽면을 뚫고 투명 유리를 둔다. 키 = 변·s0·s1(cm)</summary>
            public HashSet<string> open = new();
            /// <summary>부속 블록(wing·pavilion) 실내. 주 블록 Layout에만 채운다.</summary>
            public List<Layout> annexes = new();
            /// <summary>31단계: 보조 출입구(주 출입구 말고 층 바닥과 같은 높이의 문). 실내 벽 개구부 + 포털 상자(외관 충돌체 끔). (문 점, 바깥 법선, 층 바닥 Y)</summary>
            public List<(Vector2 p, Vector2 n, float y)> sideDoors = new();
            public bool annex, hall; public HashSet<int> hallFloors = new();
            /// <summary>이 Layout 벽의 개구부 (층 인덱스는 이 Layout 기준). n = 이 Layout 밖으로 향하는 방향. owner면 문턱 바닥을 이 쪽에서 만든다.</summary>
            public List<Opening> openings = new();
            /// <summary>출입구 → 부속 블록 → 주 블록 경로 (부속 블록을 거쳐 들어올 때): 출입구 점, 지나는 개구부들.</summary>
            public List<Opening> chain = new(); public Layout chainStart; public Vector2 chainEntry, chainEntryOut;
            public Round round;
            /// <summary>28단계: 옥외 브리지 문(호천관 4층). bridgeFloor = 층 인덱스(-1 없음), 문 안쪽은 로비처럼 실을 비워 복도와 잇는다.</summary>
            public int bridgeFloor = -1, bridgeSide; public HashSet<int> bridgeLeaves = new(); public float bridgeU; public Vector2 bridgeDoor, bridgeOut;
            public Vector2 W(float uu, float vv) => u * uu + v * vv;
            public float U(Vector2 p) => Vector2.Dot(p, u);
            public float V(Vector2 p) => Vector2.Dot(p, v);
        }

        public class Opening { public int floor; public Vector2 c, n; public float w, h; public bool owner; public string to; public Layout other; public int otherFloor; }

        /// <summary>원통 계단실(가정): 원통 1층은 출입구 홀, 계단은 참에서 시작해 벽을 따라 감겨 올라간다(가운데는 뚫림). 참은 출입구와 주 블록 쪽 문을 함께 덮는다.</summary>
        public class Round
        {
            public string id; public Vector2 center; public float R, rWall, rWell, land0, land1, doorA, entryA = float.NaN;
            public List<float> levels = new(); public List<string> names = new();
            public List<int> doorFloors = new(); // 주 블록 쪽 문을 둔 층 (주 블록 바닥과 높이가 같은 층)
            public Vector2 Dir(float deg) => new(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
            public Vector2 At(float deg, float rr) => center + Dir(deg) * rr;
            public float Sweep => 360f - (land1 - land0);
        }

        public class Core { public string id; public float near, far, v0, v1, doorV; public int dir; public float L0 => v0 + 0.05f; }

        // ---------------------------------------------------------------- 배치

        public static Layout Plan(CampusModel m, string code, Cfg c, JObject interiors, FacadePlan facades)
        {
            var b = m.Find(code);
            var L = Base(code, b.blocks.Where(k => k.kind == "main").OrderByDescending(k => Polygon2D.Area(k.Outline())).First(), c, facades);
            // 원통 계단실: stair_core 원통의 중심이 주 블록 안이면 주 블록의 계단실로 본다(가정)
            var rk = b.blocks.FirstOrDefault(k => k.kind == "stair_core" && k.shape == "cylinder" && k.radius > 0 && Polygon2D.Contains(L.inner, k.center));
            if (rk != null)
            {
                L.round = new Round { id = rk.id, center = rk.center, R = rk.radius, rWall = rk.radius - c.lining, rWell = Mathf.Min(1.2f, rk.radius * 0.25f) };
                var rl = rk.FloorLevels(); rl.Add(rk.RoofSlabY); L.round.levels = rl;
                for (int i = 0; i < rl.Count - 1; i++) { int f = i - rk.floorsBelow; L.round.names.Add(f < 0 ? "B" + (-f) : (f + 1).ToString()); }
            }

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
            if (coreBlocks.Count == 0) coreBlocks.AddRange(b.blocks.Where(k => k.kind == "stair_core" && k != rk));
            foreach (var k in coreBlocks)
            {
                var o = k.Outline(); float cu0 = o.Min(L.U), cu1 = o.Max(L.U), cv0 = o.Min(L.V), cv1 = o.Max(L.V);
                var cen = Polygon2D.Centroid(o);
                if (!Polygon2D.Contains(L.inner, cen)) { L.notes.Add($"계단실 {k.id}: 중심이 주 블록({L.main.id}) 안쪽이 아님 → 사용 안 함"); continue; }
                var core = new Core { id = k.id };
                bool south = (cu0 + cu1) / 2 < mid; core.near = south ? cu1 : cu0; core.dir = south ? -1 : 1;
                if (!FitCore(L, c, core, cv0, cv1, core.dir > 0 ? cu1 : cu0)) { L.notes.Add($"경고: 계단실 {k.id}: 폭이나 길이가 모자라 계단을 만들지 않음"); continue; }
                if (L.round != null && Rect(L, core.near, core.far, core.v0, core.v1).Concat(new[] { L.W((core.near + core.far) / 2, (core.v0 + core.v1) / 2) }).Any(p => (p - L.round.center).magnitude < L.round.R + 0.3f))
                { L.notes.Add($"계단실 단서 {k.id}: 원통 계단실 {L.round.id}와 겹쳐 쓰지 않음(원통을 계단실로 봄)"); continue; }
                L.cores.Add(core);
            }
            // 쓸 수 있는 계단실 단서가 없으면 추정 계단실: 복도 축 위, 출입구에서 가까운 자리부터 들어가는 곳 (출입구 쪽을 문으로)
            if (L.cores.Count == 0 && L.round == null)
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
            // 23단계 대체 규칙(가정): 두 계단실 문 사이가 거꾸로이거나 최소 실 폭보다 짧으면 복도를 장축 전체로 (배양관 주 블록: −1.7 m)
            if (L.uEnd - L.uStart < c.corridorMinSpan)
            {
                L.notes.Add($"**복도 대체 규칙(가정)**: 계단실 문 사이 u {L.uStart:0.0}~{L.uEnd:0.0}({L.uEnd - L.uStart:0.0} m)가 최소 {c.corridorMinSpan} m보다 짧아 복도를 장축 전체 u {bu0 + c.lining:0.0}~{bu1 - c.lining:0.0}로 잡음. 계단실 자리의 실·가구는 계단실을 피함");
                L.uStart = bu0 + c.lining; L.uEnd = bu1 - c.lining; L.corridorFallback = true;
            }

            // 출입구: 주 블록 외곽선 2.5 m 안. 데이터에 문 층(floor)이 있으면 그 층, 없으면 지면과 가장 가까운 층이 로비 층.
            // 한 단(0.35 m) 안으로 이어지는 것 > 후보가 아닌 것 > 차가 작은 것 순으로 고른다. 후보(candidate)는 문 층이 있을 때만 쓴다.
            // 부속 블록 실내(B 등급, 가정): wing·pavilion 중 1층 바닥 Y가 있는 것. 맞닿은 벽에는 층 높이가 같을 때만 연결 개구부
            foreach (var k in b.blocks.Where(k => (k.kind == "wing" || k.kind == "pavilion") && !float.IsNaN(k.groundFloorY) && k.floorsAbove > 0 && k.Outline().Count >= 3 && !Validation.SupportCheck.IsElevated(b, k)))
            {
                var A = Base(code, k, c, facades); A.annex = true;
                float au0 = A.outline.Min(A.U), au1 = A.outline.Max(A.U); var (sv0, sv1) = Span(A, (au0 + au1) / 2);
                A.vc = (sv0 + sv1) / 2; A.uStart = au0 + c.lining; A.uEnd = au1 - c.lining;
                bool special = k.roof != null || k.IsRing || k.shape == "cylinder";
                bool narrow = sv1 - sv0 < c.corridor + 2 * c.annexRoomMin || au1 - au0 < 2 * c.roomW;
                A.hall = special || narrow;
                A.notes.Add(A.hall ? $"홀 하나(가정) — {(special ? "특이 형상(" + (k.roof != null ? k.roof.type : k.shape) + ")" : $"좁음(폭 {sv1 - sv0:0.0} m, 길이 {au1 - au0:0.0} m)")}" : $"장축 중앙 복도와 양쪽 실(가정) — 폭 {sv1 - sv0:0.0} m, 길이 {au1 - au0:0.0} m");
                L.annexes.Add(A);
            }
            Connect(L, c);

            // 주 블록에서 2.5 m 넘게 떨어진 출입구는, 같은 1층 바닥의 다른 블록(원통·별동 등) 벽에 있고 거기서 주 블록 가장 가까운 점까지 곧은 길이
            // 그 블록과 주 블록 안으로만 지나가면 "연결 통로(가정)"로 잇는다. 통로 폭은 복도 폭.
            var cands = new List<(EntranceSpec e, int f, float d, float g, Vector2 door, BlockSpec via, List<Opening> chain, Layout start, bool round)>();
            foreach (var e in b.entrances.Where(e => (!e.IsCandidate || FloorIndex(L, e.floor) >= 0) && !e.IsVehicle))
            {
                // door_*(P0)가 있으면 벽 위 문 점·문 층·문 바닥 높이를 쓴다(문 앞 외부 계단(추정)으로 지면에서 올라옴)
                var ep = e.DoorPoint; string efl = e.HasDoor && !string.IsNullOrEmpty(e.doorFloor) ? e.doorFloor : e.floor; float eg = e.HasDoor && !float.IsNaN(e.doorFloorY) ? e.doorFloorY : e.groundY;
                Vector2 door = ep; BlockSpec via = null; List<Opening> chain = null; Layout start = null; bool viaRound = false;
                if (Polygon2D.DistanceToEdges(L.outline, ep) > 2.5f && L.round != null && Mathf.Abs((ep - L.round.center).magnitude - L.round.R) <= 2.5f)
                {
                    // 원통 계단실 벽의 출입구 → 원통 1층 홀
                    viaRound = true; door = L.round.center + (ep - L.round.center).normalized * L.round.R;
                }
                else if ((Polygon2D.DistanceToEdges(L.outline, ep) > 2.5f || L.annexes.Any(A => Polygon2D.Contains(A.outline, ep))) && L.annexes.Any(A => Polygon2D.DistanceToEdges(A.outline, ep) <= 2.5f))
                {
                    // 부속 블록 벽의 출입구 → 같은 높이의 개구부를 따라 주 블록까지.
                    // 출입구 점이 부속 블록 외곽선 안에 있으면 주 블록 벽이 가까워도 그 부속 블록 벽의 문으로 본다(가정)
                    var A = L.annexes.Where(x => Polygon2D.DistanceToEdges(x.outline, ep) <= 2.5f).OrderBy(x => !Polygon2D.Contains(x.outline, ep)).ThenBy(x => Polygon2D.DistanceToEdges(x.outline, ep)).First();
                    int fa = FloorIndex(A, efl);
                    if (fa < 0 && !float.IsNaN(eg)) fa = Enumerable.Range(0, A.levels.Count - 1).OrderBy(i => Mathf.Abs(eg - A.levels[i])).First();
                    if (fa < 0) continue;
                    chain = Route(L, A, fa);
                    if (chain == null) { L.notes.Add($"출입구 ({ep.x:0.0}, {ep.y:0.0})는 부속 블록 {A.main.id}의 {A.floorNames[fa]}층으로 들어가나, 같은 높이({A.levels[fa]:0.00})의 개구부로 주 블록까지 이어지지 않아 쓰지 않음"); continue; }
                    start = A; door = chain[^1].c;
                    int fm = L.levels.FindIndex(y => Mathf.Abs(y - A.levels[fa]) < 0.05f);
                    float g0 = float.IsNaN(eg) ? A.levels[fa] : eg;
                    cands.Add((e, fm, Mathf.Abs(g0 - L.levels[fm]), g0, door, null, chain, A, false));
                    continue;
                }
                else if (Polygon2D.DistanceToEdges(L.outline, ep) > 2.5f)
                {
                    door = ClosestOnEdges(L.outline, ep, c.entranceW / 2 + c.lining + 0.3f); // 모서리에서 문 폭만큼 떨어지게
                    via = b.blocks.Where(k => k != L.main && k.floorsAbove > 0 && Mathf.Abs(k.groundFloorY - L.main.groundFloorY) < 0.35f && k.Outline().Count >= 3)
                        .Where(k => { var ko = Polygon2D.Clean(k.Outline()); return (Polygon2D.Contains(ko, ep) || Polygon2D.DistanceToEdges(ko, ep) < 1f)
                            && Enumerable.Range(1, 19).Select(i => Vector2.Lerp(ep, door, i / 20f)).All(s => Polygon2D.Contains(ko, s) || Polygon2D.DistanceToEdges(ko, s) < 0.3f || Polygon2D.Contains(L.outline, s) || Polygon2D.DistanceToEdges(L.outline, s) < 0.3f); })
                        .OrderBy(k => Polygon2D.DistanceToEdges(k.Outline(), ep)).FirstOrDefault();
                    if (via == null)
                    {
                        var crossed = Enumerable.Range(0, 21).Select(i => Vector2.Lerp(ep, door, i / 20f))
                            .SelectMany(s => b.blocks.Concat(b.heldBlocks).Where(k => k != L.main && k.Outline().Count >= 3 && Polygon2D.Contains(k.Outline(), s)).Select(k => k.id + (k.massStatus == "hold" ? $"({k.kind}, 보류)" : $"({k.kind})")))
                            .Distinct().ToList();
                        L.notes.Add($"출입구 ({ep.x:0.0}, {ep.y:0.0})는 주 블록 {L.main.id}에서 {Polygon2D.DistanceToEdges(L.outline, ep):0.0} m 떨어져 있고, 주 블록까지 곧은 길이 한 블록 안으로 이어지지 않아 쓰지 않음"
                            + (crossed.Count > 0 ? $" (지나는 블록: {string.Join(" → ", crossed)})" : " (블록 밖을 지남)")
                            + $". 실내가 있는 블록 벽까지 가장 가까운 거리 {L.annexes.Select(x => Polygon2D.DistanceToEdges(x.outline, ep)).Append(Polygon2D.DistanceToEdges(L.outline, ep)).Min():0.0} m로 2.5 m 넘음 → 문 위치 미확보");
                        continue;
                    }
                }
                int f = FloorIndex(L, efl);
                if (f < 0)
                {
                    if (float.IsNaN(eg)) continue;
                    f = Enumerable.Range(0, L.levels.Count - 1).OrderBy(i => Mathf.Abs(eg - L.levels[i])).First();
                }
                float g = float.IsNaN(eg) ? L.levels[f] : eg;
                if (viaRound)
                {
                    int fr = FloorIndex(L, efl);
                    if (fr < 0) fr = Enumerable.Range(0, L.levels.Count - 1).OrderBy(i => Mathf.Abs(eg - L.levels[i])).First();
                    f = fr;
                }
                cands.Add((e, f, Mathf.Abs(g - L.levels[f]), g, door, via, null, null, viaRound));
            }
            var best = cands.OrderBy(x => x.d > 0.35f).ThenBy(x => x.e.IsCandidate).ThenBy(x => x.via != null || x.chain != null || x.round).ThenBy(x => x.d).FirstOrDefault();
            if (best.e != null)
            {
                L.entrance = best.door; L.entranceGround = best.g; L.lobbyFloor = best.f;
                if (best.chain != null)
                {
                    L.outer = best.e.DoorPoint; L.chain = best.chain; L.chainStart = best.start;
                    var A = best.start; int fa = A.levels.FindIndex(y => Mathf.Abs(y - L.levels[best.f]) < 0.05f);
                    // 문은 다른 실내 블록과 맞닿지 않은 바깥 벽에만 (맞닿은 벽 너머는 실내)
                    var blocks = L.annexes.Where(x => x != A).Select(x => x.outline).Append(L.outline).ToList();
                    var free = Enumerable.Range(0, A.outline.Count).Where(i => { Vector2 a = A.outline[i], b2 = A.outline[(i + 1) % A.outline.Count]; var m = (a + b2) / 2 + Polygon2D.OutwardNormal(a, b2) * 0.3f; return !blocks.Any(o => Polygon2D.Contains(o, m)); }).ToList();
                    if (free.Count == 0) free = Enumerable.Range(0, A.outline.Count).ToList();
                    int ai = free.OrderBy(i => DistOnEdge(A.outline[i], A.outline[(i + 1) % A.outline.Count], best.e.DoorPoint, c.entranceW / 2 + c.lining + 0.3f)).First();
                    L.chainEntry = ClosestOnEdges(new List<Vector2> { A.outline[ai], A.outline[(ai + 1) % A.outline.Count] }, best.e.DoorPoint, c.entranceW / 2 + c.lining + 0.3f, open: true);
                    L.chainEntryOut = Polygon2D.OutwardNormal(A.outline[ai], A.outline[(ai + 1) % A.outline.Count]);
                    if (Polygon2D.Contains(A.outline, best.e.DoorPoint)) L.notes.Add($"출입구 점 ({best.e.DoorPoint.x:0.0}, {best.e.DoorPoint.y:0.0})이 부속 블록 {A.main.id} 외곽선 안에 있음 → 그 블록의 맞닿지 않은 바깥 벽 가장 가까운 곳 ({L.chainEntry.x:0.0}, {L.chainEntry.y:0.0})을 문으로 봄(가정)");
                    A.openings.Add(new Opening { floor = fa, c = L.chainEntry, n = L.chainEntryOut, w = c.entranceW, h = c.entranceH, to = "출입구" });
                    // 지나는 부속 블록의 그 층은 홀(가정)
                    A.hallFloors.Add(fa); foreach (var o in best.chain) if (o.other != L) o.other.hallFloors.Add(o.otherFloor);
                    L.notes.Add($"**부속 블록을 거쳐 진입(가정)**: 출입구 ({best.e.DoorPoint.x:0.0}, {best.e.DoorPoint.y:0.0}) → {A.main.id} " + string.Join(" ", best.chain.Select(o => $"→ {o.other.main.id}")) + $" ({L.floorNames[best.f]}층 높이 {L.levels[best.f]:0.00}, 지나는 부속 블록의 이 층은 홀)");
                }
                if (best.round)
                {
                    L.outer = best.e.DoorPoint; L.round.entryA = Mathf.Atan2(best.e.DoorPoint.y - L.round.center.y, best.e.DoorPoint.x - L.round.center.x) * Mathf.Rad2Deg;
                    L.notes.Add($"**원통 계단실 진입(가정)**: 출입구 ({best.e.DoorPoint.x:0.0}, {best.e.DoorPoint.y:0.0})는 {L.round.id} 벽 → 원통 1층을 출입구 홀로 봄");
                }
                if (best.via != null) { L.outer = best.e.DoorPoint; L.via = best.via.id; L.notes.Add($"**연결 통로(가정)**: 출입구 ({best.e.DoorPoint.x:0.0}, {best.e.DoorPoint.y:0.0})는 {best.via.id}({best.via.kind}) 벽에 있음 → 주 블록 벽 ({best.door.x:0.0}, {best.door.y:0.0})까지 {(best.door - best.e.DoorPoint).magnitude:0.0} m 통로(폭 {c.corridor} m)를 {L.floorNames[best.f]}층 바닥 높이로 둠"); }
                int ei = Enumerable.Range(0, L.outline.Count).OrderBy(i => Polygon2D.DistanceToSegment(L.entrance, L.outline[i], L.outline[(i + 1) % L.outline.Count])).First();
                L.entranceOut = best.round ? (best.e.DoorPoint - L.round.center).normalized : Polygon2D.OutwardNormal(L.outline[ei], L.outline[(ei + 1) % L.outline.Count]);
                L.entranceSide = Mathf.Abs(Vector2.Dot(L.entranceOut, L.v)) > 0.7f ? (Vector2.Dot(L.entranceOut, L.v) > 0 ? 1 : -1) : 0; // 0 = 장축 끝
                L.notes.Add($"출입구 ({best.e.DoorPoint.x:0.0}, {best.e.DoorPoint.y:0.0}) → {L.floorNames[best.f]}층" + (FloorIndex(L, best.e.floor) >= 0 ? $" (데이터의 문 층 {best.e.floor}, {best.e.floorConf})" : " (지면과 가장 가까운 층)") + (best.e.IsCandidate ? " — **후보(candidate) 출입구**" : "") + (float.IsNaN(best.e.groundY) ? " — 지면값 없음" : "") + (best.e.HasDoor ? $" — **문 위치는 door_***: 출입구 점 ({best.e.pos.x:0.0}, {best.e.pos.y:0.0})에서 벽 위 문 ({best.e.doorPos.x:0.0}, {best.e.doorPos.y:0.0}) {best.e.doorFloor} Y {best.e.doorFloorY:0.00} ({best.e.doorConf})" : ""));
                if (best.d > 0.35f) L.notes.Add($"출입구 지면 {best.g:0.00}과 그 층({L.floorNames[best.f]}) 바닥 {L.levels[best.f]:0.00}의 차 {best.d:0.00} m (확인 필요)");
                // 31단계: 다른 출입구도 문 층 바닥과 0.35 m 안이면 보조 출입구로 실내와 잇는다(개구부 + 포털 상자). 원통·연결 통로는 제외
                foreach (var o in cands.Where(x => x.e != best.e && x.d <= 0.35f && !x.round && x.via == null))
                {
                    var X = o.chain != null ? o.start : L; int fx = o.chain != null ? X.levels.FindIndex(y => Mathf.Abs(y - L.levels[o.f]) < 0.05f) : o.f;
                    if (fx < 0) continue;
                    var others = L.annexes.Where(x => x != X).Select(x => x.outline).Append(L.outline).Where(ol => ol != X.outline).ToList();
                    var free = Enumerable.Range(0, X.outline.Count).Where(i => { Vector2 a = X.outline[i], b2 = X.outline[(i + 1) % X.outline.Count]; var mm = (a + b2) / 2 + Polygon2D.OutwardNormal(a, b2) * 0.3f; return !others.Any(ol => Polygon2D.Contains(ol, mm)); }).ToList();
                    if (free.Count == 0) continue;
                    int xi = free.OrderBy(i => DistOnEdge(X.outline[i], X.outline[(i + 1) % X.outline.Count], o.e.DoorPoint, c.entranceW / 2 + c.lining + 0.3f)).First();
                    var dp = ClosestOnEdges(new List<Vector2> { X.outline[xi], X.outline[(xi + 1) % X.outline.Count] }, o.e.DoorPoint, c.entranceW / 2 + c.lining + 0.3f, open: true);
                    var dn = Polygon2D.OutwardNormal(X.outline[xi], X.outline[(xi + 1) % X.outline.Count]);
                    if ((dp - o.e.DoorPoint).magnitude > 2.5f) { L.notes.Add($"보조 출입구 ({o.e.DoorPoint.x:0.0}, {o.e.DoorPoint.y:0.0}): 실내 벽까지 {(dp - o.e.DoorPoint).magnitude:0.0} m로 멀어 잇지 않음"); continue; }
                    X.openings.Add(new Opening { floor = fx, c = dp, n = dn, w = c.entranceW, h = c.entranceH, to = "출입구" });
                    if (X != L) X.hallFloors.Add(fx); if (o.chain != null) foreach (var oc in o.chain) if (oc.other != L) oc.other.hallFloors.Add(oc.otherFloor);
                    X.sideDoors.Add((dp, dn, X.levels[fx]));
                    L.notes.Add($"**보조 출입구(31단계)**: ({o.e.DoorPoint.x:0.0}, {o.e.DoorPoint.y:0.0}) → {X.main.id} {X.floorNames[fx]}층(바닥 {X.levels[fx]:0.00}, 문 바닥 {o.g:0.00}) 실내 벽 개구부·포털 상자로 연결" + (X != L ? ", 그 층은 홀(가정)" : ""));
                }
            }
            else L.notes.Add("출입구 미확보 → 진입 장치·보행 테스트 없음");
            if (L.round != null) PlanRound(L, c);

            BridgeDoor(L, c);
            Rooms(L, c);
            foreach (var A in L.annexes) if (!A.hall) Rooms(A, c); else { A.boundaries[1] = new List<float>(); A.boundaries[-1] = new List<float>(); }
            return L;
        }

        /// <summary>
        /// 28단계: P0 feature/glass_bridge 북쪽 끝이 이 건물 실내 블록 벽 1.5 m 안이고 그 자리 층 바닥이 브리지 바닥과 0.35 m 안이면,
        /// 그 벽에 출입구 폭 개구부와 여닫이 두 짝 문(실내 문과 같은 InteriorDoor)을 두고, 문 안쪽 실 자리는 로비처럼 비워 복도로 잇는다(가정).
        /// </summary>
        static void BridgeDoor(Layout L, Cfg c)
        {
            if (TerraceBridge.North() is not var (bp, by, _)) return;
            var X = L.annexes.Prepend(L).OrderBy(x => Polygon2D.DistanceToEdges(x.outline, bp)).First();
            if (Polygon2D.DistanceToEdges(X.outline, bp) > 1.5f) return;
            int f = Enumerable.Range(0, X.levels.Count - 1).OrderBy(i => Mathf.Abs(X.levels[i] - by)).First();
            if (Mathf.Abs(X.levels[f] - by) > 0.35f) { L.notes.Add($"브리지 문 없음: 브리지 바닥 {by:0.00}과 가장 가까운 {X.floorNames[f]}층 바닥 {X.levels[f]:0.00}의 차가 0.35 m 넘음"); return; }
            var door = ClosestOnEdges(X.outline, bp, c.entranceW / 2 + c.lining + 0.3f);
            int ei = Enumerable.Range(0, X.outline.Count).OrderBy(i => Polygon2D.DistanceToSegment(door, X.outline[i], X.outline[(i + 1) % X.outline.Count])).First();
            Vector2 n = Polygon2D.OutwardNormal(X.outline[ei], X.outline[(ei + 1) % X.outline.Count]), tg = new(-n.y, n.x);
            X.openings.Add(new Opening { floor = f, c = door, n = n, w = c.entranceW, h = c.entranceH, to = "브리지" });
            X.bridgeFloor = f; X.bridgeDoor = door; X.bridgeOut = n;
            X.bridgeSide = Mathf.Abs(Vector2.Dot(n, X.v)) > 0.7f ? (Vector2.Dot(n, X.v) > 0 ? 1 : -1) : 0;
            X.bridgeU = Mathf.Clamp(X.U(door), X.uStart + c.lobbyW / 2, X.uEnd - c.lobbyW / 2);
            // 두 짝 여닫이: 경첩 = 개구부 양 끝. 외관 매스에 문 구멍이 없어 외벽 면 0.04 m 바깥에 둔다(브리지에서 보이게, 정문과 같은 방식)
            Vector2 dc = door + n * 0.04f, e0 = dc - tg * (c.entranceW / 2), e1 = dc + tg * (c.entranceW / 2);
            X.bridgeLeaves.Add(X.doors.Count); X.doors.Add((f, e0, dc - tg * 0.01f, X.levels[f], c.entranceH - 0.05f));
            X.bridgeLeaves.Add(X.doors.Count); X.doors.Add((f, e1, dc + tg * 0.01f, X.levels[f], c.entranceH - 0.05f));
            L.notes.Add($"**브리지 문(28단계, 가정)**: {X.main.id} {X.floorNames[f]}층(바닥 {X.levels[f]:0.00}, 브리지 {by:0.00}) 벽 ({door.x:0.0}, {door.y:0.0})에 폭 {c.entranceW} m 두 짝 문, 문 안쪽 실 자리(폭 {c.lobbyW} m)는 비워 복도와 이음");
            // 보행 검사용: 복도 위 출발점과 문 점
            var start = X.W(X.bridgeU, X.vc);
            File.WriteAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data + "/bridge_route.json"), JsonUtility.ToJson(new BridgeRoute
            {
                code = L.code, floor = X.floorNames[f], corridor = new Vector3(start.x, X.levels[f], start.y), door = new Vector3(door.x, X.levels[f], door.y),
                note = "28단계: 호천관 4층 복도 → 브리지 문 → 브리지 → 흥학관 테라스. InteriorGenerator.BridgeDoor가 쓴다(생성 산출물)"
            }, true) + "\n");
        }
        [System.Serializable] public class BridgeRoute { public string code, floor, note; public Vector3 corridor, door; }

        /// <summary>블록 하나의 실내 바탕: 외곽선, 안쪽 외곽선, 장축, 층 바닥 Y, 관측 입면의 창.</summary>
        static Layout Base(string code, BlockSpec k, Cfg c, FacadePlan facades)
        {
            var L = new Layout { code = code, main = k };
            L.outline = Polygon2D.Clean(k.Outline());
            L.inner = Polygon2D.Offset(L.outline, -c.lining);
            // 장축 = 가장 긴 변 방향 (가정)
            int le = Enumerable.Range(0, L.outline.Count).OrderByDescending(i => (L.outline[(i + 1) % L.outline.Count] - L.outline[i]).magnitude).First();
            L.u = (L.outline[(le + 1) % L.outline.Count] - L.outline[le]).normalized; L.v = new Vector2(-L.u.y, L.u.x);
            var lv = k.FloorLevels(); lv.Add(k.RoofSlabY);
            L.levels = lv;
            for (int i = 0; i < lv.Count - 1; i++) { int f = i - k.floorsBelow; L.floorNames.Add(f < 0 ? "B" + (-f) : (f + 1).ToString()); }
            // 관측 입면의 창 (같은 FacadeBuilder로 계산)
            if (facades != null)
            {
                foreach (var p in BuildingGenerator.ExteriorModules(L.main, facades).Where(BuildingGenerator.Recessed)) L.open.Add(OpenKey(p.a, p.b, p.s0, p.s1));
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

            return L;
        }

        /// <summary>실 경계: 같은 폭으로 나누고, 그 쪽 바깥벽의 창 위에 오면 가장 가까운 창 사이로 옮김.</summary>
        static void Rooms(Layout L, Cfg c)
        {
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
                var bb = new List<float> { L.uStart }; bb.AddRange(L.boundaries[side]); bb.Add(L.uEnd);
                L.notes.Add($"{(side > 0 ? "+v" : "−v")}쪽 실 폭(m, u {L.uStart:0.0}~{L.uEnd:0.0}, 같은 폭 {n}칸 → 창 피해 옮긴 뒤): " + string.Join(" ", Enumerable.Range(0, bb.Count - 1).Select(i => (bb[i + 1] - bb[i]).ToString("0.0"))));
            }
        }

        /// <summary>
        /// 맞닿은 블록 사이 연결 개구부(가정): 두 외곽선이 붙은 가장 긴 구간 가운데에 출입구 폭만큼. 층 바닥 높이가 같은 층에만 열고 나머지는 막는다.
        /// </summary>
        static void Connect(Layout L, Cfg c)
        {
            var all = new List<Layout> { L }; all.AddRange(L.annexes);
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                {
                    Layout X = all[i], Y = all[j];
                    float bestLen = 0; Vector2 bc = default, bn = default;
                    for (int e = 0; e < X.outline.Count; e++)
                    {
                        Vector2 a = X.outline[e], b = X.outline[(e + 1) % X.outline.Count]; float len = (b - a).magnitude; if (len < 0.5f) continue;
                        Vector2 n = Polygon2D.OutwardNormal(a, b); int N = Mathf.CeilToInt(len / 0.1f); int st = -1;
                        for (int s = 0; s <= N; s++)
                        {
                            var p = Vector2.Lerp(a, b, (float)s / N);
                            bool shared = Polygon2D.DistanceToEdges(Y.outline, p) < 0.35f && Polygon2D.Contains(Y.outline, p + n * 0.4f) && !Polygon2D.Contains(Y.outline, p - n * 0.4f);
                            if (shared && st < 0) st = s;
                            if ((!shared || s == N) && st >= 0)
                            {
                                int en = shared ? s : s - 1; float l2 = len * (en - st) / N;
                                if (l2 > bestLen) { bestLen = l2; bc = Vector2.Lerp(a, b, (st + en) / 2f / N); bn = n; }
                                st = -1;
                            }
                        }
                    }
                    if (bestLen < c.entranceW + 0.6f) continue;
                    var open = new List<string>(); var shut = new List<string>();
                    for (int fx = 0; fx < X.levels.Count - 1; fx++)
                    {
                        int fy = Y.levels.Take(Y.levels.Count - 1).ToList().FindIndex(y => Mathf.Abs(y - X.levels[fx]) < 0.05f);
                        if (fy < 0) { shut.Add($"{X.floorNames[fx]}({X.levels[fx]:0.00})"); continue; }
                        open.Add(X.floorNames[fx]);
                        X.openings.Add(new Opening { floor = fx, c = bc, n = bn, w = c.entranceW, h = c.entranceH, owner = true, to = Y.main.id, other = Y, otherFloor = fy });
                        Y.openings.Add(new Opening { floor = fy, c = bc, n = -bn, w = c.entranceW, h = c.entranceH, to = X.main.id, other = X, otherFloor = fx });
                    }
                    string msg = $"{X.main.id} ↔ {Y.main.id} 맞닿은 벽 {bestLen:0.0} m, 가운데 ({bc.x:0.0}, {bc.y:0.0})에 **연결 개구부(가정)**: 연 층 {(open.Count > 0 ? string.Join(", ", open) : "없음")}" + (shut.Count > 0 ? $" / 층 높이가 달라 막은 층 {string.Join(", ", shut)}" : "");
                    X.notes.Add(msg); if (X != L) L.notes.Add(msg);
                }
        }

        /// <summary>부속 블록 A의 fa층에서 같은 높이의 개구부만 따라 주 블록까지 가는 가장 짧은 개구부 열. 없으면 null.</summary>
        static List<Opening> Route(Layout L, Layout A, int fa)
        {
            float y = A.levels[fa];
            var prev = new Dictionary<Layout, (Layout from, Opening o)>(); var q = new Queue<Layout>(); q.Enqueue(A); prev[A] = (null, null);
            while (q.Count > 0)
            {
                var X = q.Dequeue();
                if (X == L) break;
                foreach (var o in X.openings.Where(o => o.other != null && Mathf.Abs(X.levels[o.floor] - y) < 0.05f))
                    if (!prev.ContainsKey(o.other)) { prev[o.other] = (X, o); q.Enqueue(o.other); }
            }
            if (!prev.ContainsKey(L)) return null;
            var path = new List<Opening>();
            for (var X = L; prev[X].from != null; X = prev[X].from) path.Insert(0, prev[X].o);
            return path;
        }


        /// <summary>원통 계단실의 참(층마다 같은 각도): 출입구 쪽과 주 블록 쪽 문을 함께 덮는다. 문은 원통 벽 바로 밖이 주 블록 안인 각도 중 출입구에 가장 가까운 곳.</summary>
        static void PlanRound(Layout L, Cfg c)
        {
            var R = L.round;
            float aim = !float.IsNaN(R.entryA) ? R.entryA : Mathf.Atan2(Polygon2D.Centroid(L.inner).y - R.center.y, Polygon2D.Centroid(L.inner).x - R.center.x) * Mathf.Rad2Deg;
            float best = float.NaN, bd = float.MaxValue;
            for (float a = 0; a < 360; a += 2f)
            {
                if (!Polygon2D.Contains(L.inner, R.At(a, R.R + 0.8f)) || !Polygon2D.Contains(L.inner, R.At(a, R.rWall - 0.2f))) continue;
                float d = Mathf.Abs(Mathf.DeltaAngle(a, aim)); if (d < bd) { bd = d; best = a; }
            }
            if (float.IsNaN(best)) { L.notes.Add($"경고: 원통 계단실 {R.id} 벽 밖이 주 블록 안인 곳이 없어 주 블록 쪽 문 없음"); best = aim + 180; }
            R.doorA = best;
            float a0 = R.doorA, a1 = R.doorA;
            if (!float.IsNaN(R.entryA)) { float dd = Mathf.DeltaAngle(R.doorA, R.entryA); a0 = Mathf.Min(R.doorA, R.doorA + dd); a1 = Mathf.Max(R.doorA, R.doorA + dd); }
            float halfDoor = (c.entranceW / 2) / R.rWall * Mathf.Rad2Deg + 8f;
            a0 -= halfDoor; a1 += halfDoor;
            if (a1 - a0 < 60) { float m = (a0 + a1) / 2; a0 = m - 30; a1 = m + 30; }
            R.land0 = a0; R.land1 = a1;
            for (int i = 0; i < R.levels.Count - 1; i++) if (L.levels.Any(y => Mathf.Abs(y - R.levels[i]) < 0.05f)) R.doorFloors.Add(i);
            L.notes.Add($"**원통 계단실 {R.id}(가정)**: 계단은 각 층 참(각도 {R.land0:0}°~{R.land1:0}°)에서 시작해 벽을 따라 반시계로 {R.Sweep:0}° 감겨 다음 층 참에 닿음. 가운데 지름 {2 * R.rWell:0.0} m는 뚫림. 주 블록 쪽 문(각도 {R.doorA:0}°)은 층 높이가 같은 {R.doorFloors.Count}개 층에 둠" + (!float.IsNaN(R.entryA) ? $", 1층 출입구 각도 {R.entryA:0}°" : ""));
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
                bool ok = Polygon2D.Contains(L.inner, p) && (!avoidCores || !L.cores.Any(q => InCore(L, q, p, 0.05f))) && (L.round == null || (p - L.round.center).magnitude > L.round.R + 0.1f);
                if (ok && start < 0) start = i;
                if ((!ok || i == n) && start >= 0) { int end = ok ? i : i - 1; if (end > start) res.Add((Vector2.Lerp(a, b, (float)start / n), Vector2.Lerp(a, b, (float)end / n))); start = -1; }
            }
            return res;
        }

        /// <summary>외곽선 위 가장 가까운 점. 각 변의 양 끝 margin 안쪽으로만 (모서리에 문이 걸리지 않게).</summary>
        static float DistOnEdge(Vector2 a, Vector2 b, Vector2 p, float margin)
        {
            Vector2 d = b - a; float len = d.magnitude; if (len < 2 * margin + 0.01f) return float.MaxValue;
            float t = Mathf.Clamp(Vector2.Dot(p - a, d) / d.sqrMagnitude, margin / len, 1 - margin / len);
            return (a + d * t - p).magnitude;
        }

        static Vector2 ClosestOnEdges(IList<Vector2> poly, Vector2 p, float margin = 0, bool open = false)
        {
            Vector2 best = poly[0]; float bd = float.MaxValue;
            for (int i = 0; i < (open ? poly.Count - 1 : poly.Count); i++)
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
        /// <summary>블록 사이 연결 개구부 문턱 자리(두 블록 안쪽까지). 두 외곽선 사이 좁은 틈의 지형이 문턱을 막지 않게 지형도 여기를 비운다.</summary>
        public static List<List<Vector2>> OpeningRects(Layout L, Cfg c)
        {
            var r = new List<List<Vector2>>();
            foreach (var X in L.annexes.Prepend(L))
                foreach (var o in X.openings.Where(o => o.owner && o.other != null))
                {
                    Vector2 tt = new Vector2(-o.n.y, o.n.x) * (o.w / 2 + 0.3f), dn = o.n * (c.lining + 1.0f);
                    var q = new List<Vector2> { o.c - dn - tt, o.c + dn - tt, o.c + dn + tt, o.c - dn + tt }; if (Polygon2D.SignedArea(q) < 0) q.Reverse();
                    if (!r.Any(x => (Polygon2D.Centroid(x) - o.c).sqrMagnitude < 0.01f)) r.Add(q);
                }
            return r;
        }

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
            Slab(mb, 6, rect, new List<List<Vector2>>(), top + c.slab, top, onlyDown: true); // 25단계: 천장 재질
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
        static BlockShapes.Band TerraceBand(Layout L, int fi)
        {
            if (L.main.recessBands.Count == 0) return null; float y = L.levels[fi];
            // P0 099c097: 이 층 높이 [y, 다음 층) 안에서 시작하는 열린 띠도 함께(누리관 1층 9.5 위로 통로 띠 10.9가 지나감 → 실이 통로 밑·안으로 들어가지 않게)
            float yTop = fi + 1 < L.levels.Count ? L.levels[fi + 1] : y + 3f;
            var o = Polygon2D.Clean(L.main.Outline());
            var act = BlockShapes.Bands(L.main, o, L.main.BottomY, L.main.RoofSlabY, new List<string>()).Where(b => (b.terrace || b.pilotis) && b.outline != null && b.outline.Count >= 3 && ((y >= b.y0 - 0.1f && y < b.y1 - 0.1f) || (b.y0 > y + 0.1f && b.y0 < yTop - 0.1f))).ToList();
            if (act.Count == 0) return null;
            var ol = BlockShapes.OutlineOf(o, act); if (ol == null || ol.Count < 3) return act[0];
            return new BlockShapes.Band { y0 = act.Min(b => b.y0), y1 = act.Max(b => b.y1), outline = ol, terrace = act.Any(b => b.terrace), pilotis = act.Any(b => b.pilotis), sel = new HashSet<int>(act.SelectMany(b => b.sel)) };
        }
        static bool BridgeRoom(Layout L, Cfg c, int fi, int side, float r0, float r1) => fi == L.bridgeFloor && (side == L.bridgeSide || L.bridgeSide == 0) && r1 > L.bridgeU - c.lobbyW / 2 && r0 < L.bridgeU + c.lobbyW / 2;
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
            _approach = EntranceApproach.LoadSaved();
            InteriorFurniture.WriteModules();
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
            var mats = new[] { GreyboxMaterials.Get("InteriorWall", Hex(c.wallColor), 0.1f, c.wallKind), GreyboxMaterials.Get("InteriorFloor", Hex(c.floorColor), 0.35f, c.floorKind),
                GreyboxMaterials.Get("Door", new Color(0.45f, 0.36f, 0.27f)), GreyboxMaterials.Stairs,
                Emissive("InteriorCeilingLight", new Color(1f, 0.97f, 0.9f), c.panelEmission), Emissive("InteriorWindow", new Color(0.62f, 0.74f, 0.82f), c.windowEmission),
                GreyboxMaterials.Get("InteriorCeiling", Hex(c.ceilingColor), 0.1f, c.ceilingKind), GreyboxMaterials.Get("InteriorSkirting", Hex(c.skirtColor), 0.3f),
                ClearGlass("InteriorGlass") };
            const int SD = 2; int floors = L.levels.Count - 1;
            var facil = new Dictionary<string, List<string>>();
            foreach (var f in data?["floors"] ?? new JArray()) facil[(string)f["floor"]] = f["facilities"].Select(x => (string)x["name"]).ToList();

            InteriorFurniture.Begin(code, data); CorridorProps.Begin(code);
            BuildFloors(root, L, L, c, mats, meshes, facil, "");
            foreach (var A in L.annexes) BuildFloors(root, A, L, c, mats, meshes, new Dictionary<string, List<string>>(), SafeId(A.main.id));
            if (L.round != null) BuildRound(root, L, c, mats, meshes);
            Doors(root.transform, L, c, mats[SD], meshes, "");
            foreach (var A in L.annexes) Doors(root.transform, A, c, mats[SD], meshes, SafeId(A.main.id) + "_");
            if (L.via != null) Passage(root.transform, L, c, mats, meshes);

            // 진입 장치
            var portal = root.AddComponent<InteriorPortal>();
            portal.displayName = m.Find(code).name; portal.levels = L.levels.Take(L.levels.Count - 1).ToList(); portal.floorNames = new List<string>(L.floorNames);
            portal.exteriorName = code + "_Exterior"; portal.inner = new List<Vector2>(L.inner); portal.bottomY = L.levels[0]; portal.topY = L.levels[^1];
            portal.extra = L.annexes.Select(A => new InteriorPortal.Ring { pts = new List<Vector2>(A.outline) }).ToList();
            if (L.annexes.Count > 0) portal.extra.Add(new InteriorPortal.Ring { pts = new List<Vector2>(L.outline) }); // 블록 사이 벽 두께 띠
            if (L.round != null) portal.extra.Add(new InteriorPortal.Ring { pts = Polygon2D.Circle(L.round.center, L.round.rWall, 32) });
            foreach (var A in L.annexes) { portal.bottomY = Mathf.Min(portal.bottomY, A.levels[0]); portal.topY = Mathf.Max(portal.topY, A.levels[^1]); }
            foreach (var X in L.annexes.Prepend(L).Where(x => x.bridgeFloor >= 0))
                portal.extraBoxes.Add(new Bounds(new Vector3(X.bridgeDoor.x + X.bridgeOut.x * 0.8f, X.levels[X.bridgeFloor] + 1.3f, X.bridgeDoor.y + X.bridgeOut.y * 0.8f), new Vector3(4f, 2.8f, 4f)));
            foreach (var X in L.annexes.Prepend(L)) foreach (var sd in X.sideDoors) // 31단계 보조 출입구
                portal.extraBoxes.Add(new Bounds(new Vector3(sd.p.x + sd.n.x * 0.8f, sd.y + 1.3f, sd.p.y + sd.n.y * 0.8f), new Vector3(4f, 2.8f, 4f)));
            if (L.entrance != default)
            {
                float ly = L.levels[L.lobbyFloor];
                portal.entranceCenter = new Vector3(L.entrance.x, ly + 1.2f, L.entrance.y); portal.entranceSize = new Vector3(4, 3, 4);
                if (L.chain.Count > 0 || L.round != null && !float.IsNaN(L.round.entryA)) // 실제 출입구 자리
                {
                    var ep = L.chain.Count > 0 ? L.chainEntry : L.entrance;
                    portal.entranceCenter = new Vector3(ep.x, ly + 1.2f, ep.y); portal.entranceSize = new Vector3(4.5f, 3, 4.5f);
                }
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
            log.Add($"내부 {code}: {floors}개 층, 계단실 {L.cores.Count}개{(L.round != null ? " + 원통 1개" : "")}, 부속 블록 {L.annexes.Count}개(막힌 창 {L.annexes.Sum(A => CheckWindows(A, c).Count)}개), 표지 {L.signs.Count}개, 막힌 창 {CheckWindows(L, c).Count}개");
            {
                var fp = FacadePlan.Load(); int ne = 0, nok = 0, nb = 0;
                foreach (var X in L.annexes.Prepend(L)) { var r = CheckWindowDepth(X, c, fp); ne += r.ext; nok += r.ok; nb += r.bad.Count; }
                if (ne > 0) log.Add($"  내부 {code} 창 깊이 검사: 외관 모듈 창 {ne}개, 실내 유리 면과 맞음 {nok}개, 어긋남 {nb}개");
            }
            if (InteriorFurniture.Summary(code) is string fs) log.Add("  " + fs);
            if (CorridorProps.Summary(code) is string cps) log.Add("  " + cps);
            foreach (var A in L.annexes) foreach (var n in A.notes) log.Add($"  내부 {code} [{A.main.id}] {n}");
            foreach (var n in L.notes) log.Add($"  내부 {code} {n}");
            return log;
        }

        /// <summary>한 블록(주 블록 또는 부속 블록)의 층별 실내: 바닥·천장, 바깥벽 안쪽면, 복도·실(홀이면 없음), 계단실, 실내 쪽 창, 조명.</summary>
        static void BuildFloors(GameObject root, Layout L, Layout main, Cfg c, Material[] mats, List<Mesh> meshes, Dictionary<string, List<string>> facil, string tag)
        {
            const int SW = 0, SF = 1, SD = 2, SS = 3, SP = 4, SG = 5, SC = 6, SK = 7, SGC = 8;
            int floors = L.levels.Count - 1; string pre = tag == "" ? "" : "Annex_" + tag + "_";
            _skirt = SK; _skirtH = c.skirtH; _skirtT = c.skirtT;
            float recess = FacadeModules.D.recess, wf = FacadeModules.D.winFrame, fd = FacadeModules.D.winFrameDepth;
            var innerFull = L.inner;
            for (int fi = 0; fi < floors; fi++)
            {
                float y0 = L.levels[fi], y1 = L.levels[fi + 1], top = y1; // 벽은 다음 층 바닥까지(슬래브 두께만큼 틈이 생기지 않게)
                // 28단계: 옥외 테라스가 있는 층(P0 78207a5: 테라스 바닥 = 2층 바닥 12.65)은 바깥벽 안쪽면·바닥·칸막이를 물린 외곽선 안에 둔다.
                // 테라스 쪽 유리 커튼월은 TerraceBridge가 만들므로 이 층의 바깥 입면 창은 두지 않는다. 실 나누기는 다른 층과 같다(물린 외곽선으로 자름)
                L.inner = innerFull;
                var tband = TerraceBand(L, fi);
                var innerF = tband != null ? Polygon2D.Offset(Polygon2D.Clean(tband.outline), -c.lining) : L.inner;
                if (tband != null) { L.inner = innerF; L.notes.Add($"{L.floorNames[fi]}층(바닥 {y0:0.00})은 옥외 테라스 층(Y {tband.y0:0.00}~{tband.y1:0.00}) → 바닥·벽·칸막이는 물린 외곽선 안쪽, 테라스 쪽 창은 커튼월(TerraceBridge)"); }
                var mb = new MeshBuilder(mats.Length);
                // 바닥 슬래브 (계단 구멍 제외, 맨 아래층은 구멍 없음) + 아래층 천장
                var holes = fi == 0 ? new List<List<Vector2>>() : L.cores.Select(q => Rect(L, q.near + q.dir * c.landing, q.far, q.v0, q.v1)).ToList();
                if (L.round != null && y0 > L.round.levels[0] + 0.05f) holes.Add(Polygon2D.Circle(L.round.center, L.round.rWall, 32));
                Slab(mb, SF, innerF, holes, y0, y0 - c.slab, down: SC);
                if (fi == floors - 1) Slab(mb, SC, L.inner, new List<List<Vector2>>(), y1 + 0.01f, y1 - c.slab, onlyDown: true);
                // 바깥벽 안쪽면 (출입구·연결 개구부에 구멍). 원통 계단실 안과 다른 실내 블록 안은 만들지 않음
                var gapsAt = new List<(Vector2 p, float w, float h, float tol)>();
                if (fi == L.lobbyFloor && L.entrance != default && (L.round == null || (L.entrance - L.round.center).magnitude > L.round.R + 0.5f)) gapsAt.Add((L.entrance, c.entranceW, c.entranceH, c.lining + 1.5f));
                foreach (var o in L.openings.Where(o => o.floor == fi)) gapsAt.Add((o.c, o.w, o.h, c.lining + 0.6f));
                var others = main.annexes.Where(x => x != L).Select(x => x.outline).ToList(); if (L != main) others.Add(main.outline);
                // 25단계: 들인 창이라도 이 층의 출입구·연결 개구부와 겹치면 예전처럼(발광 유리판, 개구부 쪽 자름) 둔다 — 실내 쪽 옆면·유리가 문을 막지 않게
                bool OpenHere((Vector2 a, Vector2 b, float s0, float s1, float y0, float y1) w)
                {
                    if (!L.open.Contains(OpenKey(w.a, w.b, w.s0, w.s1))) return false;
                    Vector2 wd = (w.b - w.a).normalized, wn = -Polygon2D.OutwardNormal(w.a, w.b);
                    // 개구부 전체(테두리 포함, 0.1 m 간격)가 안쪽면을 만드는 곳(원통 계단실·다른 실내 블록 밖)이어야 함 — 아니면 옆면·유리 충돌체가 계단을 막음
                    int ns = Mathf.Max(2, Mathf.CeilToInt((w.s1 - w.s0 + 2 * wf) / 0.1f));
                    for (int i = 0; i <= ns; i++)
                    {
                        Vector2 q = w.a + wd * (w.s0 - wf + (w.s1 - w.s0 + 2 * wf) * i / ns);
                        if (!Keep(q + wn * (c.lining + 0.01f)) || !Keep(q + wn * recess)) return false;
                    }
                    return !gapsAt.Any(g => Polygon2D.DistanceToSegment(g.p, w.a, w.b) < g.tol && Mathf.Abs(Vector2.Dot(g.p - w.a, wd) - (w.s0 + w.s1) / 2) < (w.s1 - w.s0) / 2 + wf + g.w / 2 + 0.1f);
                }
                bool Keep(Vector2 p) => (L.round == null || (p - L.round.center).magnitude > L.round.R + 0.02f) && !others.Any(o => Polygon2D.Contains(o, p));
                for (int i = 0; i < innerF.Count; i++)
                {
                    Vector2 a = innerF[i], b2 = innerF[(i + 1) % innerF.Count]; Vector2 dd = (b2 - a).normalized; float le2 = (b2 - a).magnitude;
                    var gaps = gapsAt.Where(g => { float s = Vector2.Dot(g.p - a, dd); return s > 0 && s < le2 && Polygon2D.DistanceToSegment(g.p, a, b2) < g.tol; })
                        .Select(g => (Vector2.Dot(g.p - a, dd), g.w, y0 + g.h)).ToList();
                    // 25단계: 들인 창 자리(개구부 = 유리 + 테두리)는 안쪽면도 뚫는다
                    var wins = new List<Vector4>();
                    foreach (var w in L.windows)
                    {
                        if (tband != null || !OpenHere(w) || w.y1 <= y0 || w.y0 >= top) continue;
                        Vector2 wd = (w.b - w.a).normalized;
                        if (Mathf.Abs(Vector2.Dot(wd, dd)) < 0.99f) continue;
                        Vector2 p0 = w.a + wd * (w.s0 - wf), p1 = w.a + wd * (w.s1 + wf);
                        if (Mathf.Abs(Polygon2D.DistanceToSegment((p0 + p1) / 2, a, b2) - c.lining) > 0.05f) continue;
                        float q0 = Vector2.Dot(p0 - a, dd), q1 = Vector2.Dot(p1 - a, dd);
                        wins.Add(new Vector4(Mathf.Min(q0, q1), Mathf.Max(q0, q1), Mathf.Max(y0, w.y0 - wf), Mathf.Min(top, w.y1 + wf)));
                    }
                    LiningWall(mb, SW, a, b2, y0, top, gaps, Keep, wins);
                }
                // 연결 개구부 문턱: 두 블록의 바깥벽 안쪽면 사이 바닥과 양 옆
                foreach (var o in L.openings.Where(o => o.floor == fi && o.owner))
                {
                    Vector2 tt = new Vector2(-o.n.y, o.n.x) * (o.w / 2), dn = o.n * (c.lining + 0.08f);
                    var th = new List<Vector2> { o.c - dn - tt, o.c + dn - tt, o.c + dn + tt, o.c - dn + tt }; if (Polygon2D.SignedArea(th) < 0) th.Reverse();
                    Slab(mb, SF, th, new List<List<Vector2>>(), y0, y0 - c.slab);
                    Partition(mb, SW, o.c - dn - tt, o.c + dn - tt, y0, y0 + o.h, c); Partition(mb, SW, o.c - dn + tt, o.c + dn + tt, y0, y0 + o.h, c);
                }
                // 복도 벽과 실 칸막이
                bool lobbyHere = fi == L.lobbyFloor && !L.annex;
                bool hallHere = L.hall || L.hallFloors.Contains(fi);
                var names = facil.TryGetValue(L.floorNames[fi], out var fl) ? new List<string>(fl) : new List<string>();
                var rooms = new List<(int side, float u0, float u1)>(); var furn = new List<InteriorFurniture.Room>(); var plates = new List<CorridorProps.Plate>();
                // 22단계: 2.5 m 넘는 실이 시설 수만큼 있으면 시설은 그 실들에만 배정(좁은 틈 실 제외), 모자라면 예전처럼 순서대로
                int wide = hallHere ? 0 : new[] { 1, -1 }.Sum(sd => { var bb = new List<float> { L.uStart }; bb.AddRange(L.boundaries[sd]); bb.Add(L.uEnd); return Enumerable.Range(0, bb.Count - 1).Count(i => bb[i + 1] - bb[i] >= 2.5f); });
                bool wideOnly = wide >= names.Count + 1;
                foreach (int side in hallHere ? new int[0] : new[] { 1, -1 })
                {
                    var bnd = new List<float> { L.uStart }; bnd.AddRange(L.boundaries[side]); bnd.Add(L.uEnd);
                    float vw = L.vc + side * c.corridor / 2;
                    for (int r = 0; r + 1 < bnd.Count; r++)
                    {
                        float r0 = bnd[r], r1 = bnd[r + 1];
                        bool lobby = lobbyHere && (side == L.entranceSide || L.entranceSide == 0) && r1 > LobbyU(L, c) - c.lobbyW / 2 && r0 < LobbyU(L, c) + c.lobbyW / 2
                            || BridgeRoom(L, c, fi, side, r0, r1);
                        if (!lobby)
                        {
                            float dc = (r0 + r1) / 2;
                            foreach (var (p, q) in Runs(L, L.W(r0, vw), L.W(r1, vw)).Select(s => Trim(L, s, y0, y1, c)).Where(s => (s.Item2 - s.Item1).magnitude > 0.05f))
                                PartitionWithDoor(mb, SW, SD, p, q, y0, top, L.W(dc, vw), c, L, fi);
                            rooms.Add((side, r0, r1)); furn.Add(new InteriorFurniture.Room { side = side, u0 = r0, u1 = r1, index = r });
                            // 문 옆 표지 (시설 배정은 추정)
                            if (names.Count > 0 && (!wideOnly || r1 - r0 >= 2.5f))
                            {
                                string nm = names[0]; names.RemoveAt(0); furn[^1].name = nm;
                                var signPos = L.W(dc + c.doorW, vw - side * (c.partition / 2 + 0.02f));
                                var tmSign = Sign(root.transform, nm, new Vector3(signPos.x, y0 + 1.6f, signPos.y), -side * L.v, $"F{L.floorNames[fi]}_{side}_{r}");
                                // 27단계: 이름판이 문틀에 걸리지 않게 판의 문 쪽 끝을 문 가장자리 0.12 m 밖으로(판 폭 = 글자 폭 + 여백)
                                var pl = new CorridorProps.Plate { side = side, text = nm, tm = tmSign };
                                float su = dc + c.doorW / 2 + 0.12f + CorridorProps.PlateW(pl) / 2 + CorridorProps.PlatePad;
                                if (su > dc + c.doorW) { signPos = L.W(su, vw - side * (c.partition / 2 + 0.02f)); tmSign.transform.position = new Vector3(signPos.x, y0 + 1.6f, signPos.y); } else su = dc + c.doorW;
                                pl.p = signPos; pl.u = su; plates.Add(pl);
                                L.signs.Add($"{L.floorNames[fi]}층 {(side > 0 ? "+v" : "−v")}쪽 {r + 1}번째 실: {nm}");
                            }
                        }
                        // 실 사이 칸막이 (로비 안은 없음)
                        if (r + 1 < bnd.Count - 1)
                        {
                            bool lobbyNext = lobbyHere && (side == L.entranceSide || L.entranceSide == 0) && bnd[r + 2] > LobbyU(L, c) - c.lobbyW / 2 && r1 < LobbyU(L, c) + c.lobbyW / 2
                                || BridgeRoom(L, c, fi, side, r1, bnd[r + 2]);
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
                // 실내 쪽 창: 외관 입면의 창 위치를 바깥벽 안쪽면에 유리 면으로 (관측 면 + 22단계 추정 면)
                foreach (var w in L.windows)
                {
                    if (w.y1 <= y0 || w.y0 >= y1 || tband != null) continue;
                    Vector2 d = (w.b - w.a).normalized, inN = -Polygon2D.OutwardNormal(w.a, w.b);
                    if (OpenHere(w))
                    {
                        // 25단계 들인 창: 안쪽면 개구부(LiningWall)에서 바깥 유리까지 옆면, 테두리 안쪽면, 안쪽을 향한 투명 유리(바깥 유리와 같은 면)
                        float h0 = Mathf.Max(w.y0 - wf, y0), h1 = Mathf.Min(w.y1 + wf, top), g0 = Mathf.Max(w.y0, y0), g1 = Mathf.Min(w.y1, top), dg = recess - fd * 0.5f;
                        if (!Keep(w.a + d * ((w.s0 + w.s1) / 2) + inN * (c.lining + 0.01f)) || h1 <= h0 + 0.1f) continue;
                        Vector3 Pt(float sx, float y, float depth) => V3(w.a + d * sx + inN * depth, y);
                        Vector3 D3 = new(d.x, 0, d.y), N3 = new(inN.x, 0, inN.y);
                        float sa = w.s0 - wf, sb = w.s1 + wf;
                        void RQ(int sub, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nn) => mb.Quad(sub, p0, p1, p2, p3, nn, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                        RQ(SW, Pt(sa, h0, recess), Pt(sa, h0, c.lining), Pt(sa, h1, c.lining), Pt(sa, h1, recess), D3);
                        RQ(SW, Pt(sb, h0, recess), Pt(sb, h0, c.lining), Pt(sb, h1, c.lining), Pt(sb, h1, recess), -D3);
                        if (w.y1 + wf <= top) RQ(SW, Pt(sa, h1, recess), Pt(sb, h1, recess), Pt(sb, h1, c.lining), Pt(sa, h1, c.lining), Vector3.down);
                        if (w.y0 - wf >= y0) RQ(SW, Pt(sa, h0, recess), Pt(sb, h0, recess), Pt(sb, h0, c.lining), Pt(sa, h0, c.lining), Vector3.up);
                        // 테두리 안쪽면(깊이 recess, 유리 둘레 wf 띠)
                        RQ(SW, Pt(sa, h0, recess), Pt(w.s0, h0, recess), Pt(w.s0, h1, recess), Pt(sa, h1, recess), N3);
                        RQ(SW, Pt(w.s1, h0, recess), Pt(sb, h0, recess), Pt(sb, h1, recess), Pt(w.s1, h1, recess), N3);
                        if (g0 > h0) RQ(SW, Pt(w.s0, h0, recess), Pt(w.s1, h0, recess), Pt(w.s1, g0, recess), Pt(w.s0, g0, recess), N3);
                        if (h1 > g1) RQ(SW, Pt(w.s0, g1, recess), Pt(w.s1, g1, recess), Pt(w.s1, h1, recess), Pt(w.s0, h1, recess), N3);
                        RQ(SGC, Pt(w.s0, g0, dg), Pt(w.s1, g0, dg), Pt(w.s1, g1, dg), Pt(w.s0, g1, dg), N3);
                        continue;
                    }
                    float ya = Mathf.Max(w.y0, y0), yb = Mathf.Min(w.y1, top - c.slab);
                    // 출입구·연결 개구부 자리의 유리는 개구부 높이까지 뺀다(문 점 door_*가 관측 창 위에 놓일 수 있음)
                    var cutsW = gapsAt.Where(g => Polygon2D.DistanceToSegment(g.p, w.a, w.b) < g.tol).Select(g => { float gs = Vector2.Dot(g.p - w.a, d); return (a: gs - g.w / 2, b: gs + g.w / 2, top: y0 + g.h); })
                        .Where(g => g.b > w.s0 && g.a < w.s1).OrderBy(g => g.a).ToList();
                    void Glass(float s0, float s1, float y_0, float y_1)
                    {
                        if (s1 - s0 < 0.05f || y_1 <= y_0 + 0.1f) return;
                        // 바깥벽 안쪽면을 만들지 않는 곳(원통 계단실 안, 다른 실내 블록 안)에는 유리 면도 두지 않는다(계단에 걸림)
                        int N = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / 0.1f)); float st = float.NaN;
                        for (int i = 0; i <= N; i++)
                        {
                            float sx = s0 + (s1 - s0) * i / N;
                            bool ok = i < N && Keep(w.a + d * (sx + (s1 - s0) / N / 2) + inN * (c.lining + 0.01f));
                            if (ok && float.IsNaN(st)) st = sx;
                            if (!ok && !float.IsNaN(st))
                            {
                                Vector2 q0 = w.a + d * st + inN * (c.lining + 0.01f), q1 = w.a + d * sx + inN * (c.lining + 0.01f);
                                mb.Quad(SG, V3(q0, y_0), V3(q1, y_0), V3(q1, y_1), V3(q0, y_1), new Vector3(inN.x, 0, inN.y), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                                st = float.NaN;
                            }
                        }
                    }
                    float cur = w.s0;
                    foreach (var g in cutsW) { Glass(cur, Mathf.Max(cur, g.a), ya, yb); Glass(Mathf.Max(cur, g.a), Mathf.Min(w.s1, g.b), Mathf.Max(ya, g.top), yb); cur = Mathf.Max(cur, Mathf.Min(w.s1, g.b)); }
                    Glass(cur, w.s1, ya, yb);
                }
                // 복도 천장 조명: 발광판 + 저비용 점광원 (Forward+, 그림자 없음). 닫힌 실 안은 보이지 않아 넣지 않음
                float ceil = top - c.slab - 0.02f;
                int nl = Mathf.Max(1, Mathf.RoundToInt((L.uEnd - L.uStart) / c.lightSpacing));
                for (int k = 0; k < nl; k++)
                {
                    float uu = L.uStart + (L.uEnd - L.uStart) * (k + 0.5f) / nl;
                    var cp = L.W(uu, L.vc);
                    if (!Polygon2D.Contains(innerF, cp) || L.round != null && (cp - L.round.center).magnitude < L.round.R + 0.5f) continue;
                    var pr = Rect(L, uu - 0.6f, uu + 0.6f, L.vc - 0.3f, L.vc + 0.3f);
                    mb.Quad(SP, V3(pr[0], ceil), V3(pr[1], ceil), V3(pr[2], ceil), V3(pr[3], ceil), Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    var lg = new GameObject($"Light_{pre}F{L.floorNames[fi]}_{k}"); lg.transform.SetParent(root.transform, false);
                    lg.transform.position = V3(cp, ceil - 0.3f);
                    var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.range = c.lightRange; li.intensity = c.lightIntensity; li.shadows = LightShadows.None; li.color = new Color(1f, 0.96f, 0.9f);
                    li.lightmapBakeType = LightmapBakeType.Realtime;
                }
                // 22단계: 방 가구(시설 종류별, 추정)와 방 조명 1~2개
                InteriorFurniture.Build(root.transform, L, main, c, fi, y0, ceil, furn, mb, SP, meshes, pre);
                // 27단계: 복도 소품(추정) — 층마다 메시 1개, 충돌체 없음
                CorridorProps.Build(root.transform, L, c, fi, y0, ceil, rooms, plates, meshes, pre);
                if (mb.TriangleCount == 0) continue;
                var mesh = mb.ToMesh($"{L.code}_Interior_{pre}F{L.floorNames[fi]}"); meshes.Add(mesh);
                var go = new GameObject((tag == "" ? "Floor_" : pre + "Floor_") + L.floorNames[fi]); go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }
            L.inner = innerFull;

        }

        /// <summary>바깥벽 안쪽면 한 변: keep이 거짓인 구간은 빼고, gaps(변 위 위치 s, 폭, 위 높이)는 그 높이 위만 남긴다.</summary>
        static void LiningWall(MeshBuilder mb, int s, Vector2 a, Vector2 b, float y0, float y1, List<(float s, float w, float top)> gaps, System.Func<Vector2, bool> keep, List<Vector4> wins = null)
        {
            float len = (b - a).magnitude; if (len < 0.01f) return;
            Vector2 d = (b - a) / len, inN = -Polygon2D.OutwardNormal(a, b); var n = new Vector3(inN.x, 0, inN.y);
            void Q(float s0, float s1, float ya, float yb) { if (s1 - s0 > 0.01f && yb > ya + 0.01f) mb.Quad(s, V3(a + d * s0, ya), V3(a + d * s1, ya), V3(a + d * s1, yb), V3(a + d * s0, yb), n, Vector2.zero, Vector2.right, Vector2.one, Vector2.up); }
            int N = Mathf.Max(1, Mathf.CeilToInt(len / 0.05f)), st = -1;
            var runs = new List<(float, float)>();
            for (int i = 0; i <= N; i++)
            {
                bool ok = keep == null || keep(a + d * (len * i / N));
                if (ok && st < 0) st = i;
                if ((!ok || i == N) && st >= 0) { int en = ok ? i : i - 1; if (en > st) runs.Add((len * st / N, len * en / N)); st = -1; }
            }
            foreach (var (r0, r1) in runs)
            {
                // 문·연결 개구부(바닥부터 top까지)와 25단계 들인 창 개구부를 빼고 남은 사각형들
                var holes = gaps.Select(g => new Vector4(g.s - g.w / 2, g.s + g.w / 2, y0 - 1f, g.top)).ToList();
                if (wins != null) holes.AddRange(wins);
                holes = holes.Where(h => h.y > r0 && h.x < r1).ToList();
                foreach (var r in MeshBuilder.Subtract(r0, r1, y0, y1, holes)) Q(r.x, r.y, r.z, r.w);
                // 걸레받이: 문 자리를 뺀 바닥 구간
                if (_skirt >= 0)
                {
                    float cur = r0;
                    foreach (var h in holes.Where(h => h.z <= y0).OrderBy(h => h.x)) { Skirt(mb, a + d * cur, a + d * Mathf.Max(cur, h.x), inN, y0); cur = Mathf.Max(cur, h.y); }
                    Skirt(mb, a + d * cur, a + d * r1, inN, y0);
                }
            }
        }

        /// <summary>
        /// 원통 계단실(가정): 층마다 원통 벽(주 블록 안쪽 부분은 칸막이, 밖은 안쪽면), 1층 바닥 원판, 층마다 참, 참에서 반시계로 감기는 디딤판.
        /// 1층 출입구와 층 높이가 같은 층의 주 블록 쪽 문에 구멍.
        /// </summary>
        static void BuildRound(GameObject root, Layout L, Cfg c, Material[] mats, List<Mesh> meshes)
        {
            const int SW = 0, SF = 1, SS = 3;
            var R = L.round; var mb = new MeshBuilder(mats.Length); int segs = 48; float rOut = R.rWall - 0.05f;
            int floors = R.levels.Count - 1;
            Slab(mb, SF, Ccw(Polygon2D.Circle(R.center, R.rWall, segs)), new List<List<Vector2>>(), R.levels[0], R.levels[0] - c.slab);
            for (int fi = 0; fi < floors; fi++)
            {
                float y0 = R.levels[fi], y1 = R.levels[fi + 1];
                // 벽
                for (int i = 0; i < segs; i++)
                {
                    float aa = 360f * i / segs, ab = 360f * (i + 1) / segs, am = (aa + ab) / 2;
                    Vector2 p = R.At(aa, R.rWall), q = R.At(ab, R.rWall);
                    float gapTop = -1;
                    if (fi == 0 && !float.IsNaN(R.entryA) && Mathf.Abs(Mathf.DeltaAngle(am, R.entryA)) * Mathf.Deg2Rad * R.rWall < c.entranceW / 2) gapTop = y0 + c.entranceH;
                    if (R.doorFloors.Contains(fi) && Mathf.Abs(Mathf.DeltaAngle(am, R.doorA)) * Mathf.Deg2Rad * R.rWall < c.entranceW / 2) gapTop = y0 + c.entranceH;
                    bool inMain = Polygon2D.Contains(L.inner, R.At(am, R.R + 0.3f));
                    float ya = gapTop > 0 ? gapTop : y0;
                    if (inMain) Partition(mb, SW, p, q, ya, y1, c, skirt: false); // 원통 계단실 벽엔 걸레받이 없음(디딤판이 벽을 따라 감김)
                    else mb.Quad(SW, V3(p, ya), V3(q, ya), V3(q, y1), V3(p, y1), new Vector3(-R.Dir(am).x, 0, -R.Dir(am).y), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
                // 참 (1층 위 층마다)
                if (fi > 0) Slab(mb, SF, Sector(R, R.land0, R.land1, R.rWell, R.rWall), new List<List<Vector2>>(), y0, y0 - c.slab);
                // 디딤판: 참 끝(land1)에서 반시계로 Sweep만큼, 다음 층 참 시작(land0+360)에 닿음
                if (fi < floors - 1)
                {
                    int n = Mathf.CeilToInt((y1 - y0) / c.riser - 1e-3f);
                    for (int k = 0; k < n - 1; k++)
                    {
                        float ta = R.land1 + R.Sweep * k / (n - 1), tb = R.land1 + R.Sweep * (k + 1) / (n - 1), yt = y0 + (y1 - y0) * (k + 1) / n;
                        var poly = Sector(R, ta, tb, R.rWell, rOut);
                        mb.Walls(SS, poly, yt - 0.2f, yt); mb.Cap(SS, poly, yt, up: true); mb.Cap(SS, poly, yt - 0.2f, up: false);
                    }
                }
                if (fi == floors - 1) Slab(mb, 6, Ccw(Polygon2D.Circle(R.center, R.rWall, segs)), new List<List<Vector2>>(), y1 + 0.01f, y1 - c.slab, onlyDown: true);
            }
            var mesh = mb.ToMesh($"{L.code}_Interior_Round_{SafeId(R.id)}"); meshes.Add(mesh);
            var go = new GameObject("Round_" + SafeId(R.id)); go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = mats; go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        static Vector3 V3(Vector2 p) => new(p.x, 0, p.y);
        static List<Vector2> Ccw(List<Vector2> p) { if (Polygon2D.SignedArea(p) < 0) p.Reverse(); return p; }
        static string SafeId(string id) => id.Replace('#', '_').Replace('/', '_').Replace(' ', '_');

        /// <summary>원통 고리 부채꼴 (각도 a0→a1, 반지름 r0~r1), CCW.</summary>
        static List<Vector2> Sector(Round R, float a0, float a1, float r0, float r1)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / 7.5f)); var p = new List<Vector2>();
            for (int i = 0; i <= n; i++) p.Add(R.At(Mathf.Lerp(a0, a1, (float)i / n), r1));
            for (int i = n; i >= 0; i--) p.Add(R.At(Mathf.Lerp(a0, a1, (float)i / n), r0));
            return Ccw(p);
        }

        public static readonly Dictionary<string, Layout> Last = new();

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var col) ? col : Color.magenta;

        /// <summary>25단계: 실내 쪽 투명 유리(들인 창). URP Lit 반투명, 그림자 없음.</summary>
        internal static Material ClearGlass(string name)
        {
            var m = GreyboxMaterials.Get(name, new Color(0.80f, 0.88f, 0.90f, 0.12f), 0.95f);
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false);
            EditorUtility.SetDirty(m); return m;
        }

        public static string OpenKey(Vector2 a, Vector2 b, float s0, float s1) => $"{a.x:0.00},{a.y:0.00},{b.x:0.00},{b.y:0.00},{s0:0.00},{s1:0.00}";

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
        static void Slab(MeshBuilder mb, int s, List<Vector2> poly, List<List<Vector2>> holes, float y, float yb, bool onlyDown = false, int down = -1)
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
                        mb.Tri(down >= 0 ? down : s, V3(p[0], yb), V3(p[j], yb), V3(p[j + 1], yb), Vector3.down, p[0], p[j], p[j + 1]);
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

        /// <summary>25단계 걸레받이 재질 서브메시(BuildFloors에서 정함, 없으면 −1)와 높이·두께.</summary>
        static int _skirt = -1; static float _skirtH = 0.1f, _skirtT = 0.012f;

        /// <summary>벽면(p→q, 벽에서 방 쪽 법선 inN) 바닥 y의 걸레받이: 앞면 + 윗면.</summary>
        static void Skirt(MeshBuilder mb, Vector2 p, Vector2 q, Vector2 inN, float y)
        {
            if (_skirt < 0 || (q - p).magnitude < 0.05f) return;
            Vector2 o = inN.normalized * _skirtT; var n3 = new Vector3(inN.x, 0, inN.y).normalized;
            mb.Quad(_skirt, V3(p + o, y), V3(q + o, y), V3(q + o, y + _skirtH), V3(p + o, y + _skirtH), n3, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            mb.Quad(_skirt, V3(p, y + _skirtH), V3(q, y + _skirtH), V3(q + o, y + _skirtH), V3(p + o, y + _skirtH), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        static void Partition(MeshBuilder mb, int s, Vector2 a, Vector2 b, float y0, float y1, Cfg c, bool skirt = true)
        {
            Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x) * (c.partition / 2);
            foreach (float k in new[] { 1f, -1f })
            {
                var nn = new Vector3(n.x, 0, n.y) * k;
                mb.Quad(s, V3(a + n * k, y0), V3(b + n * k, y0), V3(b + n * k, y1), V3(a + n * k, y1), nn, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                if (skirt) Skirt(mb, a + n * k, b + n * k, n * k, y0);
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
            Partition(mb, s, a, g0, y0, y1, c); Partition(mb, s, g1, b, y0, y1, c); Partition(mb, s, g0, g1, y0 + h, y1, c, skirt: false);
            L.walls.Add((fi, a, g0)); L.walls.Add((fi, g1, b));
            if (doorSub >= 0) L.doors.Add((fi, g0, g1, y0, h));
        }

        const float SignCull = 0.05f, DoorCull = 0.04f;

        /// <summary>여닫는 문: 경첩(g0)에 놓인 상자. 실 쪽으로 열리게 각도 부호를 정한다. 같은 크기는 메시 하나를 같이 쓴다.</summary>
        static void Doors(Transform root, Layout L, Cfg c, Material mat, List<Mesh> meshes, string pre)
        {
            if (L.doors.Count == 0 && pre != "") return;
            var parent = new GameObject(pre + "Doors").transform; parent.SetParent(root, false);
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
                    mesh = meshes.FirstOrDefault(x => x.name == $"{L.code}_Door_{key}");
                    if (mesh == null) { mesh = mb.ToMesh($"{L.code}_Door_{key}"); meshes.Add(mesh); }
                    shared[key] = mesh;
                }
                var go = new GameObject($"{(L.bridgeLeaves.Contains(i) ? "BridgeDoor" : "Door")}_F{L.floorNames[d.floor]}_{i}"); i++; go.transform.SetParent(parent, false);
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

        /// <summary>글꼴 기본 재질(GUI/Text Shader)은 깊이 검사를 하지 않아 벽 너머 표지가 비친다 → 깊이 검사하는 MakeSchool/SignText(22단계).</summary>
        internal static Material SignMaterial(Font font)
        {
            string path = ProjectPaths.Greybox + "/Greybox_SignText.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("MakeSchool/SignText"); if (sh == null) return font.material;
            if (m == null) { ProjectPaths.EnsureFolder(ProjectPaths.Greybox); m = new Material(sh) { name = "Greybox_SignText" }; AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; m.mainTexture = font.material.mainTexture; m.color = Color.white;
            EditorUtility.SetDirty(m);
            return m;
        }

        static TextMesh Sign(Transform parent, string text, Vector3 at, Vector2 facing, string name)
        {
            var go = new GameObject("Sign_" + name); go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(-facing.x, 0, -facing.y)));
            var lg = go.AddComponent<LODGroup>(); // 멀면 그리지 않음 (표지마다 draw call 1회)
            var tm = go.AddComponent<TextMesh>(); tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); go.GetComponent<MeshRenderer>().sharedMaterial = SignMaterial(tm.font); tm.text = text; tm.characterSize = 0.05f; tm.fontSize = 48; tm.anchor = TextAnchor.MiddleCenter; tm.color = Color.black;
            lg.SetLODs(new[] { new LOD(SignCull, new Renderer[] { go.GetComponent<MeshRenderer>() }) }); lg.size = 1f; lg.localReferencePoint = Vector3.zero;
            return tm;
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
            if (L.round != null && !float.IsNaN(L.round.entryA) && L.entrance != default && Mathf.Abs(L.entranceGround - L.levels[L.lobbyFloor]) <= 0.35f) { RoundRoute(L, c, rp); return; }
            string why = L.entrance == default ? "출입구 미확보" : L.cores.Count == 0 ? "계단실 없음" : Mathf.Abs(L.entranceGround - L.levels[L.lobbyFloor]) > 0.35f ? $"출입구 지면({L.entranceGround:0.00})과 로비 층 바닥({L.levels[L.lobbyFloor]:0.00})의 차가 {Mathf.Abs(L.entranceGround - L.levels[L.lobbyFloor]):0.00} m로 한 단(0.35 m)보다 큼(데이터 확인 필요)" : null;
            if (why == null && L.via != null)
            {
                var inDoor = L.entrance - L.entranceOut * (c.lining + 0.3f);
                var blocked = L.cores.FirstOrDefault(q => Polygon2D.Contains(Rect(L, q.near, q.far, q.v0 - 0.3f, q.v1 + 0.3f), inDoor));
                if (blocked != null) why = $"연결 통로가 닿는 주 블록 벽 안쪽이 계단실({blocked.id}) 자리라 계단실 벽이 문 앞을 막음 — 출입구가 계단실로 바로 들어가는 구조로 보이나, 계단실 안 어느 층계참으로 들어가는지 정할 자료 없음";
            }
            if (why != null) { if (File.Exists(rp)) { File.Delete(rp); File.Delete(rp + ".meta"); } L.notes.Add("보행 테스트 없음: " + why); return; }
            // 오를 계단실: 문 앞(문에서 1 m)이 다른 계단실 안이 아닌 것 (맞붙은 계단실은 문이 옆 계단실로 막힐 수 있음)
            bool Open(Core x) { var f = L.W(x.near - x.dir * 1.0f, x.doorV); return !L.cores.Any(o => o != x && Polygon2D.Contains(Rect(L, Mathf.Min(o.near, o.far), Mathf.Max(o.near, o.far), o.v0, o.v1), f)); }
            foreach (var x in L.cores.Where(x => !Open(x))) L.notes.Add($"경고: 계단실 {x.id}의 문 앞이 다른 계단실 안 → 이 계단실로는 들어갈 수 없음(보행 경로는 다른 계단실)");
            var q = L.cores.Where(Open).OrderBy(x => x.dir > 0 ? 0 : 1).FirstOrDefault() ?? L.cores.FirstOrDefault(x => x.dir > 0) ?? L.cores[0];
            var pts = new List<Vector3>(); int fi = L.lobbyFloor; float y = L.levels[fi];
            Vector2 outN = L.entranceOut;
            void P(Vector2 p, float yy) => pts.Add(new Vector3(p.x, yy, p.y));
            if (L.chain.Count > 0)
            {
                // 부속 블록 출입구 → (홀) → 개구부들 → 주 블록. 홀 안의 곧은 길이 안쪽 외곽선 0.3 m 안으로 지나야 함
                P(L.chainEntry + L.chainEntryOut * 2f, L.entranceGround);
                var seq = new List<(Vector2 p, Layout X)> { (L.chainEntry - L.chainEntryOut * (c.lining + 1.0f), L.chainStart) };
                var cur = L.chainStart;
                foreach (var op in L.chain) { seq.Add((op.c - op.n * (c.lining + 0.8f), cur)); cur = op.other; seq.Add((op.c + op.n * (c.lining + 0.8f), cur)); }
                for (int i = 0; i + 1 < seq.Count; i++)
                {
                    if (seq[i].X != seq[i + 1].X) continue;
                    var X = seq[i].X; var shrink = Polygon2D.Offset(X.inner, -0.3f);
                    if (Enumerable.Range(0, 21).Select(k => Vector2.Lerp(seq[i].p, seq[i + 1].p, k / 20f)).Any(s => !Polygon2D.Contains(shrink, s)))
                    {
                        if (File.Exists(rp)) { File.Delete(rp); File.Delete(rp + ".meta"); }
                        L.notes.Add($"보행 테스트 없음: 부속 블록 {X.main.id} 안에서 ({seq[i].p.x:0.0}, {seq[i].p.y:0.0})→({seq[i + 1].p.x:0.0}, {seq[i + 1].p.y:0.0}) 곧은 길이 벽에 걸림"); return;
                    }
                }
                foreach (var s in seq) P(s.p, y);
            }
            else if (L.via != null) { P(L.outer + (L.outer - L.entrance).normalized * 2f, L.entranceGround); P(L.entrance, y); }
            else if (_approach.FirstOrDefault(a => a.code == L.code && (a.door - L.entrance).magnitude < 1f) is { } ap)
            {
                // 문 앞 외부 계단(추정): 계단 아래 지면 → 계단 → 문 앞 참
                P(ap.start, ap.startY); if ((ap.start - ap.foot).magnitude > 1.6f) P(ap.foot + ap.dir * 0.5f, ap.footY); P(ap.door + ap.n * (ap.landing * 0.5f), ap.doorY);
                L.notes.Add($"보행 경로: ({ap.start.x:0.0}, {ap.start.y:0.0}) Y {ap.startY:0.00}에서 문 앞 외부 계단(추정) 아래 ({ap.foot.x:0.0}, {ap.foot.y:0.0}) Y {ap.footY:0.00}로, {ap.steps}단을 올라 문으로");
            }
            else P(L.entrance + outN * 2f, L.entranceGround);
            // 로비 층: 출입구 안 → 복도 축 → 계단실 문 앞. 곧은 길이 벽·계단실·닫힌 문에 걸리면 그 뒤는 격자 길찾기로 돌아간다
            var lobby = new List<Vector2> { L.entrance - outN * (c.lining + 1.5f), L.W(Mathf.Clamp(L.U(L.entrance - outN * (c.lining + 1.5f)), L.uStart + 0.6f, L.uEnd - 0.6f), L.vc),
                L.W(q.near - q.dir * 1.0f, L.vc), L.W(q.near - q.dir * 1.0f, q.doorV) };
            var walk = LobbyPath(L, c, fi, lobby);
            if (walk == null) { if (File.Exists(rp)) { File.Delete(rp); File.Delete(rp + ".meta"); } L.notes.Add("보행 테스트 없음: 로비 층에서 출입구 안쪽부터 계단실 문 앞까지 벽을 피해 가는 길을 찾지 못함 — " + _lobbyFail + $" (곧은 길 점: {string.Join(" → ", lobby.Select(p => $"({p.x:0.0}, {p.y:0.0})"))})"); return; }
            if (walk.Count != lobby.Count || walk.Where((p, i) => p != lobby[i]).Any()) L.notes.Add($"보행 경로: 로비 층의 곧은 길이 벽·계단실에 걸려 {walk.Count}개 점으로 돌아감(격자 길찾기)");
            foreach (var p in walk) P(p, y);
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

        /// <summary>원통 계단실 경로: 출입구 밖 → 1층 홀(참) → 디딤판 가운데를 따라 감겨 올라 맨 위층 참.</summary>
        /// <summary>로비 층 안에서 pts를 차례로 잇는 걸을 수 있는 길. 곧은 구간이 막히면 그 점부터 마지막 점까지 0.2 m 격자 최단 길(8방향)로 바꾸고 보이는 점끼리 줄인다.</summary>
        static string _lobbyFail;
        static List<EntranceApproach.Plan> _approach = new();
        static List<Vector2> LobbyPath(Layout L, Cfg c, int fi, List<Vector2> pts)
        {
            _lobbyFail = null;
            var shrink = Polygon2D.Offset(L.inner, -0.3f);
            var segs = L.walls.Where(w => w.floor == fi).Select(w => (w.a, w.b)).Concat(L.doors.Where(d => d.floor == fi).Select(d => (d.a, d.b))).ToList();
            var cores = L.cores.Select(q => Rect(L, q.near, q.far, q.v0, q.v1)).ToList();
            float clear = c.partition / 2 + 0.3f;
            bool Free(Vector2 p, float extra) => Polygon2D.Contains(shrink, p) && (extra <= 0 || Polygon2D.DistanceToEdges(shrink, p) > extra)
                && segs.All(sg => Polygon2D.DistanceToSegment(p, sg.a, sg.b) > clear + extra)
                && cores.All(r => !Polygon2D.Contains(r, p) && Polygon2D.DistanceToEdges(r, p) > 0.3f + extra)
                && (L.round == null || (p - L.round.center).magnitude > L.round.R + 0.3f + extra);
            bool Line(Vector2 a, Vector2 b) { int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 0.1f)); for (int i = 0; i <= n; i++) if (!Free(Vector2.Lerp(a, b, (float)i / n), 0)) return false; return true; }
            var res = new List<Vector2> { pts[0] };
            int k = 1;
            for (; k < pts.Count; k++) { if (!Line(res[^1], pts[k])) break; res.Add(pts[k]); }
            if (k == pts.Count) return res;
            // 격자 길찾기 (res[^1] → pts[^1])
            Vector2 s0 = res[^1], g = pts[^1]; const float h = 0.2f;
            var bb = Polygon2D.Bounds(L.inner); int nx = Mathf.CeilToInt(bb.width / h) + 1, nz = Mathf.CeilToInt(bb.height / h) + 1;
            Vector2 C(int i) => new(bb.xMin + (i % nx) * h, bb.yMin + (i / nx) * h);
            var free = new sbyte[nx * nz]; bool F(int i) { if (free[i] == 0) free[i] = (sbyte)(Free(C(i), 0.05f) ? 1 : -1); return free[i] > 0; }
            int Near(Vector2 p) { int best = -1; float bd = 1e9f; int cx = Mathf.RoundToInt((p.x - bb.xMin) / h), cz = Mathf.RoundToInt((p.y - bb.yMin) / h);
                for (int dz = -4; dz <= 4; dz++) for (int dx = -4; dx <= 4; dx++) { int x = cx + dx, z = cz + dz; if (x < 0 || z < 0 || x >= nx || z >= nz) continue; int i = z * nx + x; float d = (C(i) - p).sqrMagnitude; if (d < bd && F(i) && Line(p, C(i))) { bd = d; best = i; } } return best; }
            int si = Near(s0), gi = Near(g); if (si < 0 || gi < 0) { _lobbyFail = (si < 0 ? $"곧은 길이 막힌 점 ({s0.x:0.0}, {s0.y:0.0}) 주변에 빈 칸 없음" : $"계단실 문 앞 ({g.x:0.0}, {g.y:0.0}) 주변에 빈 칸 없음"); return null; }
            var dist = new float[nx * nz]; var prev = new int[nx * nz]; for (int i = 0; i < dist.Length; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            var open = new SortedSet<(float, int)>(); dist[si] = 0; open.Add((0, si));
            while (open.Count > 0)
            {
                var (d0, i) = open.Min; open.Remove(open.Min); if (i == gi) break; if (d0 > dist[i]) continue;
                int x = i % nx, z = i / nx;
                for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue; int X = x + dx, Z = z + dz; if (X < 0 || Z < 0 || X >= nx || Z >= nz) continue;
                    int j = Z * nx + X; if (!F(j) || dx != 0 && dz != 0 && (!F(z * nx + X) || !F(Z * nx + x))) continue;
                    float nd = d0 + (dx != 0 && dz != 0 ? 1.4142f : 1f) * h; if (nd >= dist[j]) continue;
                    if (dist[j] < float.MaxValue) open.Remove((dist[j], j)); dist[j] = nd; prev[j] = i; open.Add((nd, j));
                }
            }
            if (prev[gi] < 0 && gi != si) { _lobbyFail = $"({s0.x:0.0}, {s0.y:0.0})에서 계단실 문 앞 ({g.x:0.0}, {g.y:0.0})까지 벽·닫힌 문에 막혀 이어지지 않음"; return null; }
            var cells = new List<Vector2>(); for (int i = gi; i >= 0; i = prev[i]) cells.Insert(0, C(i));
            cells.Add(g);
            // 보이는 점끼리 줄이기
            var cur = s0;
            for (int i = 0; i < cells.Count;)
            {
                int j = cells.Count - 1; while (j > i && !Line(cur, cells[j])) j--;
                cur = cells[j]; res.Add(cur); i = j + 1;
            }
            return res;
        }

        static void RoundRoute(Layout L, Cfg c, string rp)
        {
            var R = L.round; var pts = new List<Vector3>(); float rMid = (R.rWell + R.rWall) / 2;
            void P(Vector2 p, float yy) => pts.Add(new Vector3(p.x, yy, p.y));
            int f0 = R.levels.FindIndex(y => Mathf.Abs(y - L.levels[L.lobbyFloor]) < 0.05f);
            if (f0 < 0) { if (File.Exists(rp)) { File.Delete(rp); File.Delete(rp + ".meta"); } L.notes.Add("보행 테스트 없음: 출입구 층 높이가 원통 계단실 층과 다름"); return; }
            P(R.At(R.entryA, R.R + 2f), L.entranceGround);
            P(R.At(R.entryA, rMid), R.levels[f0]);
            float a = R.entryA; if (a < R.land0) a += 360; if (a > R.land1) a -= 360;
            for (float x = a + 10; x < R.land1; x += 10) P(R.At(x, rMid), R.levels[f0]);
            for (int f = f0; f < R.levels.Count - 2; f++)
            {
                float y0 = R.levels[f], y1 = R.levels[f + 1]; int n = Mathf.CeilToInt((y1 - y0) / c.riser - 1e-3f);
                for (int k = 0; k < n - 1; k++) P(R.At(R.land1 + R.Sweep * (k + 0.5f) / (n - 1), rMid), y0 + (y1 - y0) * (k + 1) / n);
                for (float x = R.land0 + 5; x < R.land1; x += 10) P(R.At(x, rMid), y1);
            }
            var o = new JObject { ["code"] = L.code, ["note"] = "생성기가 만든 실내 보행 경로(원통 계단실 감긴 계단은 가정)", ["top_floor_y"] = R.levels[^2],
                ["points"] = new JArray(pts.Select(p => new JObject { ["x"] = Mathf.Round(p.x * 100) / 100, ["y"] = Mathf.Round(p.y * 100) / 100, ["z"] = Mathf.Round(p.z * 100) / 100 })) };
            File.WriteAllText(Path.Combine(ProjectPaths.RepoRoot, RoutePath(L.code)), o.ToString() + "\n", new UTF8Encoding(false));
            L.notes.Add($"보행 경로: 원통 계단실로 {R.names[f0]}층 → {R.names[^1]}층");
        }

        /// <summary>관측 입면의 창 앞에 실내 벽이 닿는지: 창 구간 안에서 바깥벽에 0.6 m 이내로 다가온 실내 벽(칸막이·계단실 벽) 끝.</summary>
        /// <summary>
        /// 창 깊이 검사: 외관 모듈 창(유리 = 벽면 + glass_offset − 물린 거리)과 실내 쪽 창 유리(벽면 안쪽 마감 + 0.01 m)가
        /// 같은 변·같은 자리(변 위 거리·높이 ±0.02 m)에 있고, 두 유리 면 사이가 벽 두께(안쪽 마감 + glass_offset + 0.01) ± 0.05 m인지 본다.
        /// 원통 곡면 조각은 실내 창을 만들지 않으므로 뺀다. 결과: (외관 창 수, 맞는 수, 어긋난 목록)
        /// </summary>
        public static (int ext, int ok, List<string> bad) CheckWindowDepth(Layout L, Cfg c, FacadePlan plan)
        {
            var bad = new List<string>(); int n = 0, ok = 0;
            float off = FacadeConfig.D("glass_offset_m"), expect = c.lining + off + 0.01f;
            var berm = L.main.bermed;
            // 28단계: 옥외 테라스·필로티 층(물린 띠)의 물린 벽 창은 실내 쪽 유리를 두지 않는다(테라스 쪽 유리 커튼월은 TerraceBridge, 실내 그 층은 물린 외곽선 벽) → 검사에서 뺌
            var openBands = L.main.recessBands.Count == 0 ? new List<BlockShapes.Band>() : BlockShapes.Bands(L.main, Polygon2D.Clean(L.main.Outline()), L.main.BottomY, L.main.RoofSlabY, new List<string>()).Where(b => b.terrace || b.pilotis).ToList();
            foreach (var p in BuildingGenerator.ExteriorModules(L.main, plan).Where(p => !p.curve))
            {
                if (p.inset > 0.05f && openBands.Any(b => p.y0 >= b.y0 - 0.1f && p.y1 <= b.y1 + 0.1f)) continue;
                Vector2 ea = p.a, eb = p.b;
                var be = berm.FirstOrDefault(x => Mathf.Abs(Vector2.Dot((eb - ea).normalized, (x.b - x.a).normalized)) > 0.99f && Polygon2D.DistanceToSegment((ea + eb) / 2, x.a, x.b) < 1.5f);
                if (be != null && p.y1 <= L.main.groundFloorY + be.aboveFloorMax + 0.01f) continue; // 흙에 묻힌 창 (실내 창 없음)
                n++;
                var m = L.windows.FirstOrDefault(w => (w.a - p.a).sqrMagnitude < 1e-4f && (w.b - p.b).sqrMagnitude < 1e-4f && Mathf.Abs(w.s0 - p.s0) < 0.02f && Mathf.Abs(w.s1 - p.s1) < 0.02f && Mathf.Abs(w.y1 - p.y1) < 0.02f && w.y0 >= p.y0 - 0.02f);
                string at = $"{L.main.id} ({(p.a + p.b).x / 2:0.0}, {(p.a + p.b).y / 2:0.0}) {p.floor}층 s {p.s0:0.00}~{p.s1:0.00}";
                if (m == default) { bad.Add($"{at}: 실내 쪽 유리 없음"); continue; }
                if (BuildingGenerator.Recessed(p))
                {
                    // 25단계 들인 창: 바깥 유리(깊이 inset + recess − 테두리 두께/2)와 실내 쪽 투명 유리(깊이 recess − 테두리 두께/2)가 같은 면이어야 함
                    var fdm = FacadeModules.D; float dExt = p.inset + fdm.recess - fdm.winFrameDepth * 0.5f, dInt = fdm.recess - fdm.winFrameDepth * 0.5f;
                    if (!L.open.Contains(OpenKey(m.a, m.b, m.s0, m.s1))) { bad.Add($"{at}: 바깥은 들인 창인데 실내 쪽 개구부 없음"); continue; }
                    if (Mathf.Abs(dExt - dInt) > 0.05f) { bad.Add($"{at}: 들인 창 유리 면 어긋남 {dExt - dInt:0.00} m"); continue; }
                    ok++; continue;
                }
                float sep = off - p.inset + c.lining + 0.01f;
                if (Mathf.Abs(sep - expect) > 0.05f) { bad.Add($"{at}: 두 유리 면 사이 {sep:0.00} m (벽 두께 {expect:0.00} m와 다름, 물린 층 {p.inset:0.00} m){(sep <= 0 ? " — 실내 유리가 바깥 유리보다 밖" : "")}"); continue; }
                ok++;
            }
            return (n, ok, bad);
        }

        /// <summary>
        /// 1층 복도 캡처 위치: 출입구의 장축 위치에서 복도 축(vc) 위 점. 그 점이 계단실(0.6 m 여유)·원통 안이거나 안쪽 외곽선 0.5 m 안쪽이 아니면,
        /// 복도 축을 따라 0.25 m씩 양쪽으로 옮겨 가장 가까운 빈 곳을 쓴다.
        /// </summary>
        public static Vector2 CorridorViewPoint(Layout L)
        {
            var shrink = Polygon2D.Offset(L.inner, -0.5f);
            var cores = L.cores.Select(q => Rect(L, Mathf.Min(q.near, q.far) - 0.6f, Mathf.Max(q.near, q.far) + 0.6f, q.v0 - 0.6f, q.v1 + 0.6f)).ToList();
            bool Free(Vector2 p) => Polygon2D.Contains(shrink, p) && !cores.Any(r => Polygon2D.Contains(r, p)) && (L.round == null || (p - L.round.center).magnitude > L.round.R + 0.6f)
                && !L.walls.Any(w => w.floor == L.lobbyFloor && Polygon2D.DistanceToSegment(p, w.a, w.b) < 0.6f);
            float u0 = L.uEnd - L.uStart > 1.2f ? Mathf.Clamp(L.U(L.entrance), L.uStart + 0.6f, L.uEnd - 0.6f) : L.U(L.entrance); // 복도 범위 안에서 시작(출입구가 복도 끝 밖 로비에 있을 수 있음)
            for (int i = 0; i < 400; i++)
                foreach (int sg in new[] { 1, -1 })
                {
                    var p = L.W(u0 + sg * i * 0.25f, L.vc);
                    if (Free(p)) return p;
                }
            return L.W(u0, L.vc);
        }

        /// <summary>
        /// 복도 캡처 시점: 복도 축(vc) 위 빈 점들(CorridorViewPoint와 장축 1 m 간격) 중 ±u로 가장 길게 트인 점과 방향.
        /// 같으면(0.5 m 안) 출입구에 가까운 점. 복도가 계단실에서 끊겨 출입구 쪽 토막이 짧을 때(흥학관) 짧은 토막의 벽을 보지 않게.
        /// </summary>
        public static (Vector2 p, Vector2 dir) CorridorView(Layout L)
        {
            var shrink = Polygon2D.Offset(L.inner, -0.5f);
            var cores = L.cores.Select(q => Rect(L, Mathf.Min(q.near, q.far), Mathf.Max(q.near, q.far), q.v0, q.v1)).ToList();
            var coresM = L.cores.Select(q => Rect(L, Mathf.Min(q.near, q.far) - 0.6f, Mathf.Max(q.near, q.far) + 0.6f, q.v0 - 0.6f, q.v1 + 0.6f)).ToList();
            bool Free(Vector2 q) => Polygon2D.Contains(shrink, q) && !coresM.Any(r => Polygon2D.Contains(r, q)) && (L.round == null || (q - L.round.center).magnitude > L.round.R + 0.6f)
                && !L.walls.Any(w => w.floor == L.lobbyFloor && Polygon2D.DistanceToSegment(q, w.a, w.b) < 0.6f);
            float Run(Vector2 p, int sg)
            {
                float d = 0;
                while (d < 200f)
                {
                    var q = p + L.u * sg * (d + 0.25f);
                    if (!Polygon2D.Contains(shrink, q) || cores.Any(r => Polygon2D.Contains(r, q)) || (L.round != null && (q - L.round.center).magnitude < L.round.R)) break;
                    if (L.walls.Any(w => w.floor == L.lobbyFloor && Polygon2D.DistanceToSegment(q, w.a, w.b) < 0.3f)) break; // 그 층 칸막이·로비 벽
                    d += 0.25f;
                }
                return d;
            }
            var cands = new List<Vector2> { CorridorViewPoint(L) };
            var us = L.inner.Select(L.U).ToList();
            for (float uu = Mathf.Ceil(us.Min()); uu <= us.Max(); uu += 1f) { var q = L.W(uu, L.vc); if (Free(q)) cands.Add(q); }
            Vector2 best = cands[0], bestDir = L.u; float bestRun = -1, bestE = float.MaxValue;
            foreach (var q in cands)
                foreach (int sg in new[] { 1, -1 })
                {
                    float r = Run(q, sg), e = (q - L.entrance).magnitude;
                    if (r > bestRun + 0.5f || (Mathf.Abs(r - bestRun) <= 0.5f && e < bestE)) { best = q; bestDir = L.u * sg; bestRun = r; bestE = e; }
                }
            return (best, bestDir);
        }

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
                var fp = FacadePlan.Load();
                foreach (var X in L.annexes.Prepend(L))
                {
                    var (ne, nok, dbad) = CheckWindowDepth(X, c, fp);
                    if (ne == 0) continue;
                    sb.AppendLine($"- 창 깊이 검사({X.main.id}): 외관 모듈 창 {ne}개 중 실내 유리 면과 맞는 창 {nok}개, 어긋난 창 **{dbad.Count}개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 {c.lining} m + 유리 띄움 {FacadeConfig.D("glass_offset_m")} m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)");
                    foreach (var x in dbad.Take(10)) sb.AppendLine("  - " + x);
                }
                if (L.bermedWindows > 0) sb.AppendLine($"- 흙에 묻히는 변(earth_bermed)의 창 {L.bermedWindows}개는 묻힌 높이(1층 바닥 + 데이터의 최대 지형 높이)까지 창 검사에서 제외");
                if (L.dropped > 0) sb.AppendLine($"- 창과 거의 나란해 창 앞을 막는 벽 {L.dropped}곳은 만들지 않음 (가정)");
                if (L.trimmed > 0) sb.AppendLine($"- 창 앞에서 실내 벽 끝을 띄운 곳 {L.trimmed}곳 (가정: 창이 있는 바깥벽에 칸막이가 닿지 않게 0.4 m 틈)");
                foreach (var n in L.notes) sb.AppendLine("- " + n);
                if (L.annexes.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine($"부속 블록 실내 {L.annexes.Count}개 (B 등급, 배치는 모두 가정. 층 바닥 Y는 각 블록 데이터):");
                    sb.AppendLine();
                    sb.AppendLine("| 블록 | 종류 | 층 | 배치 | 관측 창 | 막힌 창 | 개구부(층) |"); sb.AppendLine("|---|---|---|---|---|---|---|");
                    foreach (var A in L.annexes)
                        sb.AppendLine($"| {A.main.id} | {A.main.kind} | {A.floorNames.First()}~{A.floorNames.Last()} | {(A.hall ? "홀" : "복도+실")}{(A.hallFloors.Count > 0 && !A.hall ? $" (진입 층 {string.Join(",", A.hallFloors.Select(f => A.floorNames[f]))}은 홀)" : "")} | {A.windows.Count} | {CheckWindows(A, c).Count} | {string.Join(", ", A.openings.Where(o => o.other != null).GroupBy(o => o.to).Select(g => $"{g.Key}: {string.Join("/", g.Select(o => A.floorNames[o.floor]))}"))} |");
                    foreach (var A in L.annexes) foreach (var x in CheckWindows(A, c).Take(5)) sb.AppendLine($"- {A.main.id} 막힌 창: {x}");
                }
                sb.AppendLine();
                sb.AppendLine("| 표지 (배정은 추정) |"); sb.AppendLine("|---|");
                foreach (var s in L.signs) sb.AppendLine($"| {s} |");
                sb.AppendLine();
            }
        }
    }
}
