using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 28단계: 물린 층 기둥·옥외 테라스, 호천관-흥학관 유리 브리지, 대계단 위 끝 단과 유리 박스 동.
    /// 위치·높이는 P0(campus_local recess_bands, streetview_features feature/glass_bridge·glass_box), 형태는 관측(사용자 제공 거리뷰 2·항공 사진 7),
    /// 치수(기둥 간격·난간·벤치·브리지 벽 높이·유리 박스 층 높이)는 추정.
    /// </summary>
    public static class TerraceBridge
    {
        const string Json = ProjectPaths.Data + "/streetview_features.json";
        public const float ColumnW = 0.6f, ColumnSpacing = 7.5f, RailH = 1.1f, BridgeWallH = 2.7f, BoxStorey = 3.6f;
        // 브리지 단면(가정): 경사로 최대 기울기 1/12(8.3%), 계단 단 높이 최대 0.18 m·디딤 0.30 m, 호천관 문 앞 단 2.0 m(여닫이 문짝이 열리는 자리)
        // PilotisApron: 필로티 바닥 포장을 바깥 변 밖으로 늘리는 최대 폭(추정)
        public const float PilotisApron = 4f;
        public const float MaxRampGrade = 0.083f, StepRiseMax = 0.18f, StepTread = 0.30f, LandN = 2.0f;

        static JArray Items => File.Exists(Path.Combine(ProjectPaths.RepoRoot, Json)) ? (JArray)JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, Json)))["items"] : new JArray();
        /// <summary>campus_local 블록의 pilotis(P0): 기둥 지름 평균, 유리 변 번호.</summary>
        static (float dia, HashSet<string> glass) PilotisData(string blockId)
        {
            var res = (dia: -1f, glass: new HashSet<string>());
            try
            {
                var root = JToken.Parse(File.ReadAllText("Assets/_Project/Data/campus_local.json"));
                var blk = root.SelectTokens("$..[?(@.block_id)]").OfType<JObject>().FirstOrDefault(o => (string)o["block_id"] == blockId);
                var pj = blk?["pilotis"] as JObject; if (pj == null) return res;
                var ds = (pj["columns"] as JArray)?.Select(c => c["diameter_m"]?.Value<float>() ?? -1).Where(v => v > 0).ToList();
                if (ds != null && ds.Count > 0) res.dia = ds.Average();
                foreach (var e in (pj["glass_edges"] as JArray) ?? new JArray()) res.glass.Add((string)e["edge"]);
            }
            catch (System.Exception) { }
            return res;
        }

        /// <summary>campus_local pilotis.floor_y_south / floor_y_north(P0 099c097). 없으면 NaN.</summary>
        public static (float south, float north) PilotisFloor(string blockId)
        {
            try
            {
                var root = JToken.Parse(File.ReadAllText("Assets/_Project/Data/campus_local.json"));
                var blk = root.SelectTokens("$..[?(@.block_id)]").OfType<JObject>().FirstOrDefault(o => (string)o["block_id"] == blockId);
                if (blk?["pilotis"] is JObject pj && pj["floor_y_south"] != null && pj["floor_y_north"] != null) return (pj["floor_y_south"].Value<float>(), pj["floor_y_north"].Value<float>());
            }
            catch (System.Exception) { }
            return (float.NaN, float.NaN);
        }

        /// <summary>둥근 기둥(옆면만, n각).</summary>
        static void RoundColumn(MeshBuilder mb, int sub, Vector2 c, float r, float y0, float y1, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = 2 * Mathf.PI * i / n, a1 = 2 * Mathf.PI * (i + 1) / n;
                Vector2 p0 = c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, p1 = c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
                var nn = new Vector3(Mathf.Cos((a0 + a1) / 2), 0, Mathf.Sin((a0 + a1) / 2));
                float u0 = r * a0, u1 = r * a1;
                mb.Quad(sub, V(p1, y0), V(p0, y0), V(p0, y1), V(p1, y1), nn, new Vector2(u1, y0), new Vector2(u0, y0), new Vector2(u0, y1), new Vector2(u1, y1));
                mb.Quad(sub, V(p0, y0), V(p1, y0), V(p1, y1), V(p0, y1), nn, new Vector2(u0, y0), new Vector2(u1, y0), new Vector2(u1, y1), new Vector2(u0, y1)); // 감기 방향을 몰라 양면(바깥 법선)
            }
        }

        static JObject Item(string id) => Items.OfType<JObject>().FirstOrDefault(o => (string)o["id"] == id && o["located"]?.Value<bool>() == true);
        static List<Vector2> Pts(JObject o) => ((JArray)o["points"]).Select(p => new Vector2(p["x"].Value<float>(), p["z"].Value<float>())).ToList();
        static Vector3 V(Vector2 p, float y) => new(p.x, y, p.y);

        public static Material Paving => GreyboxMaterials.Get("TerracePaving", new Color(0.62f, 0.60f, 0.57f), 0.15f, kind: "paving");
        public static Material Concrete => GreyboxMaterials.Get("TerraceColumn", new Color(0.70f, 0.70f, 0.69f), 0.2f, kind: "concrete");
        public static Material DarkFrame => GreyboxMaterials.Get("BridgeFrame", new Color(0.16f, 0.17f, 0.19f), 0.35f);
        public static Material GlassMat => GreyboxMaterials.Get("Glass", new Color(0.25f, 0.32f, 0.36f), 0.85f);
        public static Material Wood => GreyboxMaterials.Get("BenchWood", new Color(0.55f, 0.38f, 0.22f), 0.25f);
        public static Material IndoorFloor => GreyboxMaterials.Get("InteriorFloor", Hex("#A9A8A2"), 0.35f, "floor_tile");      // 실내 마감과 같은 재질(interior_defaults, 추정)
        public static Material IndoorCeiling => GreyboxMaterials.Get("InteriorCeiling", Hex("#EEEEEA"), 0.1f, "ceiling_tile");
        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.gray;
        /// <summary>흥학관 창 유리의 가짜 실내 재질(BuildingGenerator.FakeInteriors가 만든 것). 없으면 일반 유리.</summary>
        static Material CurtainGlass(string code, bool greenest = false)
        {
            string dir = ProjectPaths.Root + "/Shared/WindowInterior";
            var all = AssetDatabase.FindAssets("t:Material", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).Where(x => x.EndsWith($"_glass_{code}.mat")).OrderBy(x => x).ToList();
            // greenest: 그 건물 유리 색 중 가장 녹색 쪽(필로티 "짙은 녹색 유리", 색은 입면 자료 값)
            float Green(string x) { var mm = System.Text.RegularExpressions.Regex.Match(x, "Fa_([0-9A-F]{6})_glass"); if (!mm.Success || !ColorUtility.TryParseHtmlString("#" + mm.Groups[1].Value, out var cc)) return -1; return cc.g - (cc.r + cc.b) / 2; }
            var g = greenest ? all.OrderByDescending(Green).FirstOrDefault() : all.FirstOrDefault();
            return g != null ? AssetDatabase.LoadAssetAtPath<Material>(g) : GlassMat;
        }
        public static Material Planting => GreyboxMaterials.Get("PlanterGreen", new Color(0.28f, 0.42f, 0.22f), 0.1f, kind: "grass");

        /// <summary>대계단(stairs/grand) 위 끝 단: 계단 위 끝 변 ~ 유리 박스 동 ~ 호천관 남쪽 벽 사이를 계단 위 끝 높이로(TerrainModel 단). OutdoorStairs.Merge 끝에서 부른다.</summary>
        public static void AddLanding(CampusModel m, TerrainModel t)
        {
            var g = t.stairs.Where(s => s.id == "stairs/grand").ToList(); var box = Item("feature/glass_box");
            if (g.Count == 0) return;
            // 맨 아래 디딤판 앞 평평한 포장 패드(브레인 지적: 차도와 만나는 곳 지형이 톱니처럼 비침). 깊이 1.5 m·폭 = 계단 + 측벽(추정), 높이 = 계단 아래 끝
            {
                var bot = g.OrderBy(s => Mathf.Min(s.ya, s.yb)).First(); bool aLow = bot.ya <= bot.yb;
                Vector2 F = aLow ? bot.a : bot.b, nF = (aLow ? bot.na : bot.nb).normalized, outD = (aLow ? bot.a - bot.b : bot.b - bot.a).normalized;
                float w = bot.half + StreetFeatures.ParapetT, yF = Mathf.Min(bot.ya, bot.yb), D = 1.5f;
                var pp = new List<Vector2> { F + nF * w, F - nF * w, F - nF * w + outD * D, F + nF * w + outD * D };
                if (Polygon2D.SignedArea(pp) < 0) pp.Reverse();
                t.platforms.Add(new TerrainModel.Platform { id = "grand_stair_foot", y = yF, poly = pp, edges = pp.Select(_ => TerrainModel.Edge.Slope).ToList(), basis = "28단계: 대계단 맨 아래 디딤판 앞 포장 패드(깊이 1.5 m 추정)" });
                FootPad = (F, nF, outD, w, yF, D);
                t.log.Add($"대계단 아래 끝 패드(28단계, 추정): ({F.x:0.0}, {F.y:0.0}) Y {yF:0.00}, 폭 {w * 2:0.0} m·깊이 {D} m");
            }
            if (box == null) return;
            var top = g.OrderByDescending(s => Mathf.Max(s.ya, s.yb)).First();
            bool bTop = top.yb >= top.ya; Vector2 T = bTop ? top.b : top.a, nT = bTop ? top.nb : top.na; float yT = Mathf.Max(top.ya, top.yb);
            Vector2 e1 = T - nT, e2 = T + nT; if (e1.y > e2.y) (e1, e2) = (e2, e1); // e1 = 남쪽 끝
            var bp = Pts(box); float bx0 = bp.Min(p => p.x), bx1 = bp.Max(p => p.x), bz1 = bp.Max(p => p.y);
            float boxW = Mathf.Max(bx0, Mathf.Max(e1.x, e2.x) + 0.5f); // 계단 위 끝과 겹치지 않게 서쪽 면을 옮김(위치 ±5 m 안)
            float xE = bx1 + 1f;
            // 북쪽 끝 = 단 폭(계단 위 끝 ~ xE)에 걸쳐 북쪽으로 처음 만나는 건물 블록 변 중 가장 가까운 것 - 0.1 m
            float zN = float.MaxValue;
            for (float sx = Mathf.Min(e1.x, e2.x); sx <= xE; sx += 0.5f)
                foreach (var b in m.buildings) foreach (var k in b.blocks)
                {
                    if (!string.IsNullOrEmpty(k.supportedBy)) continue;
                    var o = k.Outline();
                    for (int i = 0; i < o.Count; i++)
                    {
                        Vector2 p0 = o[i], p1 = o[(i + 1) % o.Count]; if (Mathf.Abs(p1.x - p0.x) < 1e-3f) continue;
                        float u = (sx - p0.x) / (p1.x - p0.x); if (u < 0 || u > 1) continue;
                        float z = Mathf.Lerp(p0.y, p1.y, u); if (z > e2.y) zN = Mathf.Min(zN, z - 0.1f);
                    }
                }
            if (zN == float.MaxValue || zN < e2.y + 0.3f) zN = e2.y + 0.5f;
            var poly = new List<Vector2> { e1, new(boxW, e1.y), new(boxW, bz1 + 0.2f), new(xE, bz1 + 0.2f), new(xE, zN), new(e2.x, zN), e2 };
            var edges = new List<TerrainModel.Edge> { TerrainModel.Edge.Wall, TerrainModel.Edge.Building, TerrainModel.Edge.Building, TerrainModel.Edge.Wall, TerrainModel.Edge.Building, TerrainModel.Edge.Wall, TerrainModel.Edge.Building };
            if (Polygon2D.SignedArea(poly) < 0) { poly.Reverse(); var e = new List<TerrainModel.Edge>(); for (int i = 0; i < edges.Count; i++) e.Add(edges[(edges.Count - 2 - i + edges.Count) % edges.Count]); edges = e; }
            // 계단 위 끝 단 + 브리지 아래 광장 포장 구역(브레인: SV2 사진에서 계단 위는 건물·유리 브리지 아래 단; P0 브리지 메모 "아래는 계단 위 광장"). 동쪽 끝 = 브리지 동쪽 변 + 3.5 m(추정)
            {
                var brp = Item("feature/glass_bridge") is JObject brj ? Pts(brj) : new List<Vector2>();
                float xB = brp.Count > 0 ? brp.Max(p => p.x) + 3.5f : xE;
                float zS = bp.Min(p => p.y);
                StreetPaving.StairTopZone = new List<Vector2> { new(Mathf.Min(e1.x, e2.x) - 0.3f, zS), new(xB, zS), new(xB, zN), new(Mathf.Min(e1.x, e2.x) - 0.3f, zN) };
                PlanterEdges = new List<(Vector2, Vector2)> { (new(bx1, zS), new(xB, zS)), (new(xB, zS), new(xB, zN)) };
                t.log.Add($"계단 위 광장 포장 구역(28단계, 추정): x {Mathf.Min(e1.x, e2.x) - 0.3f:0.0}~{xB:0.0}, z {zS:0.0}~{zN:0.0}(브리지 동쪽 변 + 3.5 m), 남·동쪽 가장자리 화단 경계석");
            }
            t.platforms.Add(new TerrainModel.Platform { id = "grand_stair_top", y = yT, poly = poly, edges = edges, basis = "28단계: 대계단 위 끝 단(관측: 거리뷰 2·항공 사진 7에서 위 끝이 유리 박스 동·호천관 쪽 단으로 이어짐). 높이 = 대계단 위 끝, 범위 추정" });
            LandingBox = (boxW, bx1, bp.Min(p => p.y), bz1, yT);
            t.log.Add($"대계단 위 끝 단(28단계, 추정): Y {yT:0.00}, 계단 위 끝 변 ~ 유리 박스 동(서쪽 면 x {boxW:0.0}, P0 {bx0:0.0}에서 계단과 겹치지 않게 옮김) ~ 북쪽 건물 벽 z {zN:0.0}");
        }

        static (float x0, float x1, float z0, float z1, float y)? LandingBox;
        static (Vector2 F, Vector2 n, Vector2 o, float w, float y, float D)? FootPad;
        /// <summary>브리지 북쪽 끝(호천관 4층 쪽): 점, 바닥 Y, 북→남 방향(P0 feature/glass_bridge). 실내 생성기가 이 자리에 문을 단다.</summary>
        public static (Vector2 p, float y, Vector2 dir)? North()
        {
            var br = Item("feature/glass_bridge"); if (br == null) return null;
            var bp = Pts(br); float yN = br["north_floor_y"]?.Value<float>() ?? float.NaN; if (float.IsNaN(yN) || bp.Count < 2) return null;
            Vector2 a = bp[0], b = bp[^1]; if (a.y < b.y) (a, b) = (b, a);
            return (a, yN, (b - a).normalized);
        }
        public static void Reset() { LandingBox = null; FootPad = null; PlanterEdges = null; }
        /// <summary>계단 위 광장 포장 구역의 화단 쪽 가장자리(경계석).</summary>
        public static List<(Vector2 a, Vector2 b)> PlanterEdges;

        public static void Build(Transform root, CampusModel m, TerrainModel t, List<Mesh> meshes, List<string> log)
        {
            var mb = new MeshBuilder(19); // 18 통로 밝은 회색 타공 천장판; // 16 필로티 녹색 유리, 17 짙은 화강석 벽; 0 포장, 1 콘크리트 기둥, 2 짙은 틀, 3 짙은 유리, 4 나무, 5 식재, 6 투명 유리, 7 실내 바닥, 8 실내 천장, 9 커튼월(가짜 실내), 10 화강석, 11 흰 원기둥, 12 은회색 금속 원기둥, 13 붉은 벽돌색 포장, 14 짙은 천장, 15 매입등
            string curtainCode = "";
            var notes = new List<string>();
            Transform rails = new GameObject("TerraceRailings").transform; rails.SetParent(root, false);
            var railMat = GreyboxMaterials.Get("Railing", FacadeConfig.DefaultFrame, 0.3f); int railN = 0;
            var bridge = Item("feature/glass_bridge");
            Vector2 bA = default, bB = default; float bHalf = 0;
            if (bridge != null) { var bp = Pts(bridge); bA = bp[0]; bB = bp[^1]; bHalf = (bridge["width_m"]?.Value<float>() ?? 4.5f) / 2; }
            bool InBridge(Vector2 p) => bridge != null && Polygon2D.DistanceToSegment(p, bA, bB) < bHalf + 0.3f;

            // 1) 물린 층: 바깥 변을 따라 기둥(관측: 흥학관 Y 0~3.7 "기둥이 드러난 유리 층", Y 12.65~16.8 "기둥만 있는 열린 층"(P0 78207a5: 테라스 바닥 = 2층 바닥)), 테라스면 포장·난간·벤치·화분
            int cols = 0, benches = 0, planters = 0, doors = 0; float terraceArea = 0, pilotisArea = 0;
            int colsMoved = 0, colsSkipped = 0; float pilotisWall = 0, pilotisApron = 0; string pilotisCode = "";
            int ceilLights = 0, passDoors = 0, wedges = 0; float passLouver = 0; var endSteps = new List<string>();
            var pilLedges = new List<(string id, Vector2[] q, Vector2 nIn, float ext)>();
            var roadsSeg = m.paths.Where(l => l.group == "roads" && l.points.Count >= 2).SelectMany(l => Enumerable.Range(0, l.points.Count - 1).Select(i => (l.P(i), l.P(i + 1), t.paths.Width(l) / 2))).ToList();
            var walkways = m.paths.Where(l => l.group == "paths" && l.points.Count >= 2).SelectMany(l => Enumerable.Range(0, l.points.Count - 1).Select(i => (l.P(i), l.P(i + 1)))).ToList();
            foreach (var b in m.buildings) foreach (var k in b.blocks)
            {
                if (k.recessBands.Count == 0 || k.Outline().Count < 3) continue;
                var bands = BlockShapes.Bands(k, Polygon2D.Clean(k.Outline()), k.BottomY, k.RoofSlabY, new List<string>());
                foreach (var band in bands)
                    foreach (var q in band.ledges)
                    {
                        Vector2 a = q[0], c = q[1], inner = (q[2] + q[3]) / 2 - (a + c) / 2; float L = (c - a).magnitude; if (L < 1f) continue;
                        Vector2 d = (c - a) / L, nIn = inner.normalized; float depth = inner.magnitude;
                        var rot = Quaternion.LookRotation(new Vector3(d.x, 0, d.y));
                        if (band.pilotis)
                        {
                            // 필로티(P0 e8c5d78): 둥근 기둥(지름 = pilotis.columns 값), 유리 변(glass_edges)은 흰 원기둥, 열린 변은 은회색 금속. 기둥 수·간격은 미확보 → ColumnSpacing(추정).
                            // P0 기둥 좌표(±4~6 m)는 모델 외곽선과 항공 화면이 5~9 m 어긋나 개별 좌표로 놓지 않음
                            var pj = PilotisData(k.id); float dia = pj.dia > 0 ? pj.dia : ColumnW;
                            pilotisCode = b.code;
                            var rb = band.src ?? k.recessBands.FirstOrDefault(r => Mathf.Abs(r.y0 - band.y0) < 0.2f);
                            var er = rb?.edges.OrderBy(e => ((e.a + e.b) / 2 - (a + c) / 2).sqrMagnitude).FirstOrDefault();
                            // P0 099c097: 안쪽 벽은 띠의 inner_wall(회랑 = 녹색 유리 커튼월, 통로 = 짙은 회색 판 + 유리문 + 세로 루버). 없으면 glass_edges 변 이름
                            string iw = rb?.innerWall ?? "";
                            bool glassE = iw != "" ? iw.Contains("녹색 유리") : er != null && pj.glass.Contains(er.label ?? "");
                            bool passage = (rb?.use ?? "").Contains("통로");
                            int ncp = Mathf.Max(1, Mathf.RoundToInt(L / ColumnSpacing));
                            for (int j = 0; j <= ncp; j++)
                            {
                                var p = a + d * Mathf.Lerp(dia, L - dia, (float)j / ncp) + nIn * (dia / 2 + 0.1f);
                                // 간격이 추정이므로 보도 중심선(OSM) 위에는 두지 않는다: 1 m 안이면 변을 따라 ±0.5 m씩 최대 3 m 옮기고, 못 비키면 뺌
                                bool OnPath(Vector2 x) => walkways.Any(w => Polygon2D.DistanceToSegment(x, w.Item1, w.Item2) < dia / 2 + 1.0f);
                                if (OnPath(p))
                                {
                                    var alt = Enumerable.Range(1, 6).SelectMany(st => new[] { p + d * 0.5f * st, p - d * 0.5f * st }).FirstOrDefault(x => !OnPath(x) && Vector2.Dot(x - a, d) > dia && Vector2.Dot(x - a, d) < L - dia);
                                    if (alt == default) { colsSkipped++; continue; }
                                    p = alt; colsMoved++;
                                }
                                RoundColumn(mb, glassE ? 11 : 12, p, dia / 2, Mathf.Min(band.y0, t.Height(p.x, p.y)) - 0.3f, band.y1, 16); cols++;
                            }
                            // 바닥: 붉은 벽돌색 블록 포장(관측 paving/nuri_pilotis_floor, 색 추정), 천장: 짙은 판 + 매입등(관측 feature/nuri_pilotis, 간격 추정)
                            // 바닥은 지형을 따른다(필로티 바닥 높이 미확보: 1층 바닥 9.5와 둘레 지형 9.8~11.2가 달라 단으로 펴면 둘레가 1 m 넘는 벽이 됨, 가정)
                            float yc = band.y1 - 0.02f;
                            {
                                // 포장을 바깥 변 밖으로 길 쪽 경계까지 늘린다(브레인: 잔디가 필로티 바로 옆까지 들어옴). 도로 가장자리 0.3 m 앞까지, 최대 PilotisApron m(추정)
                                // 9d8cc4a: 자리마다 따로 잰다. 도로뿐 아니라 단(terrace/nuri_east 등)과 계단(sv/3) 0.3 m 앞에서도 멈춘다
                                int nu = Mathf.Max(1, Mathf.CeilToInt(L / 0.5f));
                                bool Stop(Vector2 x) => roadsSeg.Any(rs => Polygon2D.DistanceToSegment(x, rs.Item1, rs.Item2) < rs.Item3 + 0.3f)
                                    || t.platforms.Any(pl => Polygon2D.Contains(pl.poly, x) || Polygon2D.DistanceToEdges(pl.poly, x) < 0.3f)
                                    || t.stairs.Any(st => st.Local(x, 0.3f, out _, out _));
                                var exts = new float[nu + 1];
                                for (int i = 0; i <= nu; i++)
                                {
                                    var op = Vector2.Lerp(q[0], q[1], (float)i / nu); exts[i] = PilotisApron;
                                    for (float e = 0; e <= PilotisApron; e += 0.25f) if (Stop(op - nIn * e)) { exts[i] = Mathf.Max(0, e - 0.25f); break; }
                                }
                                float ext = exts.Min();
                                int nv = Mathf.Max(1, Mathf.CeilToInt((depth + exts.Max()) / 0.5f));
                                Vector2 P(int i, int j) { float u = (float)i / nu, v = (float)j / nv; return Vector2.Lerp(Vector2.Lerp(q[0], q[1], u) - nIn * exts[i], Vector2.Lerp(q[3], q[2], u), v); }
                                pilotisApron = Mathf.Max(pilotisApron, exts.Max());
                                pilLedges.Add((k.id, q, nIn, ext));
                                Vector3 G(Vector2 x) => V(x, t.SurfaceHeight(x.x, x.y) + 0.05f);
                                for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                                {
                                    Vector2 g0 = P(i, j), g1 = P(i + 1, j), g2 = P(i + 1, j + 1), g3 = P(i, j + 1);
                                    mb.Quad(13, G(g0), G(g3), G(g2), G(g1), Vector3.up, g0, g3, g2, g1);
                                    mb.Quad(13, G(g0), G(g1), G(g2), G(g3), Vector3.up, g0, g1, g2, g3);
                                }
                            }
                            // 천장: 통로 = 밝은 회색 타공판 + 매입 원형 등(관측 거리뷰 3, 등 간격 추정 4 m × 2줄), 회랑 = 짙은 판 + 매입등
                            int csub = passage ? 18 : 14;
                            mb.Quad(csub, V(q[0], yc), V(q[1], yc), V(q[2], yc), V(q[3], yc), Vector3.down, q[0], q[1], q[2], q[3]);
                            mb.Quad(csub, V(q[0], yc), V(q[3], yc), V(q[2], yc), V(q[1], yc), Vector3.down, q[0], q[3], q[2], q[1]);
                            if (passage)
                            {
                                for (float u = 1.2f; u < L - 0.5f; u += 1.2f) mb.Box(2, V(a + d * u + nIn * (depth / 2), yc - 0.01f), new Vector3(0.02f, 0.01f, depth - 0.2f), Quaternion.LookRotation(new Vector3(nIn.x, 0, nIn.y))); // 천장판 줄눈 1.2 m(추정)
                                foreach (float fr in new[] { 1f / 3, 2f / 3 })
                                    for (float u = 2f; u < L - 1f; u += 4f) { var lp = a + d * u + nIn * (depth * fr); mb.Cap(15, Polygon2D.Circle(lp, 0.22f, 12), yc - 0.015f, up: false); ceilLights++; }
                            }
                            else for (float u = 2f; u < L - 1f; u += 4f) { var lp = a + d * u + nIn * (depth / 2); mb.Box(15, V(lp, yc - 0.015f), new Vector3(0.6f, 0.02f, 0.6f), rot); ceilLights++; }
                            // 안쪽 벽(브레인·P0 사진 3·4): 유리 변 = 짙은 녹색 유리 커튼월(그 건물 가짜 실내 유리, 멀리언 1.5 m), 열린 변 = 짙은 화강석 벽. 물린 벽 면 0.05 m 앞, 지형 아래 0.3 m ~ 천장
                            {
                                Vector2 w0 = q[3] - nIn * 0.05f, w1 = q[2] - nIn * 0.05f; float wl = (w1 - w0).magnitude;
                                if (wl > 0.3f)
                                {
                                    Vector2 wd = (w1 - w0) / wl; int ns = Mathf.Max(1, Mathf.CeilToInt(wl / 1.5f)); int wsub = glassE ? 16 : 17;
                                    for (int j = 0; j < ns; j++)
                                    {
                                        Vector2 s0 = w0 + wd * (wl * j / ns), s1 = w0 + wd * (wl * (j + 1) / ns);
                                        float b0 = Mathf.Min(band.y0, t.Height(s0.x, s0.y)) - 0.3f, b1 = Mathf.Min(band.y0, t.Height(s1.x, s1.y)) - 0.3f;
                                        float ua = wl * j / ns, ub = wl * (j + 1) / ns; // UV = (변 따라 거리, 높이)
                                        mb.Quad(wsub, V(s0, b0), V(s1, b1), V(s1, yc), V(s0, yc), new Vector3(-nIn.x, 0, -nIn.y), new Vector2(ua, b0), new Vector2(ub, b1), new Vector2(ub, yc), new Vector2(ua, yc));
                                        mb.Quad(wsub, V(s1, b1), V(s0, b0), V(s0, yc), V(s1, yc), new Vector3(nIn.x, 0, nIn.y), new Vector2(ub, b1), new Vector2(ua, b0), new Vector2(ua, yc), new Vector2(ub, yc));
                                        if (glassE) mb.Box(2, V(s0 - nIn * 0.04f, (b0 + yc) / 2), new Vector3(0.08f, yc - b0, 0.08f), rot);
                                    }
                                    if (glassE) mb.Box(2, V(w1 - nIn * 0.04f, (band.y0 + yc) / 2), new Vector3(0.08f, yc - band.y0 + 0.6f, 0.08f), rot);
                                    if (passage)
                                    {
                                        // 통로 안쪽 벽: 짙은 회색 판 줄눈(1.5 m) + 유리문(12 m마다, 위치 추정) + 세로 루버 한 구간(3 m, 위치 추정). 문·루버는 판 0.06 m 앞
                                        var rotW = Quaternion.LookRotation(new Vector3(-nIn.x, 0, -nIn.y));
                                        float Fl(Vector2 x) => t.SurfaceHeight(x.x, x.y);
                                        for (float u = 1.5f; u < wl; u += 1.5f) { var jp = w0 + wd * u - nIn * 0.01f; float fy0 = Fl(jp); mb.Box(2, V(jp, (fy0 + yc) / 2), new Vector3(0.02f, yc - fy0, 0.02f), rotW); }
                                        int nd = Mathf.Max(1, Mathf.FloorToInt(wl / 12f));
                                        for (int j = 0; j < nd; j++)
                                        {
                                            var dp = w0 + wd * (wl * (j + 0.5f) / nd) - nIn * 0.06f; float fy0 = Fl(dp);
                                            mb.Box(2, V(dp, fy0 + 1.25f), new Vector3(2.2f, 2.5f, 0.08f), rotW);
                                            mb.Box(3, V(dp - nIn * 0.03f, fy0 + 1.2f), new Vector3(2.0f, 2.35f, 0.025f), rotW);
                                            mb.Box(2, V(dp - nIn * 0.05f, fy0 + 1.2f), new Vector3(0.05f, 2.35f, 0.03f), rotW);
                                            passDoors++;
                                        }
                                        if (wl > 8f)
                                        {
                                            float lu0 = wl * 0.5f / nd + 2.5f; // 첫 문 옆
                                            for (float u = lu0; u < Mathf.Min(lu0 + 3f, wl - 0.3f); u += 0.15f) { var lp2 = w0 + wd * u - nIn * 0.08f; float fy0 = Fl(lp2); mb.Box(2, V(lp2, (fy0 + 0.1f + yc - 0.4f) / 2), new Vector3(0.04f, yc - 0.4f - fy0 - 0.1f, 0.12f), rotW); }
                                            passLouver += 3f;
                                        }
                                    }
                                    pilotisWall += wl;
                                }
                            }
                            pilotisArea += Mathf.Abs(Polygon2D.SignedArea(q));
                            continue;
                        }
                        int nc = Mathf.Max(1, Mathf.RoundToInt(L / ColumnSpacing));
                        for (int j = 0; j <= nc; j++)
                        {
                            var p = a + d * Mathf.Lerp(ColumnW, L - ColumnW, (float)j / nc) + nIn * (ColumnW / 2 + 0.1f);
                            if (band.terrace && InBridge(p)) continue;
                            mb.Box(1, V(p, (band.y0 + band.y1) / 2), new Vector3(ColumnW, band.y1 - band.y0, ColumnW), rot); cols++;
                        }
                        if (!band.terrace) continue;
                        float y = band.y0 + 0.02f;
                        mb.Quad(0, V(q[0], y), V(q[3], y), V(q[2], y), V(q[1], y), Vector3.up, q[0], q[3], q[2], q[1]);
                        mb.Quad(0, V(q[0], y), V(q[1], y), V(q[2], y), V(q[3], y), Vector3.up, q[0], q[1], q[2], q[3]); // 감기 방향을 몰라 양면(위쪽 법선)
                        terraceArea += Mathf.Abs(Polygon2D.SignedArea(q));
                        // 32단계: 테라스 조각의 짧은 끝이 더 낮은 걷는 면(단·지면)과 0.1~1.05 m 차로 맞닿으면 끝에서 바깥으로 계단(규칙 b, 단 높이·디딤 추정).
                        // 흥학관 테라스 서쪽 띠 남쪽 끝(12.65)과 운동장 단(12.0) 사이 0.65 m를 내려가기만 하고 오르지 못하던 일방통행을 고침
                        foreach (var (e0, e1, outD) in new[] { (q[0], q[3], -d), (q[1], q[2], d) })
                        {
                            Vector2 em = (e0 + e1) / 2, probe = em + outD * 0.6f; float ew = (e1 - e0).magnitude;
                            if (ew < 1f || band.ledges.Any(o2 => o2 != q && Polygon2D.Contains(o2.ToList(), probe))) continue;
                            if (m.buildings.SelectMany(bb => bb.blocks).Any(kk => kk.Outline().Count >= 3 && Polygon2D.Contains(kk.Outline(), probe))) continue;
                            float gy = t.SurfaceHeight(probe.x, probe.y), diff = band.y0 - gy;
                            if (diff <= 0.1f || diff > 1.05f) continue;
                            int ns2 = Mathf.CeilToInt(diff / StepRiseMax); float rs2 = diff / ns2;
                            var rotE = Quaternion.LookRotation(new Vector3(outD.x, 0, outD.y));
                            for (int si = 1; si < ns2; si++)
                            {
                                float top = band.y0 - rs2 * si, bot = gy - 0.3f;
                                Vector2 cen = em + outD * (StepTread * (si - 0.5f));
                                mb.Box(0, V(cen, (top + bot) / 2), new Vector3(ew - 0.1f, top - bot, StepTread), rotE);
                            }
                            endSteps.Add($"({em.x:0.0}, {em.y:0.0}) 테라스 {band.y0:0.00} → 지면 {gy:0.00}: {ns2}단(단 {rs2:0.000} m, 디딤 {StepTread} m, 폭 {ew - 0.1f:0.0} m)");
                        }
                        // 안쪽 벽 = 유리 커튼월(관측: 참고 그림 5·항공 사진 7, 멀리언 1.5 m·문 위치 추정). 벽 면 0.05 m 앞
                        {
                            curtainCode = b.code;
                            Vector2 i0 = q[3] - nIn * 0.05f, i1 = q[2] - nIn * 0.05f; float Li = (i1 - i0).magnitude; Vector2 di = (i1 - i0) / Li;
                            float gy0 = band.y0 + 0.02f, gy1 = band.y1 - 0.05f;
                            var rotI = Quaternion.LookRotation(new Vector3(-nIn.x, 0, -nIn.y));
                            // 다른 테라스 변(직사각형 조각)의 포장 위로 지나는 부분은 열린 테라스라 뺀다(모서리 겹침, 브리지가 닿는 자리)
                            bool OnOther(Vector2 pt) => band.ledges.Any(o2 => o2 != q && Polygon2D.Contains(o2.ToList(), pt - nIn * 0.15f));
                            var spans = new List<(float s0, float s1)>(); float st = float.NaN; int ns = Mathf.Max(1, Mathf.CeilToInt(Li / 0.1f));
                            for (int j = 0; j <= ns; j++)
                            {
                                float sx = Li * j / ns; bool ok = j < ns && !OnOther(i0 + di * (sx + Li / ns / 2));
                                if (ok && float.IsNaN(st)) st = sx;
                                if (!ok && !float.IsNaN(st)) { if (sx - st > 0.3f) spans.Add((st, sx)); st = float.NaN; }
                            }
                            foreach (var (s0, s1) in spans)
                            {
                                Vector2 g0 = i0 + di * s0, g1 = i0 + di * s1; float gl = s1 - s0;
                                var A3 = V(g0, gy0); var B3 = V(g1, gy0); var C3 = V(g1, gy1); var D3 = V(g0, gy1);
                                mb.Quad(9, A3, B3, C3, D3, new Vector3(-nIn.x, 0, -nIn.y), new Vector2(s0, gy0), new Vector2(s1, gy0), new Vector2(s1, gy1), new Vector2(s0, gy1));
                                mb.Quad(9, A3, D3, C3, B3, new Vector3(-nIn.x, 0, -nIn.y), new Vector2(s0, gy0), new Vector2(s0, gy1), new Vector2(s1, gy1), new Vector2(s1, gy0));
                                int nmI = Mathf.Max(1, Mathf.RoundToInt(gl / 1.5f));
                                for (int j = 0; j <= nmI; j++) mb.Box(2, V(g0 + di * (gl * j / nmI), (gy0 + gy1) / 2), new Vector3(0.07f, gy1 - gy0, 0.1f), rotI);
                            }
                            if (spans.Count > 0) { var (s0, s1) = spans.OrderByDescending(x => x.s1 - x.s0).First(); i1 = i0 + di * s1; i0 += di * s0; Li = s1 - s0; } else Li = 0; // 문은 가장 긴 유리 구간에
                            // 유리문: 브리지 남쪽 끝 정면(브리지가 닿는 변이면) 아니면 변 가운데. 짙은 틀 + 어두운 유리 두 짝(겉모양)
                            Vector2 dp = (i0 + i1) / 2;
                            if (bridge != null) { var bs = bA.y < bB.y ? bA : bB; float u = Mathf.Clamp(Vector2.Dot(bs - i0, di), 1.5f, Li - 1.5f); if (Polygon2D.DistanceToSegment(bs, a, c) < 2f) dp = i0 + di * u; }
                            if (Li > 3.5f)
                            {
                                mb.Box(2, V(dp - nIn * 0.03f, gy0 + 1.2f), new Vector3(2.1f, 2.4f, 0.1f), rotI);
                                mb.Box(3, V(dp - nIn * 0.09f, gy0 + 1.15f), new Vector3(1.9f, 2.25f, 0.025f), rotI);
                                mb.Box(2, V(dp - nIn * 0.12f, gy0 + 1.15f), new Vector3(0.05f, 2.25f, 0.04f), rotI); // 가운데 틀
                                doors++;
                            }
                        }
                        // 가장자리 난간(1 m 조각, 브리지가 닿는 구간은 비움)
                        int nr = Mathf.Max(1, Mathf.FloorToInt(L / 1.5f)); var rail = FacadeModules.Railing(L / nr, 0);
                        for (int j = 0; j < nr; j++)
                        {
                            Vector2 p0 = a + d * (L * j / nr) + nIn * 0.08f, p1 = a + d * (L * (j + 1) / nr) + nIn * 0.08f;
                            if (InBridge((p0 + p1) / 2)) continue;
                            var dir3 = new Vector3(d.x, 0, d.y);
                            FacadeModules.Place(rails, V(p0, band.y0), Quaternion.LookRotation(Vector3.Cross(dir3, Vector3.up), Vector3.up), rail, new[] { railMat },
                                new MakeSchool.Buildings.FacadeModule { kind = "railing", blockId = k.id, floor = "", edge = -1, s = L * j / nr, width = L / nr, height = RailH, basis = "옥외 테라스 가장자리 난간(관측: 열린 변 N·W, 높이 추정)" }, $"TerraceRail_{railN++}");
                        }
                        // 벤치(안쪽 벽 앞 0.4 m)와 화분, 10 m마다 번갈아(추정)
                        for (float s = 4f; s < L - 2f; s += 5f)
                        {
                            var p = a + d * s + nIn * (depth - 0.65f);
                            if (InBridge(p)) continue;
                            if (Mathf.RoundToInt(s / 5f) % 2 == 0) { mb.Box(4, V(p, band.y0 + 0.42f), new Vector3(0.45f, 0.06f, 1.8f), rot); mb.Box(1, V(p, band.y0 + 0.2f), new Vector3(0.4f, 0.4f, 1.4f), rot); benches++; }
                            else { mb.Box(1, V(p, band.y0 + 0.3f), new Vector3(0.6f, 0.6f, 1.2f), rot); mb.Box(5, V(p, band.y0 + 0.62f), new Vector3(0.5f, 0.06f, 1.1f), rot); planters++; }
                        }
                    }
            }
            // 물린 깊이보다 좁은 변이 통째로 열린 자리(BlockShapes.extra, 누리관 통로 북쪽 끝): 포장 + 천장
            int extraN = 0;
            foreach (var b in m.buildings) foreach (var k in b.blocks)
            {
                if (!k.recessBands.Any(r => r.IsPilotis) || k.Outline().Count < 3) continue;
                foreach (var band in BlockShapes.Bands(k, Polygon2D.Clean(k.Outline()), k.BottomY, k.RoofSlabY, new List<string>()).Where(bd => bd.pilotis))
                {
                    bool psg = (band.src?.use ?? "").Contains("통로"); float yc2 = band.y1 - 0.02f;
                    foreach (var tq in band.extra)
                    {
                        Vector3 Gx(Vector2 x) => V(x, t.SurfaceHeight(x.x, x.y) + 0.05f);
                        const int nx = 8;
                        for (int i = 0; i < nx; i++) for (int j = 0; j < nx; j++)
                        {
                            Vector2 W(int u, int v) => Vector2.Lerp(Vector2.Lerp(tq[0], tq[1], (float)u / nx), Vector2.Lerp(tq[0], tq[2], (float)u / nx), (float)v / nx);
                            Vector2 g0 = W(i, j), g1 = W(i + 1, j), g2 = W(i + 1, j + 1), g3 = W(i, j + 1);
                            mb.Quad(13, Gx(g0), Gx(g3), Gx(g2), Gx(g1), Vector3.up, g0, g3, g2, g1);
                            mb.Quad(13, Gx(g0), Gx(g1), Gx(g2), Gx(g3), Vector3.up, g0, g1, g2, g3);
                        }
                        mb.Quad(psg ? 18 : 14, V(tq[0], yc2), V(tq[1], yc2), V(tq[2], yc2), V(tq[2], yc2), Vector3.down, tq[0], tq[1], tq[2], tq[2]);
                        mb.Quad(psg ? 18 : 14, V(tq[0], yc2), V(tq[2], yc2), V(tq[1], yc2), V(tq[1], yc2), Vector3.down, tq[0], tq[2], tq[1], tq[1]);
                        extraN++;
                    }
                }
            }
            if (extraN > 0) notes.Add($"필로티 물린 선으로 잘린 모서리 바닥·천장 조각 {extraN}개(통로가 짧은 변을 지나 끝까지 열림, P0 099c097)");
            // 이웃한 필로티 조각의 바깥 포장 사이 모서리 쐐기(브레인: 붉은 바닥 사이로 잔디 삼각형이 보임)를 같은 포장으로 채운다
            foreach (var A in pilLedges) foreach (var B in pilLedges)
            {
                if (A.id != B.id || A.q == B.q || (A.q[1] - B.q[0]).sqrMagnitude > 0.04f || Mathf.Min(A.ext, B.ext) < 0.05f) continue;
                Vector2 cc = A.q[1], pA = cc - A.nIn * A.ext, pB = cc - B.nIn * B.ext;
                if ((pA - pB).magnitude < 0.05f || Vector2.Dot((B.q[1] - B.q[0]).normalized, -A.nIn) > 0.05f) continue; // 오목 모서리는 이미 겹침
                Vector3 Gw(Vector2 x) => V(x, t.SurfaceHeight(x.x, x.y) + 0.05f);
                const int nw = 6;
                for (int i = 0; i < nw; i++) for (int j = 0; j < nw; j++)
                {
                    Vector2 W(int u, int v) => Vector2.Lerp(Vector2.Lerp(cc, pA, (float)u / nw), Vector2.Lerp(cc, pB, (float)u / nw), (float)v / nw);
                    Vector2 g0 = W(i, j), g1 = W(i + 1, j), g2 = W(i + 1, j + 1), g3 = W(i, j + 1);
                    mb.Quad(13, Gw(g0), Gw(g3), Gw(g2), Gw(g1), Vector3.up, g0, g3, g2, g1);
                    mb.Quad(13, Gw(g0), Gw(g1), Gw(g2), Gw(g3), Vector3.up, g0, g1, g2, g3);
                }
                wedges++;
            }
            if (pilotisArea > 0) notes.Add($"필로티 P0 099c097: 띠 2개(W면 회랑 녹색 유리 커튼월, 통로 짙은 회색 판 + 유리문 {passDoors}곳·세로 루버 {passLouver:0} m(위치 추정)), 통로 천장 밝은 회색 타공판 + 원형 매입등(등 {ceilLights}개, 간격 추정), 바깥 포장 모서리 쐐기 채움 {wedges}곳");
            if (pilotisArea > 0) notes.Add($"필로티(P0 e8c5d78): 바닥 붉은 벽돌색 포장·짙은 천장·매입등 {pilotisArea:0} m², 바깥 변 밖 포장 최대 {pilotisApron:0.0} m(길 0.3 m 앞까지), 안쪽 벽 {pilotisWall:0} m(회랑 녹색 유리 커튼월·통로 짙은 회색 판, 입면 창·모듈은 필로티 높이에서 끊음), 둥근 기둥(지름 P0 값, 간격 {ColumnSpacing} m 추정, 유리 변 흰색·열린 변 은회색 금속), 보도 중심선 1 m 안이라 옮긴 기둥 {colsMoved}·뺀 기둥 {colsSkipped}");
            notes.Add($"물린 층 기둥 {cols}개(간격 약 {ColumnSpacing} m, {ColumnW} m 각, 추정), 테라스 포장 {terraceArea:0} m², 난간 {railN}개, 벤치 {benches}·화분 {planters}(추정), 안쪽 벽 유리 커튼월·유리문 {doors}곳(겉모양, 관측: 참고 그림 5·항공 사진 7)");

            // 2) 브리지(feature/glass_bridge): 북쪽 끝 = 호천관 4층 바닥, 남쪽 끝 = 테라스 바닥(P0 추정값). 바닥·지붕·유리 벽·짙은 멀리언, 양 끝 유리문
            if (bridge != null)
            {
                float yN = bridge["north_floor_y"]?.Value<float>() ?? float.NaN, yS = bridge["south_floor_y"]?.Value<float>() ?? float.NaN;
                Vector2 pN = bA.y > bB.y ? bA : bB, pS = bA.y > bB.y ? bB : bA;
                // 남쪽 끝을 흥학관 테라스 바깥 변까지(가장 가까운 물린 층 테라스 변 위 점)
                // 북쪽 끝을 호천관 벽 면까지 늘린다(P0 점이 벽 면 앞 0.4 m라 틈이 생김). 브리지 축을 따라 2 m 안에서 처음 만나는 땅에 닿는 블록
                {
                    Vector2 dd = (pN - pS).normalized; float ext = 0;
                    for (float u = 0; u <= 2f; u += 0.05f)
                        if (m.buildings.SelectMany(b => b.blocks).Any(k => string.IsNullOrEmpty(k.supportedBy) && k.Outline().Count >= 3 && Polygon2D.Contains(k.Outline(), pN + dd * u))) { ext = u + 0.05f; break; }
                    if (ext > 0) { pN += dd * ext; notes.Add($"브리지 북쪽 끝을 호천관 벽 면까지 {ext:0.00} m 늘림"); }
                }
                if (!float.IsNaN(yN + yS))
                {
                    Vector2 d = (pS - pN).normalized, side = new(-d.y, d.x); float L = (pS - pN).magnitude;
                    var hq = Quaternion.LookRotation(new Vector3(d.x, 0, d.y));
                    // P0 78207a5: 두 끝 높이차(남쪽 테라스 12.65 − 북쪽 호천관 4층 10.65 = 2.0 m). 실제 단면은 미확보(deck_y −1).
                    // 기울기 ≤ MaxRampGrade(8.3%)면 브리지 안 전체를 경사로, 넘으면 호천관 문 앞 단(LandN) + 계단 한 무리 + 남은 구간 평탄(모두 가정)
                    float rise = yS - yN, grade = Mathf.Abs(rise) / Mathf.Max(L, 0.1f); bool ramp = grade <= MaxRampGrade;
                    int nStep = ramp ? 0 : Mathf.CeilToInt(Mathf.Abs(rise) / StepRiseMax); float riser = nStep > 0 ? rise / nStep : 0, runL = nStep * StepTread;
                    float sA = LandN, sB = LandN + runL; // 계단 구간 u
                    if (!ramp && sB > L - 0.5f) { ramp = true; nStep = 0; }
                    float yTop = Mathf.Max(yN, yS);
                    float FloorAt(float u) => ramp ? Mathf.Lerp(yN, yS, u / L) : u <= sA ? yN : u >= sB ? yS : yN + riser * Mathf.Min(nStep, Mathf.FloorToInt((u - sA) / StepTread) + 1);
                    float RoofAt(float u) => ramp ? Mathf.Lerp(yN, yS, u / L) + BridgeWallH : yTop + BridgeWallH;
                    Vector3 At(float u, float y, float off = 0) => V(pN + d * u + side * off, y);
                    // u0→u1 사이에 중심선 높이 ya→yb로 놓인 막대(옆 오프셋 off, 높이 h, 폭 w)
                    void Beam(int sub, float u0, float u1, float ya, float yq, float off, float h, float w, bool bottom = false)
                    {
                        Vector3 p0 = At(u0, ya, off), p1 = At(u1, yq, off); var dir = p1 - p0; if (dir.sqrMagnitude < 1e-6f) return;
                        mb.Box(sub, (p0 + p1) / 2, new Vector3(w, h, dir.magnitude), Quaternion.LookRotation(dir), bottom: bottom);
                    }
                    // 걷는 면 조각: (u0, u1, ya, yq)
                    var pieces = new List<(float u0, float u1, float ya, float yq)>();
                    if (ramp) pieces.Add((0, L, yN, yS));
                    else
                    {
                        pieces.Add((0, sA, yN, yN));
                        for (int i = 0; i < nStep; i++) { float y = yN + riser * (i + 1); pieces.Add((sA + i * StepTread, sA + (i + 1) * StepTread, y, y)); }
                        pieces.Add((sB, L, yS, yS));
                    }
                    float baseY = Mathf.Min(yN, yS) - 0.3f;
                    for (int k = 0; k < pieces.Count; k++)
                    {
                        var (u0, u1, ya, yq) = pieces[k];
                        bool step = !ramp && k > 0 && k < pieces.Count - 1;
                        if (step) Beam(7, u0, u1, (ya + baseY) / 2, (yq + baseY) / 2, 0, ya - baseY, bHalf * 2 - 0.02f, bottom: true);   // 계단 단(속이 찬 덩어리, 실내 바닥 마감)
                        else
                        {
                            Beam(2, u0, u1, ya - 0.16f, yq - 0.16f, 0, 0.3f, bHalf * 2 + 0.1f, bottom: true);   // 바닥판(위 = 걷는 면)
                            Beam(7, u0, u1, ya + 0.005f, yq + 0.005f, 0, 0.02f, bHalf * 2 - 0.1f);                // 실내 바닥 마감(데코타일, 추정)
                        }
                        // 양옆 투명 유리 벽(바닥 → 지붕)과 아래 틀
                        foreach (float e2 in new[] { -1f, 1f })
                        {
                            float h = RoofAt(u0) - ya;
                            Beam(6, u0, u1, ya + h / 2, yq + h / 2, e2 * (bHalf - 0.03f), h - 0.1f, 0.03f);
                            Beam(2, u0, u1, ya + 0.06f, yq + 0.06f, e2 * (bHalf - 0.03f), 0.12f, 0.1f);
                        }
                    }
                    // 지붕: 얇은 슬래브 + 양옆 처마 0.4 m(추정), 밑면은 실내 천장
                    float rs = ramp ? rise / L : 0;
                    Beam(2, -0.2f, L + 0.2f, RoofAt(0) + 0.12f - 0.2f * rs, RoofAt(L) + 0.12f + 0.2f * rs, 0, 0.22f, bHalf * 2 + 0.8f, bottom: true);
                    {
                        float hw = bHalf - 0.05f;
                        Vector3 c0 = At(0, RoofAt(0), -hw), c1 = At(0, RoofAt(0), hw), c2 = At(L, RoofAt(L), hw), c3 = At(L, RoofAt(L), -hw);
                        mb.Quad(8, c0, c1, c2, c3, Vector3.down, Vector2.zero, new Vector2(hw * 2, 0), new Vector2(hw * 2, L), new Vector2(0, L));
                        mb.Quad(8, c0, c3, c2, c1, Vector3.down, Vector2.zero, new Vector2(0, L), new Vector2(hw * 2, L), new Vector2(hw * 2, 0));
                    }
                    // 짙은 멀리언(약 1.5 m 간격, 바닥 → 지붕)
                    int nm = Mathf.Max(1, Mathf.RoundToInt(L / 1.5f));
                    foreach (float e2 in new[] { -1f, 1f })
                        for (int j = 0; j <= nm; j++)
                        {
                            float u = L * j / nm, yf = FloorAt(Mathf.Clamp(u, 0.01f, L - 0.01f)), yr = RoofAt(u);
                            mb.Box(2, At(u, (yf + yr) / 2, e2 * (bHalf - 0.03f)), new Vector3(0.07f, yr - yf, 0.1f), hq);
                        }
                    // 손잡이 0.9 m(추정): 평탄 구간은 수평, 계단은 디딤판 앞끝 선을 따라 기울게
                    var railSegs = ramp ? new[] { (0f, L, yN, yS) } : new[] { (0f, sA, yN, yN), (sA, sB, yN, yS), (sB, L, yS, yS) };
                    foreach (var (u0, u1, ya, yq) in railSegs)
                        foreach (float e2 in new[] { -1f, 1f }) Beam(2, u0, u1, ya + 0.9f, yq + 0.9f, e2 * (bHalf - 0.12f), 0.05f, 0.05f);
                    // 양 끝 문틀: 테라스 쪽은 문 없이 열린 개구부(짙은 틀), 호천관 쪽은 유리문 틀(문짝은 호천관 실내 4층 문)
                    foreach (var (ue, ye) in new[] { (L, yS), (0f, yN) })
                    {
                        float yr = RoofAt(ue);
                        foreach (float e2 in new[] { -1f, 1f }) mb.Box(2, At(ue, (ye + yr) / 2, e2 * (bHalf - 0.05f)), new Vector3(0.12f, yr - ye, 0.15f), hq);
                        mb.Box(2, At(ue, yr - 0.06f), new Vector3(bHalf * 2, 0.12f, 0.15f), hq);
                    }
                    notes.Add(ramp
                        ? $"브리지 단면(가정): 두 끝 높이차 {rise:0.00} m, 길이 {L:0.0} m → 기울기 {grade * 100:0.0}% ≤ {MaxRampGrade * 100:0.0}%라 브리지 안 전체를 경사로로"
                        : $"브리지 단면(가정): 두 끝 높이차 {rise:0.00} m, 길이 {L:0.0} m → 기울기 {grade * 100:0.0}% > {MaxRampGrade * 100:0.0}%라 호천관 문 앞 단 {LandN} m + 계단 {nStep}단(단 높이 {Mathf.Abs(riser):0.000} m·디딤 {StepTread} m, 길이 {runL:0.0} m) + 남은 {L - sB:0.0} m 평탄(Y {yS:0.00}), 지붕은 수평(Y {yTop + BridgeWallH:0.00})");
                    notes.Add($"브리지 {bridge["id"]}: ({pN.x:0.0}, {pN.y:0.0}) Y {yN:0.00}(호천관 4층, P0 추정; 유리문은 호천관 실내 4층 문) → ({pS.x:0.0}, {pS.y:0.0}) Y {yS:0.00}(흥학관 테라스, P0 추정), 길이 {L:0.0} m·폭 {bHalf * 2:0.0} m, 벽 높이 {BridgeWallH} m·멀리언 1.5 m(추정). 투명 유리 벽·지붕(처마 0.4 m)·실내 바닥, 테라스 쪽은 열린 개구부");
                }
            }

            // 3) 유리 박스 동(feature/glass_box): 바닥 = 대계단 위 끝 단, 유리 2개 층(관측: 항공 사진 7), 층 높이 추정, 옥상 난간
            // 계단 위 광장 화단 경계석(화강석 0.2 × 0.3 m, 지형을 따라 1 m 조각, 추정)
            if (PlanterEdges != null)
            {
                float curbM = 0;
                foreach (var (pa, pb) in PlanterEdges)
                {
                    float le = (pb - pa).magnitude; if (le < 0.3f) continue; Vector2 dd = (pb - pa) / le; var cr = Quaternion.LookRotation(new Vector3(dd.x, 0, dd.y));
                    for (float u = 0; u < le; u += 1f)
                    {
                        float u1 = Mathf.Min(u + 1f, le); var cp = pa + dd * ((u + u1) / 2); float gy = t.SurfaceHeight(cp.x, cp.y);
                        mb.Box(10, V(cp, gy + 0.1f), new Vector3(0.2f, 0.4f, u1 - u + 0.01f), cr); curbM += u1 - u;
                    }
                }
                notes.Add($"계단 위 광장 화단 경계석 {curbM:0} m(추정)");
            }
            if (LandingBox is var (x0, x1, z0, z1, yb))
            {
                float gy = Mathf.Min(t.Height(x0, z0), t.Height(x1, z0), yb) - 0.3f, top = yb + 2 * BoxStorey;
                var c = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2); var sz = new Vector2(x1 - x0, z1 - z0);
                mb.Box(1, new Vector3(c.x, (gy + yb) / 2, c.z), new Vector3(sz.x, yb - gy, sz.y), Quaternion.identity);       // 기단
                mb.Box(3, new Vector3(c.x, (yb + top) / 2, c.z), new Vector3(sz.x - 0.1f, top - yb, sz.y - 0.1f), Quaternion.identity); // 유리
                for (int f = 0; f <= 2; f++) mb.Box(2, new Vector3(c.x, yb + f * BoxStorey, c.z), new Vector3(sz.x + 0.05f, 0.3f, sz.y + 0.05f), Quaternion.identity);
                foreach (var (p0, p1) in new[] { (new Vector2(x0, z0), new Vector2(x1, z0)), (new Vector2(x1, z0), new Vector2(x1, z1)), (new Vector2(x1, z1), new Vector2(x0, z1)), (new Vector2(x0, z1), new Vector2(x0, z0)) })
                {
                    float L = (p1 - p0).magnitude; int nm = Mathf.Max(1, Mathf.RoundToInt(L / 1.5f));
                    for (int j = 0; j <= nm; j++) { var p = Vector2.Lerp(p0, p1, (float)j / nm); mb.Box(2, V(p, (yb + top) / 2), new Vector3(0.1f, top - yb, 0.1f), Quaternion.identity); }
                    var dir3 = new Vector3(p1.x - p0.x, 0, p1.y - p0.y).normalized;
                    FacadeModules.Place(rails, V(p0, top + 0.15f), Quaternion.LookRotation(Vector3.Cross(dir3, Vector3.up), Vector3.up), FacadeModules.Railing(L, 0), new[] { railMat },
                        new MakeSchool.Buildings.FacadeModule { kind = "railing", blockId = "", floor = "", edge = -1, s = 0, width = L, height = RailH, basis = "유리 박스 동 옥상 난간(관측: 항공 사진 7, 높이 추정)" }, $"BoxRoofRail_{railN++}");
                }
                notes.Add($"유리 박스 동: x {x0:0.0}~{x1:0.0}, z {z0:0.0}~{z1:0.0}, 바닥 Y {yb:0.00}(대계단 위 끝 단), 유리 2개 층 × {BoxStorey} m(추정) → 옥상 Y {top:0.0}");
            }

            if (FootPad is var (fF, fn, fo, fpw, fy, fD))
                mb.Box(10, V(fF + fo * (fD / 2 - 0.02f), fy - 0.15f), new Vector3(fpw * 2, 0.3f, fD), Quaternion.LookRotation(new Vector3(fo.x, 0, fo.y)));
            if (mb.TriangleCount > 0)
            {
                var mesh = mb.ToMesh("TerraceBridge"); meshes.Add(mesh);
                var go = new GameObject("TerraceBridge"); go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { Paving, Concrete, DarkFrame, GlassMat, Wood, Planting, InteriorGenerator.ClearGlass("BridgeGlass"), IndoorFloor, IndoorCeiling, curtainCode != "" ? CurtainGlass(curtainCode) : GlassMat, StreetFeatures.Granite,
                    StreetFeatures.WhiteStone, GreyboxMaterials.Get("PilotisMetal", new Color(0.70f, 0.71f, 0.72f), 0.55f, kind: "metal_panel"), GreyboxMaterials.Get("PilotisBrick", new Color(0.55f, 0.29f, 0.23f), 0.15f, kind: "paving") /* 브레인: 기존 포장 텍스처를 붉은 벽돌색으로 틴트 */, GreyboxMaterials.Get("PilotisSoffit", new Color(0.17f, 0.17f, 0.18f), 0.2f), GreyboxMaterials.Get("PilotisLight", new Color(0.98f, 0.97f, 0.92f), 0.3f),
                    pilotisCode != "" ? CurtainGlass(pilotisCode, true) : GlassMat, GreyboxMaterials.Get("PilotisPanel", new Color(0.29f, 0.30f, 0.31f), 0.35f),
                    GreyboxMaterials.Get("PilotisPerforated", new Color(0.784f, 0.784f, 0.769f), 0.05f) /* P0 밝은 회색 타공판, 브레인 #C8C8C4. 무광 타공판이라 매끄러움 0.05(추정): 0.2면 반사 프로브의 붉은 바닥이 비쳐 따뜻해 보임 */ };
                // 32단계: 양면 충돌체(유리 벽·커튼월 판이 한 면이라 한쪽에서만 막히던 일방통행을 고침)
                var colMesh = MeshBuilder.DoubleSidedCollider(mesh, "TerraceBridge_Collider"); meshes.Add(colMesh);
                go.AddComponent<MeshCollider>().sharedMesh = colMesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
            if (endSteps.Count > 0) notes.Add("테라스 끝 계단(32단계, 규칙 b, 추정): " + string.Join(", ", endSteps));
            log.Add("테라스·브리지(28단계): " + string.Join("; ", notes));
        }
    }
}
