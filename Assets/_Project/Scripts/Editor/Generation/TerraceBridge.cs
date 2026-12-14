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

        static JArray Items => File.Exists(Path.Combine(ProjectPaths.RepoRoot, Json)) ? (JArray)JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, Json)))["items"] : new JArray();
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
        static Material CurtainGlass(string code)
        {
            string dir = ProjectPaths.Root + "/Shared/WindowInterior";
            var g = AssetDatabase.FindAssets("t:Material", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).Where(x => x.EndsWith($"_glass_{code}.mat")).OrderBy(x => x).FirstOrDefault();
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
        public static void Reset() { LandingBox = null; FootPad = null; }

        public static void Build(Transform root, CampusModel m, TerrainModel t, List<Mesh> meshes, List<string> log)
        {
            var mb = new MeshBuilder(11); // 0 포장, 1 콘크리트 기둥, 2 짙은 틀, 3 짙은 유리, 4 나무, 5 식재, 6 투명 유리, 7 실내 바닥, 8 실내 천장, 9 커튼월(가짜 실내), 10 화강석
            string curtainCode = "";
            var notes = new List<string>();
            Transform rails = new GameObject("TerraceRailings").transform; rails.SetParent(root, false);
            var railMat = GreyboxMaterials.Get("Railing", FacadeConfig.DefaultFrame, 0.3f); int railN = 0;
            var bridge = Item("feature/glass_bridge");
            Vector2 bA = default, bB = default; float bHalf = 0;
            if (bridge != null) { var bp = Pts(bridge); bA = bp[0]; bB = bp[^1]; bHalf = (bridge["width_m"]?.Value<float>() ?? 4.5f) / 2; }
            bool InBridge(Vector2 p) => bridge != null && Polygon2D.DistanceToSegment(p, bA, bB) < bHalf + 0.3f;

            // 1) 물린 층: 바깥 변을 따라 기둥(관측: 흥학관 Y 0~3.7 "기둥이 드러난 유리 층", Y 11.3~13.8 "기둥만 있는 열린 층"), 테라스면 포장·난간·벤치·화분
            int cols = 0, benches = 0, planters = 0, doors = 0; float terraceArea = 0;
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
                    var rot = Quaternion.LookRotation(new Vector3(pS.x - pN.x, yS - yN, pS.y - pN.y));
                    Vector3 mid = (V(pN, yN) + V(pS, yS)) / 2; float slopeL = new Vector3(pS.x - pN.x, yS - yN, pS.y - pN.y).magnitude;
                    var sideV = new Vector3(side.x, 0, side.y);
                    mb.Box(2, mid - Vector3.up * 0.16f, new Vector3(bHalf * 2 + 0.1f, 0.3f, slopeL), rot, bottom: true);  // 바닥판(위 = 걷는 면)
                    mb.Box(7, mid + Vector3.up * 0.005f, new Vector3(bHalf * 2 - 0.1f, 0.02f, slopeL), rot);           // 실내 바닥 마감(데코타일, 추정)
                    // 지붕: 얇은 슬래브 + 양옆 처마 0.4 m(추정), 밑면은 실내 천장
                    mb.Box(2, mid + Vector3.up * (BridgeWallH + 0.12f), new Vector3(bHalf * 2 + 0.8f, 0.22f, slopeL + 0.4f), rot, bottom: true);
                    {
                        float hw = bHalf - 0.05f, hl = slopeL / 2; Vector3 fw = rot * Vector3.forward, cy = mid + Vector3.up * (BridgeWallH - 0.0f);
                        Vector3 c0 = cy - sideV * hw - fw * hl, c1 = cy + sideV * hw - fw * hl, c2 = cy + sideV * hw + fw * hl, c3 = cy - sideV * hw + fw * hl;
                        mb.Quad(8, c0, c1, c2, c3, Vector3.down, Vector2.zero, new Vector2(hw * 2, 0), new Vector2(hw * 2, slopeL), new Vector2(0, slopeL));
                        mb.Quad(8, c0, c3, c2, c1, Vector3.down, Vector2.zero, new Vector2(0, slopeL), new Vector2(hw * 2, slopeL), new Vector2(hw * 2, 0));
                    }
                    foreach (float e in new[] { -1f, 1f })
                    {
                        var wc = mid + sideV * e * (bHalf - 0.03f) + Vector3.up * (BridgeWallH / 2);
                        mb.Box(6, wc, new Vector3(0.03f, BridgeWallH - 0.1f, slopeL), rot);                           // 투명 유리 벽
                        int nm = Mathf.Max(1, Mathf.RoundToInt(L / 1.5f));
                        for (int j = 0; j <= nm; j++)
                        {
                            var p = Vector2.Lerp(pN, pS, (float)j / nm) + side * e * (bHalf - 0.03f); float y = Mathf.Lerp(yN, yS, (float)j / nm);
                            mb.Box(2, V(p, y + BridgeWallH / 2), new Vector3(0.07f, BridgeWallH, 0.1f), Quaternion.LookRotation(new Vector3(d.x, 0, d.y)));
                        }
                        mb.Box(2, mid + sideV * e * (bHalf - 0.03f) + Vector3.up * 0.06f, new Vector3(0.1f, 0.12f, slopeL), rot);        // 아래 틀
                        mb.Box(2, mid + sideV * e * (bHalf - 0.12f) + Vector3.up * 0.9f, new Vector3(0.05f, 0.05f, slopeL), rot);        // 손잡이(추정)
                    }
                    // 테라스 쪽 끝: 문 없이 열린 개구부(짙은 문틀만), 호천관 쪽 끝: 유리문 틀(문짝은 실내 생성기가 호천관 벽에 단다)
                    var dq = Quaternion.LookRotation(sideV);
                    foreach (var (pe, ye) in new[] { (pS, yS), (pN, yN) })
                    {
                        foreach (float e in new[] { -1f, 1f }) mb.Box(2, V(pe + side * e * (bHalf - 0.05f), ye + BridgeWallH / 2), new Vector3(0.12f, BridgeWallH, 0.15f), Quaternion.LookRotation(new Vector3(d.x, 0, d.y)));
                        mb.Box(2, V(pe, ye + BridgeWallH - 0.06f), new Vector3(bHalf * 2, 0.12f, 0.15f), Quaternion.LookRotation(new Vector3(d.x, 0, d.y)));
                    }
                    notes.Add($"브리지 {bridge["id"]}: ({pN.x:0.0}, {pN.y:0.0}) Y {yN:0.00}(호천관 4층, P0 추정; 유리문은 호천관 실내 4층 문) → ({pS.x:0.0}, {pS.y:0.0}) Y {yS:0.00}(흥학관 테라스, P0 추정), 길이 {L:0.0} m·폭 {bHalf * 2:0.0} m, 기울기 {(yS - yN) / L * 100:0.0}%(경사로 규칙 8% 이하 → 계단 없음). 벽 높이 {BridgeWallH} m·멀리언 1.5 m(추정). 투명 유리 벽·지붕(처마 0.4 m)·실내 바닥, 테라스 쪽은 열린 개구부");
                }
            }

            // 3) 유리 박스 동(feature/glass_box): 바닥 = 대계단 위 끝 단, 유리 2개 층(관측: 항공 사진 7), 층 높이 추정, 옥상 난간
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
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { Paving, Concrete, DarkFrame, GlassMat, Wood, Planting, InteriorGenerator.ClearGlass("BridgeGlass"), IndoorFloor, IndoorCeiling, curtainCode != "" ? CurtainGlass(curtainCode) : GlassMat, StreetFeatures.Granite };
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
            log.Add("테라스·브리지(28단계): " + string.Join("; ", notes));
        }
    }
}
