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
            Assert.AreEqual(17, m.groundCover.Count);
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
            foreach (var n in new[] { "Greybox_Ground", "Greybox_GroundPaved", "Greybox_GroundForest", "Greybox_GroundGrass", "Greybox_GroundSoil" })
                CollectionAssert.Contains(mats, n);
        }
    }
}
