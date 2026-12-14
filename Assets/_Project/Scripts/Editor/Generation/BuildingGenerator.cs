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
        /// <summary>28단계 규칙 b 기록: (건물, 출입구, 문 점, 문 바닥 Y, 문 앞 1.5 m 지면 Y, 만든 단 수, 자료 계단 id). 재생성마다 비운다.</summary>
        public static readonly List<(string code, int entrance, Vector2 door, float doorY, float groundY, int steps, string dataStair)> RuleB = new();

        public const float BandHeight = 0.30f;     // 층 구분선(슬래브 끝) 띠 높이
        public const float ParapetThickness = 0.25f;
        const int SubWall = 0, SubBand = 1, SubRoof = 2, SubBasement = 3;

        public class Result
        {
            public string code; public string prefabPath; public int triangles; public List<string> notes = new();
            /// <summary>LOD별 삼각형 수 (LOD0 = 매스 + 입면 공용 모듈, LOD1 = 매스 + 평면 입면, LOD2 = 매스만).</summary>
            public int lod0, lod1, lod2, facadeWalls, windows, modules, doors, canopies, recessed;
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
            GameObject lod1 = null, lod2 = null;
            var wallMats = new Dictionary<(string block, int edge), (Material frame, Material glass)>();
            var lods = new[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
            BuildingSigns.WallColors.Clear();
            var bWalls = plan?.walls.Where(w => w.building == b.code).ToList() ?? new List<FacadePlan.Wall>();
            var mats = new[] { GreyboxMaterials.Wall, GreyboxMaterials.FloorBand, GreyboxMaterials.Roof, GreyboxMaterials.Basement };
            var renderers = new List<Renderer>();
            var meshes = new List<Mesh>();
            var plinthSkip = new HashSet<(string, int)>(); var doorSpans = new List<(Vector2, float)>();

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
                    if (w.aboveBlock != null) w.minY = b.blocks.FirstOrDefault(x => x.id == w.aboveBlock)?.TopY ?? float.NegativeInfinity;
                    // 관측 벽이 추정(placeholder) 벽보다 우선
                    if (!found.TryGetValue(ei, out var had) || (had.zone == "face" && !w.estimated) || (had.estimated && !w.estimated)) found[ei] = w;
                }
                res.facadeWalls += found.Count;
                foreach (var kv in found) if (kv.Value.At(1).kind == FacadePlan.Kind.Curtain) plinthSkip.Add((k.id, kv.Key)); // 1층 커튼월 밑단엔 걸레받이 없음
                foreach (var bd in BlockShapes.Bands(k, outline, levels0(k, baseY), k.RoofSlabY, new List<string>()))
                    if (bd.inset > 0.05f && (bd.y0 <= k.groundFloorY + 0.5f || bd.pilotis)) foreach (int j in bd.sel) plinthSkip.Add((k.id, j)); // 물린 밑층 앞에 뜨지 않게
                var blockMats = new List<Material>(mats);
                var edgeSub = new Dictionary<int, int>();
                foreach (var kv in found)
                {
                    var c = FacadeConfig.Pick(kv.Value.colorKey, "wall");
                    if (c == null) continue;
                    // 구역 material 글에 재질 키워드(석재·노출콘크리트)가 있으면 그 표면 텍스처를 팔레트 색으로 틴트해 붙인다
                    // 25단계: P0 면별 재질(facade_materials.json) → 없으면 구역 material 글 키워드 → 기본값(도장 콘크리트, 추정)
                    string tk = SurfaceTextures.ForWall(kv.Value.building, kv.Value.face, kv.Value.material);
                    string mn = "Fa_" + ColorUtility.ToHtmlStringRGB(c.Value) + (tk != null ? "_" + tk : "");
                    int si = blockMats.FindIndex(x => x.name == "Greybox_" + mn);
                    if (si < 0) { blockMats.Add(GreyboxMaterials.Get(mn, c.Value, 0.1f, tk)); si = blockMats.Count - 1; }
                    edgeSub[kv.Key] = si; BuildingSigns.WallColors[(k.id, kv.Key)] = c.Value;
                }
                // 25단계: 입면 구역이 없는 변도 방위(바깥 법선 → N/E/S/W)로 P0 면별 재질을 찾아 붙인다(색은 그레이박스 벽 회색 그대로)
                if (!edgeSub.ContainsKey(-2))
                    for (int i = 0; i < outline.Count; i++)
                    {
                        if (edgeSub.ContainsKey(i)) continue;
                        Vector2 ea = outline[i], eb = outline[(i + 1) % outline.Count]; if ((eb - ea).magnitude < 0.3f) continue;
                        var on = Polygon2D.OutwardNormal(ea, eb); if (Polygon2D.SignedArea(outline) < 0) on = -on;
                        string face = SurfaceTextures.Compass(on);
                        if (SurfaceTextures.FaceData(b.code, face) is not { } fd) continue;
                        string mn = "Wall_" + fd.kind;
                        int si = blockMats.FindIndex(x => x.name == "Greybox_" + mn);
                        if (si < 0) { blockMats.Add(GreyboxMaterials.Get(mn, new Color(0.78f, 0.78f, 0.76f), 0.1f, fd.kind)); si = blockMats.Count - 1; }
                        edgeSub[i] = si;
                    }
                var mb = new MeshBuilder(blockMats.Count) { origin = pivot };
                // 25단계: 들인 창 자리는 매스 벽에 개구부를 뚫는다 (옆면 = 벽 재질, 깊이 window_recess_m)
                var recessed = ExteriorModules(k, plan).Where(Recessed).ToList();
                if (recessed.Count > 0) { mb.RevealDepth = FacadeModules.D.recess; mb.Holes = (p, q) => HolesOn(recessed, p, q); res.recessed += recessed.Count; }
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
                var colMesh = mb.ColliderWithFills(mesh); if (colMesh != mesh) meshes.Add(colMesh); // 창 개구부는 충돌체에서 막아 둠
                go.AddComponent<MeshCollider>().sharedMesh = colMesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                renderers.Add(mr);
                lods[0].Add(mr); lods[1].Add(mr);

                // LOD0 입면 (창·커튼월)
                if (found.Values.Any(w => w.kind != FacadePlan.Kind.None || w.bands.Any(r => r.kind != FacadePlan.Kind.None)))
                {
                    var fMats = new List<Material>(); var fSub = new Dictionary<string, int>();
                    int Sub(Color c, float smooth) { string n = "Fa_" + ColorUtility.ToHtmlStringRGB(c) + (smooth > 0.5f ? "_glass" : ""); if (!fSub.TryGetValue(n, out int i)) { var gm = GreyboxMaterials.Get(n, c, smooth); if (smooth > 0.5f) Glass(gm); fMats.Add(gm); i = fSub[n] = fMats.Count - 1; } return i; }
                    float gs = FacadeConfig.D("glass_smoothness");
                    var subs = found.ToDictionary(kv => kv.Key, kv => (g: Sub(FacadeConfig.Pick(kv.Value.colorKey, "glass") ?? FacadeConfig.DefaultGlass, gs), f: Sub(FacadeConfig.Pick(kv.Value.colorKey, "frame") ?? FacadeConfig.DefaultFrame, 0.2f)));
                    var fm = new MeshBuilder(fMats.Count) { origin = pivot };
                    var bands = BlockShapes.Bands(k, outline, levels0(k, baseY), k.RoofSlabY, new List<string>());
                    var levels = k.FloorLevels();
                    Transform modParent = null; int idx = 0;
                    void Modules(FacadeBuilder fb, int edgeKey, FacadePlan.Wall w)
                    {
                        var m2 = new[] { fMats[subs[edgeKey].f], fMats[subs[edgeKey].g] };
                        foreach (var p in fb.modules)
                        {
                            if (modParent == null) { modParent = new GameObject(SafeId(k.id) + "_Modules").transform; modParent.SetParent(lod0.transform, false); }
                            float w0 = p.s1 - p.s0, h0 = p.y1 - p.y0;
                            bool rc = Recessed(p);
                            var mesh = p.kind == FacadePlan.Kind.Curtain ? FacadeModules.Curtain(w0, h0, p.cols, p.curve) : rc ? FacadeModules.RecessedWindow(w0, h0, p.cols) : FacadeModules.Window(w0, h0, p.cols, !p.curve);
                            string fl = FloorName(k, k.floorsBelow + p.floor - 1);
                            var go = FacadeModules.PlaceOnWall(modParent, pivot, mesh, m2, p.a, p.b, p.s0, p.s1, p.y0, p.inset + (rc ? FacadeModules.D.recess : 0), new MakeSchool.Buildings.FacadeModule
                            {
                                kind = p.kind == FacadePlan.Kind.Curtain ? "curtain" : "window", blockId = k.id, floor = fl, edge = edgeKey, s = p.s0, width = w0, height = h0,
                                basis = w.estimated ? $"추정 면 {w.building}/{w.face}: {w.why}" : $"관측 면 {w.building}/{w.face}/{w.zone}: {w.why}",
                            }, $"{(p.kind == FacadePlan.Kind.Curtain ? "Curtain" : "Window")}_F{fl}_{idx++}");
                            int t = mesh.triangles.Length / 3; res.lod0 += t; res.triangles += t; res.modules++;
                        }
                    }
                    foreach (var kv in found)
                    {
                        var fb = new FacadeBuilder(fm, subs[kv.Key].g, subs[kv.Key].f);
                        if (terrain != null && !SupportCheck.IsElevated(b, k)) fb.Ground = (p, q) => GroundAlong(terrain, p, q);
                        if (kv.Key == -2)
                            for (int i = 0; i < outline.Count; i++) fb.Wall(k, kv.Value, outline[i], outline[(i + 1) % outline.Count], y => 0, res.notes, true);
                        else
                        {
                            int ei = kv.Key;
                            fb.SkipAt = y => bands.Any(bd => bd.pilotis && bd.sel.Contains(ei) && y > bd.y0 && y < bd.y1);
                            fb.Wall(k, kv.Value, outline[ei], outline[(ei + 1) % outline.Count],
                                y => bands.Where(bd => bd.sel.Contains(ei) && y > bd.y0 && y < bd.y1).Select(bd => bd.inset).DefaultIfEmpty(0).Max(), res.notes);
                        }
                        res.windows += fb.windows;
                        Modules(fb, kv.Key, kv.Value);
                    }
                    // 블록의 모듈 인스턴스를 재질별로 합친 메시 하나로 그린다(정적 배칭만으로는 인스턴스마다 draw call이 남음)
                    if (modParent != null)
                    {
                        var mmr = FacadeModules.Merge(modParent, $"{b.code}_{SafeId(k.id)}_Modules");
                        meshes.Add(mmr.GetComponent<MeshFilter>().sharedMesh); lods[0].Add(mmr);
                    }
                    foreach (var kv in found) wallMats[(k.id, kv.Key)] = (fMats[subs[kv.Key].f], fMats[subs[kv.Key].g]);
                    // LOD1: 기존 평면 입면 (유리판 + 얇은 테두리)
                    if (fm.TriangleCount > 0)
                    {
                        if (lod1 == null) { lod1 = new GameObject("LOD1"); lod1.transform.SetParent(root.transform, false); }
                        var fmesh = fm.ToMesh($"{b.code}_{SafeId(k.id)}_Facade"); meshes.Add(fmesh);
                        var fgo = new GameObject(SafeId(k.id) + "_Facade"); fgo.transform.SetParent(lod1.transform, false);
                        fgo.AddComponent<MeshFilter>().sharedMesh = fmesh;
                        var fr = fgo.AddComponent<MeshRenderer>(); fr.sharedMaterials = fMats.ToArray();
                        GameObjectUtility.SetStaticEditorFlags(fgo, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                        lods[1].Add(fr); res.lod1 += fm.TriangleCount;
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

            Doors(b, pivot, lod0.transform, lods, wallMats, bWalls, res, terrain, meshes, doorSpans);
            var fms = new[] { "N", "E", "S", "W" }.Select(f => (f, d: SurfaceTextures.FaceData(b.code, f))).Where(x => x.d != null).ToList();
            if (fms.Count > 0) res.notes.Add("외벽 재질(P0 facade_materials 50474dd): " + string.Join(", ", fms.Select(x => $"{x.f} {x.d.Value.material}→{x.d.Value.kind}({x.d.Value.status})")));

            // 22단계 외관 디테일(추정): 옥탑 문·환기구, 지붕 설비, 걸레받이 → 메시 하나(LOD0)
            {
                var dn = new BuildingDetails.Counts(); var dmb = new MeshBuilder(3) { origin = pivot };
                BuildingDetails.Roof(dmb, b, dn, res.notes);
                BuildingDetails.Plinth(dmb, b, terrain, plinthSkip, doorSpans, dn);
                if (dmb.TriangleCount > 0)
                {
                    var dmesh = dmb.ToMesh($"{b.code}_Details"); meshes.Add(dmesh);
                    var dgo = new GameObject("Details"); dgo.transform.SetParent(lod0.transform, false);
                    dgo.AddComponent<MeshFilter>().sharedMesh = dmesh;
                    var dr = dgo.AddComponent<MeshRenderer>(); dr.sharedMaterials = BuildingDetails.Materials();
                    GameObjectUtility.SetStaticEditorFlags(dgo, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                    lods[0].Add(dr); res.lod0 += dmb.TriangleCount; res.triangles += dmb.TriangleCount;
                    res.notes.Add($"외관 디테일(추정): 파라펫 캡 {dn.coping}블록, 옥탑 문 {dn.roofDoors}, 환기구 {dn.vents}, 실외기 {dn.acUnits}대, 물탱크 {dn.tanks}, 걸레받이 약 {dn.plinthM} m");
                }
            }

            // 22단계 건물명 간판(signage.json 자리 + 공식 명칭, 정적 글꼴 아틀라스)
            BuildingSigns.Place(b, pivot, lod0.transform, lods, meshes, res.notes);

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

            FakeInteriors(root, b, res);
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

        /// <summary>블록 k에 외관 생성기가 놓는 창·커튼월 모듈 배치(물린 층 inset 포함). 실내 창 깊이 검사에 쓴다.</summary>
        public static List<FacadeBuilder.Placement> ExteriorModules(BlockSpec k, FacadePlan plan)
        {
            var res = new List<FacadeBuilder.Placement>();
            var outline = Polygon2D.Clean(k.Outline()); if (outline.Count < 3 || plan == null) return res;
            var found = new Dictionary<int, FacadePlan.Wall>();
            foreach (var w in plan.walls.Where(w => w.blockId == k.id))
            {
                int ei = FacadePlan.Resolve(w, k, outline, out _); if (ei == -1) continue;
                if (!found.TryGetValue(ei, out var had) || (had.zone == "face" && !w.estimated) || (had.estimated && !w.estimated)) found[ei] = w;
            }
            var bands = BlockShapes.Bands(k, outline, levels0(k, k.BottomY), k.RoofSlabY, new List<string>());
            foreach (var kv in found)
            {
                var fb = new FacadeBuilder(new MeshBuilder(2), 0, 1);
                if (kv.Key == -2) for (int i = 0; i < outline.Count; i++) fb.Wall(k, kv.Value, outline[i], outline[(i + 1) % outline.Count], y => 0, new List<string>(), true);
                else { int ei = kv.Key; fb.SkipAt = y => bands.Any(bd => bd.pilotis && bd.sel.Contains(ei) && y > bd.y0 && y < bd.y1); fb.Wall(k, kv.Value, outline[ei], outline[(ei + 1) % outline.Count], y => bands.Where(bd => bd.sel.Contains(ei) && y > bd.y0 && y < bd.y1).Select(bd => bd.inset).DefaultIfEmpty(0).Max(), new List<string>()); }
                res.AddRange(fb.modules);
            }
            return res;
        }

        /// <summary>
        /// 25단계: 벽에 개구부를 뚫고 window_recess_m 안쪽에 두는 창인지. 커튼월·곡면 조각·물린 층(inset)의 창과,
        /// 개구부(유리 + 테두리)가 변 끝 0.05 m 안에 닿는 창(모서리를 뚫게 됨)은 예전처럼 벽면에 붙인다.
        /// </summary>
        public static bool Recessed(FacadeBuilder.Placement p)
        {
            var d = FacadeModules.D; if (d.recess <= 0) return false;
            float len = (p.b - p.a).magnitude;
            return p.kind != FacadePlan.Kind.Curtain && !p.curve && p.inset < 0.01f && p.s0 - d.winFrame > 0.05f && p.s1 + d.winFrame < len - 0.05f;
        }

        /// <summary>들인 창의 개구부 사각형(유리 + 둘레 winFrame). 변 p→q 기준 거리(x, y)와 높이(z, w).</summary>
        public static List<Vector4> HolesOn(List<FacadeBuilder.Placement> ps, Vector2 p, Vector2 q)
        {
            var r = new List<Vector4>(); float len = (q - p).magnitude, f = FacadeModules.D.winFrame;
            foreach (var x in ps)
            {
                bool same = (x.a - p).sqrMagnitude < 1e-6f && (x.b - q).sqrMagnitude < 1e-6f, rev = (x.a - q).sqrMagnitude < 1e-6f && (x.b - p).sqrMagnitude < 1e-6f;
                if (!same && !rev) continue;
                float s0 = x.s0 - f, s1 = x.s1 + f;
                if (rev) (s0, s1) = (len - s1, len - s0);
                r.Add(new Vector4(s0, s1, x.y0 - f, x.y1 + f));
            }
            return r;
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

        static string FloorName(BlockSpec k, int levelIndex) { int f = levelIndex - k.floorsBelow; return f < 0 ? "B" + (-f) : (f + 1).ToString(); }

        /// <summary>
        /// 출입구 문(공용 모듈)과 캐노피. 출입구가 지상 블록 벽 2.5 m 안에 있을 때만 그 벽에 둔다(후보 출입구 제외).
        /// 문 종류: 출입구 메모나 그 벽 관측 구역의 entrance 문장에 "유리"가 있으면 유리문, "철문"이면 철문, 둘 다 없으면 두지 않는다.
        /// 캐노피: 출입구 메모에 "캐노피"가 있거나, 그 벽 구역 문장에 "캐노피 출입구"가 있고 다른 문을 가리키는 말(왼쪽·오른쪽·옆)이 없을 때만.
        /// 문 폭·높이는 interior_defaults의 출입구 값(실내 개구부와 같음), 캐노피 치수는 facade_defaults(추정(임시)).
        /// </summary>
        static void Doors(BuildingSpec b, Vector3 pivot, Transform lod0, List<Renderer>[] lods, Dictionary<(string, int), (Material frame, Material glass)> wallMats, List<FacadePlan.Wall> bWalls, Result res, TerrainModel terrain, List<Mesh> meshes, List<(Vector2, float)> doorSpans)
        {
            var ic = InteriorGenerator.Cfg.Load(); var d = FacadeModules.D;
            Transform parent = null; int idx = 0;
            for (int i = 0; i < b.entrances.Count; i++)
            {
                var e = b.entrances[i];
                if (e.IsCandidate) continue;
                if (e.IsVehicle) { res.notes.Add($"문: 출입구 {i} ({e.pos.x:0.0}, {e.pos.y:0.0})는 차량 출입구(use: {e.use}) → 보행 문 없음, 주차장 개구부는 StreetFeatures"); continue; }
                // door_*(P0)가 있으면 그 블록 벽 위 문 점을 쓴다. 없으면 출입구 점에서 2.5 m 안의 가장 가까운 블록 벽
                var ep = e.DoorPoint;
                var near = b.blocks.Where(k => !SupportCheck.IsElevated(b, k) && k.Outline().Count >= 3 && (!e.HasDoor || k.id == e.doorBlock))
                    .Select(k => (k, o: Polygon2D.Clean(k.Outline()))).Select(x => (x.k, x.o, dist: Polygon2D.DistanceToEdges(x.o, ep))).OrderBy(x => x.dist).FirstOrDefault();
                string tag = $"출입구 {i} ({e.pos.x:0.0}, {e.pos.y:0.0})" + (e.HasDoor ? $" 문 점 ({ep.x:0.0}, {ep.y:0.0}, door_*)" : "");
                if (near.k == null || near.dist > 2.5f) { res.notes.Add($"문: {tag}는 블록 벽에서 {(near.k == null ? float.NaN : near.dist):0.0} m → 문 위치 미확보, 문 없음"); continue; }
                var (k, o, _) = near;
                // 다른 블록과 맞닿은 변(바깥 0.3 m가 다른 블록 안)에는 문을 두지 않는다 (실내 진입 규칙과 같음)
                var others = b.blocks.Where(x => x != k && !SupportCheck.IsElevated(b, x) && x.Outline().Count >= 3).Select(x => x.Outline()).ToList();
                var free = Enumerable.Range(0, o.Count).Where(j => { Vector2 p0 = o[j], p1 = o[(j + 1) % o.Count]; var mid = (p0 + p1) / 2 + Polygon2D.OutwardNormal(p0, p1) * 0.3f; return !others.Any(x => Polygon2D.Contains(x, mid)); }).ToList();
                if (free.Count == 0) { res.notes.Add($"문: {tag} {k.id}: 다른 블록과 맞닿지 않은 벽이 없음 → 문 없음"); continue; }
                int ei = free.OrderBy(j => Polygon2D.DistanceToSegment(ep, o[j], o[(j + 1) % o.Count])).First();
                Vector2 a = o[ei], bb = o[(ei + 1) % o.Count]; float len = (bb - a).magnitude;
                int edgeKey = k.shape == "cylinder" ? -2 : ei;
                if (k.shape == "cylinder")
                {
                    // 원통: 출입구 쪽 접선 위에 문을 둔다 (중심 = 외곽선 중심, 반지름 = 꼭짓점까지 평균)
                    var cc = Polygon2D.Centroid(o); float rr = o.Average(q => (q - cc).magnitude);
                    var rd = (ep - cc).normalized; var tg = new Vector2(-rd.y, rd.x); var on = cc + rd * rr; float hw = ic.entranceW / 2 + d.frame + 0.1f;
                    if (Vector2.Dot(Polygon2D.OutwardNormal(on - tg, on + tg), rd) > 0) { a = on - tg * hw; bb = on + tg * hw; } else { a = on + tg * hw; bb = on - tg * hw; }
                    len = 2 * hw;
                }
                // 문 바닥 = 데이터의 문 층, 없으면 지면과 한 단(0.35 m) 안의 층
                var lv = k.FloorLevels(); int li = -1;
                string efloor = e.HasDoor && !string.IsNullOrEmpty(e.doorFloor) ? e.doorFloor : e.floor; float eg = e.HasDoor && !float.IsNaN(e.doorFloorY) ? e.doorFloorY : e.groundY;
                if (!string.IsNullOrEmpty(efloor)) li = Enumerable.Range(0, lv.Count).Where(j => { string n = FloorName(k, j); return (n.StartsWith("B") ? n : n + "F") == efloor; }).DefaultIfEmpty(-1).First();
                if (li < 0 && !float.IsNaN(eg)) { int j = Enumerable.Range(0, lv.Count).OrderBy(x => Mathf.Abs(lv[x] - eg)).First(); if (Mathf.Abs(lv[j] - eg) <= 0.35f) li = j; }
                if (li < 0) { res.notes.Add($"문: {tag} {k.id}: 문 층 미확보(지면과 한 단 안의 층 없음) → 문 없음"); continue; }
                float w = ic.entranceW, h = ic.entranceH;
                // 30단계(브레인 A안): door_floor_y가 문 층 바닥보다 0.1~1.05 m 높으면 문턱만 그 높이로 올리고(층 바닥은 그대로),
                // 문 안쪽에 실내 단차 계단(단 InnerRiser, 디딤 InnerTread, 참 InnerLanding, 난간)을 둔다. 단차·위치·치수 모두 추정
                float sill = lv[li], innerDrop = 0;
                if (e.HasDoor && !float.IsNaN(e.doorFloorY) && e.doorFloorY - lv[li] > 0.1f && e.doorFloorY - lv[li] <= 1.05f) { sill = e.doorFloorY; innerDrop = sill - lv[li]; }
                if (len < w + 2 * d.frame + 0.1f) { res.notes.Add($"문: {tag} {k.id} 변 {ei} 길이 {len:0.0} m가 문 폭보다 짧음 → 문 없음"); continue; }
                float sc = Mathf.Clamp(Vector2.Dot(ep - a, (bb - a) / len), w / 2 + d.frame, len - w / 2 - d.frame);
                // 문 앞 외부 계단(추정): 28단계 규칙 b — 문이 놓이는 모든 출입구에서 문 바닥이 문 앞 지면보다 approach_min_rise_m(0.1 m) 넘게 높을 때.
                // outdoor_stairs 자료의 계단 끝이 문 앞 3 m 안이고 그 끝 높이가 문 바닥과 0.3 m 안이면 그 자료를 우선(문 앞 계단을 만들지 않음)
                {
                    Vector2 dc = a + (bb - a) / len * sc, on = Polygon2D.OutwardNormal(a, bb);
                    if (k.shape == "cylinder") on = (dc - Polygon2D.Centroid(o)).normalized;
                    var dataStair = terrain?.stairs.FirstOrDefault(s => !s.id.StartsWith("rule_c/") && ((s.a - dc).magnitude < 3f && Mathf.Abs(s.ya - sill) < 0.3f || (s.b - dc).magnitude < 3f && Mathf.Abs(s.yb - sill) < 0.3f));
                    var ap = dataStair != null ? null : EntranceApproach.Make(b, i, dc, on, sill, terrain, w + 2 * FacadeConfig.D("approach_side_m"), o);
                    float g0 = terrain != null ? terrain.SurfaceHeight(dc.x + on.x * 1.5f, dc.y + on.y * 1.5f) : float.NaN;
                    if (dataStair != null) res.notes.Add($"{tag}: 문 앞 계단 = outdoor_stairs 자료 {dataStair.id}(규칙 b, 자료 우선)");
                    else if (ap == null && sill - g0 < -0.1f) res.notes.Add($"{tag}: 규칙 b 확인 필요 — 문 앞 지면 Y {g0:0.00}가 문 바닥 {sill:0.00}보다 {g0 - sill:0.00} m 높음(내려가는 계단 자료 없음)");
                    RuleB.Add((b.code, i, dc, sill, g0, ap?.steps ?? 0, dataStair?.id));
                    if (ap != null)
                    {
                        if (parent == null) { parent = new GameObject("Doors").transform; parent.SetParent(lod0, false); }
                        EntranceApproach.Place(ap, parent, pivot, meshes, i); if (e.HasDoor || !EntranceApproach.Last.ContainsKey(b.code)) EntranceApproach.Last[b.code] = ap;
                        lods[0].AddRange(parent.Find($"Approach_{i}").GetComponentsInChildren<Renderer>());
                        res.notes.Add($"{tag}: {ap.note}");
                    }
                    if (innerDrop > 0)
                    {
                        int st = Mathf.Max(1, Mathf.RoundToInt(innerDrop / InnerRiser));
                        var ip = new EntranceApproach.Plan
                        {
                            code = b.code, blockId = e.doorBlock, entrance = InnerIdx + i, door = dc, n = -on, dir = -on, top = dc - on * InnerLanding, doorY = sill, footY = lv[li],
                            steps = st, riser = innerDrop / st, tread = InnerTread, landing = InnerLanding, run = st * InnerTread, width = w + 2 * d.frame + 0.4f,
                        };
                        ip.foot = ip.top + ip.dir * ip.run; ip.start = ip.foot + ip.dir * 1f; ip.startY = lv[li];
                        ip.note = $"문 안쪽 실내 단차 계단(30단계 A안, 추정): 문턱 Y {sill:0.00}(door_floor_y) → {FloorName(k, li)}층 바닥 {lv[li]:0.00}, {st}단(단 {ip.riser:0.000} m, 디딤 {InnerTread:0.00} m), 문 안 참 {InnerLanding:0.0} m, 양옆 난간. 단차·위치·치수 모두 추정";
                        if (parent == null) { parent = new GameObject("Doors").transform; parent.SetParent(lod0, false); }
                        EntranceApproach.Place(ip, parent, pivot, meshes, InnerIdx + i);
                        lods[0].AddRange(parent.Find($"Approach_{InnerIdx + i}").GetComponentsInChildren<Renderer>());
                        res.notes.Add($"{tag}: {ip.note}");
                    }
                }
                var zone = bWalls.FirstOrDefault(w => w.blockId == k.id && FacadePlan.Resolve(w, k, o, out _) == edgeKey && !string.IsNullOrEmpty(w.entrance));
                string text = (e.note ?? "") + " " + (e.doorBasis ?? "") + " / " + (zone?.entrance ?? "");
                bool glass = text.Contains("유리"), steel = text.Contains("철문"), guessed = false;
                if (!glass && !steel) { glass = true; guessed = true; res.notes.Add($"문: {tag} {k.id} 변 {ei}: 문 종류 자료 없음(메모·구역 문장에 유리/철문 없음) → 유리문(추정)"); } // 22단계
                (Material frame, Material glass) mats = wallMats.TryGetValue((k.id, edgeKey), out var wm) ? wm : (GreyboxMaterials.Get("Fa_" + ColorUtility.ToHtmlStringRGB(FacadeConfig.DefaultFrame), FacadeConfig.DefaultFrame, 0.2f), Glass(GreyboxMaterials.Get("Fa_" + ColorUtility.ToHtmlStringRGB(FacadeConfig.DefaultGlass) + "_glass", FacadeConfig.DefaultGlass, FacadeConfig.D("glass_smoothness"))));
                if (parent == null) { parent = new GameObject("Doors").transform; parent.SetParent(lod0, false); }
                string fl = FloorName(k, li), why = guessed ? $"{tag}: 추정(문 종류 자료 없음 → 유리문)" : $"{tag}: \"{(glass ? "유리" : "철문")}\" ({(text.IndexOf(glass ? "유리" : "철문") < (e.note ?? "").Length ? "출입구 메모" : text.IndexOf(glass ? "유리" : "철문") < (e.note ?? "").Length + 1 + (e.doorBasis ?? "").Length ? "문 위치 근거(door_basis)" : $"관측 구역 {zone.face}/{zone.zone} 문장")})";
                var dm = FacadeModules.Door(w, h, glass);
                var go = FacadeModules.PlaceOnWall(parent, pivot, dm, new[] { mats.frame, mats.glass }, a, bb, sc - w / 2, sc + w / 2, sill, 0,
                    new MakeSchool.Buildings.FacadeModule { kind = glass ? "door_glass" : "door_steel", blockId = k.id, floor = fl, edge = edgeKey, s = sc - w / 2, width = w, height = h, basis = why + ", 폭·높이는 실내 출입구 값(추정(임시))" }, $"Door_{i}_{idx++}");
                lods[0].Add(go.GetComponent<MeshRenderer>()); res.doors++; res.lod0 += dm.triangles.Length / 3;
                res.notes.Add($"문: {tag} → {k.id} 변 {ei} {fl}층 {(glass ? "유리문" : "철문")} — {why}");
                doorSpans.Add((a + (bb - a) / len * sc, w / 2 + d.frame));
                bool canopy = (e.note ?? "").Contains("캐노피") || (e.doorBasis ?? "").Contains("캐노피") || zone != null && zone.entrance.Contains("캐노피 출입구") && !new[] { "왼쪽", "오른쪽", "옆" }.Any(zone.entrance.Contains);
                string cBasis = canopy ? $"{tag}: 데이터 문장에 캐노피. 크기·높이는 추정(임시)" : $"{tag}: 추정(캐노피 자료 없음 → 모든 출입구에 둠, 22단계). 크기·높이는 추정(임시)";
                float cw = w + 2 * d.frame + 2 * d.canopySide;
                var cm = FacadeModules.Canopy(cw, d.canopyDepth, d.canopyThick);
                var cgo = FacadeModules.PlaceOnWall(parent, pivot, cm, new[] { mats.frame }, a, bb, sc - cw / 2, sc + cw / 2, sill + h + d.frame + d.canopyGap, 0,
                    new MakeSchool.Buildings.FacadeModule { kind = "canopy", blockId = k.id, floor = fl, edge = edgeKey, s = sc - cw / 2, width = cw, height = d.canopyThick, basis = cBasis }, $"Canopy_{i}");
                lods[0].Add(cgo.GetComponent<MeshRenderer>()); res.canopies++; res.lod0 += cm.triangles.Length / 3;
                res.notes.Add($"캐노피: {tag} → {k.id} 변 {ei} 문 위 (폭 {cw:0.00} m, 깊이 {d.canopyDepth:0.00} m, {(canopy ? "데이터" : "추정")})");
            }
        }

        /// <summary>30단계 실내 단차 계단(추정, 브레인 A안): 단 높이·디딤·문 안 참 깊이. InnerIdx = 계단 오브젝트 번호(문 앞 계단과 겹치지 않게).</summary>
        const float InnerRiser = 0.175f, InnerTread = 0.30f, InnerLanding = 1.0f; const int InnerIdx = 100;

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

        /// <summary>
        /// 24단계: 창 유리(이름 끝 "_glass", 문 모듈 제외)를 가짜 실내 재질로 바꾸고, 실내가 로드되면 되돌릴 수 있게 WindowInteriorSwap에 짝을 적는다.
        /// 방 높이 = 주 블록(지상, 면적 최대) 층고, 바닥 기준 = 그 블록 1층 바닥. 다른 블록은 층고가 달라도 같은 값(추정).
        /// </summary>
        static void FakeInteriors(GameObject root, BuildingSpec b, Result res)
        {
            var main = b.blocks.Where(k => !SupportCheck.IsElevated(b, k) && k.floorsAbove > 0 && !float.IsNaN(k.groundFloorY)).OrderByDescending(k => Polygon2D.Area(k.Outline())).FirstOrDefault();
            if (main == null) return;
            var lv = main.FloorLevels().Where(y => y >= main.groundFloorY - 0.01f).ToList();
            float fh = lv.Count >= 2 ? lv[1] - lv[0] : main.floorHeight;
            if (float.IsNaN(fh) || fh < 2.4f) fh = 3.6f;
            string dir = ProjectPaths.Root + "/Shared/WindowInterior"; ProjectPaths.EnsureFolder(dir);
            var shader = Shader.Find("MakeSchool/WindowInterior"); if (shader == null) { res.notes.Add("경고: WindowInterior 셰이더 없음"); return; }
            var pairs = new Dictionary<Material, Material>(); int seed = 0; foreach (char ch in b.code) seed = seed * 31 + ch;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var fm = r.GetComponentInParent<MakeSchool.Buildings.FacadeModule>();
                if (fm != null && fm.kind != null && fm.kind.StartsWith("door")) continue;
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i]; if (m == null || !m.name.EndsWith("_glass")) continue;
                    if (!pairs.TryGetValue(m, out var f))
                    {
                        string path = $"{dir}/WI_{m.name}_{b.code}.mat";
                        f = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (f == null) { f = new Material(shader); AssetDatabase.CreateAsset(f, path); }
                        f.shader = shader;
                        f.SetColor("_BaseColor", m.GetColor("_BaseColor")); f.SetFloat("_FloorBase", main.groundFloorY); f.SetFloat("_FloorH", fh);
                        f.SetFloat("_RoomW", FacadeConfig.D("window_interior_room_w_m")); f.SetFloat("_RoomD", FacadeConfig.D("window_interior_room_d_m"));
                        f.SetFloat("_Dim", FacadeConfig.D("window_interior_brightness")); f.SetFloat("_LightOn", FacadeConfig.D("window_interior_lit_ratio"));
                        f.SetFloat("_Blind", FacadeConfig.D("window_interior_blind_max")); f.SetFloat("_Seed", (seed & 0xffff) * 0.013f);
                        EditorUtility.SetDirty(f); pairs[m] = f;
                    }
                    ms[i] = f; ch = true;
                }
                if (ch) r.sharedMaterials = ms;
            }
            if (pairs.Count == 0) return;
            var sw = root.AddComponent<MakeSchool.Buildings.WindowInteriorSwap>();
            sw.code = b.code; sw.fake = pairs.Values.ToArray(); sw.plain = pairs.Keys.ToArray();
            res.notes.Add($"창 안쪽 가짜 실내(추정): 유리 재질 {pairs.Count}종, 방 높이 {fh:0.00} m(주 블록 {main.id} 층고), 바닥 기준 {main.groundFloorY:0.00}");
        }

        /// <summary>23단계 창 유리: 금속성(glass_metallic)을 조금 줘 하늘·반사 프로브가 더 비치게(추정(임시)). 실내 투과는 투명 정렬·과다 그리기 비용으로 생략.</summary>
        static Material Glass(Material m)
        {
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", FacadeConfig.D("glass_metallic"));
            m.SetFloat("_EnvironmentReflections", 1f); m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetShaderPassEnabled("ShadowCaster", false); // 25단계: 창으로 햇빛이 들게 유리는 그림자를 드리우지 않음
            EditorUtility.SetDirty(m); return m;
        }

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
        public static void CopyMesh(Mesh from, Mesh to)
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
