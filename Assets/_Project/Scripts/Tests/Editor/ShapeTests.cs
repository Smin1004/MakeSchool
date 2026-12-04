using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MakeSchool.Data;
using MakeSchool.EditorTools;
using MakeSchool.EditorTools.Generation;
using MakeSchool.EditorTools.Validation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>새 모양(박공, 고리, 물린 층)과 후보 출입구. 시험용 건물 T97_Test만 쓰고 실제 건물 값은 쓰지 않는다.</summary>
    public class ShapeTests
    {
        const string Code = "T97_Test", Dir = ProjectPaths.Buildings + "/" + Code;
        const string Rect = "\"footprint\":[{\"x\":0,\"z\":0},{\"x\":20,\"z\":0},{\"x\":20,\"z\":10},{\"x\":0,\"z\":10}]";
        const string Base = ",\"ground_floor_y\":0,\"floors_above\":3,\"floors_below\":0,\"floor_height_m\":3";
        const string Flat = "{\"block_id\":\"M\",\"kind\":\"main\"," + Rect + Base + ",\"parapet_m\":1.2,\"top_y\":10.2}";

        static string Gable(string ridge = "\"ridge_from\":{\"x\":0,\"z\":5},\"ridge_to\":{\"x\":20,\"z\":5}", string top = "12") =>
            "{\"block_id\":\"G\",\"kind\":\"main\"," + Rect + Base + ",\"parapet_m\":0,\"top_y\":" + top + ",\"roof\":{\"type\":\"gable\",\"eave_y\":9,\"ridge_y\":12," + ridge + ",\"conf\":\"시험\"}}";
        static string RingBlock(string inner) => "{\"block_id\":\"R\",\"kind\":\"rooftop\",\"shape\":\"ring\",\"supported_by\":\"M\",\"center\":{\"x\":10,\"z\":5},\"outer_radius_m\":4,\"inner_radius_m\":" + inner
            + ",\"ground_floor_y\":9,\"floors_above\":1,\"floors_below\":0,\"floor_height_m\":2,\"parapet_m\":0,\"top_y\":11}";
        static string Recess(string edges, string inset = "-1", string y = "\"y0\":3,\"y1\":6") =>
            Flat.Substring(0, Flat.Length - 1) + ",\"recess_bands\":[{" + y + ",\"edges\":[" + edges + "],\"inset_m\":" + inset + ",\"conf\":\"시험\",\"source\":\"시험\"}]}";
        static string Edge(float x0, float z0, float x1, float z1)
        {
            string s(float f) => f.ToString(CultureInfo.InvariantCulture);
            return "{\"edge\":\"E\",\"x0\":" + s(x0) + ",\"z0\":" + s(z0) + ",\"x1\":" + s(x1) + ",\"z1\":" + s(z1) + "}";
        }

        static CampusModel Load(string blocks, string entrances = "") => CampusDataLoader.Load(
            "{\"meta\":{\"elevation_datum_m\":40.0},\"buildings\":[{\"code\":\"" + Code + "\",\"ground_floor_y\":0,\"entrances\":[" + entrances + "],\"blocks\":[" + blocks + "]}]}");

        GameObject _go; BuildingGenerator.Result _res;

        [SetUp] public void SetUp() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Mesh Make(CampusModel m, string id)
        {
            if (_go != null) Object.DestroyImmediate(_go);
            _res = BuildingGenerator.Generate(m.buildings[0], null);
            _go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectPaths.BuildingPrefab(Code)));
            Physics.SyncTransforms();
            return _go.transform.Find("LOD0/" + id).GetComponent<MeshFilter>().sharedMesh;
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            AssetDatabase.DeleteAsset(Dir);
        }

        /// <summary>광선이 처음 닿는 점.</summary>
        static Vector3 Hit(float x, float y, float z, Vector3 dir)
        {
            Assert.IsTrue(Physics.Raycast(new Vector3(x, y, z), dir, out var h, 200f), $"({x}, {y}, {z}) {dir}: 닿는 면 없음");
            return h.point;
        }
        static float Down(float x, float z) => Hit(x, 100, z, Vector3.down).y;

        /// <summary>겉면이 닫혀 있으면 면적 벡터의 합이 0이다 (빠지거나 뒤집힌 면 검출).</summary>
        static void AssertClosed(Mesh m)
        {
            Vector3 sum = Vector3.zero; var v = m.vertices; var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3) sum += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            Assert.Less(sum.magnitude, 0.05f, "겉면이 닫혀 있지 않거나 뒤집힌 면이 있음");
        }

        [Test]
        public void GableHasRidgeEaveAndSlab()
        {
            var m = Load(Gable()); var k = m.buildings[0].blocks[0];
            Assert.IsEmpty(m.warnings, string.Join("\n", m.warnings));
            Assert.AreEqual(9f, k.RoofSlabY); Assert.AreEqual(12f, k.TopY);
            var mesh = Make(m, "G");
            AssertClosed(mesh);
            Assert.AreEqual(12f, mesh.bounds.max.y, 1e-3f);
            Assert.AreEqual(12f, Down(10.3f, 5.001f), 0.01f); Assert.AreEqual(10.5f, Down(10.3f, 2.5f), 0.01f);
            Assert.AreEqual(10.5f, Down(3, 7.5f), 0.01f); Assert.AreEqual(9.06f, Down(10.3f, 0.1f), 0.01f);
        }

        [Test]
        public void GableProblemsWarn()
        {
            Assert.IsTrue(Load(Gable(top: "13")).warnings.Any(w => w.Contains("ridge_y")));
            Assert.IsTrue(Load(Gable().Replace("\"floor_height_m\":3", "\"floor_height_m\":4")).warnings.Any(w => w.Contains("eave_y")));
            Assert.IsTrue(Load(Gable().Replace("\"parapet_m\":0", "\"parapet_m\":1.2")).warnings.Any(w => w.Contains("parapet_m")));
            Assert.IsNull(Load(Gable().Replace("\"gable\"", "\"dome\"")).buildings[0].blocks[0].roof);
            var mesh = Make(Load(Gable("\"ridge_from\":{\"x\":0,\"z\":50},\"ridge_to\":{\"x\":20,\"z\":50}")), "G");
            Assert.IsTrue(_res.notes.Any(n => n.StartsWith("경고") && n.Contains("박공")));
            Assert.AreEqual(9f, mesh.bounds.max.y, 1e-3f); AssertClosed(mesh);
        }

        [Test]
        public void RooftopOnGableIsCheckedAgainstEave()
        {
            string roof(int y) => ",{\"block_id\":\"T\",\"kind\":\"rooftop\",\"supported_by\":\"G\",\"footprint\":[{\"x\":5,\"z\":3},{\"x\":8,\"z\":3},{\"x\":8,\"z\":6},{\"x\":5,\"z\":6}],\"ground_floor_y\":" + y
                + ",\"floors_above\":1,\"floor_height_m\":4,\"parapet_m\":0,\"top_y\":" + (y + 4) + "}";
            Assert.IsTrue(SupportCheck.Run(Load(Gable() + roof(9))).Single().Ok);
            Assert.IsFalse(SupportCheck.Run(Load(Gable() + roof(12))).Single().Ok, "용마루가 아니라 처마(슬래브) 높이와 비교");
        }

        [Test]
        public void RingIsHollowAndTemporaryOnlyWhenUnknown()
        {
            var known = Load(Flat + "," + RingBlock("3"));
            AssertClosed(Make(known, "R"));
            Assert.AreEqual(11f, Down(13.5f, 5.1f), 1e-2f);
            Assert.AreEqual(9f, Down(10.1f, 5.2f), 1e-2f, "가운데는 비어 아래 지붕이 보임"); Assert.AreEqual(9f, Down(12.8f, 5.1f), 1e-2f);
            Assert.IsFalse(_res.notes.Any(n => n.Contains("추정(임시)")));
            Assert.IsFalse(ValidationReport.ShapeRows(new StringBuilder(), known));

            var unknown = Load(Flat + "," + RingBlock("-1"));
            Make(unknown, "R");
            float th = ShapeDefaults.RingThickness;
            Assert.AreEqual(11f, Down(14 - th * 0.5f, 5.1f), 1e-2f); Assert.AreEqual(9f, Down(14 - th - 0.15f, 5.1f), 1e-2f);
            Assert.IsTrue(_res.notes.Any(n => n.Contains("추정(임시)")));
            var sb = new StringBuilder();
            Assert.IsTrue(ValidationReport.ShapeRows(sb, unknown)); StringAssert.Contains("추정(임시)", sb.ToString());
        }

        [Test]
        public void RingSupportCountsOnlyTheRing()
        {
            Assert.IsTrue(SupportCheck.Run(Load(Flat + "," + RingBlock("3"))).Single().Ok);
            var e = SupportCheck.Run(Load(Flat + "," + RingBlock("3").Replace("\"z\":5}", "\"z\":1}"))).Single();
            Assert.Less(e.coverage, 0.9f, "몸통 밖으로 나간 고리"); Assert.AreEqual(Mathf.PI * 7f, e.areaM2, 0.3f);
        }

        [Test]
        public void RecessMovesOnlyTheGivenWallAndBand()
        {
            foreach (string e in new[] { Edge(0, 0, 20, 0), Edge(20, 0, 0, 0) }) // 데이터의 변 방향이 반대여도 찾는다
            {
                var mesh = Make(Load(Recess(e, "2")), "M");
                Assert.IsFalse(_res.notes.Any(n => n.StartsWith("경고")), string.Join("\n", _res.notes));
                AssertClosed(mesh);
                Assert.AreEqual(0f, Hit(10.3f, 1.5f, -10, Vector3.forward).z, 1e-2f);
                Assert.AreEqual(2f, Hit(10.3f, 4.6f, -10, Vector3.forward).z, 1e-2f);
                Assert.AreEqual(0f, Hit(10.3f, 7.5f, -10, Vector3.forward).z, 1e-2f);
                Assert.AreEqual(20f, Hit(30, 4.6f, 5.2f, Vector3.left).x, 1e-2f, "다른 벽은 그대로");
                Assert.AreEqual(6f, Hit(10.3f, 4.6f, 1, Vector3.up).y, 1e-2f); Assert.AreEqual(3f, Hit(10.3f, 4.6f, 1, Vector3.down).y, 1e-2f);
            }
        }

        [Test]
        public void RecessUnknownDepthIsTemporary()
        {
            var m = Load(Recess(Edge(0, 0, 20, 0) + "," + Edge(20, 0, 20, 10)));
            AssertClosed(Make(m, "M"));
            Assert.AreEqual(ShapeDefaults.RecessInset, Hit(10.3f, 4.6f, -10, Vector3.forward).z, 1e-2f);
            Assert.AreEqual(20 - ShapeDefaults.RecessInset, Hit(30, 4.6f, 5.2f, Vector3.left).x, 1e-2f);
            Assert.IsTrue(_res.notes.Any(n => n.Contains("추정(임시)")));
            var sb = new StringBuilder();
            Assert.IsTrue(ValidationReport.ShapeRows(sb, m)); StringAssert.Contains("변 2/2개", sb.ToString());
        }

        [Test]
        public void RecessNextToNearlyParallelWallMakesAStep()
        {
            string fp = "\"footprint\":[{\"x\":0,\"z\":0},{\"x\":8,\"z\":0},{\"x\":20,\"z\":0.5},{\"x\":20,\"z\":10},{\"x\":0,\"z\":10}]";
            var mesh = Make(Load(Recess(Edge(0, 0, 8, 0), "1").Replace(Rect, fp)), "M");
            Assert.IsFalse(_res.notes.Any(n => n.StartsWith("경고")), string.Join("\n", _res.notes));
            AssertClosed(mesh);
            Assert.AreEqual(1f, Hit(7.5f, 4.6f, -10, Vector3.forward).z, 1e-2f);
            Assert.AreEqual(0.02f, Hit(8.5f, 4.6f, -10, Vector3.forward).z, 0.02f);
        }

        [Test]
        public void RecessProblemsWarnAndKeepTheWall()
        {
            void Expect(string block, string why)
            {
                var mesh = Make(Load(block), "M");
                Assert.IsTrue(_res.notes.Any(n => n.StartsWith("경고") && n.Contains(why)), why + "\n" + string.Join("\n", _res.notes));
                AssertClosed(mesh);
                Assert.AreEqual(0f, Hit(10.3f, 4.6f, -10, Vector3.forward).z, 1e-2f, "벽은 그대로");
            }
            Expect(Recess(Edge(50, 50, 70, 50)), "맞는 변 없음");
            Expect(Recess(Edge(0, 0, 10, 0)), "한쪽 모서리만 맞음");
            Expect(Recess(Edge(0, 0, 20, 0), "12"), "꼬임");
            Expect(Recess(Edge(0, 0, 20, 0), y: "\"y0\":30,\"y1\":33"), "밖이라");
        }

        [Test]
        public void ExposedBasementUsesWallMaterialAndBuriedPartStaysBasement()
        {
            // 지하 2개 층(Y -6~0), 주변 지형은 평평하게 Y -2 → -2~0은 밖에서 보이고 -6~-2는 땅속
            string block = "{\"block_id\":\"M\",\"kind\":\"main\"," + Rect + ",\"ground_floor_y\":0,\"floors_above\":3,\"floors_below\":2,\"floor_height_m\":3,\"basement_floor_height_m\":3,\"parapet_m\":1.2,\"top_y\":10.2}";
            var m = Load(block);
            for (int i = 0; i < 4; i++) m.spots.Add(new SpotElevation { name = "s" + i, pos = new Vector2(i % 2 * 100 - 50, i / 2 * 100 - 50), y = -2 });
            var t = TerrainModel.Build(m, null);
            Assert.AreEqual(-2f, t.SurfaceHeight(10, -1), 1e-3f);
            BuildingGenerator.Generate(m.buildings[0], t);
            _go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectPaths.BuildingPrefab(Code)));
            var mesh = _go.transform.Find("LOD0/M").GetComponent<MeshFilter>().sharedMesh;
            float y0 = _go.transform.position.y;
            var v = mesh.vertices;
            float Max(int sub) => mesh.GetTriangles(sub).Select(i => v[i].y + y0).Max();
            float Min(int sub) => mesh.GetTriangles(sub).Select(i => v[i].y + y0).Min();
            // 서브메시 0 = 벽, 3 = 지하
            Assert.AreEqual(-2f, Min(0), 1e-3f, "드러난 지하층 벽은 지상 벽 재질");
            Assert.LessOrEqual(Max(3), -2f + 1e-3f, "지하 재질은 땅속 부분만");
            Assert.AreEqual(-6f, Min(3), 1e-3f);
        }

        [Test]
        public void CandidateEntranceIsMarkerOnly()
        {
            string e(string status) => "{\"x\":10,\"z\":-5,\"ground_y\":7.7,\"source\":\"시험\",\"conf\":\"추정\"" + status + "}";
            var cand = Load(Flat, e(",\"status\":\"candidate\""));
            Make(cand, "M");
            Assert.IsNotNull(_go.transform.Find("Entrances/Entrance_0_Candidate"));
            Assert.IsFalse(TerrainSources(cand).Any(s => s.StartsWith("entrance")), "후보는 지형 제어점이 아님");
            Assert.IsTrue(TerrainSources(Load(Flat, e(""))).Any(s => s.StartsWith("entrance")));
        }

        static List<string> TerrainSources(CampusModel m)
        {
            for (int i = 0; i < 4; i++) m.spots.Add(new SpotElevation { name = "s" + i, pos = new Vector2(i % 2 * 100 - 50, i / 2 * 100 - 50), y = 0 });
            return TerrainModel.Build(m, null).controlSources;
        }
    }
}
