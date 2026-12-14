using System.Collections.Generic;
using System.Linq;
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
            var cover = new GroundCover.Classifier(model); var coverArea = new double[GroundCover.Names.Length]; int clipped = 0;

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
                    go.AddComponent<MeshRenderer>().sharedMaterials = GroundCover.Split(mesh, new Vector2(cx, cz), cover, null, coverArea, ref clipped);
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                    chunks++;
                }
            log.Add($"지형 메시: X {x0}…{x1}, Z {z0}…{z1}, 격자 {Cell} m, 청크 {chunks}개");
            {
                var ring = FarRing(t, x0, z0, x1, z1, out string rlog);
                meshes.Add(ring);
                var go = new GameObject(ring.name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = ring;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { FarRingMaterial(), FarRingNearMaterial(model) }; // 30단계: P0 토지피복(300 m 칸) 색 텍스처. 31단계: 중심 ±NearHalf m 안 삼각형은 도로·골목을 칠한 근거리 텍스처(같은 UV, 타일링만 다름)
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                log.Add(rlog); log.Add(NearLog);
            }

            // 단 덮개(전면) + 옹벽
            foreach (var pl in t.platforms)
            {
                var mb = new MeshBuilder(4);
                if (!mb.Cap(0, pl.poly, pl.y, up: true)) log.Add($"경고: 단 {pl.id} 덮개 삼각분할 면적 불일치");
                int walls = BuildWalls(mb, t, pl, out float maxDrop, out float maxGap);
                var mesh = mb.ToMesh("Platform_" + pl.id);
                meshes.Add(mesh);
                var go = new GameObject("Platform_" + pl.id);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = GroundCover.Split(mesh, Vector2.zero, cover, new[] { GreyboxMaterials.RetainingWall, GreyboxMaterials.Get("RetainingJoint", new Color(0.30f, 0.30f, 0.29f), 0.05f), CladdingMaterial() }, coverArea, ref clipped);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                log.Add($"단 {pl.id}: Y {pl.y:0.0}(해발 {CampusGeo.YToElev(pl.y):0.0}), 옹벽 구간 약 {walls} m(위치 추정), 옹벽 최대 낙차 {maxDrop:0.0} m, 사면 구간 경계 틈 최대 {maxGap:0.00} m");
            }

            log.Add($"지면 피복(ground_cover {model.groundCover.Count}개, 항공사진 판독): " + string.Join(", ", Enumerable.Range(0, coverArea.Length).Where(i => coverArea[i] > 0).Select(i => $"{GroundCover.Names[i]} {coverArea[i]:0} ㎡")) + $"; 경계에 걸친 삼각형 {clipped}개는 피복 외곽선으로 잘라 나눔");

            // 운동장 등 면 표시 (OSM pitch)
            foreach (var a in model.areas)
            {
                if (a.kind != "pitch" || a.footprint.Count < 3) continue;
                var poly = Polygon2D.Clean(a.footprint);
                var c = Polygon2D.Centroid(poly);
                float y = t.SurfaceHeight(c.x, c.y) + 0.03f;
                var mb = new MeshBuilder(2);
                mb.Cap(0, poly, y, up: true);
                string lineLog = PitchLines(mb, 1, poly, y + 0.01f);
                var mesh = mb.ToMesh("Area_" + a.id.Replace('/', '_'));
                meshes.Add(mesh);
                var go = new GameObject($"Area_{a.name}_{a.id.Replace('/', '_')}");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { GreyboxMaterials.Pitch, GreyboxMaterials.PitchLine };
                log.Add($"면 {a.name}({a.id}): Y {y:0.00}, 밝은 연두색 인조잔디(P0 feature/pitch_turf, 색 추정), {lineLog}");
            }

            BuildingGenerator.ReplaceMeshes(bundle, meshes, root);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, TerrainPrefab);
            Object.DestroyImmediate(root);
            return log;
        }

        /// <summary>
        /// 28단계 항공 7 "흰 선": 운동장 경기장 선(배치는 자료 없음 → 추정). 외곽선의 주축(PCA)에 맞춘 직사각형을 가장자리에서 PitchMargin m 안에 가장 크게 넣고,
        /// 하프라인·센터 서클(반지름 = 짧은 변 × 0.15)·양 끝 페널티 구역(짧은 변 × 0.6 × 긴 변 × 0.16)·골 구역을 그린다. 선 폭 PitchLineW m.
        /// </summary>
        const float PitchMargin = 2.0f, PitchLineW = 0.12f;
        static string PitchLines(MeshBuilder mb, int sub, List<Vector2> poly, float y)
        {
            var c = Polygon2D.Centroid(poly);
            float sxx = 0, szz = 0, sxz = 0; foreach (var p in poly) { var d = p - c; sxx += d.x * d.x; szz += d.y * d.y; sxz += d.x * d.y; }
            float ang = 0.5f * Mathf.Atan2(2 * sxz, sxx - szz); Vector2 u = new(Mathf.Cos(ang), Mathf.Sin(ang)), v = new(-u.y, u.x);
            float hu = poly.Max(p => Mathf.Abs(Vector2.Dot(p - c, u))), hv = poly.Max(p => Mathf.Abs(Vector2.Dot(p - c, v)));
            bool Fits(float a, float b) => new[] { (1, 1), (1, -1), (-1, 1), (-1, -1), (1, 0), (-1, 0), (0, 1), (0, -1) }.All(s =>
            {
                var q = c + u * (a * s.Item1) + v * (b * s.Item2);
                return Polygon2D.Contains(poly, q) && Polygon2D.DistanceToEdges(poly, q) >= PitchMargin;
            });
            float k = 1f; while (k > 0.2f && !Fits(hu * k, hv * k)) k -= 0.01f;
            float a = hu * k, b = hv * k; // 크게 맞춘 뒤 각 축을 따로 더 늘려 본다
            while (Fits(a + 0.2f, b)) a += 0.2f; while (Fits(a, b + 0.2f)) b += 0.2f;
            if (a < b) { (u, v) = (v, -u); (a, b) = (b, a); } // u = 긴 축
            Vector2 P(float x, float z) => c + u * x + v * z;
            void Seg(Vector2 p0, Vector2 p1)
            {
                Vector2 d = (p1 - p0).normalized, n = new Vector2(-d.y, d.x) * (PitchLineW / 2);
                Vector3 V3(Vector2 q) => new(q.x, y, q.y);
                mb.Quad(sub, V3(p0 - n), V3(p0 + n), V3(p1 + n), V3(p1 - n), Vector3.up, p0 - n, p0 + n, p1 + n, p1 - n);
                mb.Quad(sub, V3(p0 - n), V3(p1 - n), V3(p1 + n), V3(p0 + n), Vector3.up, p0 - n, p1 - n, p1 + n, p0 + n);
            }
            void Rect(float x0, float z0, float x1, float z1) { Seg(P(x0, z0), P(x1, z0)); Seg(P(x1, z0), P(x1, z1)); Seg(P(x1, z1), P(x0, z1)); Seg(P(x0, z1), P(x0, z0)); }
            Rect(-a, -b, a, b);
            Seg(P(0, -b), P(0, b));
            float r = b * 2 * 0.15f; const int nc = 48;
            for (int i = 0; i < nc; i++) Seg(c + (u * Mathf.Cos(2 * Mathf.PI * i / nc) + v * Mathf.Sin(2 * Mathf.PI * i / nc)) * r, c + (u * Mathf.Cos(2 * Mathf.PI * (i + 1) / nc) + v * Mathf.Sin(2 * Mathf.PI * (i + 1) / nc)) * r);
            float pd = a * 2 * 0.16f, pw = b * 0.6f, gd = pd * 0.35f, gw = pw * 0.45f;
            foreach (float sgn in new[] { -1f, 1f }) { Rect(sgn * a, -pw, sgn * (a - pd), pw); Rect(sgn * a, -gw, sgn * (a - gd), gw); }
            return $"흰 경기장 선(배치 추정, 자료 없음) {a * 2:0.0} × {b * 2:0.0} m, 방향 {Mathf.Atan2(u.x, u.y) * Mathf.Rad2Deg:0}°";
        }

        /// <summary>
        /// 원경 고리(29단계): 지형 직사각형 가장자리(1 m 간격 꼭짓점, 지형 청크 가장자리와 같은 높이)에서 중심 반대 방향으로
        /// lighting_defaults far_ring.distances_m 거리의 고리들을 잇는다. 높이는 P0 terrain_far.json(SRTM GL1, 300 m 격자 ±15 km) 쌍선형 값에
        /// 지구 곡률·대기 굴절 강하(r²(1−k)/2R, k 0.13)를 뺀 값. 캠퍼스 지형과는 가장자리에서의 고리 거리 blend_edge_from_m → blend_edge_to_m(30단계, 0~150 m)에서 가장자리 높이와 섞어 단차 없이 잇는다.
        /// 맨 바깥 고리만 rim_rise_m 올려 하늘 아래 반구를 가린다(안개에 잠김). 먼 고리는 꼭짓점을 2·4개마다 써서(지퍼 삼각형) 메시 하나로 유지.
        /// </summary>
        public static Mesh FarRing(TerrainModel t, float x0, float z0, float x1, float z1, out string log)
        {
            var cfg = (Newtonsoft.Json.Linq.JObject)CampusLighting.Cfg()["far_ring"];
            var ds = cfg["distances_m"].Select(x => (float)x).ToArray();
            float bFrom = (float)cfg["blend_edge_from_m"], bTo = (float)cfg["blend_edge_to_m"], rim = (float)cfg["rim_rise_m"];
            var far = FarGrid.Load();
            var edge = new List<Vector2>();
            for (float x = x0; x < x1; x += Cell) edge.Add(new Vector2(x, z0));
            for (float z = z0; z < z1; z += Cell) edge.Add(new Vector2(x1, z));
            for (float x = x1; x > x0; x -= Cell) edge.Add(new Vector2(x, z1));
            for (float z = z1; z > z0; z -= Cell) edge.Add(new Vector2(x0, z));
            int n = edge.Count;
            var c = new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
            var h0 = edge.Select(p => t.Height(p.x, p.y)).ToArray();
            int Stride(float d) => d <= 100 ? 1 : d < 2000 ? 2 : 4;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var nrm = new List<Vector3>();
            var rings = new List<List<(int vi, int ei)>>(); float maxStep = 0, maxY = float.MinValue;
            for (int k = 0; k < ds.Length; k++)
            {
                var ring = new List<(int, int)>(); int st = Stride(ds[k]);
                for (int i = 0; i < n; i += st)
                {
                    var dir = (edge[i] - c).normalized; var p = edge[i] + dir * ds[k];
                    float r = p.magnitude, w = far != null ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(bFrom, bTo, ds[k])) : 0; // 30단계: 가장자리에서의 고리 거리로 섞음
                    float y = far != null ? Mathf.Lerp(h0[i], far.Y(p.x, p.y) - FarGrid.Drop(r), w) : h0[i];
                    if (k == ds.Length - 1) y += rim; else maxY = Mathf.Max(maxY, y);
                    if (k == 1) maxStep = Mathf.Max(maxStep, Mathf.Abs(y - h0[i]));
                    ring.Add((v.Count, i));
                    v.Add(new Vector3(p.x, y, p.y)); uv.Add(far != null ? far.UV(p.x, p.y) : new Vector2(0.5f, 0.5f));
                    nrm.Add(k == 0 ? new Vector3(t.Height(p.x - Cell, p.y) - t.Height(p.x + Cell, p.y), 2 * Cell, t.Height(p.x, p.y - Cell) - t.Height(p.x, p.y + Cell)).normalized : Vector3.up);
                }
                rings.Add(ring);
            }
            var tri = new List<int>();
            void T(int a, int b, int d)
            {
                var A = new Vector2(v[a].x, v[a].z); var B = new Vector2(v[b].x, v[b].z); var D = new Vector2(v[d].x, v[d].z);
                if (Polygon2D.Cross(B - A, D - A) < 0) { tri.Add(a); tri.Add(b); tri.Add(d); } else { tri.Add(a); tri.Add(d); tri.Add(b); } // 위를 향함: 지형 청크처럼 2D 시계 방향
            }
            for (int k = 0; k + 1 < ds.Length; k++)
            {
                // 지퍼: 가장자리 순번(ei)이 작은 쪽을 한 칸씩 나아가며 삼각형(두 고리의 꼭짓점 수가 달라도 틈 없음)
                var A = rings[k]; var B = rings[k + 1]; int ia = 0, ib = 0;
                while (ia < A.Count || ib < B.Count)
                {
                    int a0 = A[ia % A.Count].vi, b0 = B[ib % B.Count].vi;
                    int na = ia + 1 < A.Count ? A[ia + 1].ei : n + A[0].ei, nb = ib + 1 < B.Count ? B[ib + 1].ei : n + B[0].ei;
                    if (ia < A.Count && (ib >= B.Count || na <= nb)) { T(a0, A[(ia + 1) % A.Count].vi, b0); ia++; }
                    else { T(a0, B[(ib + 1) % B.Count].vi, b0); ib++; }
                }
            }
            var mesh = new Mesh { name = "Terrain_FarRing", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            // 31단계: 세 꼭짓점이 모두 중심 ±NearHalf 안인 삼각형은 둘째 서브메시(근거리 도로 텍스처). 메시·꼭짓점은 그대로
            var near = new List<int>(); var farT = new List<int>();
            bool In(int i) => Mathf.Abs(v[i].x) < NearHalf - 1 && Mathf.Abs(v[i].z) < NearHalf - 1;
            for (int i = 0; i < tri.Count; i += 3) (In(tri[i]) && In(tri[i + 1]) && In(tri[i + 2]) ? near : farT).AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] });
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.subMeshCount = 2; mesh.SetTriangles(farT, 0); mesh.SetTriangles(near, 1);
            mesh.RecalculateNormals();
            var rn = mesh.normals; for (int i = 0; i < rings[0].Count; i++) rn[i] = nrm[i]; mesh.normals = rn; // 안쪽 고리는 지형 가장자리 법선
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            log = far == null ? "경고: terrain_far.json 없음 — 원경 고리를 가장자리 높이로 평평하게"
                : $"원경 지형(29단계): terrain_far.json(SRTM GL1 300 m 격자, 퍼블릭 도메인)으로 고리 {ds.Length}개·꼭짓점 {v.Count}개·삼각형 {tri.Count / 3}개 메시 1개, 지구 곡률·굴절 강하(15 km에서 {FarGrid.Drop(15000):0.0} m) 뺌, 가장자리에서 {bFrom}~{bTo} m에 걸쳐 캠퍼스 지형 가장자리 높이와 섞음(첫 고리 {ds[1]:0} m 높이차 최대 {maxStep:0.00} m), 최고 Y {maxY:0}, 맨 바깥 +{rim} m(안개 속, 하늘 아래 반구 가림)";
            return mesh;
        }

        public const string FarCoverPng = ProjectPaths.Environment + "/Terrain/FarRing_Cover.png";

        /// <summary>
        /// 30단계: 원경 고리 재질 1개. P0 terrain_far.json landcover(300 m 칸, W 물·F 숲·A 농지·P 공원·U 시가지)를 칸당 1 px 텍스처로 칠하고
        /// UV = 격자 위치(쌍선형이라 칸 사이가 섞임). 칸 색 = 비시가지 색(칸 분류, U 칸은 숲으로 봄)과 시가지 색을 urban_votes_rows(9점 중 시가지 점 수)/9로 섞음.
        /// 색 값은 lighting_defaults far_ring.cover_colors_srgb(시가지·숲은 지형 피복과 같은 색, 물·농지·공원은 추정).
        /// </summary>
        public static Material FarRingMaterial()
        {
            var cfg = (Newtonsoft.Json.Linq.JObject)CampusLighting.Cfg()["far_ring"]["cover_colors_srgb"];
            Color Col(string k) { ColorUtility.TryParseHtmlString((string)cfg[k], out var c); return c; }
            Color urban = Col("U");
            var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(ProjectPaths.Data + "/terrain_far.json"));
            var g = j["grid"]; int nx = (int)g["nx"], nz = (int)g["nz"];
            var cls = j["landcover"]["class_rows"].Select(x => (string)x).ToArray(); var votes = j["landcover"]["urban_votes_rows"].Select(x => (string)x).ToArray();
            var tex = new Texture2D(nx, nz, TextureFormat.RGBA32, false);
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    char c = cls[z][x]; float u = (votes[z][x] - '0') / 9f;
                    Color baseC = c == 'U' ? Col("F") : Col(c.ToString());
                    tex.SetPixel(x, z, Color.Lerp(baseC, urban, c == 'W' ? 0 : u));
                }
            tex.Apply();
            string full = System.IO.Path.Combine(ProjectPaths.RepoRoot, FarCoverPng); var bytes = tex.EncodeToPNG(); Object.DestroyImmediate(tex);
            ProjectPaths.EnsureFolder(ProjectPaths.Environment + "/Terrain");
            if (!System.IO.File.Exists(full) || !System.IO.File.ReadAllBytes(full).SequenceEqual(bytes)) System.IO.File.WriteAllBytes(full, bytes);
            AssetDatabase.ImportAsset(FarCoverPng, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(FarCoverPng);
            if (ti != null && (!ti.mipmapEnabled || ti.wrapMode != TextureWrapMode.Clamp || ti.textureCompression != TextureImporterCompression.Uncompressed || ti.npotScale != TextureImporterNPOTScale.None))
            { ti.mipmapEnabled = true; ti.npotScale = TextureImporterNPOTScale.None; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.sRGBTexture = true; ti.SaveAndReimport(); }
            var t2 = AssetDatabase.LoadAssetAtPath<Texture2D>(FarCoverPng);
            var m = GreyboxMaterials.Get("FarRingCover", Color.white, 0.05f, kind: "none");
            m.SetTexture("_BaseMap", t2); m.mainTexture = t2; m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero); m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            return m;
        }

        public const string FarNearPng = ProjectPaths.Environment + "/Terrain/FarRing_Near.png";
        public const float NearHalf = 1024f; const int NearPx = 2048;

        /// <summary>32단계 범위(사용자 지시 "학교 근처만"): 주변 건물은 외곽선이 캠퍼스 경계(campus_local areas role campus_boundary)에서 이 거리 안에 걸치는 것만.</summary>
        public const float KeepM = 100f;
        /// <summary>32단계: 절차 빌라(30단계, origin=procedural_villa)는 기본 off. 코드는 남겨 둠.</summary>
        public static bool ProceduralVillas = false;
        /// <summary>남긴 건물과 맞닿은 도로를 잇기 위해, 도로 칠은 남긴 건물 외곽 상자에서 이 거리 안도 칠함(추정).</summary>
        const float RoadNearKeptM = 15f;

        public static List<Vector2> CampusBoundary(CampusModel m)
        {
            var a = m.areas.FirstOrDefault(x => x.role == "campus_boundary" && x.footprint.Count >= 3);
            return a == null ? null : Polygon2D.Clean(a.footprint);
        }

        /// <summary>두 다각형 사이 최단 거리(겹치거나 한쪽 꼭짓점이 다른 쪽 안이면 0, 변끼리 교차해도 0).</summary>
        public static float PolyDistance(IList<Vector2> a, IList<Vector2> b)
        {
            if (a.Any(p => Polygon2D.Contains(b, p)) || b.Any(p => Polygon2D.Contains(a, p))) return 0;
            for (int i = 0; i < a.Count; i++) for (int j = 0; j < b.Count; j++)
                if (SegCross(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count])) return 0;
            return Mathf.Min(a.Min(p => Polygon2D.DistanceToEdges(b, p)), b.Min(p => Polygon2D.DistanceToEdges(a, p)));
        }
        static bool SegCross(Vector2 p, Vector2 q, Vector2 r, Vector2 s)
        {
            float d1 = Polygon2D.Cross(q - p, r - p), d2 = Polygon2D.Cross(q - p, s - p), d3 = Polygon2D.Cross(s - r, p - r), d4 = Polygon2D.Cross(s - r, q - r);
            return d1 * d2 < 0 && d3 * d4 < 0;
        }

        /// <summary>32단계: 장면에 둘 주변 건물. 손배치 이웃(environment.json neighbor_buildings, role neighbor: 향군회관)은 거리와 상관없이 남김.
        /// 경계가 없으면 모두 남김. 자료(model.surroundings, neighborhood.json)는 그대로.</summary>
        public static List<SurroundingSpec> KeptSurroundings(CampusModel m, out int dropped)
        {
            var bd = CampusBoundary(m); dropped = 0;
            if (bd == null) return m.surroundings.ToList();
            var r = new List<SurroundingSpec>();
            foreach (var s in m.surroundings)
            {
                if (s.role == "neighbor" || s.footprint.Count >= 3 && PolyDistance(Polygon2D.Clean(s.footprint), bd) <= KeepM) r.Add(s);
                else dropped++;
            }
            return r;
        }
        /// <summary>31단계 시가지 도로 폭(추정, 자료에 폭 없음): 간선도로(P0 major_roads) 10 m, campus_local 동네 도로 6 m, 서비스 도로 4 m. 빌라 골목은 생성 폭(4~6 m).</summary>
        public const float MajorRoadW = 10f, LocalRoadW = 6f, ServiceRoadW = 4f;

        /// <summary>
        /// 31단계: 원경 고리 근거리(중심 ±1024 m, 2048 px = 1 m/px) 텍스처. 바탕 = 토지피복 색(원경 텍스처와 같은 값을 쌍선형),
        /// 위에 P0 간선도로 중심선·campus_local 동네 도로·절차 빌라 골목을 아스팔트(Road 색)로 칠함(2×2 표본 덮임 비율로 가장자리 섞음).
        /// 중앙선은 넣지 않음: 1 m/px에서 폭 0.15 m 선은 1 px 띠(실제의 6배 굵기)가 되어 오히려 틀린 모양이 됨(판단).
        /// </summary>
        public static Material FarRingNearMaterial(CampusModel model)
        {
            var cfg = (Newtonsoft.Json.Linq.JObject)CampusLighting.Cfg()["far_ring"]["cover_colors_srgb"];
            Color Col(string k) { ColorUtility.TryParseHtmlString((string)cfg[k], out var c); return c; }
            var far = FarGrid.Load();
            var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(ProjectPaths.Data + "/terrain_far.json"));
            int gnx = (int)j["grid"]["nx"], gnz = (int)j["grid"]["nz"];
            var cls = j["landcover"]["class_rows"].Select(x => (string)x).ToArray(); var votes = j["landcover"]["urban_votes_rows"].Select(x => (string)x).ToArray();
            var cover = new Texture2D(gnx, gnz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int z = 0; z < gnz; z++) for (int x = 0; x < gnx; x++)
                { char c = cls[z][x]; cover.SetPixel(x, z, Color.Lerp(c == 'U' ? Col("F") : Col(c.ToString()), Col("U"), c == 'W' ? 0 : (votes[z][x] - '0') / 9f)); }
            cover.Apply();
            var road = new Color(0.30f, 0.30f, 0.32f); // GreyboxMaterials.Road의 정의 색(재질 _BaseColor는 아스팔트 텍스처가 색을 맡아 흰색)
            var cov = new float[NearPx * NearPx]; float mpp = 2 * NearHalf / NearPx;
            // 32단계: 도로는 캠퍼스 경계 KeepM 안과, 남긴 주변 건물 외곽 상자 RoadNearKeptM 안만 칠함(그 밖 도로·빌라 골목은 뺌)
            var keep = new bool[NearPx * NearPx]; var bd = CampusBoundary(model);
            void KeepRect(Rect r, System.Func<Vector2, bool> f)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((r.xMin + NearHalf) / mpp)), x1 = Mathf.Min(NearPx - 1, Mathf.CeilToInt((r.xMax + NearHalf) / mpp));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((r.yMin + NearHalf) / mpp)), z1 = Mathf.Min(NearPx - 1, Mathf.CeilToInt((r.yMax + NearHalf) / mpp));
                for (int pz = z0; pz <= z1; pz++) for (int px = x0; px <= x1; px++)
                    if (f == null || f(new Vector2(-NearHalf + (px + 0.5f) * mpp, -NearHalf + (pz + 0.5f) * mpp))) keep[pz * NearPx + px] = true;
            }
            if (bd != null)
            {
                var bb0 = Polygon2D.Bounds(bd);
                KeepRect(Rect.MinMaxRect(bb0.xMin - KeepM, bb0.yMin - KeepM, bb0.xMax + KeepM, bb0.yMax + KeepM), q => Polygon2D.Contains(bd, q) || Polygon2D.DistanceToEdges(bd, q) <= KeepM);
                foreach (var s in KeptSurroundings(model, out _)) if (s.footprint.Count >= 3)
                    { var b1 = Polygon2D.Bounds(s.footprint); KeepRect(Rect.MinMaxRect(b1.xMin - RoadNearKeptM, b1.yMin - RoadNearKeptM, b1.xMax + RoadNearKeptM, b1.yMax + RoadNearKeptM), null); }
            }
            else for (int i = 0; i < keep.Length; i++) keep[i] = true;
            void Mark(Rect bb, System.Func<Vector2, bool> inside)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((bb.xMin + NearHalf) / mpp)), x1 = Mathf.Min(NearPx - 1, Mathf.CeilToInt((bb.xMax + NearHalf) / mpp));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((bb.yMin + NearHalf) / mpp)), z1 = Mathf.Min(NearPx - 1, Mathf.CeilToInt((bb.yMax + NearHalf) / mpp));
                for (int pz = z0; pz <= z1; pz++) for (int px = x0; px <= x1; px++)
                {
                    int hits = 0;
                    for (int s = 0; s < 4; s++) if (inside(new Vector2(-NearHalf + (px + 0.25f + 0.5f * (s & 1)) * mpp, -NearHalf + (pz + 0.25f + 0.5f * (s >> 1)) * mpp))) hits++;
                    int i = pz * NearPx + px; if (keep[i]) cov[i] = Mathf.Max(cov[i], hits / 4f);
                }
            }
            void Seg(Vector2 a, Vector2 b, float half)
            {
                var bb = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - half, Mathf.Min(a.y, b.y) - half, Mathf.Max(a.x, b.x) + half, Mathf.Max(a.y, b.y) + half);
                Mark(bb, q => Polygon2D.DistanceToSegment(q, a, b) <= half);
            }
            int majors = 0, locals = 0;
            var nbPath = ProjectPaths.NeighborhoodJson; NeighborhoodVillas.Result vr = null;
            if (System.IO.File.Exists(nbPath))
            {
                var nb = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(nbPath));
                foreach (Newtonsoft.Json.Linq.JObject r in (nb["major_roads"] as Newtonsoft.Json.Linq.JArray) ?? new Newtonsoft.Json.Linq.JArray())
                { var pts = CampusDataLoader.Pts(r["points"]); for (int i = 0; i + 1 < pts.Count; i++) Seg(pts[i], pts[i + 1], MajorRoadW / 2); majors++; }
                if (ProceduralVillas) vr = NeighborhoodVillas.Generate(nb, model);
                if (vr != null) foreach (var (cell, q) in vr.alleys)
                {
                    var bb = Polygon2D.Bounds(q); var qq = q.ToList(); var cr = new Rect(cell.x - 50, cell.y - 50, 100, 100);
                    Mark(Rect.MinMaxRect(Mathf.Max(bb.xMin, cr.xMin), Mathf.Max(bb.yMin, cr.yMin), Mathf.Min(bb.xMax, cr.xMax), Mathf.Min(bb.yMax, cr.yMax)), p => cr.Contains(p) && Polygon2D.Contains(qq, p));
                }
            }
            foreach (var l in model.lines)
            {
                float w = l.kind is "residential" or "unclassified" or "living_street" or "tertiary" ? LocalRoadW : l.kind == "service" ? ServiceRoadW : l.kind is "primary" or "secondary" ? MajorRoadW : 0;
                if (w <= 0) continue; locals++;
                for (int i = 0; i + 1 < l.points.Count; i++) Seg(l.points[i], l.points[i + 1], w / 2);
            }
            var px32 = new Color32[NearPx * NearPx];
            for (int pz = 0; pz < NearPx; pz++) for (int px = 0; px < NearPx; px++)
            {
                float wx = -NearHalf + (px + 0.5f) * mpp, wz = -NearHalf + (pz + 0.5f) * mpp;
                var uv = far.UV(wx, wz); var baseC = cover.GetPixelBilinear(uv.x, uv.y);
                px32[pz * NearPx + px] = Color.Lerp(baseC, road, cov[pz * NearPx + px]);
            }
            Object.DestroyImmediate(cover);
            var tex = new Texture2D(NearPx, NearPx, TextureFormat.RGBA32, false); tex.SetPixels32(px32); tex.Apply();
            string full = System.IO.Path.Combine(ProjectPaths.RepoRoot, FarNearPng); var bytes = tex.EncodeToPNG(); Object.DestroyImmediate(tex);
            if (!System.IO.File.Exists(full) || !System.IO.File.ReadAllBytes(full).SequenceEqual(bytes)) System.IO.File.WriteAllBytes(full, bytes);
            AssetDatabase.ImportAsset(FarNearPng, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(FarNearPng);
            if (ti != null && (!ti.mipmapEnabled || ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize < NearPx || ti.anisoLevel < 4))
            { ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 4; ti.maxTextureSize = NearPx; ti.textureCompression = TextureImporterCompression.Compressed; ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.None; ti.SaveAndReimport(); }
            var t2 = AssetDatabase.LoadAssetAtPath<Texture2D>(FarNearPng);
            var m = GreyboxMaterials.Get("FarRingNear", Color.white, 0.05f, kind: "none");
            var (sc, off) = far.NearST(NearHalf);
            m.SetTexture("_BaseMap", t2); m.mainTexture = t2; m.SetTextureScale("_BaseMap", sc); m.SetTextureOffset("_BaseMap", off); m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            NearLog = $"원경 근거리 도로 텍스처(31단계): 중심 ±{NearHalf:0} m, {NearPx} px(1 m/px), 간선도로 {majors}줄(폭 {MajorRoadW} m, 추정)·동네·서비스 도로 {locals}줄(폭 {LocalRoadW}·{ServiceRoadW} m, 추정)·빌라 골목 {vr?.alleys.Count ?? 0}개를 아스팔트 색으로. 32단계: 칠은 캠퍼스 경계 {KeepM:0} m 안·남긴 주변 건물 외곽 상자 {RoadNearKeptM:0} m 안만(도로 픽셀 {cov.Count(x => x > 0)}개), 절차 빌라 {(ProceduralVillas ? "on" : "off")}. 중앙선 없음(1 m/px에서 0.15 m 선은 6배 굵어짐). 메시는 그대로(고리 삼각형만 서브메시 2개로 나눔)";
            return m;
        }
        public static string NearLog = "";

        /// <summary>P0 terrain_far.json 격자(Y = 해발 − 40). 격자 밖은 가장자리 값.</summary>
        public sealed class FarGrid
        {
            float x0, z0, step; int nx, nz; float[] y;
            public const float EarthR = 6371000f, Refraction = 0.13f;
            public static float Drop(float r) => r * r * (1 - Refraction) / (2 * EarthR);
            public static FarGrid Load()
            {
                string path = ProjectPaths.Data + "/terrain_far.json";
                if (!System.IO.File.Exists(path)) return null;
                var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(path));
                var g = j["grid"]; float datum = (float)j["meta"]["elevation_datum_m"];
                var f = new FarGrid { x0 = (float)g["x0"], z0 = (float)g["z0"], step = (float)g["step_m"], nx = (int)g["nx"], nz = (int)g["nz"] };
                f.y = new float[f.nx * f.nz]; var rows = (Newtonsoft.Json.Linq.JArray)g["elev_m"];
                for (int jz = 0; jz < f.nz; jz++) for (int ix = 0; ix < f.nx; ix++) { var e = rows[jz][ix]; f.y[jz * f.nx + ix] = (e == null || e.Type == Newtonsoft.Json.Linq.JTokenType.Null ? datum : (float)e) - datum; }
                return f;
            }
            /// <summary>31단계: 같은 UV를 중심 (0,0) ±half m 정사각형 텍스처 좌표로 바꾸는 타일링·오프셋.</summary>
            public (Vector2 scale, Vector2 offset) NearST(float half) => (new Vector2(nx * step / (2 * half), nz * step / (2 * half)),
                new Vector2((x0 - 0.5f * step + half) / (2 * half), (z0 - 0.5f * step + half) / (2 * half)));
            /// <summary>토지피복 텍스처 UV(칸 중심 = 텍셀 중심).</summary>
            public Vector2 UV(float x, float z) => new Vector2(((x - x0) / step + 0.5f) / nx, ((z - z0) / step + 0.5f) / nz);
            public float Y(float x, float z)
            {
                float fx = Mathf.Clamp((x - x0) / step, 0, nx - 1.001f), fz = Mathf.Clamp((z - z0) / step, 0, nz - 1.001f);
                int ix = (int)fx, iz = (int)fz; float u = fx - ix, w = fz - iz; int i = iz * nx + ix;
                return Mathf.Lerp(Mathf.Lerp(y[i], y[i + 1], u), Mathf.Lerp(y[i + nx], y[i + nx + 1], u), w);
            }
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
                    uv[i] = new Vector2(cx + ix * Cell, cz + iz * Cell); // UV = 월드 미터 (표면 텍스처 타일링 기준)
                }
            var tri = new List<int>((nx - 1) * (nz - 1) * 6);
            var vl = new List<Vector3>(v); var nl = new List<Vector3>(n); var ul = new List<Vector2>(uv);
            // 실내가 있는 건물 외곽선 안은 비운다: 걸치는 삼각형은 외곽선 밖 조각만 남김
            var cutTris = t.cuts.Select(cp => (bounds: Polygon2D.Bounds(cp), tris: Polygon2D.Triangulate(cp).Select((x, i) => (x, i)).GroupBy(q => q.i / 3).Select(g => g.Select(q => cp[q.x]).ToList()).Select(tr => Polygon2D.SignedArea(tr) < 0 ? Enumerable.Reverse(tr).ToList() : tr).ToList())).ToList();
            void Tri(int a, int b, int c)
            {
                Vector2 A = new(cx + v[a].x, cz + v[a].z), B = new(cx + v[b].x, cz + v[b].z), C = new(cx + v[c].x, cz + v[c].z);
                var cell = Polygon2D.Bounds(new[] { A, B, C });
                var hit = cutTris.Where(q => q.bounds.Overlaps(cell)).ToList();
                if (hit.Count == 0) { tri.Add(a); tri.Add(b); tri.Add(c); return; }
                var pieces = new List<List<Vector2>> { Polygon2D.SignedArea(new[] { A, B, C }) > 0 ? new List<Vector2> { A, B, C } : new List<Vector2> { A, C, B } };
                foreach (var q in hit) foreach (var ct in q.tris) pieces = Polygon2D.SubtractConvex(pieces, ct);
                float det = Polygon2D.Cross(B - A, C - A);
                foreach (var p in pieces)
                {
                    int i0 = vl.Count;
                    foreach (var s in p)
                    {
                        float wb = Polygon2D.Cross(s - A, C - A) / det, wc = Polygon2D.Cross(B - A, s - A) / det, wa = 1 - wb - wc;
                        vl.Add(new Vector3(s.x - cx, wa * v[a].y + wb * v[b].y + wc * v[c].y, s.y - cz));
                        nl.Add((wa * n[a] + wb * n[b] + wc * n[c]).normalized); ul.Add(new Vector2(s.x, s.y));
                    }
                    for (int j = 1; j + 1 < p.Count; j++)
                    {
                        // 원래 삼각형과 같은 감기(위를 향함): 2D CCW 조각 → (0, j+1, j)
                        tri.Add(i0); tri.Add(i0 + j + 1); tri.Add(i0 + j);
                    }
                }
            }
            for (int iz = 0; iz < nz - 1; iz++)
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    int a = iz * nx + ix, b = a + 1, c = a + nx, d = c + 1;
                    // 위를 향하도록: (a, c, b), (b, c, d)  → Cross(c−a, b−a)는 +Y
                    Tri(a, c, b);
                    Tri(b, c, d);
                }
            var m = new Mesh();
            if (vl.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(vl); m.SetNormals(nl); m.SetUVs(0, ul); m.SetTriangles(tri, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        /// <summary>단 경계의 수직면. Wall 구간은 옹벽, Slope 구간은 이어 붙인 경계의 작은 틈막이(지면 아래로 들어감)만.</summary>
        static int BuildWalls(MeshBuilder mb, TerrainModel t, TerrainModel.Platform pl, out float maxDrop, out float maxGap)
        {
            maxDrop = 0; maxGap = 0; int count = 0;
            // 26단계 옹벽 마감(추정): 갓돌(서브메시 1, 벽 재질) + 수축 줄눈(서브메시 2, 짙은 회색 띠). 치수는 shape_defaults outdoor.retaining_*
            var od = ShapeDefaultsOutdoor();
            float cw = od("retaining_coping_width_m"), ch = od("retaining_coping_height_m"), co = od("retaining_coping_overhang_m"), js = od("retaining_joint_spacing_m"), jw = od("retaining_joint_width_m");
            for (int i = 0; i < pl.poly.Count; i++)
            {
                if (pl.edges[i] == TerrainModel.Edge.Building) continue;
                Vector2 a = pl.poly[i], b = pl.poly[(i + 1) % pl.poly.Count];
                Vector2 on = Polygon2D.OutwardNormal(a, b);
                int segs = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 1f));
                bool wall = pl.edges[i] == TerrainModel.Edge.Wall;
                var clad = wall ? Cladding(pl.id, a, b) : null; int ws = clad != null ? 3 : 1; // 28단계: 사진으로 마감이 보이는 벽
                for (int s = 0; s < segs; s++)
                {
                    Vector2 p0 = Vector2.Lerp(a, b, (float)s / segs), p1 = Vector2.Lerp(a, b, (float)(s + 1) / segs);
                    // 계단이 단 가장자리를 지나는 곳은 벽을 비운다(P0 sv/3_pilotis_stairs가 terrace/nuri_east 서쪽 옹벽을 지남)
                    if (wall && t.stairs.Any(st => st.Local((p0 + p1) / 2, 0.1f, out _, out _))) continue;
                    float at = wall ? 0.6f : 0f; // 사면 구간은 경계선 바로 위의 지형과 비교
                    float o0 = t.BaseHeight(p0.x + on.x * at, p0.y + on.y * at), o1 = t.BaseHeight(p1.x + on.x * at, p1.y + on.y * at);
                    float y = pl.y, low = Mathf.Min(o0, o1);
                    float l0 = Mathf.Min(o0, y) - 0.5f, l1 = Mathf.Min(o1, y) - 0.5f;
                    // u = 변을 따라 잰 거리(m): 1 m 조각마다 0~1로 되풀이하면 조각 길이에 따라 질감이 늘어난다
                    float u0 = (p0 - a).magnitude, u1 = (p1 - a).magnitude;
                    mb.Quad(ws, V(p0, l0), V(p1, l1), V(p1, y), V(p0, y), new Vector3(on.x, 0, on.y),
                        new Vector2(u0, l0), new Vector2(u1, l1), new Vector2(u1, y), new Vector2(u0, y));
                    if (wall) { maxDrop = Mathf.Max(maxDrop, y - low); count++; }
                    else maxGap = Mathf.Max(maxGap, y - low);
                }
                if (!wall) continue;
                float len = (b - a).magnitude; if (len < 0.5f) continue;
                Vector2 d = (b - a) / len;
                if (clad != null)
                {
                    // 세로 리브(금속 패널 띠)와 위 끝 난간: 리브는 rib_spacing마다, 난간은 기둥 1.5 m + 손잡이
                    var q = Quaternion.LookRotation(new Vector3(d.x, 0, d.y), Vector3.up);
                    int nr = Mathf.FloorToInt(len / clad.rib);
                    for (int r = 1; r < nr; r++)
                    {
                        Vector2 c = a + d * (len * r / nr) + on * (clad.ribD / 2);
                        float lo = Mathf.Min(t.BaseHeight(c.x + on.x * 0.6f, c.y + on.y * 0.6f), pl.y) - 0.3f;
                        mb.Box(3, new Vector3(c.x, (lo + pl.y) / 2, c.y), new Vector3(clad.ribD, pl.y - lo, clad.ribW), q);
                    }
                    int np = Mathf.Max(1, Mathf.RoundToInt(len / 1.5f));
                    for (int r = 0; r <= np; r++) { Vector2 c = a + d * (len * r / np) - on * 0.1f; mb.Box(3, new Vector3(c.x, pl.y + clad.railH / 2, c.y), new Vector3(0.05f, clad.railH, 0.05f), q); }
                    Vector2 cm2 = (a + b) / 2 - on * 0.1f;
                    mb.Box(3, new Vector3(cm2.x, pl.y + clad.railH, cm2.y), new Vector3(0.06f, 0.05f, len), q);
                    mb.Box(3, new Vector3(cm2.x, pl.y + 0.1f, cm2.y), new Vector3(0.04f, 0.04f, len), q);
                    continue;
                }
                // 갓돌: 벽 선에서 바깥으로 overhang, 안쪽으로 (폭 − overhang). 윗면 = 단 높이 + 높이
                Vector2 cm = (a + b) / 2 + on * (co - cw / 2);
                mb.Box(1, new Vector3(cm.x, pl.y + ch / 2 - 0.01f, cm.y), new Vector3(cw, ch + 0.02f, len), Quaternion.LookRotation(new Vector3(d.x, 0, d.y), Vector3.up));
                // 수축 줄눈: 변 끝에서 js마다(양 끝 1 m 안 제외), 벽면 0.005 m 앞
                int nj = Mathf.FloorToInt(len / js);
                for (int j = 1; j <= nj; j++)
                {
                    float sj = len * j / (nj + 1); if (sj < 1f || sj > len - 1f) continue;
                    Vector2 c = a + d * sj + on * 0.005f, q0 = c - d * jw / 2, q1 = c + d * jw / 2;
                    float oj = t.BaseHeight(c.x + on.x * 0.6f, c.y + on.y * 0.6f), lj = Mathf.Min(oj, pl.y) - 0.5f;
                    mb.Quad(2, V(q0, lj), V(q1, lj), V(q1, pl.y), V(q0, pl.y), new Vector3(on.x, 0, on.y), new Vector2(0, lj), new Vector2(jw, lj), new Vector2(jw, pl.y), new Vector2(0, pl.y));
                }
            }
            return count;
        }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        public class Clad { public float rib, ribD, ribW, railH; public string kind, basis; public Color color; }
        static Newtonsoft.Json.Linq.JArray CladList() => (Newtonsoft.Json.Linq.JArray)Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data + "/shape_defaults.json")))["outdoor"]?["retaining_cladding"];
        /// <summary>28단계: shape_defaults outdoor.retaining_cladding에서 이 단 변(a-b)에 맞는 마감. 없으면 null(콘크리트 옹벽).</summary>
        static Clad Cladding(string platform, Vector2 a, Vector2 b)
        {
            foreach (var o in CladList() ?? new Newtonsoft.Json.Linq.JArray())
            {
                if ((string)o["platform"] != platform) continue;
                Vector2 f = new((float)o["from"][0], (float)o["from"][1]), to = new((float)o["to"][0], (float)o["to"][1]); float tol = (float)o["tol_m"];
                if (Polygon2D.DistanceToSegment(a, f, to) > tol || Polygon2D.DistanceToSegment(b, f, to) > tol) continue;
                return new Clad { rib = (float)o["rib_spacing_m"], ribD = (float)o["rib_depth_m"], ribW = (float)o["rib_width_m"], railH = (float)o["rail_height_m"], kind = (string)o["kind"], basis = (string)o["basis"], color = FacadeConfig.Hex((string)o["color"]) };
            }
            return null;
        }
        static Material CladdingMaterial()
        {
            var first = (CladList() ?? new Newtonsoft.Json.Linq.JArray()).FirstOrDefault();
            return GreyboxMaterials.Get("RetainingCladding", first != null ? FacadeConfig.Hex((string)first["color"]) : new Color(0.3f, 0.3f, 0.32f), 0.35f, kind: first != null ? (string)first["kind"] : "metal_panel");
        }

        static System.Func<string, float> ShapeDefaultsOutdoor()
        {
            var o = (Newtonsoft.Json.Linq.JObject)Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.ShapeDefaultsJson)))["outdoor"];
            return k => (float)o[k];
        }

        // ---------------------------------------------------------------- 주변 블록

        /// <summary>
        /// 30단계 주변 시가지 대량 경로: 건물을 ChunkM m 격자(중심점 기준)로 묶어 청크마다 LODGroup 하나.
        ///  LOD0 = 창 격자 아틀라스(27단계), LOD1 = 단색 상자(그림자 드리움), LOD2 = 같은 단색 상자(그림자 안 드리움). 재질은 아틀라스 1개.
        ///  전환 거리(청크 중심까지, 추정): LodPlainM m 밖 단색, LodNoShadowM m 밖 그림자 off. LODGroup은 화면 높이 비율로 바뀌므로
        ///  size·시야각 60°·품질 lodBias로 그 거리에 맞는 비율을 계산해 넣는다(시야각이 다른 캡처에서는 조금 달라짐).
        /// </summary>
        public const float ChunkM = 200f, LodPlainM = 300f, LodNoShadowM = 600f;

        /// <summary>
        /// 30단계: 화면에 그려지는 지면 높이. 지형 메시 범위 안은 TerrainModel.Height, 밖은 원경 고리 메시(같은 함수로 다시 만듦)를 삼각형 보간.
        /// 주변 건물은 P0 ground_y(SRTM ±5 m) 대신 이 높이에 앉혀 뜨거나 묻히지 않게 한다.
        /// </summary>
        public sealed class GroundSampler
        {
            readonly TerrainModel t; readonly Rect inner; readonly Vector3[] v; readonly int[] tri;
            readonly Dictionary<(int, int), List<int>> cells = new(); const float C = 40f, Reach = 3000f;
            public GroundSampler(TerrainModel t)
            {
                this.t = t; Rect e = t.extent;
                float x0 = Mathf.Floor(e.xMin), z0 = Mathf.Floor(e.yMin), x1 = Mathf.Ceil(e.xMax), z1 = Mathf.Ceil(e.yMax);
                inner = Rect.MinMaxRect(x0, z0, x1, z1);
                var ring = FarRing(t, x0, z0, x1, z1, out _);
                v = ring.vertices; tri = ring.triangles; Object.DestroyImmediate(ring);
                for (int i = 0; i < tri.Length; i += 3)
                {
                    Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                    float mnx = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), mxx = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                    float mnz = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), mxz = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                    if (mnx > Reach || mxx < -Reach || mnz > Reach || mxz < -Reach) continue;
                    for (int gz = Mathf.FloorToInt(Mathf.Max(mnz, -Reach) / C); gz <= Mathf.FloorToInt(Mathf.Min(mxz, Reach) / C); gz++)
                        for (int gx = Mathf.FloorToInt(Mathf.Max(mnx, -Reach) / C); gx <= Mathf.FloorToInt(Mathf.Min(mxx, Reach) / C); gx++)
                        {
                            if (!cells.TryGetValue((gx, gz), out var l)) cells[(gx, gz)] = l = new List<int>();
                            l.Add(i);
                        }
                }
            }
            /// <summary>31단계: 기초용 보수적 높이. 지형 모델 안은 그 점을 둘러싼 1 m 격자 꼭짓점 4개 중 최저(메시 보간이 어떻게 되든 그보다 낮지 않음), 밖은 고리 메시 값.</summary>
            public float YMin(float x, float z)
            {
                if (!inner.Contains(new Vector2(x, z))) return Y(x, z);
                float gx = Mathf.Floor(x - inner.xMin) + inner.xMin, gz = Mathf.Floor(z - inner.yMin) + inner.yMin;
                return Mathf.Min(Mathf.Min(t.Height(gx, gz), t.Height(gx + Cell, gz)), Mathf.Min(t.Height(gx, gz + Cell), t.Height(gx + Cell, gz + Cell)));
            }
            public float Y(float x, float z)
            {
                if (inner.Contains(new Vector2(x, z))) return t.Height(x, z);
                if (!cells.TryGetValue((Mathf.FloorToInt(x / C), Mathf.FloorToInt(z / C)), out var l)) return float.NaN;
                foreach (int i in l)
                {
                    Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                    float den = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(den) < 1e-9f) continue;
                    float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / den, l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / den, l3 = 1 - l1 - l2;
                    if (l1 >= -1e-4f && l2 >= -1e-4f && l3 >= -1e-4f) return l1 * a.y + l2 * b.y + l3 * c.y;
                }
                return float.NaN;
            }
        }

        public static List<string> GenerateSurroundings(CampusModel model, TerrainModel t)
        {
            var log = new List<string>();
            ProjectPaths.EnsureFolder(SurrDir);
            var bundle = BuildingGenerator.LoadOrCreateBundle(SurrMeshes);
            var root = new GameObject("Surroundings");
            var meshes = new List<Mesh>();
            var atlasMat = SurroundingFacade.Material();
            var ground = new GroundSampler(t);
            // 화면 높이 비율 = size / (2·d·tan(시야각/2)) × lodBias
            const float Size = 100f; float k = Size * QualitySettings.lodBias / (2f * Mathf.Tan(30f * Mathf.Deg2Rad));
            float h1 = k / LodPlainM, h2 = k / LodNoShadowM;

            // 31단계 기초 연장: 바닥 = 외곽선 아래 그려지는 지면의 최저점(꼭짓점·변 위 2 m 간격·중심·안쪽 4 m 격자, 지형 모델 안은 1 m 격자 꼭짓점 최저).
            // 그 아래로 땅속 띠 FootingM. P0 ground_y(SRTM 30 m)와의 차이 상위 10동은 로그로.
            var gaps = new List<(SurroundingSpec s, Vector2 c, float centerY, float baseY, float diff)>();
            List<(SurroundingSpec s, List<Vector2> poly, float baseY)> Seat(IEnumerable<SurroundingSpec> specs, out int skipped, out int farOff, out float maxOff)
            {
                var r = new List<(SurroundingSpec, List<Vector2>, float)>(); skipped = 0; farOff = 0; maxOff = 0;
                foreach (var s in specs)
                {
                    if (float.IsNaN(s.heightM) || s.heightM <= 0 || s.footprint.Count < 3) { skipped++; continue; }
                    var poly = Polygon2D.Clean(s.footprint); if (poly.Count < 3) { skipped++; continue; }
                    var samples = new List<Vector2>(poly) { Polygon2D.Centroid(poly) };
                    for (int i = 0; i < poly.Count; i++)
                    {
                        Vector2 a = poly[i], b = poly[(i + 1) % poly.Count]; int n = Mathf.FloorToInt((b - a).magnitude / 2f);
                        for (int k2 = 1; k2 <= n; k2++) samples.Add(Vector2.Lerp(a, b, k2 / (n + 1f)));
                    }
                    var bb = Polygon2D.Bounds(poly);
                    for (float x = bb.xMin + 2; x < bb.xMax; x += 4) for (float z = bb.yMin + 2; z < bb.yMax; z += 4) if (Polygon2D.Contains(poly, new Vector2(x, z))) samples.Add(new Vector2(x, z));
                    float baseY = float.MaxValue;
                    foreach (var p in samples) { float y = ground.YMin(p.x, p.y); if (!float.IsNaN(y)) baseY = Mathf.Min(baseY, y); }
                    if (baseY == float.MaxValue) { skipped++; continue; }
                    if (!float.IsNaN(s.p0GroundY))
                    {
                        var c = samples[poly.Count]; float cy = ground.Y(c.x, c.y), off = Mathf.Abs(cy - s.p0GroundY);
                        maxOff = Mathf.Max(maxOff, off); if (off > 5f) farOff++;
                        gaps.Add((s, c, cy, baseY, s.p0GroundY - cy));
                    }
                    r.Add((s, poly, baseY));
                }
                return r;
            }

            (int chunks, int tris0, int tris1) Chunks(string group, List<(SurroundingSpec s, List<Vector2> poly, float baseY)> items)
            {
                var g = new GameObject(group); g.transform.SetParent(root.transform, false);
                var chunks = new Dictionary<(int, int), List<(SurroundingSpec s, List<Vector2> poly, float baseY)>>();
                foreach (var it in items)
                {
                    var c = Polygon2D.Centroid(it.poly);
                    var key = (Mathf.FloorToInt(c.x / ChunkM), Mathf.FloorToInt(c.y / ChunkM));
                    if (!chunks.TryGetValue(key, out var list)) chunks[key] = list = new();
                    list.Add(it);
                }
                int tris0 = 0, tris1 = 0;
                foreach (var kv in chunks.OrderBy(q => q.Key.Item2).ThenBy(q => q.Key.Item1))
                {
                    var cen = new Vector2((kv.Key.Item1 + 0.5f) * ChunkM, (kv.Key.Item2 + 0.5f) * ChunkM);
                    float gy = kv.Value.Average(q => q.baseY);
                    var origin = new Vector3(cen.x, 0, cen.y);
                    var mb0 = new MeshBuilder(1) { origin = origin }; var mb1 = new MeshBuilder(1) { origin = origin };
                    foreach (var (s, poly, baseY) in kv.Value)
                    {
                        SurroundingFacade.Build(mb0, 0, s, poly, baseY, baseY + s.heightM);
                        SurroundingFacade.BuildPlain(mb1, 0, s, poly, baseY, baseY + s.heightM);
                    }
                    string nm = $"SurrChunk_{group}_{kv.Key.Item1}_{kv.Key.Item2}";
                    var m0 = mb0.ToMesh(nm + "_LOD0"); var m1 = mb1.ToMesh(nm + "_LOD1");
                    meshes.Add(m0); meshes.Add(m1); tris0 += m0.triangles.Length / 3; tris1 += m1.triangles.Length / 3;
                    var go = new GameObject(nm); go.transform.SetParent(g.transform, false); go.transform.position = origin;
                    Renderer Part(string n, Mesh mesh, bool shadow)
                    {
                        var pg = new GameObject(n); pg.transform.SetParent(go.transform, false);
                        pg.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var r = pg.AddComponent<MeshRenderer>(); r.sharedMaterial = atlasMat;
                        r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                        GameObjectUtility.SetStaticEditorFlags(pg, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI);
                        return r;
                    }
                    var lg = go.AddComponent<LODGroup>();
                    lg.localReferencePoint = new Vector3(0, gy, 0); lg.size = Size;
                    lg.SetLODs(new[] { new LOD(h1, new[] { Part("LOD0", m0, true) }), new LOD(h2, new[] { Part("LOD1", m1, true) }), new LOD(0f, new[] { Part("LOD2", m1, false) }) });
                    lg.fadeMode = LODFadeMode.None;
                }
                return (chunks.Count, tris0, tris1);
            }

            // 32단계: 캠퍼스 경계 KeepM 안에 걸치는 주변 건물과 손배치 이웃만
            var keptSpecs = KeptSurroundings(model, out int outOfScope);
            log.Add($"주변 건물 범위(32단계, 사용자 지시 \"학교 근처만\"): 자료 {model.surroundings.Count}동 중 캠퍼스 경계에서 {KeepM:0} m 안에 걸치는 것(외곽선–경계 최단 거리)과 손배치 이웃(environment.json neighbor_buildings) {keptSpecs.Count}동 남김, {outOfScope}동 장면에서 뺌(자료 파일은 그대로). 손배치 이웃: {string.Join(", ", keptSpecs.Where(s => s.role == "neighbor").Select(s => s.name))}");
            var osm = Seat(keptSpecs, out int skipped, out int farOff, out float maxOff);
            var (c0, t0, t1) = Chunks("OSM", osm);
            foreach (var gq in gaps.OrderByDescending(q => Mathf.Abs(q.diff)).Take(10))
                log.Add($"주변 건물 지면 차이 상위(31단계): {gq.s.id} {gq.s.kind} ({gq.c.x:0}, {gq.c.y:0}) P0 ground_y {gq.s.p0GroundY:0.0}, 그려지는 지면(중심) {gq.centerY:0.0}, 차이 {gq.diff:+0.0;-0.0} m → 바닥 {gq.baseY:0.0}(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)");
            log.Add($"주변 블록: OSM·이웃 건물 높이 있는 {osm.Count}동 생성, 높이 없거나 지면 밖인 {skipped}동은 지어내지 않고 생략. 지면 = 모델 지형(범위 안)·원경 고리 메시(밖) 높이, P0 ground_y와 중심 차이 최대 {maxOff:0.0} m, 5 m 넘는 것 {farOff}동");

            string nbPath = ProjectPaths.NeighborhoodJson;
            if (!ProceduralVillas) log.Add("절차 빌라(30단계): 32단계부터 기본 off(TerrainGenerator.ProceduralVillas) → 장면·프리팹에 없음");
            else if (System.IO.File.Exists(nbPath))
            {
                var vr = NeighborhoodVillas.Generate(Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(nbPath)), model);
                var villas = Seat(vr.villas, out int vs, out _, out _);
                var (c1, v0, v1) = Chunks("Villas_Procedural", villas);
                log.Add($"절차 빌라(30단계, 추정, origin=procedural_villa): osm_sparse 칸 {vr.cells}개, 필지 {vr.parcels}개 중 {villas.Count}동(도로 {vr.byRoad}·건물 {vr.byBuilding}·학교·공원·캠퍼스 {vr.byArea}·지형 피복 자료 {vr.byCover}·칸 경계 {vr.byEdge} 피함, 지면 밖 {vs}), 청크 {c1}개, LOD0 삼각형 {v0}개·LOD1 {v1}개");
                c0 += c1; t0 += v0; t1 += v1;
            }
            BuildingGenerator.ReplaceMeshes(bundle, meshes, root);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, SurrPrefab);
            Object.DestroyImmediate(root);
            log.Add($"주변 시가지 경로(30단계, 추정): {ChunkM:0} m 청크 {c0}개(LODGroup), 재질 1개(창 격자 아틀라스). LOD0 창 무늬 삼각형 {t0}개, LOD1·2 단색 상자 {t1}개. 청크 중심 {LodPlainM:0} m 밖 단색, {LodNoShadowM:0} m 밖 그림자 off(시야각 60°, lodBias {QualitySettings.lodBias} 기준 화면 비율 {h1:0.000}·{h2:0.000})");
            return log;
        }
    }
}
