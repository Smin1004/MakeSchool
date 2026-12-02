using System.Collections.Generic;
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
        }

        public static List<Result> GenerateAll(CampusModel model, TerrainModel terrain)
        {
            var results = new List<Result>();
            try
            {
                for (int i = 0; i < model.buildings.Count; i++)
                {
                    var b = model.buildings[i];
                    EditorUtility.DisplayProgressBar("MakeSchool", $"건물 생성 {b.code}", (float)i / model.buildings.Count);
                    results.Add(Generate(b, terrain));
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            AssetDatabase.SaveAssets();
            return results;
        }

        public static Result Generate(BuildingSpec b, TerrainModel terrain)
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
            var mats = new[] { GreyboxMaterials.Wall, GreyboxMaterials.FloorBand, GreyboxMaterials.Roof, GreyboxMaterials.Basement };
            var renderers = new List<Renderer>();
            var meshes = new List<Mesh>();

            foreach (var k in b.blocks)
            {
                var outline = Polygon2D.Clean(k.Outline());
                if (outline.Count < 3) { res.notes.Add($"{k.id}: 외곽선 없음 → 건너뜀"); continue; }
                float baseY = SupportBase(b, k, out string supportNote);
                if (supportNote != null) res.notes.Add(supportNote);
                float groundMin = GroundMin(k, outline, terrain);
                var mb = new MeshBuilder(4) { origin = pivot };
                if (!BuildBlock(mb, k, outline, baseY, groundMin, SupportCheck.IsElevated(b, k), res)) continue;

                var mesh = mb.ToMesh($"{b.code}_{SafeId(k.id)}");
                meshes.Add(mesh);
                res.triangles += mb.TriangleCount;

                var go = new GameObject(SafeId(k.id));
                go.transform.SetParent(lod0.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                renderers.Add(mr);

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
                    float y = float.IsNaN(e.groundY) ? pivotY : e.groundY;
                    var eg = new GameObject($"Entrance_{i}");
                    eg.transform.SetParent(eRoot.transform, false);
                    eg.transform.position = new Vector3(e.pos.x, y, e.pos.y);
                }
            }

            if (renderers.Count > 0)
            {
                var lg = root.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.01f, renderers.ToArray()) });
                lg.RecalculateBounds();
            }
            else res.notes.Add("매스 없음 (마커만)");

            ReplaceMeshes(bundle, meshes);
            var sb = new StringBuilder();
            sb.Append($"schema={b.schema}, blocks={b.blocks.Count}, tris={res.triangles}");
            info.generatedFrom = sb.ToString();

            PrefabUtility.SaveAsPrefabAsset(root, res.prefabPath);
            Object.DestroyImmediate(root);
            return res;
        }

        /// <summary>
        /// 옥탑·계단실처럼 다른 블록 지붕 위에 선 블록: 데이터의 ground_floor_y는 아래 블록 top_y(파라펫 상단)이므로
        /// 파라펫 안쪽 지붕 슬래브까지 벽을 내린다 (안 그러면 파라펫 높이만큼 떠 보임).
        /// </summary>
        static float SupportBase(BuildingSpec b, BlockSpec k, out string note)
        {
            note = null;
            float baseY = k.BottomY;
            if (k.floorsBelow > 0) return baseY;
            if (!SupportCheck.IsElevated(b, k)) return baseY;
            float bestSlab = float.NaN;
            var c = Polygon2D.Centroid(k.Outline());
            foreach (var o in SupportCheck.Supporters(b, k))
            {
                // supported_by가 없으면 높이만 같은 떨어진 블록을 지지 블록으로 오인하지 않도록 평면 위치도 본다
                var op = Polygon2D.Clean(o.Outline());
                if (string.IsNullOrEmpty(k.supportedBy) && !Polygon2D.Contains(op, c) && Polygon2D.DistanceToEdges(op, c) > 3f) continue;
                if (Mathf.Abs(o.TopY - k.groundFloorY) > 0.15f) continue; // 파라펫 높이만큼만 내린다. 그보다 큰 틈은 데이터 문제
                if (float.IsNaN(bestSlab) || o.RoofSlabY < bestSlab) bestSlab = o.RoofSlabY;
            }
            if (!float.IsNaN(bestSlab) && bestSlab < baseY - 0.01f)
            {
                note = $"{k.id}: 지지 블록 지붕 슬래브 Y {bestSlab:0.00}까지 벽 연장 (데이터 1층 Y {k.groundFloorY:0.00} = 아래 블록 파라펫 상단)";
                return bestSlab;
            }
            return baseY;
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
            if (float.IsNaN(slab) || slab - baseY < 0.5f) { res.notes.Add($"{k.id}: 높이 부족/없음 → 건너뜀"); return false; }

            // 층 레벨 (최하층 → 최상층)
            var levels = k.FloorLevels();
            levels[0] = Mathf.Min(levels[0], baseY);
            if (k.floorsBelow == 0) levels[0] = baseY;

            for (int i = 0; i < levels.Count; i++)
            {
                float y0 = levels[i];
                float y1 = i + 1 < levels.Count ? levels[i + 1] : slab;
                if (y1 <= y0 + 0.01f) continue;
                bool below = i < k.floorsBelow;
                int sub = below ? SubBasement : SubWall;
                if (i > 0 && y1 - y0 > BandHeight * 2)
                {
                    mb.Walls(SubBand, outline, y0, y0 + BandHeight);
                    mb.Walls(sub, outline, y0 + BandHeight, y1);
                }
                else mb.Walls(sub, outline, y0, y1);
            }

            // 지붕 + 파라펫
            float parapet = top - slab;
            if (parapet > 0.05f)
            {
                mb.Walls(SubBand, outline, slab, slab + BandHeight);          // 지붕 슬래브 끝선
                mb.Walls(SubWall, outline, slab + BandHeight, top);           // 파라펫 바깥면
                var inner = Polygon2D.Offset(outline, -ParapetThickness);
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
                mb.Walls(SubBasement, outline, skirt, bottom);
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

        public static void ReplaceMeshes(GeneratedMeshBundle bundle, List<Mesh> meshes)
        {
            string path = AssetDatabase.GetAssetPath(bundle);
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
                if (o is Mesh) Object.DestroyImmediate(o, true);
            foreach (var m in meshes) AssetDatabase.AddObjectToAsset(m, bundle);
            EditorUtility.SetDirty(bundle);
        }
    }
}
