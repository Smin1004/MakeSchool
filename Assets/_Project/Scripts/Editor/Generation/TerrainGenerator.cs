using System.Collections.Generic;
using MakeSchool.Data;
using MakeSchool.Geo;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 메시 지형 + 옹벽 + 주변 블록 생성.
    /// Unity Terrain(높이맵) 대신 메시를 쓰는 이유: 운동장 단의 11.6 m 수직 옹벽처럼 높이맵으로는 표현할 수 없는
    /// 수직 단차를 단 경계에서 그대로 만들 수 있고, 관측 제어점(TIN)을 정확히 통과시킬 수 있다.
    /// 40 m 청크로 나눠 이후 LOD·스트리밍을 붙일 수 있게 한다.
    /// </summary>
    public static class TerrainGenerator
    {
        public const float Cell = 1f;
        public const float Chunk = 40f;
        public const string TerrainDir = ProjectPaths.Environment + "/Terrain";
        public const string TerrainPrefab = TerrainDir + "/Campus_Terrain.prefab";
        public const string TerrainMeshes = TerrainDir + "/Campus_Terrain_Generated.asset";
        public const string SurrDir = ProjectPaths.Environment + "/Surroundings";
        public const string SurrPrefab = SurrDir + "/Surroundings.prefab";
        public const string SurrMeshes = SurrDir + "/Surroundings_Generated.asset";

        public static List<string> GenerateTerrain(CampusModel model, TerrainModel t)
        {
            var log = new List<string>(t.log);
            ProjectPaths.EnsureFolder(TerrainDir);
            var bundle = BuildingGenerator.LoadOrCreateBundle(TerrainMeshes);
            var meshes = new List<Mesh>();
            var root = new GameObject("Campus_Terrain");
            var ground = GreyboxMaterials.Ground;

            Rect e = t.extent;
            float x0 = Mathf.Floor(e.xMin), z0 = Mathf.Floor(e.yMin), x1 = Mathf.Ceil(e.xMax), z1 = Mathf.Ceil(e.yMax);
            int chunks = 0;
            for (float cz = z0; cz < z1; cz += Chunk)
                for (float cx = x0; cx < x1; cx += Chunk)
                {
                    float ex = Mathf.Min(cx + Chunk, x1), ez = Mathf.Min(cz + Chunk, z1);
                    var mesh = ChunkMesh(t, cx, cz, ex, ez);
                    mesh.name = $"Terrain_{(int)cx}_{(int)cz}";
                    meshes.Add(mesh);
                    var go = new GameObject(mesh.name);
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = new Vector3(cx, 0, cz);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = ground;
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                    chunks++;
                }
            log.Add($"지형 메시: X {x0}…{x1}, Z {z0}…{z1}, 격자 {Cell} m, 청크 {chunks}개");

            // 단 덮개(전면) + 옹벽
            foreach (var pl in t.platforms)
            {
                var mb = new MeshBuilder(2);
                if (!mb.Cap(0, pl.poly, pl.y, up: true)) log.Add($"경고: 단 {pl.id} 덮개 삼각분할 면적 불일치");
                int walls = BuildWalls(mb, t, pl, out float maxDrop, out float maxRise);
                var mesh = mb.ToMesh("Platform_" + pl.id);
                meshes.Add(mesh);
                var go = new GameObject("Platform_" + pl.id);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { ground, GreyboxMaterials.RetainingWall };
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                log.Add($"단 {pl.id}: Y {pl.y:0.0}(해발 {CampusGeo.YToElev(pl.y):0.0}), 옹벽 구간 {walls} m, 최대 낙차 {maxDrop:0.0} m, 최대 절토 {maxRise:0.0} m");
            }

            // 운동장 등 면 표시 (OSM pitch)
            foreach (var a in model.areas)
            {
                if (a.kind != "pitch" || a.footprint.Count < 3) continue;
                var poly = Polygon2D.Clean(a.footprint);
                var c = Polygon2D.Centroid(poly);
                float y = t.SurfaceHeight(c.x, c.y) + 0.03f;
                var mb = new MeshBuilder(1);
                mb.Cap(0, poly, y, up: true);
                var mesh = mb.ToMesh("Area_" + a.id.Replace('/', '_'));
                meshes.Add(mesh);
                var go = new GameObject($"Area_{a.name}_{a.id.Replace('/', '_')}");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = GreyboxMaterials.Pitch;
                log.Add($"면 {a.name}({a.id}): Y {y:0.00}");
            }

            BuildingGenerator.ReplaceMeshes(bundle, meshes);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, TerrainPrefab);
            Object.DestroyImmediate(root);
            return log;
        }

        static Mesh ChunkMesh(TerrainModel t, float cx, float cz, float ex, float ez)
        {
            int nx = Mathf.RoundToInt((ex - cx) / Cell) + 1, nz = Mathf.RoundToInt((ez - cz) / Cell) + 1;
            // 법선 계산용으로 한 칸 바깥까지 샘플
            var h = new float[(nx + 2) * (nz + 2)];
            for (int iz = -1; iz <= nz; iz++)
                for (int ix = -1; ix <= nx; ix++)
                    h[(iz + 1) * (nx + 2) + ix + 1] = t.Height(cx + ix * Cell, cz + iz * Cell);
            float H(int ix, int iz) => h[(iz + 1) * (nx + 2) + ix + 1];

            var v = new Vector3[nx * nz]; var n = new Vector3[nx * nz]; var uv = new Vector2[nx * nz];
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    int i = iz * nx + ix;
                    v[i] = new Vector3(ix * Cell, H(ix, iz), iz * Cell);
                    n[i] = new Vector3(H(ix - 1, iz) - H(ix + 1, iz), 2 * Cell, H(ix, iz - 1) - H(ix, iz + 1)).normalized;
                    uv[i] = new Vector2((cx + ix * Cell) * 0.1f, (cz + iz * Cell) * 0.1f);
                }
            var tri = new List<int>((nx - 1) * (nz - 1) * 6);
            for (int iz = 0; iz < nz - 1; iz++)
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    int a = iz * nx + ix, b = a + 1, c = a + nx, d = c + 1;
                    // 위를 향하도록: (a, c, b), (b, c, d)  → Cross(c−a, b−a)는 +Y
                    tri.Add(a); tri.Add(c); tri.Add(b);
                    tri.Add(b); tri.Add(c); tri.Add(d);
                }
            var m = new Mesh();
            if (v.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v; m.normals = n; m.uv = uv; m.SetTriangles(tri, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        /// <summary>단 경계를 1 m 간격으로 따라가며 바깥 관측 지형과의 높이차가 있으면 수직 옹벽 면을 만든다.</summary>
        static int BuildWalls(MeshBuilder mb, TerrainModel t, TerrainModel.Platform pl, out float maxDrop, out float maxRise)
        {
            maxDrop = 0; maxRise = 0; int count = 0;
            var poly = pl.poly;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                Vector2 on = Polygon2D.OutwardNormal(a, b);
                Vector3 nOut = new Vector3(on.x, 0, on.y);
                int segs = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 1f));
                for (int s = 0; s < segs; s++)
                {
                    Vector2 p0 = Vector2.Lerp(a, b, (float)s / segs), p1 = Vector2.Lerp(a, b, (float)(s + 1) / segs);
                    Vector2 mid = (p0 + p1) * 0.5f + on * 0.6f;
                    if (t.platforms.Exists(q => q != pl && q.y >= pl.y - 0.01f && Polygon2D.Contains(q.poly, mid))) continue; // 옆 단과 이어짐
                    float o0 = t.BaseHeight(p0.x + on.x * 0.6f, p0.y + on.y * 0.6f);
                    float o1 = t.BaseHeight(p1.x + on.x * 0.6f, p1.y + on.y * 0.6f);
                    float y = pl.y;
                    if (Mathf.Min(o0, o1) < y - 0.02f) // 이어 붙인 경계의 작은 틈까지 막는다
                    {
                        float l0 = Mathf.Min(o0, y) - 0.5f, l1 = Mathf.Min(o1, y) - 0.5f;
                        mb.Quad(1, V(p0, l0), V(p1, l1), V(p1, y), V(p0, y), nOut,
                            new Vector2(0, l0), new Vector2(1, l1), new Vector2(1, y), new Vector2(0, y));
                        maxDrop = Mathf.Max(maxDrop, y - Mathf.Min(o0, o1)); if (y - Mathf.Min(o0, o1) >= pl.wallMinDiff) count++;
                    }
                    else if (Mathf.Max(o0, o1) > y + pl.wallMinDiff)
                    {
                        float u0 = Mathf.Max(o0, y) + 0.3f, u1 = Mathf.Max(o1, y) + 0.3f;
                        mb.Quad(1, V(p0, y), V(p1, y), V(p1, u1), V(p0, u0), -nOut,
                            new Vector2(0, y), new Vector2(1, y), new Vector2(1, u1), new Vector2(0, u0));
                        maxRise = Mathf.Max(maxRise, Mathf.Max(o0, o1) - y); count++;
                    }
                }
            }
            return count;
        }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        // ---------------------------------------------------------------- 주변 블록

        public static List<string> GenerateSurroundings(CampusModel model, TerrainModel t)
        {
            var log = new List<string>();
            ProjectPaths.EnsureFolder(SurrDir);
            var bundle = BuildingGenerator.LoadOrCreateBundle(SurrMeshes);
            var root = new GameObject("Surroundings");
            var meshes = new List<Mesh>();
            int made = 0, skipped = 0;
            foreach (var s in model.surroundings)
            {
                if (float.IsNaN(s.heightM) || s.heightM <= 0 || s.footprint.Count < 3) { skipped++; continue; }
                var poly = Polygon2D.Clean(s.footprint);
                float baseY = float.MaxValue;
                foreach (var p in poly) baseY = Mathf.Min(baseY, t.SurfaceHeight(p.x, p.y));
                var c = Polygon2D.Centroid(poly);
                var mb = new MeshBuilder(1) { origin = new Vector3(c.x, baseY, c.y) };
                mb.Walls(0, poly, baseY - 1f, baseY + s.heightM);
                mb.Cap(0, poly, baseY + s.heightM, up: true);
                string nm = $"{(string.IsNullOrEmpty(s.name) ? "bld" : s.name)}_{s.id.Replace('/', '_')}";
                var mesh = mb.ToMesh(nm); meshes.Add(mesh);
                var go = new GameObject(nm);
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(c.x, baseY, c.y);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = GreyboxMaterials.Context;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                made++;
            }
            BuildingGenerator.ReplaceMeshes(bundle, meshes);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, SurrPrefab);
            Object.DestroyImmediate(root);
            log.Add($"주변 블록: OSM 높이 있는 {made}동 생성, 높이 없는 {skipped}동은 지어내지 않고 생략");
            return log;
        }
    }
}
