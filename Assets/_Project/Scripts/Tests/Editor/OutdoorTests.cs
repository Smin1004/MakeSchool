using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.EditorTools;
using MakeSchool.EditorTools.Generation;
using NUnit.Framework;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>외부 환경(나무·숲·옹벽·펜스) 규칙. 시험용 지형과 선만 쓴다.</summary>
    public class OutdoorTests
    {
        static OutdoorGenerator.Config C => OutdoorGenerator.Config.Load();

        /// <summary>y = slope × x인 평면 지형. 보도 하나(x축과 나란한 z = 0 선)를 넣을 수 있다.</summary>
        static (CampusModel, TerrainModel) World(float slope, bool path = false)
        {
            var m = CampusDataLoader.Load("{\"meta\":{\"elevation_datum_m\":40.0},\"buildings\":[]}");
            for (int i = 0; i < 4; i++) { float x = i % 2 * 200 - 100, z = i / 2 * 200 - 100; m.spots.Add(new SpotElevation { name = "s" + i, pos = new Vector2(x, z), y = slope * x }); }
            if (path) m.paths.Add(new PathSpec { id = "way/test", group = "paths", kind = "footway", points = { new Vector3(-30, 0, 0), new Vector3(30, 0, 0) } });
            string widths = File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.PathWidthsJson));
            return (m, TerrainModel.Build(m, null, widths));
        }

        [Test]
        public void TreeHeightComesFromCrownDiameterRatio()
        {
            var (a, _) = OutdoorGenerator.Tree(C, Vector3.zero, 4f, true);
            Assert.AreEqual(4f * C.heightPerCrownEvergreen, a.bounds.max.y, 1e-3f);
            float CrownR(Mesh m) { var tri = m.GetTriangles(1).Concat(m.GetTriangles(2)).ToArray(); return tri.Max(i => new Vector2(m.vertices[i].x, m.vertices[i].z).magnitude); }
            Assert.AreEqual(2f, CrownR(a), 1e-3f, "수관 반지름 = 데이터 지름/2 (침엽 덩어리)");
            var (b, b1) = OutdoorGenerator.Tree(C, Vector3.zero, 4f, false);
            Assert.AreEqual(4f * C.heightPerCrownOther, b.bounds.max.y, 1e-3f);
            Assert.AreEqual(2f, CrownR(b), 1e-3f, "활엽 덩어리");
            Assert.AreEqual(TreeBuilder.Subs, b.subMeshCount); Assert.Greater(b.GetTriangles(0).Length, b1.GetTriangles(0).Length, "가까이만 가지");
            Assert.Less(b1.triangles.Length, b.triangles.Length, "LOD1은 단순");
        }

        [Test]
        public void ForestIsDeterministicInsideAndAvoidsBuildings()
        {
            var (_, t) = World(0);
            var f = new ForestSpec { id = "forest/test", outline = new List<Vector2> { new(0, 0), new(40, 0), new(40, 40), new(0, 40) } };
            var a = OutdoorGenerator.ForestPoints(f, C, new List<List<Vector2>>(), t);
            Assert.Greater(a.Count, 10);
            Assert.IsTrue(a.All(p => p.Item1.x > 0 && p.Item1.x < 40 && p.Item1.y > 0 && p.Item1.y < 40));
            CollectionAssert.AreEqual(a, OutdoorGenerator.ForestPoints(f, C, new List<List<Vector2>>(), t), "같은 id면 같은 배치");
            var house = new List<Vector2> { new(0, 0), new(20, 0), new(20, 40), new(0, 40) };
            Assert.IsTrue(OutdoorGenerator.ForestPoints(f, C, new List<List<Vector2>> { house }, t).All(p => p.Item1.x > 20));
        }

        [Test]
        public void WallHeightComesOnlyFromTerrainAndLeavesPathsOpen()
        {
            var (m, t) = World(0.5f, path: true);
            var w = new LineFeatureSpec { id = "wall/test", points = new List<Vector2> { new(0, -10), new(0, 10) } };
            var mb = new MeshBuilder(1); var notes = new List<string>(); float maxH = 0;
            int made = OutdoorGenerator.Wall(mb, w, C, t, m, new List<List<Vector2>>(), notes, ref maxH);
            var mesh = mb.ToMesh("w");
            float probe = C.wallProbe;
            Assert.AreEqual(0.5f * probe, mesh.bounds.max.y, 1e-3f, "윗면 = 높은 쪽 지형");
            Assert.AreEqual(-0.5f * probe - 0.5f, mesh.bounds.min.y, 1e-3f, "밑면 = 낮은 쪽 지형 − 0.5");
            float clear = t.paths.Width(m.paths[0]) * 0.5f + C.wallPathClear;
            Assert.IsFalse(mesh.vertices.Any(v => Mathf.Abs(v.z) < clear - 1.01f), "보도 자리는 비움");
            Assert.Less(made, 20); Assert.IsTrue(notes.Any(n => n.Contains("길")));
        }

        [Test]
        public void FenceFollowsTheGround()
        {
            var (_, t) = World(0.3f);
            var mb = new MeshBuilder(1);
            OutdoorGenerator.Fence(mb, new List<Vector2> { new(0, 0), new(10, 0), new(10, 5), new(0, 5) }, 3f, C, t);
            var v = mb.ToMesh("f").vertices;
            foreach (var p in v.Where(p => p.y > t.SurfaceHeight(p.x, p.z) + 1f)) Assert.AreEqual(t.SurfaceHeight(p.x, p.z) + 3f, p.y, 0.05f);
        }
    }
}
