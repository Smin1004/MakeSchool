using System.Collections.Generic;
using System.Linq;
using System.Text;
using MakeSchool.Data;
using MakeSchool.Geo;
using MakeSchool.EditorTools.Validation;
using MakeSchool.Validation;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 절차적 건물 생성기 v1 (그레이박스).
    /// blocks[] → 블록마다: 외곽선 압출, 층별 벽 띠 + 층 구분선(슬래브 띠), 지하층(다른 재질), 평지붕 + 파라펫, 기초 스커트.
    /// 결과: Buildings/&lt;코드&gt;/Prefabs/&lt;코드&gt;_Exterior.prefab (메시는 Models/&lt;코드&gt;_Exterior_Generated.asset 하위 에셋).
    /// 프리팹 루트 = (블록 외곽 중심 x, 건물 1층 Y, 중심 z). 구조: 루트(LODGroup) → LOD0 → 블록들. LOD1·2는 P3에서 추가.
    /// </summary>
    public static class BuildingGenerator
    {
        public const float BandHeight = 0.30f;     // 층 구분선(슬래브 끝) 띠 높이
        public const float ParapetThickness = 0.25f;
        const int SubWall = 0, SubBand = 1, SubRoof = 2, SubBasement = 3;

        public class Result
        {
            public string code; public string prefabPath; public int triangles; public List<string> notes = new();
            /// <summary>LOD별 삼각형 수 (LOD0 = 매스 + 입면, LOD1 = 매스, LOD2 = 매스만).</summary>
            public int lod0, lod1, lod2, facadeWalls, windows;
        }

        public static List<Result> GenerateAll(CampusModel model, TerrainModel terrain)
        {
            var results = new List<Result>();
            var plan = FacadePlan.Load();
            try
            {
                for (int i = 0; i < model.buildings.Count; i++)
                {
                    var b = model.buildings[i];
                    EditorUtility.DisplayProgressBar("MakeSchool", $"건물 생성 {b.code}", (float)i / model.buildings.Count);
                    results.Add(Generate(b, terrain, plan));
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            AssetDatabase.SaveAssets();
            return results;
        }

        public static Result Generate(BuildingSpec b, TerrainModel terrain, FacadePlan plan = null)
        {
            var res = new Result { code = b.code, prefabPath = ProjectPaths.BuildingPrefab(b.code) };
            string dir = $"{ProjectPaths.Buildings}/{b.code}";
            ProjectPaths.EnsureFolder(dir + "/Prefabs");
            ProjectPaths.EnsureFolder(dir + "/Models");

            // 피벗
            Vector2 pivotXZ;
            var all = new List<Vector2>();
            foreach (var k in b.blocks) all.AddRange(k.Outline());
            if (all.Count >= 3) pivotXZ = Polygon2D.Bounds(all).center;
            else if (!float.IsNaN(b.marker.x)) pivotXZ = b.marker;
            else pivotXZ = Vector2.zero;
            float pivotY = float.IsNaN(b.groundFloorY) ? 0 : b.groundFloorY;
            Vector3 pivot = new Vector3(pivotXZ.x, pivotY, pivotXZ.y);

            var bundle = LoadOrCreateBundle(ProjectPaths.BuildingMeshes(b.code));
            var root = new GameObject(b.code + "_Exterior");
            root.transform.position = pivot;
            var info = root.AddComponent<BuildingInfo>();
            info.code = b.code; info.displayName = b.name; info.schema = b.schema; info.groundFloorY = b.groundFloorY;
            var lod0 = new GameObject("LOD0"); lod0.transform.SetParent(root.transform, false);
            GameObject lod2 = null;
            var lods = new[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
            var bWalls = plan?.walls.Where(w => w.building == b.code).ToList() ?? new List<FacadePlan.Wall>();
            var mats = new[] { GreyboxMaterials.Wall, GreyboxMaterials.FloorBand, GreyboxMaterials.Roof, GreyboxMaterials.Basement };
            var renderers = new List<Renderer>();
            var meshes = new List<Mesh>();

            foreach (var k in b.blocks)
            {
                var outline = Polygon2D.Clean(k.Outline());
                if (outline.Count < 3) { res.notes.Add($"{k.id}: 외곽선 없음 → 건너뜀"); continue; }
                // 옥탑의 ground_floor_y = 받치는 블록의 지붕 슬래브 Y. 어긋나면 보정하지 않고 SupportCheck가 경고한다.
                float baseY = k.BottomY;
                float groundMin = GroundMin(k, outline, terrain);
                // 입면: 이 블록의 관측 벽을 좌표로 찾는다. 같은 변에 여러 구역이면 face가 아닌 구역을 쓴다
                var found = new Dictionary<int, FacadePlan.Wall>();
                foreach (var w in bWalls.Where(w => w.blockId == k.id))
                {
                    int ei = FacadePlan.Resolve(w, k, outline, out string err);
                    if (ei == -1) { res.notes.Add($"경고: 입면 {w.building}/{w.face}/{w.zone} {k.id}: 벽을 못 찾음 ({err}) → 적용 안 함"); continue; }
                    if (!found.TryGetValue(ei, out var had) || had.zone == "face") found[ei] = w;
                }
                res.facadeWalls += found.Count;
                var blockMats = new List<Material>(mats);
                var edgeSub = new Dictionary<int, int>();
                foreach (var kv in found)
                {
                    var c = FacadeConfig.Pick(kv.Value.colorKey, "wall");
                    if (c == null) continue;
                    string mn = "Fa_" + ColorUtility.ToHtmlStringRGB(c.Value);
                    int si = blockMats.FindIndex(x => x.name == "Greybox_" + mn);
                    if (si < 0) { blockMats.Add(GreyboxMaterials.Get(mn, c.Value)); si = blockMats.Count - 1; }
                    edgeSub[kv.Key] = si;
                }
                var mb = new MeshBuilder(blockMats.Count) { origin = pivot };
                if (edgeSub.Count > 0) mb.SubFor = (p, q, s) => s == SubWall && EdgeOf(outline, p, q, edgeSub) is int j ? edgeSub[j] : s;
                // 지하층 벽 중 지형보다 위로 드러난 부분은 지상 벽 재질 (변마다 바깥 0.8 m 지형의 최저값 기준)
                if (terrain != null && !SupportCheck.IsElevated(b, k)) { mb.ExposedFrom = (p, q) => GroundAlong(terrain, p, q); mb.BuriedSub = SubBasement; mb.ExposedSub = SubWall; }
                // 흙에 묻히는 변: 지상층 벽도 땅속 부분은 지하 재질 (지면 = 생성 지형, 없으면 데이터 값)
                if (k.bermed.Count > 0)
                {
                    mb.BuriedSub = SubBasement; mb.ExposedSub = SubWall;
                    mb.BermFrom = (p, q) =>
                    {
                        var be = k.bermed.FirstOrDefault(x => Mathf.Abs(Vector2.Dot((q - p).normalized, (x.b - x.a).normalized)) > 0.99f && Polygon2D.DistanceToSegment((p + q) / 2, x.a, x.b) < 1.5f);
                        if (be == null) return float.NaN;
                        return terrain != null ? GroundAlong(terrain, p, q) : k.groundFloorY + be.aboveFloorMax;
                    };
                }
                if (!BuildBlock(mb, k, outline, baseY, groundMin, SupportCheck.IsElevated(b, k), res)) continue;

                var mesh = mb.ToMesh($"{b.code}_{SafeId(k.id)}");
                meshes.Add(mesh);
                res.triangles += mb.TriangleCount;
                res.lod0 += mb.TriangleCount; res.lod1 += mb.TriangleCount;

                var go = new GameObject(SafeId(k.id));
                go.transform.SetParent(lod0.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = blockMats.ToArray();
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                renderers.Add(mr);
                lods[0].Add(mr); lods[1].Add(mr);

                // LOD0 입면 (창·커튼월)
                if (found.Values.Any(w => w.kind != FacadePlan.Kind.None || w.bands.Any(r => r.kind != FacadePlan.Kind.None)))
                {
                    var fMats = new List<Material>(); var fSub = new Dictionary<string, int>();
                    int Sub(Color c, float smooth) { string n = "Fa_" + ColorUtility.ToHtmlStringRGB(c) + (smooth > 0.5f ? "_glass" : ""); if (!fSub.TryGetValue(n, out int i)) { fMats.Add(GreyboxMaterials.Get(n, c, smooth)); i = fSub[n] = fMats.Count - 1; } return i; }
                    float gs = FacadeConfig.D("glass_smoothness");
                    var subs = found.ToDictionary(kv => kv.Key, kv => (g: Sub(FacadeConfig.Pick(kv.Value.colorKey, "glass") ?? FacadeConfig.DefaultGlass, gs), f: Sub(FacadeConfig.Pick(kv.Value.colorKey, "frame") ?? FacadeConfig.DefaultFrame, 0.2f)));
                    var fm = new MeshBuilder(fMats.Count) { origin = pivot };
                    var bands = BlockShapes.Bands(k, outline, levels0(k, baseY), k.RoofSlabY, new List<string>());
                    foreach (var kv in found)
                    {
                        var fb = new FacadeBuilder(fm, subs[kv.Key].g, subs[kv.Key].f);
                        if (kv.Key == -2)
                            for (int i = 0; i < outline.Count; i++) fb.Wall(k, kv.Value, outline[i], outline[(i + 1) % outline.Count], y => 0, res.notes, true);
                        else
                        {
                            int ei = kv.Key;
                            fb.Wall(k, kv.Value, outline[ei], outline[(ei + 1) % outline.Count],
                                y => bands.Where(bd => bd.sel.Contains(ei) && y > bd.y0 && y < bd.y1).Select(bd => bd.inset).DefaultIfEmpty(0).Max(), res.notes);
                        }
                        res.windows += fb.windows;
                    }
                    if (fm.TriangleCount > 0)
                    {
                        var fmesh = fm.ToMesh($"{b.code}_{SafeId(k.id)}_Facade"); meshes.Add(fmesh);
                        var fgo = new GameObject(SafeId(k.id) + "_Facade"); fgo.transform.SetParent(lod0.transform, false);
                        fgo.AddComponent<MeshFilter>().sharedMesh = fmesh;
                        var fr = fgo.AddComponent<MeshRenderer>(); fr.sharedMaterials = fMats.ToArray();
                        GameObjectUtility.SetStaticEditorFlags(fgo, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                        lods[0].Add(fr); res.lod0 += fm.TriangleCount; res.triangles += fm.TriangleCount;
                    }
                }

                // LOD2: 매스만 (층 구분선·파라펫 안쪽 없음). 박공·고리는 LOD1 매스를 그대로 씀
                var sm = new MeshBuilder(blockMats.Count) { origin = pivot, SubFor = mb.SubFor };
                if (k.roof == null && !k.IsRing && BuildSimple(sm, k, outline, baseY, groundMin, SupportCheck.IsElevated(b, k)))
                {
                    if (lod2 == null) { lod2 = new GameObject("LOD2"); lod2.transform.SetParent(root.transform, false); }
                    var smesh = sm.ToMesh($"{b.code}_{SafeId(k.id)}_LOD2"); meshes.Add(smesh);
                    var sgo = new GameObject(SafeId(k.id) + "_LOD2"); sgo.transform.SetParent(lod2.transform, false);
                    sgo.AddComponent<MeshFilter>().sharedMesh = smesh;
                    var sr = sgo.AddComponent<MeshRenderer>(); sr.sharedMaterials = blockMats.ToArray();
                    GameObjectUtility.SetStaticEditorFlags(sgo, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                    lods[2].Add(sr); res.lod2 += sm.TriangleCount;
                }
                else { lods[2].Add(mr); res.lod2 += mb.TriangleCount; }

                if (!SupportCheck.IsElevated(b, k)) info.outlines.Add(new BuildingInfo.Ring { pts = new List<Vector2>(outline) });
                info.blocks.Add(new BuildingInfo.BlockInfo
                {
                    id = k.id, kind = k.kind, conf = k.conf, floorsAbove = k.floorsAbove, floorsBelow = k.floorsBelow,
                    groundFloorY = k.groundFloorY, roofSlabY = k.RoofSlabY, topY = k.TopY, bottomY = baseY,
                    floorHeight = k.floorsAbove > 0 ? (k.RoofSlabY - k.groundFloorY) / k.floorsAbove : 0,
                    labelPos = new Vector3(Polygon2D.Centroid(outline).x, k.TopY + 3f, Polygon2D.Centroid(outline).y) - pivot,
                });
            }

            // 출입구 마커 (관측 위치·지면 레벨)
            if (b.entrances.Count > 0)
            {
                var eRoot = new GameObject("Entrances"); eRoot.transform.SetParent(root.transform, false);
                for (int i = 0; i < b.entrances.Count; i++)
                {
                    var e = b.entrances[i];
                    float y = !float.IsNaN(e.groundY) ? e.groundY : terrain != null ? terrain.SurfaceHeight(e.pos.x, e.pos.y) : pivotY;
                    var eg = new GameObject($"Entrance_{i}{(e.IsCandidate ? "_Candidate" : "")}");
                    eg.transform.SetParent(eRoot.transform, false);
                    eg.transform.position = new Vector3(e.pos.x, y, e.pos.y);
                }
            }

            foreach (var k in b.heldBlocks)
            {
                if (k.kind == "portico") { Portico(b, k, pivot, lod0.transform, lods, meshes, res); continue; }
                res.notes.Add($"{k.id}: 보류(hold) → 매스 생성 안 함. {k.holdReason}");
            }

            if (renderers.Count > 0)
            {
                var lg = root.AddComponent<LODGroup>();
                var h = FacadeConfig.Defaults["lod_screen_heights"].Select(x => (float)x).ToArray();
                lg.SetLODs(new[] { new LOD(h[0], lods[0].ToArray()), new LOD(h[1], lods[1].ToArray()), new LOD(h[2], lods[2].ToArray()) });
                lg.RecalculateBounds();
            }
            else res.notes.Add("매스 없음 (마커만)");

            ReplaceMeshes(bundle, meshes, root);
            var sb = new StringBuilder();
            sb.Append($"schema={b.schema}, blocks={b.blocks.Count}, tris={res.triangles}");
            info.generatedFrom = sb.ToString();

            PrefabUtility.SaveAsPrefabAsset(root, res.prefabPath);
            Object.DestroyImmediate(root);
            return res;
        }

        /// <summary>
        /// 포르티코(hold + kind portico): 속이 찬 매스 대신 지붕판(지붕 슬래브 아래 두께 ~ top_y)과 기둥.
        /// 기둥은 다른 블록과 맞닿지 않은 바깥 변을 따라 간격 portico_column_spacing_m으로 둔다. 간격·지름·지붕판 두께는 shape_defaults의 추정(임시).
        /// </summary>
        static void Portico(BuildingSpec b, BlockSpec k, Vector3 pivot, Transform lod0, List<Renderer>[] lods, List<Mesh> meshes, Result res)
        {
            var d = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.ShapeDefaultsJson)))["portico"];
            float spacing = (float)d["column_spacing_m"], dia = (float)d["column_diameter_m"], slabT = (float)d["roof_slab_m"], inset = (float)d["column_inset_m"];
            var o = Polygon2D.Clean(k.Outline());
            float slabTop = k.TopY, slabBot = k.RoofSlabY - slabT, floor = k.groundFloorY;
            var mb = new MeshBuilder(4) { origin = pivot };
            mb.Walls(SubWall, o, slabBot, slabTop); mb.Cap(SubRoof, o, slabTop, up: true); mb.Cap(SubBand, o, slabBot, up: false);
            var others = b.blocks.Where(x => !SupportCheck.IsElevated(b, x)).Select(x => Polygon2D.Clean(x.Outline())).ToList();
            int cols = 0;
            for (int i = 0; i < o.Count; i++)
            {
                Vector2 a = o[i], c = o[(i + 1) % o.Count]; float len = (c - a).magnitude;
                if (len < 1f || others.Any(x => Polygon2D.DistanceToEdges(x, (a + c) / 2) < 0.3f)) continue; // 건물에 붙은 변
                Vector2 dir = (c - a) / len, inN = -Polygon2D.OutwardNormal(a, c);
                int n = Mathf.Max(2, Mathf.RoundToInt((len - 2 * inset) / spacing) + 1);
                for (int j = 0; j < n; j++)
                {
                    var p = a + dir * Mathf.Lerp(inset, len - inset, (float)j / (n - 1)) + inN * inset;
                    var ring = Polygon2D.Circle(p, dia / 2, 8);
                    mb.Walls(SubWall, ring, floor - 0.3f, slabBot);
                    cols++;
                }
            }
            var mesh = mb.ToMesh($"{b.code}_{SafeId(k.id)}_Portico"); meshes.Add(mesh);
            var go = new GameObject(SafeId(k.id) + "_Portico"); go.transform.SetParent(lod0, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { GreyboxMaterials.Wall, GreyboxMaterials.FloorBand, GreyboxMaterials.Roof, GreyboxMaterials.Basement };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic);
            foreach (var l in lods) l.Add(mr);
            res.lod0 += mb.TriangleCount; res.lod1 += mb.TriangleCount; res.lod2 += mb.TriangleCount; res.triangles += mb.TriangleCount;
            res.notes.Add($"{k.id}: 포르티코 → 지붕판 Y {slabBot:0.0}~{slabTop:0.0} + 기둥 {cols}개 (간격 {spacing} m·지름 {dia} m·지붕판 두께 {slabT} m는 추정(임시))");
        }

        static float levels0(BlockSpec k, float baseY) { var l = k.FloorLevels(); return k.floorsBelow == 0 ? baseY : Mathf.Min(l[0], baseY); }

        /// <summary>외곽선(또는 물린 외곽선)의 조각 p→q가 원래 외곽선의 어느 변 위에 있는지. 물린 깊이만큼 떨어져 있어도 같은 변으로 본다.</summary>
        static int? EdgeOf(List<Vector2> o, Vector2 p, Vector2 q, Dictionary<int, int> want)
        {
            if (want.ContainsKey(-2)) return -2;
            Vector2 mid = (p + q) * 0.5f, d = (q - p).normalized;
            foreach (int j in want.Keys)
            {
                Vector2 a = o[j], b = o[(j + 1) % o.Count]; float len = (b - a).magnitude; Vector2 e = (b - a) / len;
                if (Vector2.Dot(d, e) < 0.99f) continue;
                float s = Vector2.Dot(mid - a, e), dist = Mathf.Abs(Polygon2D.Cross(e, mid - a));
                if (s > -0.1f && s < len + 0.1f && dist < 1.5f) return j;
            }
            return null;
        }

        /// <summary>LOD2 매스: 바닥에서 최고점까지 벽 한 겹 + 윗면 + 밑면.</summary>
        static bool BuildSimple(MeshBuilder mb, BlockSpec k, List<Vector2> outline, float baseY, float groundMin, bool elevated)
        {
            if (float.IsNaN(k.groundFloorY) || float.IsNaN(k.TopY) || k.TopY - baseY < 0.5f) return false;
            float bottom = levels0(k, baseY);
            if (!elevated && !float.IsInfinity(groundMin) && groundMin < bottom - 0.05f) bottom = groundMin - 0.5f;
            mb.Walls(SubWall, outline, bottom, k.TopY);
            mb.Cap(SubRoof, outline, k.TopY, up: true);
            mb.Cap(SubBasement, outline, bottom, up: false);
            return true;
        }

        /// <summary>변 p→q 바깥 0.8 m를 따라 1 m 간격으로 잰 지형 표면의 최저값.</summary>
        public static float GroundAlong(TerrainModel t, Vector2 p, Vector2 q)
        {
            Vector2 o = Polygon2D.OutwardNormal(p, q) * 0.8f; float g = float.MaxValue;
            int n = Mathf.Max(1, Mathf.CeilToInt((q - p).magnitude));
            for (int i = 0; i <= n; i++) { var s = Vector2.Lerp(p, q, (float)i / n) + o; g = Mathf.Min(g, t.SurfaceHeight(s.x, s.y)); }
            return g;
        }

        static float GroundMin(BlockSpec k, List<Vector2> outline, TerrainModel terrain)
        {
            float g = float.IsNaN(k.lowestGroundY) ? float.PositiveInfinity : k.lowestGroundY;
            if (terrain != null)
            {
                for (int i = 0; i < outline.Count; i++)
                {
                    Vector2 a = outline[i], c = outline[(i + 1) % outline.Count];
                    int n = Mathf.Max(1, Mathf.CeilToInt((c - a).magnitude / 1f));
                    for (int s = 0; s < n; s++)
                    {
                        Vector2 p = Vector2.Lerp(a, c, (float)s / n);
                        g = Mathf.Min(g, terrain.SurfaceHeight(p.x, p.y));
                    }
                }
            }
            return g;
        }

        static bool BuildBlock(MeshBuilder mb, BlockSpec k, List<Vector2> outline, float baseY, float groundMin, bool elevated, Result res)
        {
            if (float.IsNaN(k.groundFloorY)) { res.notes.Add($"{k.id}: 1층 Y 없음 → 건너뜀"); return false; }
            float slab = k.RoofSlabY, top = k.TopY;
            if (k.IsRing)
            {
                if (k.radius <= 0 || top - k.groundFloorY < 0.05f) { res.notes.Add($"경고: {k.id}: 고리 치수 이상 → 건너뜀"); return false; }
                if (k.innerRadius <= 0) res.notes.Add($"{k.id}: 고리 안쪽 반지름 미확보 → 추정(임시) 두께 {ShapeDefaults.RingThickness:0.00} m");
                BlockShapes.Ring(mb, k, ShapeDefaults.InnerRadius(k), SubWall, SubRoof, SubBasement);
                return true;
            }
            if (float.IsNaN(slab) || slab - baseY < 0.5f) { res.notes.Add($"{k.id}: 높이 부족/없음 → 건너뜀"); return false; }

            // 층 레벨 (최하층 → 최상층)
            var levels = k.FloorLevels();
            levels[0] = Mathf.Min(levels[0], baseY);
            if (k.floorsBelow == 0) levels[0] = baseY;

            var bands = BlockShapes.Bands(k, outline, levels[0], slab, res.notes);
            for (int i = 0; i < levels.Count; i++)
            {
                float y0 = levels[i];
                float y1 = i + 1 < levels.Count ? levels[i + 1] : slab;
                if (y1 <= y0 + 0.01f) continue;
                bool below = i < k.floorsBelow;
                int sub = below ? SubBasement : SubWall;
                if (i > 0 && y1 - y0 > BandHeight * 2)
                {
                    BlockShapes.Walls(mb, SubBand, outline, bands, y0, y0 + BandHeight);
                    BlockShapes.Walls(mb, sub, outline, bands, y0 + BandHeight, y1);
                }
                else BlockShapes.Walls(mb, sub, outline, bands, y0, y1);
            }
            BlockShapes.Ledges(mb, SubBand, bands);

            // 지붕 + 파라펫
            float parapet = top - slab;
            if (k.roof != null)
            {
                if (!BlockShapes.TryGable(mb, k, outline, SubWall, SubRoof, res.notes)) mb.Cap(SubRoof, outline, slab, up: true);
            }
            else if (parapet > 0.05f)
            {
                mb.Walls(SubBand, outline, slab, slab + BandHeight);          // 지붕 슬래브 끝선
                mb.Walls(SubWall, outline, slab + BandHeight, top);           // 파라펫 바깥면
                var inner = Polygon2D.Offset(outline, -ParapetThickness);
                // 폭이 파라펫 두께보다 좁은 목에서는 안쪽 점이 외곽선 밖으로 나간다 → 그 점은 외곽선에 붙인다(외곽선은 바꾸지 않음)
                int pinched = 0;
                for (int i = 0; i < inner.Count; i++)
                    if (!Polygon2D.Contains(outline, inner[i])) { inner[i] = outline[i]; pinched++; }
                if (pinched > 0) res.notes.Add($"{k.id}: 폭이 파라펫 두께({ParapetThickness} m)보다 좁은 곳의 꼭짓점 {pinched}개에서 파라펫 두께 0 (외곽선 확인 필요)");
                mb.Walls(SubWall, inner, slab, top, outward: false);          // 파라펫 안쪽면
                mb.Ring(SubBand, outline, inner, top, up: true);              // 파라펫 상단
                if (!mb.Cap(SubRoof, inner, slab, up: true))
                    if (!mb.Cap(SubRoof, outline, slab, up: true)) res.notes.Add($"{k.id}: 지붕 삼각분할 면적 불일치 (외곽선 확인 필요)");
            }
            else
            {
                if (!mb.Cap(SubRoof, outline, slab, up: true)) res.notes.Add($"{k.id}: 지붕 삼각분할 면적 불일치 (외곽선 확인 필요)");
            }

            // 기초 스커트: 지면에 서는 블록만, 블록 바닥보다 지면이 낮으면 지면 아래 0.5 m까지.
            // 옥탑 등 올라선 블록은 지면까지 내리지 않는다 (몸통의 구멍을 가리게 됨 → SupportCheck가 경고).
            float bottom = levels[0];
            if (!elevated && !float.IsInfinity(groundMin) && groundMin < bottom - 0.05f)
            {
                float skirt = groundMin - 0.5f;
                var exposed = mb.ExposedFrom; mb.ExposedFrom = null; // 기초 스커트는 지하 재질 그대로
                mb.Walls(SubBasement, outline, skirt, bottom);
                mb.ExposedFrom = exposed;
                res.notes.Add($"{k.id}: 블록 바닥 Y {bottom:0.0}보다 지면이 {bottom - groundMin:0.0} m 낮음 → 기초 스커트");
                bottom = skirt;
            }
            mb.Cap(SubBasement, outline, bottom, up: false);
            return true;
        }

        static string SafeId(string id) => string.IsNullOrEmpty(id) ? "block" : id.Replace('#', '_').Replace('/', '_').Replace(' ', '_');

        // ---------------------------------------------------------------- mesh bundle

        public static GeneratedMeshBundle LoadOrCreateBundle(string path)
        {
            var bundle = AssetDatabase.LoadAssetAtPath<GeneratedMeshBundle>(path);
            if (bundle == null)
            {
                bundle = ScriptableObject.CreateInstance<GeneratedMeshBundle>();
                bundle.generatorNote = "MakeSchool 생성기 출력. 직접 수정하지 말 것 (재생성 시 덮어씀).";
                AssetDatabase.CreateAsset(bundle, path);
            }
            return bundle;
        }

        /// <summary>
        /// Mesh API로 내용을 옮긴다. EditorUtility.CopySerialized는 메모리의 렌더·충돌 데이터를 갱신하지 않아,
        /// 같은 실행 안의 캡처와 레이캐스트가 예전 형상을 쓰게 된다.
        /// </summary>
        static void CopyMesh(Mesh from, Mesh to)
        {
            to.Clear();
            to.indexFormat = from.indexFormat;
            to.vertices = from.vertices; to.normals = from.normals; to.tangents = from.tangents; to.uv = from.uv;
            to.subMeshCount = from.subMeshCount;
            for (int i = 0; i < from.subMeshCount; i++) to.SetTriangles(from.GetTriangles(i), i, true);
            to.bounds = from.bounds;
        }

        /// <summary>
        /// 묶음의 메시를 바꾼다. 같은 이름의 기존 메시는 지우지 않고 내용만 덮어써 fileID를 유지한다.
        /// (지우고 새로 넣으면 fileID가 무작위로 바뀌어, 형상이 같아도 재생성할 때마다 LFS 파일과 프리팹이 모두 달라짐)
        /// root 아래에서 새 메시를 쓰던 MeshFilter·MeshCollider는 유지된 메시로 바꾼다.
        /// </summary>
        public static void ReplaceMeshes(GeneratedMeshBundle bundle, List<Mesh> meshes, GameObject root)
        {
            var old = new Dictionary<string, Mesh>();
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(AssetDatabase.GetAssetPath(bundle)))
                if (o is Mesh m && !old.TryAdd(m.name, m)) Object.DestroyImmediate(m, true);
            var kept = new Dictionary<Mesh, Mesh>();
            foreach (var m in meshes)
            {
                if (old.TryGetValue(m.name, out var e)) { CopyMesh(m, e); EditorUtility.SetDirty(e); old.Remove(m.name); kept[m] = e; }
                else AssetDatabase.AddObjectToAsset(m, bundle);
            }
            foreach (var m in old.Values) Object.DestroyImmediate(m, true); // 더는 만들지 않는 메시
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null && kept.TryGetValue(f.sharedMesh, out var e)) f.sharedMesh = e;
            foreach (var c in root.GetComponentsInChildren<MeshCollider>(true)) if (c.sharedMesh != null && kept.TryGetValue(c.sharedMesh, out var e)) c.sharedMesh = e;
            foreach (var m in kept.Keys) Object.DestroyImmediate(m);
            EditorUtility.SetDirty(bundle);
        }
    }
}
