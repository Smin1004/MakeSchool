using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.EditorTools;
using MakeSchool.EditorTools.Generation;
using MakeSchool.Geo;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>지면 피복(environment.json ground_cover): 칠하는 순서, 미확인 = 기본값, 숲은 건물 안에서 빠짐, 숲 나무도 건물 밖.</summary>
    public class GroundCoverTests
    {
        static List<Vector2> Sq(float x0, float z0, float x1, float z1) => new() { new(x0, z0), new(x1, z0), new(x1, z1), new(x0, z1) };

        [Test]
        public void LaterItemsWinUnknownIsDefaultAndForestSkipsBuildings()
        {
            var items = new[]
            {
                new GroundCoverSpec { id = "1", cover = "포장", outline = Sq(0, 0, 100, 100) },
                new GroundCoverSpec { id = "2", cover = "미확인", outline = Sq(0, 0, 10, 10) },
                new GroundCoverSpec { id = "3", cover = "숲", outline = Sq(50, 50, 100, 100) },
                new GroundCoverSpec { id = "4", cover = "잔디·관목", outline = Sq(90, 90, 100, 100) },
                new GroundCoverSpec { id = "5", cover = "맨흙", outline = Sq(20, 70, 30, 80) },
            };
            var c = new GroundCover.Classifier(items, new[] { Sq(60, 60, 70, 70) });
            Assert.AreEqual(GroundCover.Paved, c.At(new Vector2(20, 20)));
            Assert.AreEqual(GroundCover.Default, c.At(new Vector2(5, 5)), "미확인은 기본값(뒤 항목이라 포장을 덮음)");
            Assert.AreEqual(GroundCover.Forest, c.At(new Vector2(80, 80)));
            Assert.AreEqual(GroundCover.Paved, c.At(new Vector2(65, 65)), "건물 외곽선 안은 숲 바닥을 빼고 아래 항목");
            Assert.AreEqual(GroundCover.Grass, c.At(new Vector2(95, 95)), "뒤 항목이 앞을 덮음");
            Assert.AreEqual(GroundCover.Soil, c.At(new Vector2(25, 75)));
            Assert.AreEqual(GroundCover.Default, c.At(new Vector2(200, 200)), "어느 항목에도 없으면 기본값");
        }

        [Test]
        public void RealGroundCoverUsesReferencedOutlines()
        {
            var m = CampusMenu.LoadModel();
            Assert.AreEqual(18, m.groundCover.Count); // P0 5c9ee00 ground/18 브리지 동쪽 계단식 화단
            var pitch = m.groundCover.Single(g => g.refId == "pitch");
            Assert.AreEqual("pitch.footprint", pitch.outlineFrom); Assert.GreaterOrEqual(pitch.outline.Count, 3);
            foreach (var g in m.groundCover.Where(g => g.refId.StartsWith("forest/")))
                CollectionAssert.AreEqual(m.forests.Single(f => f.id == g.refId).outline, g.outline, g.id);
            StringAssert.Contains("뒤의 항목이 앞의 항목을 덮음", m.groundCoverRule);
        }

        [Test]
        public void ForestTreesStayOutsideEveryBuildingOutline()
        {
            var m = CampusMenu.LoadModel(); var t = CampusMenu.LoadTerrain(m);
            var bl = GroundCover.BuildingOutlines(m);
            foreach (var f in m.forests)
                foreach (var (p, _) in OutdoorGenerator.ForestPoints(f, OutdoorGenerator.Config.Load(), bl, t))
                    Assert.IsFalse(bl.Any(o => Polygon2D.Contains(o, p)), $"{f.id} 나무 {p}가 건물 외곽선 안");
        }

        [Test]
        public void TerrainChunksUseGroundCoverMaterials()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TerrainGenerator.TerrainPrefab);
            var mats = prefab.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).Select(x => x.name).Distinct().ToList();
            foreach (var n in new[] { "Greybox_Ground", "Greybox_GroundPaved", "Greybox_GroundForest", "Greybox_GroundGrass", "Greybox_GroundSoil", "Greybox_GroundUrban" })
                CollectionAssert.Contains(mats, n);
        }

        [Test]
        public void OutsideCampusIsUrbanAndInsideIsDefault()
        {
            var items = new[] { new GroundCoverSpec { id = "1", cover = "포장", outline = Sq(40, 40, 60, 60) } };
            var c = new GroundCover.Classifier(items, new List<Vector2>[0], Sq(0, 0, 100, 100));
            Assert.AreEqual(GroundCover.Default, c.At(new Vector2(10, 10)));
            Assert.AreEqual(GroundCover.Urban, c.At(new Vector2(150, 10)), "캠퍼스 경계 밖 = 도시 지면");
            Assert.AreEqual(GroundCover.Paved, c.At(new Vector2(50, 50)));
        }

        [Test]
        public void BoundaryTrianglesAreCutAlongTheCoverOutline()
        {
            var items = new[] { new GroundCoverSpec { id = "1", cover = "포장", outline = Sq(0.4f, -5, 5, 5) } };
            var c = new GroundCover.Classifier(items, new List<Vector2>[0]);
            var pieces = c.Pieces(new List<Vector2> { new(0, 0), new(0, 1), new(1, 0) }); // 2D 시계 방향(지형과 같음)
            float paved = pieces.Where(q => q.code == GroundCover.Paved).Sum(q => Polygon2D.Area(q.poly));
            float rest = pieces.Where(q => q.code == GroundCover.Default).Sum(q => Polygon2D.Area(q.poly));
            Assert.AreEqual(0.18f, paved, 1e-4f, "x ≥ 0.4 부분 = 0.6²/2");
            Assert.AreEqual(0.5f - 0.18f, rest, 1e-4f);
            foreach (var q in pieces) Assert.Less(Polygon2D.SignedArea(q.poly), 0, "조각도 원래 삼각형과 같은 감기");

            // 메시로: 1 m 격자 한 칸(삼각형 2개)을 x = 0.4에서 나눔
            var mesh = new Mesh();
            mesh.SetVertices(new List<Vector3> { new(0, 0, 0), new(1, 0, 0), new(0, 0, 1), new(1, 0, 1) });
            mesh.SetNormals(Enumerable.Repeat(Vector3.up, 4).ToList()); mesh.SetUVs(0, new List<Vector2> { new(0, 0), new(1, 0), new(0, 1), new(1, 1) });
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            var area = new double[GroundCover.Names.Length]; int clipped = 0;
            var mats = GroundCover.Split(mesh, Vector2.zero, c, null, area, ref clipped);
            Assert.AreEqual(2, mats.Length); Assert.AreEqual(2, clipped);
            Assert.AreEqual(0.6, area[GroundCover.Paved], 1e-4); Assert.AreEqual(0.4, area[GroundCover.Default], 1e-4);
            var n = mesh.normals; var v = mesh.vertices;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3) Assert.Greater(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).y, 0, "위를 향함");
            }
            Object.DestroyImmediate(mesh);
        }

        /// <summary>
        /// 31단계: 주변 건물·절차 빌라가 뜨지 않는다. 건물 바닥(LOD1 단색 상자의 맨 아래 + 땅속 띠 FootingM)이
        /// 외곽선 꼭짓점·중심 아래 그려지는 지면(지형 청크·원경 고리 메시에 위에서 쏜 광선)보다 0.1 m 넘게 높으면 실패.
        /// </summary>
        [Test]
        public void SurroundingBuildingsSitOnTheRenderedGround()
        {
            var surr = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TerrainGenerator.SurrPrefab));
            var terr = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TerrainGenerator.TerrainPrefab));
            try
            {
                foreach (var mf in terr.GetComponentsInChildren<MeshFilter>()) if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                Physics.SyncTransforms();
                var bottom = new Dictionary<(int, int), float>();
                foreach (var mf in surr.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "LOD1"))
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var w = mf.transform.TransformPoint(v); var key = (Mathf.RoundToInt(w.x * 20), Mathf.RoundToInt(w.z * 20));
                        bottom[key] = bottom.TryGetValue(key, out var y) ? Mathf.Min(y, w.y) : w.y;
                    }
                var m = CampusMenu.LoadModel();
                var nb = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(ProjectPaths.NeighborhoodJson));
                var specs = TerrainGenerator.KeptSurroundings(m, out _).Concat(TerrainGenerator.ProceduralVillas ? NeighborhoodVillas.Generate(nb, m).villas : new List<SurroundingSpec>()).Where(s => !float.IsNaN(s.heightM) && s.heightM > 0 && s.footprint.Count >= 3).ToList();
                int checkedN = 0, missing = 0; var bad = new List<string>();
                foreach (var s in specs)
                {
                    var poly = Polygon2D.Clean(s.footprint); if (poly.Count < 3) continue;
                    var ys = poly.Select(p => bottom.TryGetValue((Mathf.RoundToInt(p.x * 20), Mathf.RoundToInt(p.y * 20)), out var y) ? y : float.NaN).Where(y => !float.IsNaN(y)).ToList();
                    if (ys.Count == 0) { missing++; continue; }
                    float floor = ys.Min() + SurroundingFacade.FootingM;
                    checkedN++;
                    foreach (var p in poly.Append(Polygon2D.Centroid(poly)))
                    {
                        if (!Physics.Raycast(new Vector3(p.x, 3000, p.y), Vector3.down, out var hit, 6000)) continue;
                        if (floor > hit.point.y + 0.1f) { bad.Add($"{s.id} ({p.x:0.0}, {p.y:0.0}) 바닥 {floor:0.00} > 지면 {hit.point.y:0.00}"); break; }
                    }
                }
                Assert.Greater(checkedN, TerrainGenerator.ProceduralVillas ? 4000 : 20, "검사한 건물 수");
                Assert.Less(missing, specs.Count / 100 + 1, "메시에서 바닥을 못 찾은 건물");
                Assert.IsEmpty(bad, $"뜬 건물 {bad.Count}동: " + string.Join("; ", bad.Take(5)));
            }
            finally { Object.DestroyImmediate(surr); Object.DestroyImmediate(terr); }
        }

        /// <summary>
        /// 32단계 범위: 남긴 주변 건물은 손배치 이웃이거나 외곽선이 캠퍼스 경계에서 KeepM 안에 걸친다.
        /// 장면(프리팹)의 건물 꼭짓점도 경계에서 KeepM + 남긴 건물 중 가장 큰 외곽 상자 대각선 안에만 있다.
        /// </summary>
        [Test]
        public void SurroundingsStayNearTheCampus()
        {
            var m = CampusMenu.LoadModel();
            var bd = TerrainGenerator.CampusBoundary(m);
            Assert.IsNotNull(bd, "campus_boundary");
            var kept = TerrainGenerator.KeptSurroundings(m, out int dropped);
            Assert.Greater(dropped, 0, "100 m 밖 건물을 뺌");
            Assert.IsTrue(kept.Any(s => s.role == "neighbor"), "손배치 이웃 유지");
            foreach (var s in kept.Where(s => s.role != "neighbor"))
                Assert.LessOrEqual(TerrainGenerator.PolyDistance(Polygon2D.Clean(s.footprint), bd), TerrainGenerator.KeepM + 1e-3f, s.id);
            float diag = kept.Where(s => s.footprint.Count >= 3).Max(s => { var b = Polygon2D.Bounds(s.footprint); return b.size.magnitude; });
            var far = kept.Where(s => s.role == "neighbor").SelectMany(s => s.footprint).ToList();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TerrainGenerator.SurrPrefab);
            int n = 0;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "LOD1"))
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var w = mf.transform.TransformPoint(v); var q = new Vector2(w.x, w.z); n++;
                    float d = Polygon2D.Contains(bd, q) ? 0 : Polygon2D.DistanceToEdges(bd, q);
                    if (d > TerrainGenerator.KeepM + diag) Assert.IsTrue(far.Any(p => (p - q).magnitude < diag), $"경계에서 {d:0} m 떨어진 꼭짓점 ({q.x:0}, {q.y:0})");
                }
            Assert.Greater(n, 0);
        }

        /// <summary>30단계: 주변 건물은 200 m 청크마다 LODGroup(창 무늬 → 단색 → 그림자 off), 재질은 아틀라스 1개.</summary>
        [Test]
        public void SurroundingsAreChunkedWithLodsAndOneMaterial()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TerrainGenerator.SurrPrefab);
            Assert.IsNotNull(prefab);
            var groups = prefab.GetComponentsInChildren<LODGroup>();
            Assert.Greater(groups.Length, 0, "청크 LODGroup");
            Assert.AreEqual(groups.Length, prefab.GetComponentsInChildren<Transform>().Count(x => x.name.StartsWith("SurrChunk_")), "청크마다 LODGroup");
            var villas = prefab.transform.Find("Villas_Procedural");
            if (TerrainGenerator.ProceduralVillas) { Assert.IsNotNull(villas, "절차 빌라는 따로 묶음(나중에 다른 자료로 바꿀 수 있게)"); Assert.Greater(villas.GetComponentsInChildren<LODGroup>().Length, 0); }
            else Assert.IsNull(villas, "32단계: 절차 빌라 기본 off");
            var mats = prefab.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).Distinct().ToList();
            Assert.AreEqual(1, mats.Count, "재질 1개");
            foreach (var g in groups)
            {
                var lods = g.GetLODs();
                Assert.AreEqual(3, lods.Length);
                Assert.Greater(lods[0].screenRelativeTransitionHeight, lods[1].screenRelativeTransitionHeight, "가까울수록 자세히");
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, lods[2].renderers[0].shadowCastingMode, "먼 청크는 그림자 off");
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, lods[1].renderers[0].shadowCastingMode);
                Assert.Less(lods[1].renderers[0].GetComponent<MeshFilter>().sharedMesh.triangles.Length, lods[0].renderers[0].GetComponent<MeshFilter>().sharedMesh.triangles.Length + 1, "단색 상자가 창 무늬보다 가벼움");
            }
        }

        [Test]
        public void FarRingHidesTheLowerSkyWithoutColliders()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TerrainGenerator.TerrainPrefab);
            var ring = prefab.transform.Find("Terrain_FarRing");
            Assert.IsNotNull(ring);
            Assert.IsNull(ring.GetComponent<Collider>(), "원경 고리는 걷는 땅이 아님");
            CollectionAssert.AreEqual(new[] { "Greybox_FarRingCover", "Greybox_FarRingNear" }, ring.GetComponent<MeshRenderer>().sharedMaterials.Select(x => x.name).ToArray()); // 30단계 토지피복, 31단계 근거리 도로 텍스처(메시 1개, 서브메시 2개)
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, ring.GetComponent<MeshRenderer>().shadowCastingMode, "원경은 그림자 안 드리움");
            var b = ring.GetComponent<MeshFilter>().sharedMesh.bounds;
            float outer = (float)CampusLighting.Cfg()["far_ring"]["outer_m"];
            Assert.Greater(b.extents.x, outer, "가장자리에서 outer_m 넘게 퍼짐");
            Assert.Less(outer + 2000, (float)CampusLighting.Cfg()["camera_far_clip_m"], "먼 클립 안에 들어옴");
            var mesh = ring.GetComponent<MeshFilter>().sharedMesh; var v = mesh.vertices; var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3) Assert.Greater(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).y, 0, "위를 향함");
        }
    }
}
