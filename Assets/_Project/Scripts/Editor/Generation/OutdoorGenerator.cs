using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MakeSchool.Data;
using MakeSchool.EditorTools.Validation;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// P4 외부 환경: 수목, 숲, 옹벽·단차, 펜스, 정문 섬 (environment.json).
    /// 위치는 데이터, 치수 중 미확보인 것은 shape_defaults.json의 outdoor 임시값. 숲 안의 나무 개수·배치는 관측이 아니라 구역 안 임의 배치.
    /// mass_status가 hold인 구조물과 located=false 항목은 만들지 않는다.
    /// </summary>
    public static class OutdoorGenerator
    {
        public const string Dir = ProjectPaths.Environment + "/Outdoor";
        public const string Prefab = Dir + "/Campus_Outdoor.prefab";
        public const string Meshes = Dir + "/Campus_Outdoor_Generated.asset";

        public class Config
        {
            public float heightPerCrownEvergreen, heightPerCrownOther, trunkHeightRatio, trunkRadiusRatio;
            public float forestSpacing, forestJitter, forestCrownMin, forestCrownMax, forestConifer, forestShrub, forestInner, shrubHeight;
            public float wallThickness, wallProbe, wallPathClear, fenceHeight, fencePostSpacing, islandDiameter, islandHeight;
            public float lightSpacing, lightMinPath, lightOffset, lightHeight, lightPoleD, lightHead, poleHeight, poleD;
            public float[] lod;
            public static Config Load()
            {
                var o = (JObject)JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.ShapeDefaultsJson)))["outdoor"];
                float F(string k) => (float)o[k];
                return new Config
                {
                    heightPerCrownEvergreen = F("tree_height_per_crown_d_evergreen"), heightPerCrownOther = F("tree_height_per_crown_d_other"),
                    trunkHeightRatio = F("tree_trunk_height_ratio"), trunkRadiusRatio = F("tree_trunk_radius_ratio"),
                    forestSpacing = F("forest_spacing_m"), forestJitter = F("forest_jitter_ratio"), forestCrownMin = F("forest_crown_d_min_m"), forestCrownMax = F("forest_crown_d_max_m"),
                    forestConifer = F("forest_conifer_ratio"), forestShrub = F("forest_shrub_ratio"), forestInner = F("forest_inner_simplify_m"), shrubHeight = F("shrub_height_per_crown_d"),
                    wallThickness = F("wall_thickness_m"), wallProbe = F("wall_probe_m"), wallPathClear = F("wall_path_clearance_m"),
                    fenceHeight = F("fence_height_m"), fencePostSpacing = F("fence_post_spacing_m"),
                    islandDiameter = F("gate_island_diameter_m"), islandHeight = F("gate_island_height_m"),
                    lightSpacing = F("street_light_spacing_m"), lightMinPath = F("street_light_min_path_len_m"), lightOffset = F("street_light_offset_m"), lightHeight = F("street_light_height_m"),
                    lightPoleD = F("street_light_pole_d_m"), lightHead = F("street_light_head_m"), poleHeight = F("utility_pole_height_m"), poleD = F("utility_pole_d_m"),
                    lod = o["lod_screen_heights"].Select(x => (float)x).ToArray(),
                };
            }
        }

        public class Report { public List<string> rows = new(); public int forestTrees, lights; public float treeYDiffMax; public CampusProps.Result props; }
        public static Report Last;

        public static List<string> Generate(CampusModel m, TerrainModel t)
        {
            var log = new List<string>(); var rep = Last = new Report();
            var c = Config.Load();
            ProjectPaths.EnsureFolder(Dir);
            var bundle = BuildingGenerator.LoadOrCreateBundle(Meshes);
            var meshes = new List<Mesh>();
            var root = new GameObject("Campus_Outdoor");
            var foliage = GreyboxMaterials.Foliage; var trunk = GreyboxMaterials.Trunk;
            var treeMats = TreeMaterials();

            GameObject Put(string name, Transform parent, Mesh lod0, Material[] mats, Mesh lod1 = null, bool collider = false, bool occluder = false)
            {
                var go = new GameObject(name); go.transform.SetParent(parent, false);
                var a = Child(go, name + "_LOD0", lod0, mats, collider);
                var lods = new List<LOD> { new(c.lod[0], new Renderer[] { a }) };
                if (lod1 != null) { var b = Child(go, name + "_LOD1", lod1, mats, false); lods.Add(new LOD(c.lod[1], new Renderer[] { b })); }
                else lods[0] = new LOD(c.lod[1], new Renderer[] { a });
                var lg = go.AddComponent<LODGroup>(); lg.SetLODs(lods.ToArray()); lg.RecalculateBounds();
                return go;
                Renderer Child(GameObject p, string n, Mesh mesh, Material[] mm, bool col)
                {
                    meshes.Add(mesh); mesh.name = n;
                    var g = new GameObject(n); g.transform.SetParent(p.transform, false);
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mm;
                    if (col) g.AddComponent<MeshCollider>().sharedMesh = mesh;
                    GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | (occluder ? StaticEditorFlags.OccluderStatic : 0));
                    return r;
                }
            }

            // ---------------------------------------------------------------- 수목 (관측 위치·수관 지름)
            var trees = new GameObject("Trees"); trees.transform.SetParent(root.transform, false);
            foreach (var tr in m.trees)
            {
                bool ever = tr.leaf.StartsWith("상록");
                float y = t.SurfaceHeight(tr.pos.x, tr.pos.y);
                rep.treeYDiffMax = Mathf.Max(rep.treeYDiffMax, Mathf.Abs(y - tr.y));
                var (l0, l1) = Tree(c, new Vector3(tr.pos.x, y, tr.pos.y), tr.crownD, ever, Seed(tr.id));
                Put(tr.id.Replace('/', '_'), trees.transform, l0, treeMats, l1);
                float h = tr.crownD * (ever ? c.heightPerCrownEvergreen : c.heightPerCrownOther);
                rep.rows.Add($"| {tr.id} | 나무 ({(ever ? "상록 → 침엽 덩어리 층" : "상록/낙엽 미확보 → 활엽 덩어리")}, 절차 생성 모양 추정) | 수관 지름 {F(tr.crownD)} m (데이터) | 높이 {F(h)} m **추정(임시)** = 지름 × {F(ever ? c.heightPerCrownEvergreen : c.heightPerCrownOther)} | {tr.note} |");
            }

            // ---------------------------------------------------------------- 숲 (구역만 관측, 나무는 임의 배치)
            var blocks = m.buildings.SelectMany(b => b.blocks.Where(k => !SupportCheck.IsElevated(b, k)).Select(k => Polygon2D.Clean(k.Outline()))).ToList();
            // 숲 나무는 건물 외곽선(떠 있는 블록·OSM 외곽선 포함) 안에 두지 않는다(ground_cover_rule: forest/2·3·4가 세종관·서일관·배양관·도서관 일부와 겹침)
            var forestBlocks = GroundCover.BuildingOutlines(m);
            var forests = new GameObject("Forests"); forests.transform.SetParent(root.transform, false);
            foreach (var f in m.forests)
            {
                var pts = ForestPoints(f, c, forestBlocks, t);
                rep.forestTrees += pts.Count;
                var b0 = new TreeBuilder(); var b1 = new TreeBuilder(); var poly = Polygon2D.Clean(f.outline);
                int nCon = 0, nShrub = 0, nInner = 0, idx = 0;
                foreach (var (p, d) in pts)
                {
                    var at = new Vector3(p.x, t.SurfaceHeight(p.x, p.y), p.y);
                    int seed = Seed(f.id) + 7919 * idx++; var kr = new System.Random(seed); double roll = kr.NextDouble();
                    var kind = roll < c.forestShrub ? TreeBuilder.Kind.Shrub : roll < c.forestShrub + c.forestConifer ? TreeBuilder.Kind.Conifer : TreeBuilder.Kind.Broadleaf;
                    float dd = kind == TreeBuilder.Kind.Shrub ? d * 0.5f : d;
                    // 숲 안쪽(가장자리에서 forest_inner_simplify_m 넘게)은 가까이서도 단순한 모양
                    bool inner = Polygon2D.DistanceToEdges(poly, p) > c.forestInner;
                    if (kind == TreeBuilder.Kind.Conifer) nCon++; else if (kind == TreeBuilder.Kind.Shrub) nShrub++; if (inner) nInner++;
                    TreeInto(b0, c, at, dd, kind, seed, inner ? 1 : 0); TreeInto(b1, c, at, dd, kind, seed, 1, lowest: true);
                }
                if (b0.TriangleCount == 0) { log.Add($"경고: {f.id}: 구역 안에 나무를 놓을 자리가 없음"); continue; }
                Put(f.id.Replace('/', '_'), forests.transform, b0.ToMesh(""), treeMats, b1.ToMesh(""));
                rep.rows.Add($"| {f.id} | 숲 나무 종류 | 활엽 {pts.Count - nCon - nShrub}, 침엽 {nCon}, 관목 {nShrub} (비율 {F(c.forestConifer)}·{F(c.forestShrub)}, 고정 난수 **추정**), 숲 안쪽 {nInner}그루는 단순 모양 | 관목 지름 = 숲 지름 × 0.5 추정 | |");
                rep.rows.Add($"| {f.id} | 숲 | 구역 외곽선 (데이터, {f.outline.Count}점) | **나무 {pts.Count}그루는 관측이 아니라 구역 안 임의 배치**(간격 {F(c.forestSpacing)} m, 지름 {F(c.forestCrownMin)}~{F(c.forestCrownMax)} m, 고정 난수) | {f.name} |");
            }

            // ---------------------------------------------------------------- 28단계 항공 7: 옥상 녹화·화분(P0 streetview_features kind green_roof, 위치가 있는 것만)
            {
                var sfPath = System.IO.Path.Combine(ProjectPaths.RepoRoot, "Assets/_Project/Data/streetview_features.json");
                var sfItems = System.IO.File.Exists(sfPath) ? (Newtonsoft.Json.Linq.JArray)Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(sfPath))["items"] : new Newtonsoft.Json.Linq.JArray();
                List<Vector2> XZ(Newtonsoft.Json.Linq.JToken o2) => ((Newtonsoft.Json.Linq.JArray)o2["points"]).Select(q => new Vector2(q["x"].Value<float>(), q["z"].Value<float>())).ToList();
                var greens = new GameObject("GreenRoofs"); greens.transform.SetParent(root.transform, false);
                var potM = new MeshBuilder(1); var gb0 = new TreeBuilder(); var gb1 = new TreeBuilder(); int shrubs = 0, pots = 0; var gnotes = new List<string>();
                foreach (var g in sfItems.OfType<Newtonsoft.Json.Linq.JObject>().Where(o2 => (string)o2["kind"] == "green_roof"))
                {
                    string gid = (string)g["id"];
                    if (g["located"]?.Value<bool>() != true || ((Newtonsoft.Json.Linq.JArray)g["points"]).Count < 2) { gnotes.Add($"{gid}: 위치 미확보라 넣지 않음"); continue; }
                    var gp = XZ(g); var refs = (g["refs"] as Newtonsoft.Json.Linq.JArray)?.Select(x => (string)x).ToList() ?? new List<string>();
                    var host = refs.Select(rid => sfItems.OfType<Newtonsoft.Json.Linq.JObject>().FirstOrDefault(o2 => (string)o2["id"] == rid && (string)o2["kind"] == "low_mass" && o2["located"]?.Value<bool>() == true)).FirstOrDefault(x => x != null);
                    if (host != null && (string)host["id"] != "feature/glass_box")
                    {
                        // 흰 매스 지붕 화단 띠: 지붕(= 바닥 + StreetFeatures.MottoTopAboveGround) 동쪽 가장자리 안쪽 0.3~1.5 m, 자료 z 범위(관측 ±1.5 m), 화단 턱 0.4 m·관목 1.2 m 간격(추정)
                        var hp = XZ(host); float top = ((Newtonsoft.Json.Linq.JArray)host["points"]).Min(q => q["y"].Value<float>()) + StreetFeatures.MottoTopAboveGround;
                        int ei = Enumerable.Range(0, hp.Count).OrderByDescending(i => hp[i].x + hp[(i + 1) % hp.Count].x).First();
                        Vector2 ea = hp[ei], eb = hp[(ei + 1) % hp.Count]; Vector2 ed = (eb - ea).normalized; Vector2 inw = -Polygon2D.OutwardNormal(ea, eb);
                        if (Polygon2D.SignedArea(hp) < 0) inw = -inw;
                        float z0 = gp.Min(q => q.y), z1 = gp.Max(q => q.y);
                        float s0 = Mathf.Clamp(Vector2.Dot(new Vector2(ea.x + (z0 - ea.y) * (eb.x - ea.x) / Mathf.Max(1e-3f, eb.y - ea.y), z0) - ea, ed), 0, (eb - ea).magnitude);
                        float s1 = Mathf.Clamp(Vector2.Dot(new Vector2(ea.x + (z1 - ea.y) * (eb.x - ea.x) / Mathf.Max(1e-3f, eb.y - ea.y), z1) - ea, ed), 0, (eb - ea).magnitude);
                        if (s1 < s0) (s0, s1) = (s1, s0);
                        var rot = Quaternion.LookRotation(new Vector3(ed.x, 0, ed.y));
                        var mid = ea + ed * ((s0 + s1) / 2) + inw * 0.9f;
                        potM.Box(0, new Vector3(mid.x, top + 0.2f, mid.y), new Vector3(1.4f, 0.4f, s1 - s0), rot); pots++;
                        for (float sx = s0 + 0.6f; sx < s1 - 0.3f; sx += 1.2f)
                        {
                            var sp = ea + ed * sx + inw * 0.9f; int seed = 104729 + shrubs * 31;
                            TreeInto(gb0, c, new Vector3(sp.x, top + 0.4f, sp.y), 1.1f, TreeBuilder.Kind.Shrub, seed, 0); TreeInto(gb1, c, new Vector3(sp.x, top + 0.4f, sp.y), 1.1f, TreeBuilder.Kind.Shrub, seed, 1, lowest: true); shrubs++;
                        }
                        gnotes.Add($"{gid}: {(string)host["id"]} 지붕 Y {top:0.0} 동쪽 가장자리 화단 띠 {s1 - s0:0.0} m(위치 관측 ±1.5 m, 화단 폭·관목 간격 추정)");
                    }
                    else
                    {
                        // 낮은 지붕(또는 데크) 위 화분·나무로 보이는 점들(녹화 지붕인지 미확인): 자료 선을 따라 화분 2.5 m 간격(추정), 바닥은 걷는 땅
                        float len = 0; for (int i = 0; i + 1 < gp.Count; i++) len += (gp[i + 1] - gp[i]).magnitude;
                        int n = Mathf.Max(2, Mathf.RoundToInt(len / 2.5f) + 1);
                        for (int j = 0; j < n; j++)
                        {
                            float u = len * j / (n - 1), acc = 0; Vector2 pp = gp[0];
                            for (int i = 0; i + 1 < gp.Count; i++) { float l = (gp[i + 1] - gp[i]).magnitude; if (u <= acc + l) { pp = Vector2.Lerp(gp[i], gp[i + 1], (u - acc) / Mathf.Max(l, 1e-3f)); break; } acc += l; pp = gp[i + 1]; }
                            if (Polygon2D.DistanceToSegment(pp, gp[0], gp[^1]) > 3f) continue;
                            float gy = t.SurfaceHeight(pp.x, pp.y);
                            potM.Box(0, new Vector3(pp.x, gy + 0.25f, pp.y), new Vector3(0.7f, 0.5f, 0.7f), Quaternion.identity); pots++;
                            int seed = 130363 + shrubs * 17;
                            TreeInto(gb0, c, new Vector3(pp.x, gy + 0.5f, pp.y), 0.9f, TreeBuilder.Kind.Shrub, seed, 0); TreeInto(gb1, c, new Vector3(pp.x, gy + 0.5f, pp.y), 0.9f, TreeBuilder.Kind.Shrub, seed, 1, lowest: true); shrubs++;
                        }
                        gnotes.Add($"{gid}: 자료 선을 따라 화분 {n}개(2.5 m 간격·크기 추정, 녹화 지붕인지 데크 화분인지 미확인)");
                    }
                }
                if (gb0.TriangleCount > 0) Put("GreenRoof_shrubs", greens.transform, gb0.ToMesh(""), treeMats, gb1.ToMesh(""));
                if (pots > 0) Put("GreenRoof_planters", greens.transform, potM.ToMesh("GreenRoof_planters"), new[] { GreyboxMaterials.Get("PlanterConcrete", new Color(0.62f, 0.61f, 0.58f), 0.1f, kind: "concrete") });
                log.Add($"옥상 녹화·화분(28단계 항공 7, P0 green_roof): 관목 {shrubs}·화단/화분 {pots}. " + string.Join("; ", gnotes) + " (P0 5c9ee00: roof/heunghak_ne_plants는 지붕이 아니라 지면 계단식 화단 ground/18의 서쪽 부분)");
            }

            // ---------------------------------------------------------------- P0 5c9ee00·9d8cc4a: 위 단 화단 나무, 브리지 동쪽 계단식 화단 관목
            {
                var envPath = System.IO.Path.Combine(ProjectPaths.RepoRoot, "Assets/_Project/Data/environment.json");
                var env = System.IO.File.Exists(envPath) ? Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(envPath)) : new Newtonsoft.Json.Linq.JObject();
                var extra = new GameObject("TerraceGardens"); extra.transform.SetParent(root.transform, false);
                var notes2 = new List<string>();
                // 위 단 화단 나무: 위치 ±3 m(DSM - DTM), 높이 = tree_height_m(관측, DSM 최댓값). 소나무 → 상록 침엽 덩어리, 수관 지름 = 높이 ÷ 상록 높이 비(추정). 화단 높이는 미확보라 테두리를 그리지 않음
                foreach (var rt in (env["raised_terraces"] as Newtonsoft.Json.Linq.JArray) ?? new Newtonsoft.Json.Linq.JArray())
                    foreach (var pb in (rt["planters"] as Newtonsoft.Json.Linq.JArray) ?? new Newtonsoft.Json.Linq.JArray())
                    {
                        float th = pb["tree_height_m"]?.Value<float>() ?? -1; if (th <= 0) continue;
                        var at = new Vector2(pb["x"].Value<float>(), pb["z"].Value<float>());
                        float cd = th / c.heightPerCrownEvergreen;
                        var (l0, l1) = Tree(c, new Vector3(at.x, t.SurfaceHeight(at.x, at.y), at.y), cd, true, Seed((string)rt["id"] + (string)pb["id"]));
                        Put(((string)rt["id"] + "_" + (string)pb["id"]).Replace('/', '_'), extra.transform, l0, treeMats, l1);
                        notes2.Add($"{(string)rt["id"]} {(string)pb["id"]}: 소나무(상록) 높이 {th:0.0} m(DSM 관측)·수관 지름 {cd:0.0} m(추정), 위치 ±3 m, 화단 테두리 높이 미확보");
                    }
                // 브리지 동쪽 계단식 화단(ground/18, 외곽선 ±3 m): 관목·화초는 관측, 자리는 3 m 격자에 흔들림(고정 난수, 추정). 건물 블록·보도·계단 1 m 안은 비움.
                // 단 사이 낮은 옹벽과 보도 배치는 자료가 없어 그리지 않음
                var g18 = m.groundCover.FirstOrDefault(g => g.id == "ground/18");
                if (g18 != null && g18.outline.Count >= 3)
                {
                    var sb0 = new TreeBuilder(); var sb1 = new TreeBuilder(); int ns = 0; var rnd = new System.Random(Seed(g18.id));
                    var bounds = Polygon2D.Bounds(g18.outline);
                    for (float x = bounds.xMin + 1.5f; x < bounds.xMax; x += 3f)
                        for (float z = bounds.yMin + 1.5f; z < bounds.yMax; z += 3f)
                        {
                            var p = new Vector2(x + (float)(rnd.NextDouble() - 0.5) * 1.6f, z + (float)(rnd.NextDouble() - 0.5) * 1.6f);
                            if (!Polygon2D.Contains(g18.outline, p) || Polygon2D.DistanceToEdges(g18.outline, p) < 0.8f) continue;
                            if (m.buildings.Any(b => b.blocks.Any(k => Polygon2D.Contains(k.Outline(), p) || Polygon2D.DistanceToEdges(k.Outline(), p) < 1f))) continue;
                            if (m.paths.Any(l => Enumerable.Range(0, l.points.Count - 1).Any(i => Polygon2D.DistanceToSegment(p, l.P(i), l.P(i + 1)) < 1.8f))) continue;
                            if (t.TryStair(p, out _)) continue;
                            int seed = Seed(g18.id) + 7919 * ns;
                            var at = new Vector3(p.x, t.SurfaceHeight(p.x, p.y), p.y); float d = 1.0f + (float)rnd.NextDouble() * 0.6f;
                            TreeInto(sb0, c, at, d, TreeBuilder.Kind.Shrub, seed, 0); TreeInto(sb1, c, at, d, TreeBuilder.Kind.Shrub, seed, 1, lowest: true); ns++;
                        }
                    if (sb0.TriangleCount > 0) Put("ground_18_shrubs", extra.transform, sb0.ToMesh(""), treeMats, sb1.ToMesh(""));
                    notes2.Add($"ground/18 브리지 동쪽 계단식 화단: 관목 {ns}개(관목은 관측, 자리 3 m 격자 + 흔들림 추정), 단 사이 낮은 옹벽·보도 배치는 자료 없어 그리지 않음");
                }
                log.Add("위 단·계단식 화단(P0 5c9ee00·9d8cc4a): " + string.Join("; ", notes2));
            }

            // ---------------------------------------------------------------- 옹벽·단차 (높이는 지형 차에서만)
            var walls = new GameObject("RetainingWalls"); walls.transform.SetParent(root.transform, false);
            foreach (var w in m.retainingWalls)
            {
                var mb = new MeshBuilder(1); var notes = new List<string>();
                float maxH = 0;
                int made = Wall(mb, w, c, t, m, blocks, notes, ref maxH);
                if (made == 0) { rep.rows.Add($"| {w.id} | 옹벽·단차 | 만들지 않음 | {string.Join("; ", notes)} | {w.name} |"); continue; }
                Put(w.id.Replace('/', '_'), walls.transform, mb.ToMesh(""), new[] { GreyboxMaterials.RetainingWall }, null, collider: true, occluder: true);
                rep.rows.Add($"| {w.id} | 옹벽·단차 | {made} m 구간, 벽 윗면 = 높은 쪽 지형, 밖으로 드러난 높이 최대 {F(maxH)} m (지형 차) | 두께 {F(c.wallThickness)} m **추정(임시)**{(notes.Count > 0 ? "; " + string.Join("; ", notes) : "")} | {w.name}. 데이터의 지형 차 {F(w.dropMin)}~{F(w.dropMax)} m |");
            }

            // ---------------------------------------------------------------- 펜스
            var fences = new GameObject("Fences"); fences.transform.SetParent(root.transform, false);
            foreach (var f in m.fences)
            {
                float h = f.heightM > 0 ? f.heightM : c.fenceHeight;
                var mb = new MeshBuilder(1);
                Fence(mb, f.outline, h, c, t);
                Put(f.id.Replace('/', '_'), fences.transform, mb.ToMesh(""), new[] { GreyboxMaterials.Fence }, null, collider: true);
                rep.rows.Add($"| {f.id} | 펜스 | 외곽선 (데이터) | 높이 {F(h)} m {(f.heightM > 0 ? "(데이터)" : "**추정(임시)**")}, 기둥 간격 {F(c.fencePostSpacing)} m **추정(임시)** | {f.name} |");
            }

            // ---------------------------------------------------------------- 길가 시설물 (위치 관측, 크기 추정)
            foreach (var f in m.furniture.Where(f => f.kind == "utility_pole"))
            {
                var mb = new MeshBuilder(1); float g = t.SurfaceHeight(f.pos.x, f.pos.y);
                Pole(mb, f.pos, g - 0.3f, g + c.poleHeight, c.poleD / 2, 8);
                Put(f.id.Replace('/', '_'), root.transform, mb.ToMesh(""), new[] { GreyboxMaterials.Get("UtilityPole", new Color(0.62f, 0.61f, 0.58f)) }, null, collider: true);
                rep.rows.Add($"| {f.id} | 전신주 | 위치 (데이터, ±2 m) | 높이 {F(c.poleHeight)} m, 지름 {c.poleD.ToString("0.00", CultureInfo.InvariantCulture)} m **추정(임시)** (크기 미확보), 변압기는 만들지 않음 | {f.name} |");
            }
            foreach (var f in m.furniture.Where(f => f.kind != "utility_pole")) rep.rows.Add($"| {f.id} | 만들지 않음 | – | 종류 {f.kind}: 모양 규칙 없음 | {f.name} |");

            // ---------------------------------------------------------------- 가로등 (위치 추정: 캠퍼스 안 가로등은 미확보)
            var lights = StreetLightPoints(m, t, c, blocks);
            if (lights.Count > 0)
            {
                var mb = new MeshBuilder(1);
                foreach (var (p, side) in lights)
                {
                    float g = t.SurfaceHeight(p.x, p.y);
                    Pole(mb, p, g - 0.2f, g + c.lightHeight, c.lightPoleD / 2, 6);
                    // 등: 기둥 위에서 길 쪽으로 내민 상자
                    Vector2 hc = p - side * (c.lightHead * 0.5f); float hh = c.lightHead * 0.3f, hw = c.lightHead * 0.5f;
                    var ring = new List<Vector2> { hc + new Vector2(-hw, -hw), hc + new Vector2(hw, -hw), hc + new Vector2(hw, hw), hc + new Vector2(-hw, hw) };
                    mb.Walls(0, ring, g + c.lightHeight - hh, g + c.lightHeight); mb.Cap(0, ring, g + c.lightHeight, up: true); mb.Cap(0, ring, g + c.lightHeight - hh, up: false);
                }
                Put("StreetLights", root.transform, mb.ToMesh(""), new[] { GreyboxMaterials.Get("StreetLight", new Color(0.33f, 0.34f, 0.36f), 0.3f) }, null);
            }
            rep.lights = lights.Count;
            // 25단계 소품(추정): 벤치·휴지통·볼라드
            var props = CampusProps.Build(m, t, blocks, lights, c.lightMinPath);
            if (props.mesh.vertexCount > 0) { Put("CampusProps", root.transform, props.mesh, CampusProps.Materials(), null); }
            rep.props = props;
            rep.rows.Add($"| campus_props | 벤치 {props.benches}개, 휴지통 {props.bins + props.entranceBins}개(출입구 {props.entranceBins}), 볼라드 {props.bollards}개({props.bollardSites}곳) | **위치 추정**: 캠퍼스 안 소품은 OSM·항공사진에 없음. 벤치 = 주 보행로 가로등 반대쪽 가장자리에 간격마다, 휴지통 = 벤치 두 개에 하나 + 확정 출입구 옆, 볼라드 = 보도 끝이 도로에 닿는 곳 | 크기·간격 shape_defaults prop_* **추정(임시)**, 충돌체 없음 | 사람·차량 없음(D8) |");
            rep.rows.Add($"| street_lights | 가로등 {lights.Count}개 | **위치 추정**: 캠퍼스 안 가로등은 OSM·항공사진에 없어 미확보. 주 보행로(campus 구역 OSM footway 중 {F(c.lightMinPath)} m 이상)를 따라 한쪽에 {F(c.lightSpacing)} m 간격 | 높이 {F(c.lightHeight)} m, 기둥 지름 {c.lightPoleD.ToString("0.00", CultureInfo.InvariantCulture)} m, 등 {F(c.lightHead)} m **추정(임시)**. 불빛(광원)은 없음, 충돌체 없음 | 벤치·표지판은 근거가 없어 넣지 않음 |");

            // ---------------------------------------------------------------- 정문 섬
            foreach (var p in m.gateParts)
            {
                var mb = new MeshBuilder(1);
                var ring = Polygon2D.Circle(p.pos, c.islandDiameter * 0.5f, 12);
                float g = ring.Min(q => t.SurfaceHeight(q.x, q.y));
                mb.Walls(0, ring, g - 0.2f, ring.Max(q => t.SurfaceHeight(q.x, q.y)) + c.islandHeight);
                mb.Cap(0, ring, ring.Max(q => t.SurfaceHeight(q.x, q.y)) + c.islandHeight, up: true);
                Put("GateIsland", root.transform, mb.ToMesh(""), new[] { GreyboxMaterials.Curb }, null, collider: true);
                rep.rows.Add($"| gate | {p.name} | 위치 (데이터, ±2 m) | 지름 {F(c.islandDiameter)} m, 높이 {c.islandHeight.ToString("0.00", CultureInfo.InvariantCulture)} m, 원형 **추정(임시)** (크기·방향 미확보) | 정문 |");
            }

            foreach (var s in m.skippedOutdoor) rep.rows.Add($"| {s.id} | 만들지 않음 | – | {s.why} | {s.name} |");

            int wallsMade = walls.transform.childCount;
            BuildingGenerator.ReplaceMeshes(bundle, meshes, root);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            Object.DestroyImmediate(root);
            log.Add($"외부 환경: 나무 {m.trees.Count}그루, 숲 {m.forests.Count}곳(임의 배치 {rep.forestTrees}그루), 옹벽·단차 {m.retainingWalls.Count}개 중 {wallsMade}개, 펜스 {m.fences.Count}개, 정문 섬 {m.gateParts.Count}개, 전신주 {m.furniture.Count(f => f.kind == "utility_pole")}개, 가로등 {rep.lights}개(위치 추정), 소품(추정) 벤치 {rep.props?.benches}·휴지통 {rep.props?.bins + rep.props?.entranceBins}·볼라드 {rep.props?.bollards}");
            return log;
        }

        static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);

        static void Pole(MeshBuilder mb, Vector2 at, float y0, float y1, float r, int seg)
        {
            var ring = Polygon2D.Circle(at, r, seg);
            mb.Walls(0, ring, y0, y1); mb.Cap(0, ring, y1, up: true);
        }

        /// <summary>가로등 자리(위치 추정): campus 구역 OSM footway 중 길이가 기준 이상인 길을 따라 왼쪽 가장자리 바깥에 간격마다.
        /// 건물 블록 안·1 m 안, 다른 길·도로 띠 위, 이미 놓은 등과 간격의 0.6배 안이면 건너뛴다. side = 길 바깥 방향(등은 반대쪽, 길 쪽으로 내민다).</summary>
        public static List<(Vector2 p, Vector2 side)> StreetLightPoints(CampusModel m, TerrainModel t, Config c, List<List<Vector2>> blocks)
        {
            var res = new List<(Vector2, Vector2)>();
            var all = m.paths.Where(l => l.group != "stairs").ToList();
            float Len(PathSpec l) => Enumerable.Range(0, l.points.Count - 1).Sum(i => (l.P(i + 1) - l.P(i)).magnitude);
            foreach (var l in all.Where(l => l.group == "paths" && l.kind == "footway" && l.zone == "campus" && Len(l) >= c.lightMinPath).OrderBy(l => l.id, System.StringComparer.Ordinal))
            {
                float w = t.paths.Width(l), next = c.lightSpacing / 2, acc = 0;
                for (int i = 0; i + 1 < l.points.Count; i++)
                {
                    Vector2 a = l.P(i), b = l.P(i + 1); float len = (b - a).magnitude; if (len < 1e-3f) continue;
                    Vector2 d = (b - a) / len, side = new Vector2(-d.y, d.x);
                    while (next <= acc + len)
                    {
                        var p = a + d * (next - acc) + side * (w / 2 + c.lightOffset);
                        next += c.lightSpacing;
                        if (blocks.Any(o => Polygon2D.Contains(o, p) || Polygon2D.DistanceToEdges(o, p) < 1f)) continue;
                        if (all.Any(o => Enumerable.Range(0, o.points.Count - 1).Any(j => Polygon2D.DistanceToSegment(p, o.P(j), o.P(j + 1)) < t.paths.Width(o) / 2 + 0.3f))) continue;
                        if (res.Any(q => (q.Item1 - p).magnitude < c.lightSpacing * 0.6f)) continue;
                        res.Add((p, side));
                    }
                    acc += len;
                }
            }
            return res;
        }

        // ---------------------------------------------------------------- 나무 메시

        public static (Mesh, Mesh) Tree(Config c, Vector3 at, float crownD, bool evergreen, int seed = 1)
        {
            var a = new TreeBuilder(); var b = new TreeBuilder(); var k = evergreen ? TreeBuilder.Kind.Conifer : TreeBuilder.Kind.Broadleaf;
            TreeInto(a, c, at, crownD, k, seed, 0); TreeInto(b, c, at, crownD, k, seed, 1, lowest: true);
            return (a.ToMesh(""), b.ToMesh(""));
        }

        /// <summary>23단계 절차 나무: 높이 = 지름 × 비율(상록·기타, 관목은 shrub_height_per_crown_d), 줄기 높이·반지름 비율은 이전과 같음.</summary>
        public static void TreeInto(TreeBuilder tb, Config c, Vector3 at, float crownD, TreeBuilder.Kind kind, int seed, int detail, bool lowest = false)
        {
            float h = crownD * (kind == TreeBuilder.Kind.Conifer ? c.heightPerCrownEvergreen : kind == TreeBuilder.Kind.Shrub ? c.shrubHeight : c.heightPerCrownOther);
            tb.Tree(at, kind, crownD, h, h * c.trunkHeightRatio, Mathf.Max(0.08f, h * c.trunkRadiusRatio), seed, detail);
        }

        static int Seed(string id) { int s = 17; foreach (char ch in id) s = s * 31 + ch; return s; }

        /// <summary>줄기(수피 Bark012)·활엽·침엽·관목 잎(ScatteredLeaves007 밝기 + 색 틴트). 텍스처 종류는 texture_defaults greybox 표.</summary>
        public static Material[] TreeMaterials() => new[]
        {
            GreyboxMaterials.Get("Trunk", new Color(0.40f, 0.32f, 0.25f), 0.05f),
            GreyboxMaterials.Get("Foliage", new Color(0.33f, 0.45f, 0.28f), 0.05f),
            GreyboxMaterials.Get("FoliageConifer", new Color(0.22f, 0.33f, 0.22f), 0.05f),
            GreyboxMaterials.Get("FoliageShrub", new Color(0.38f, 0.50f, 0.30f), 0.05f),
        };

        /// <summary>숲 구역 안 흔들린 격자 점. 건물·운동장 단·길 위는 뺀다. 같은 id면 항상 같은 배치.</summary>
        public static List<(Vector2, float)> ForestPoints(ForestSpec f, Config c, List<List<Vector2>> blocks, TerrainModel t)
        {
            int seed = 17; foreach (char ch in f.id) seed = seed * 31 + ch;
            var rnd = new System.Random(seed); var res = new List<(Vector2, float)>();
            var poly = Polygon2D.Clean(f.outline); Rect r = Polygon2D.Bounds(poly);
            for (float x = r.xMin + c.forestSpacing * 0.5f; x < r.xMax; x += c.forestSpacing)
                for (float z = r.yMin + c.forestSpacing * 0.5f; z < r.yMax; z += c.forestSpacing)
                {
                    var p = new Vector2(x + (float)(rnd.NextDouble() * 2 - 1) * c.forestJitter * c.forestSpacing, z + (float)(rnd.NextDouble() * 2 - 1) * c.forestJitter * c.forestSpacing);
                    float d = c.forestCrownMin + (float)rnd.NextDouble() * (c.forestCrownMax - c.forestCrownMin);
                    if (!Polygon2D.Contains(poly, p) || !t.extent.Contains(p) || t.TryPlatform(p, out _) || t.TryStair(p, out _)) continue;
                    if (blocks.Any(b => Polygon2D.Contains(b, p) || Polygon2D.DistanceToEdges(b, p) < d * 0.5f)) continue;
                    res.Add((p, d));
                }
            return res;
        }

        // ---------------------------------------------------------------- 옹벽

        /// <summary>
        /// 선을 따라 1 m마다: 양쪽 wall_probe_m 지점의 지형 표면 중 높은 쪽을 벽 윗면, 낮은 쪽 − 0.5 m를 밑면으로 한다(높이는 지형에서만).
        /// 길·계단과 wall_path_clearance_m 안, 건물 안, 운동장 단 안·경계 2 m 안 구간은 만들지 않는다.
        /// </summary>
        public static int Wall(MeshBuilder mb, LineFeatureSpec w, Config c, TerrainModel t, CampusModel m, List<List<Vector2>> blocks, List<string> notes, ref float maxH)
        {
            if (w.step) return StepWall(mb, w, t, blocks, notes, ref maxH);
            int made = 0, path = 0, plat = 0, bld = 0;
            for (int i = 0; i + 1 < w.points.Count; i++)
            {
                Vector2 a = w.points[i], b = w.points[i + 1]; float len = (b - a).magnitude; if (len < 0.1f) continue;
                Vector2 d = (b - a) / len, n = new(-d.y, d.x), h = n * (c.wallThickness * 0.5f);
                int segs = Mathf.CeilToInt(len);
                for (int s = 0; s < segs; s++)
                {
                    Vector2 p = a + d * (len * s / segs), q = a + d * (len * (s + 1) / segs), mid = (p + q) * 0.5f;
                    if (t.platforms.Any(pl => Polygon2D.Contains(pl.poly, mid) || Polygon2D.DistanceToEdges(pl.poly, mid) < 2f)) { plat++; continue; }
                    if (blocks.Any(bk => Polygon2D.Contains(bk, mid))) { bld++; continue; }
                    if (m.paths.Any(l => Enumerable.Range(0, l.points.Count - 1).Any(j => Polygon2D.DistanceToSegment(mid, l.P(j), l.P(j + 1)) < t.paths.Width(l) * 0.5f + c.wallPathClear))) { path++; continue; }
                    float Top(Vector2 x) => Mathf.Max(t.SurfaceHeight(x.x + n.x * c.wallProbe, x.y + n.y * c.wallProbe), t.SurfaceHeight(x.x - n.x * c.wallProbe, x.y - n.y * c.wallProbe));
                    float Low(Vector2 x) => Mathf.Min(t.SurfaceHeight(x.x + n.x * c.wallProbe, x.y + n.y * c.wallProbe), t.SurfaceHeight(x.x - n.x * c.wallProbe, x.y - n.y * c.wallProbe));
                    float tp = Top(p), tq = Top(q), lp = Low(p) - 0.5f, lq = Low(q) - 0.5f;
                    maxH = Mathf.Max(maxH, Mathf.Max(tp - lp, tq - lq) - 0.5f);
                    Vector3 V(Vector2 x, float y) => new(x.x, y, x.y);
                    Vector3 N3 = new(n.x, 0, n.y);
                    // UV = 미터 (벽 길이 방향 거리, 높이)
                    float sa = len * s / segs, sb = len * (s + 1) / segs;
                    mb.Quad(0, V(p + h, lp), V(q + h, lq), V(q + h, tq), V(p + h, tp), N3, new Vector2(sa, lp), new Vector2(sb, lq), new Vector2(sb, tq), new Vector2(sa, tp));
                    mb.Quad(0, V(p - h, lp), V(q - h, lq), V(q - h, tq), V(p - h, tp), -N3, new Vector2(-sa, lp), new Vector2(-sb, lq), new Vector2(-sb, tq), new Vector2(-sa, tp));
                    mb.Quad(0, V(p + h, tp), V(q + h, tq), V(q - h, tq), V(p - h, tp), Vector3.up, new Vector2(sa, 0), new Vector2(sb, 0), new Vector2(sb, c.wallThickness), new Vector2(sa, c.wallThickness));
                    made++;
                }
            }
            if (path > 0) notes.Add($"길·계단과 겹치는 {path} m는 비움");
            if (plat > 0) notes.Add($"운동장 단 안이거나 단 경계 2 m 안인 {plat} m는 단의 옹벽·사면으로 대신함");
            if (bld > 0) notes.Add($"건물 안 {bld} m는 비움");
            return made;
        }

        /// <summary>
        /// 29단계 P0 fa23ee9 낮은 옹벽(단): 높이는 자료 top_y·bottom_y(관측). 낮은 쪽 면은 선 위, 덮개는 높은 쪽으로 TerrainModel.StepCap m
        /// (지형 메시가 높은 쪽 StepDrop m를 낮은 쪽 높이로 내린 자리를 덮음). 길 겹침으로 비우지 않음(P0: 이 벽을 지나는 길·계단 없음).
        /// 이름에 "난간벽"이 있으면 위에 난간벽(높이 1.0 m·두께 0.2 m, 거리뷰 1 근사 추정)
        /// </summary>
        static int StepWall(MeshBuilder mb, LineFeatureSpec w, TerrainModel t, List<List<Vector2>> blocks, List<string> notes, ref float maxH)
        {
            int made = 0, bld = 0; bool parapet = (w.name ?? "").Contains("난간벽");
            const float PH = 1.0f, PT = 0.2f;
            Vector3 V(Vector2 x, float y) => new(x.x, y, x.y);
            for (int i = 0; i + 1 < w.points.Count; i++)
            {
                Vector2 a = w.points[i], b = w.points[i + 1]; float len = (b - a).magnitude; if (len < 0.1f) continue;
                var d = (b - a) / len; var nH = TerrainModel.StepNormal(w, a, b); var back = nH * TerrainModel.StepCap; var N3 = new Vector3(nH.x, 0, nH.y);
                int segs = Mathf.CeilToInt(len);
                for (int k = 0; k < segs; k++)
                {
                    float u0 = (float)k / segs, u1 = (float)(k + 1) / segs;
                    Vector2 p = Vector2.Lerp(a, b, u0), q = Vector2.Lerp(a, b, u1);
                    if (blocks.Any(bk => Polygon2D.Contains(bk, (p + q) * 0.5f))) { bld++; continue; }
                    float tp = Mathf.Lerp(w.topY[i], w.topY[i + 1], u0), tq = Mathf.Lerp(w.topY[i], w.topY[i + 1], u1);
                    float lp = Mathf.Lerp(w.bottomY[i], w.bottomY[i + 1], u0) - 0.5f, lq = Mathf.Lerp(w.bottomY[i], w.bottomY[i + 1], u1) - 0.5f;
                    maxH = Mathf.Max(maxH, Mathf.Max(tp - lp, tq - lq) - 0.5f);
                    float sa = len * u0, sb = len * u1;
                    mb.Quad(0, V(p, lp), V(q, lq), V(q, tq), V(p, tp), -N3, new Vector2(sa, lp), new Vector2(sb, lq), new Vector2(sb, tq), new Vector2(sa, tp)); // 낮은 쪽 면
                    mb.Quad(0, V(p + back, tp), V(q + back, tq), V(q, tq), V(p, tp), Vector3.up, new Vector2(sa, 0), new Vector2(sb, 0), new Vector2(sb, TerrainModel.StepCap), new Vector2(sa, TerrainModel.StepCap)); // 덮개
                    mb.Quad(0, V(q + back, lq), V(p + back, lp), V(p + back, tp), V(q + back, tq), N3, new Vector2(sb, lq), new Vector2(sa, lp), new Vector2(sa, tp), new Vector2(sb, tq)); // 높은 쪽 끝(땅에 묻힘)
                    if (parapet)
                    {
                        Vector2 pp = p + nH * PT, qq = q + nH * PT;
                        mb.Quad(0, V(p, tp), V(q, tq), V(q, tq + PH), V(p, tp + PH), -N3, new Vector2(sa, tp), new Vector2(sb, tq), new Vector2(sb, tq + PH), new Vector2(sa, tp + PH));
                        mb.Quad(0, V(qq, tq), V(pp, tp), V(pp, tp + PH), V(qq, tq + PH), N3, new Vector2(sb, tq), new Vector2(sa, tp), new Vector2(sa, tp + PH), new Vector2(sb, tq + PH));
                        mb.Quad(0, V(pp, tp + PH), V(qq, tq + PH), V(q, tq + PH), V(p, tp + PH), Vector3.up, new Vector2(sa, 0), new Vector2(sb, 0), new Vector2(sb, PT), new Vector2(sa, PT));
                    }
                    made++;
                }
                // 양 끝 마구리
                foreach (var (e, tY, bY, sgn) in new[] { (a, w.topY[i], w.bottomY[i] - 0.5f, -1f), (b, w.topY[i + 1], w.bottomY[i + 1] - 0.5f, 1f) })
                {
                    if ((sgn < 0 && i > 0) || (sgn > 0 && i + 2 < w.points.Count)) continue;
                    var nE = new Vector3(d.x * sgn, 0, d.y * sgn);
                    if (sgn < 0) mb.Quad(0, V(e + back, bY), V(e, bY), V(e, tY), V(e + back, tY), nE, new Vector2(0, bY), new Vector2(TerrainModel.StepCap, bY), new Vector2(TerrainModel.StepCap, tY), new Vector2(0, tY));
                    else mb.Quad(0, V(e, bY), V(e + back, bY), V(e + back, tY), V(e, tY), nE, new Vector2(0, bY), new Vector2(TerrainModel.StepCap, bY), new Vector2(TerrainModel.StepCap, tY), new Vector2(0, tY));
                }
            }
            notes.Add($"낮은 옹벽(단, P0 fa23ee9): 높이 = 자료 top_y·bottom_y(관측), 덮개 높은 쪽 {TerrainModel.StepCap} m(추정){(parapet ? $", 위 난간벽 {PH} m·두께 {PT} m(거리뷰 1 근사, 추정)" : "")}");
            if (bld > 0) notes.Add($"건물 안 {bld} m는 비움");
            return made;
        }

        // ---------------------------------------------------------------- 펜스

        public static void Fence(MeshBuilder mb, List<Vector2> ring, float h, Config c, TerrainModel t)
        {
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Count]; float len = (b - a).magnitude;
                int segs = Mathf.Max(1, Mathf.CeilToInt(len / 1f)); Vector2 d = (b - a) / len, n = new(-d.y, d.x);
                for (int s = 0; s < segs; s++)
                {
                    Vector2 p = Vector2.Lerp(a, b, (float)s / segs), q = Vector2.Lerp(a, b, (float)(s + 1) / segs);
                    float gp = t.SurfaceHeight(p.x, p.y), gq = t.SurfaceHeight(q.x, q.y);
                    Vector3 P0 = new(p.x, gp - 0.1f, p.y), Q0 = new(q.x, gq - 0.1f, q.y), Q1 = new(q.x, gq + h, q.y), P1 = new(p.x, gp + h, p.y);
                    mb.Quad(0, P0, Q0, Q1, P1, new Vector3(n.x, 0, n.y), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    mb.Quad(0, P0, Q0, Q1, P1, new Vector3(-n.x, 0, -n.y), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
                int posts = Mathf.Max(1, Mathf.RoundToInt(len / c.fencePostSpacing));
                for (int k = 0; k < posts; k++)
                {
                    var p = Vector2.Lerp(a, b, (float)k / posts); float g = t.SurfaceHeight(p.x, p.y);
                    var sq = new List<Vector2> { p + new Vector2(-0.04f, -0.04f), p + new Vector2(0.04f, -0.04f), p + new Vector2(0.04f, 0.04f), p + new Vector2(-0.04f, 0.04f) };
                    mb.Walls(0, sq, g - 0.1f, g + h);
                }
            }
        }

        public static void Append(StringBuilder sb)
        {
            sb.AppendLine("### 수목·숲·옹벽·펜스 (P4)");
            sb.AppendLine();
            if (Last == null) { sb.AppendLine("이번 실행에서 생성하지 않아 표 없음(전체 재생성 때 채워짐)."); sb.AppendLine(); return; }
            sb.AppendLine("위치는 데이터(항공사진 판독, ±2~4 m). 높이·두께 등 미확보 치수는 `shape_defaults.json`의 `outdoor` **추정(임시)** 값이며 실측이 아닙니다. 숲 안 나무의 개수와 자리는 관측이 아니라 구역 안 임의 배치입니다.");
            sb.AppendLine();
            sb.AppendLine("| id | 종류 | 데이터에서 온 것 | 임시값·처리 | 메모 |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var r in Last.rows) sb.AppendLine(r);
            sb.AppendLine();
            sb.AppendLine($"나무 높이는 생성 지형 표면에 둠. 데이터의 나무 지면 Y와 생성 지형의 차 최대 {F(Last.treeYDiffMax)} m.");
            sb.AppendLine();
        }
    }
}
