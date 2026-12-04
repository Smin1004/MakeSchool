using System.Linq;
using MakeSchool.Data;
using MakeSchool.EditorTools;
using MakeSchool.EditorTools.Generation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>입면 v2: facade_rules 해석, 창·커튼월 메시, LOD. 시험용 건물 T96_Test와 시험용 규칙만 쓴다.</summary>
    public class FacadeTests
    {
        const string Code = "T96_Test", Dir = ProjectPaths.Buildings + "/" + Code;
        const string Rect = "\"footprint\":[{\"x\":0,\"z\":0},{\"x\":20,\"z\":0},{\"x\":20,\"z\":10},{\"x\":0,\"z\":10}]";
        const string Main = "{\"block_id\":\"M\",\"kind\":\"main\"," + Rect + ",\"ground_floor_y\":0,\"floors_above\":3,\"floors_below\":0,\"floor_height_m\":3,\"parapet_m\":1.2,\"top_y\":10.2}";
        // 남쪽 변 (0,0)→(20,0)
        const string South = "{\"block_id\":\"M\",\"edge\":0,\"x0\":0,\"z0\":0,\"x1\":20,\"z1\":0}";

        static string Zone(string id, int bays, string window, string curtain, string edges = South, string bands = "") =>
            "{\"zone_id\":\"" + id + "\",\"bays\":" + bays + ",\"window_type\":\"" + window + "\",\"curtain_wall\":\"" + curtain + "\",\"edges\":[" + edges + "],\"bands\":[" + bands + "]}";
        static string Band(int from, int to, string window = "", string curtain = "") =>
            "{\"label\":\"띠\",\"floor_from\":" + from + ",\"floor_to\":" + to + ",\"window_type\":\"" + window + "\",\"curtain_wall\":\"" + curtain + "\"}";
        static FacadePlan Plan(params string[] zones) => FacadePlan.Parse("{\"meta\":{\"version\":\"시험\"},\"buildings\":[{\"code\":\"" + Code
            + "\",\"faces\":[{\"face\":\"S\",\"status\":\"observed\",\"zones\":[" + string.Join(",", zones) + "]},{\"face\":\"N\",\"status\":\"placeholder\",\"zones\":[]}]}]}");
        static BuildingSpec Load(string blocks = Main) => CampusDataLoader.Load("{\"meta\":{\"elevation_datum_m\":40.0},\"buildings\":[{\"code\":\"" + Code + "\",\"ground_floor_y\":0,\"blocks\":[" + blocks + "]}]}").buildings[0];

        BuildingGenerator.Result _res; GameObject _prefab;

        [SetUp] public void SetUp() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        [TearDown] public void TearDown() => AssetDatabase.DeleteAsset(Dir);

        Mesh Make(FacadePlan plan, string blocks = Main)
        {
            _res = BuildingGenerator.Generate(Load(blocks), null, plan);
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectPaths.BuildingPrefab(Code));
            return _prefab.transform.Find("LOD0/M_Facade")?.GetComponent<MeshFilter>().sharedMesh;
        }

        [Test]
        public void ClassifyReadsOnlyWhatIsWritten()
        {
            Assert.AreEqual(FacadePlan.Kind.Curtain, FacadePlan.Classify("", "격자형 유리 커튼월", -1, out _));
            Assert.AreEqual(FacadePlan.Kind.Ribbon, FacadePlan.Classify("층별 띠창", "저층 모서리 유리", -1, out string why));
            StringAssert.Contains("위치를 몰라", why);
            Assert.AreEqual(FacadePlan.Kind.Bays, FacadePlan.Classify("격자 창", "", 3, out _));
            Assert.AreEqual(FacadePlan.Kind.None, FacadePlan.Classify("", "", 3, out _));
            Assert.AreEqual(FacadePlan.Kind.None, FacadePlan.Classify("", "중앙 커튼월", -1, out _));
        }

        [Test]
        public void BaysMakeThatManyWindowsPerFloorOnTheRightWall()
        {
            var mesh = Make(Plan(Zone("main", 3, "격자 창", "")));
            Assert.AreEqual(9, _res.windows, "3층 × 3칸");
            Assert.IsNotNull(mesh);
            Assert.Less(mesh.bounds.max.z + _prefab.transform.position.z, 0f, "남쪽 벽 바깥에만");
            Assert.AreEqual(1, Plan(Zone("main", 3, "격자 창", "")).placeholderFaces);
        }

        [Test]
        public void UnknownBaysBecomeOneRibbonPerFloor()
        {
            Make(Plan(Zone("main", -1, "세로 띠창", "")));
            Assert.AreEqual(3, _res.windows);
            StringAssert.Contains("가로 띠창", Plan(Zone("main", -1, "세로 띠창", "")).rows.Single().result);
        }

        [Test]
        public void CurtainWallCoversTheWholeWall()
        {
            var mesh = Make(Plan(Zone("main", -1, "", "격자형 유리 커튼월")));
            Assert.AreEqual(0, _res.windows);
            var b = mesh.bounds; b.center += _prefab.transform.position;
            Assert.AreEqual(0f, b.min.x, 0.01f); Assert.AreEqual(20f, b.max.x, 0.01f); Assert.AreEqual(0f, b.min.y, 0.01f); Assert.AreEqual(9f, b.max.y, 0.01f);
        }

        [Test]
        public void NothingIsInventedWhenPositionIsUnknown()
        {
            Assert.IsNull(Make(Plan(Zone("main", -1, "", "저층 유리"))), "위치를 모르는 커튼월만 있으면 창 없음");
            var amb = Plan(Zone("left", 2, "창", ""), Zone("right", 2, "창", ""));
            Assert.IsEmpty(amb.walls);
            Assert.IsTrue(amb.rows.All(r => r.result.Contains("위치를 모르는 구역 2개")));
            var noEdge = Plan(Zone("main", 2, "창", "", edges: ""));
            Assert.IsEmpty(noEdge.walls); StringAssert.Contains("벽 미확보", noEdge.rows.Single().result);
            var bandNoFloor = Plan(Zone("main", 2, "창", "", bands: Band(-1, -1, curtain: "유리 커튼월")));
            Assert.IsEmpty(bandNoFloor.walls[0].bands); StringAssert.Contains("층 미확보", bandNoFloor.rows.Single().result);
        }

        [Test]
        public void BandsWithFloorNumbersOverrideTheZone()
        {
            Make(Plan(Zone("main", 2, "창", "", bands: Band(2, 3, curtain: "유리 커튼월"))));
            Assert.AreEqual(2, _res.windows, "1층만 2칸 창, 2~3층은 커튼월");
        }

        [Test]
        public void MissingWallWarnsAndIsSkipped()
        {
            var mesh = Make(Plan(Zone("main", 2, "창", "", edges: "{\"block_id\":\"M\",\"edge\":0,\"x0\":50,\"z0\":50,\"x1\":70,\"z1\":50}")));
            Assert.IsNull(mesh);
            Assert.IsTrue(_res.notes.Any(n => n.StartsWith("경고") && n.Contains("벽을 못 찾음")), string.Join("\n", _res.notes));
        }

        [Test]
        public void WindowsFollowARecessedWall()
        {
            string recessed = Main.Substring(0, Main.Length - 1) + ",\"recess_bands\":[{\"y0\":3,\"y1\":6,\"edges\":[{\"edge\":\"S\",\"x0\":0,\"z0\":0,\"x1\":20,\"z1\":0}],\"inset_m\":2}]}";
            var mesh = Make(Plan(Zone("main", 1, "창", "")), recessed);
            float z0 = _prefab.transform.position.z, off = FacadeConfig.D("glass_offset_m");
            var zs = mesh.vertices.Select(v => v.z + z0).ToList();
            Assert.IsTrue(zs.Any(z => Mathf.Abs(z - (2 - off)) < 0.02f), "2층 창은 물린 벽 앞");
            Assert.IsTrue(zs.Any(z => Mathf.Abs(z + off) < 0.02f), "1·3층 창은 원래 벽 앞");
        }

        [Test]
        public void LodsAreMassWithWindowsThenMassWithBandsThenMassOnly()
        {
            Make(Plan(Zone("main", 3, "격자 창", "")));
            var lods = _prefab.GetComponent<LODGroup>().GetLODs();
            Assert.AreEqual(3, lods.Length);
            Assert.IsTrue(lods[0].renderers.Any(r => r.name == "M_Facade"));
            Assert.IsFalse(lods[1].renderers.Any(r => r.name == "M_Facade"));
            var l2 = lods[2].renderers.Single();
            Assert.AreEqual("LOD2", l2.transform.parent.name);
            Assert.IsNull(l2.GetComponent<Collider>()); Assert.IsNull(_prefab.transform.Find("LOD0/M_Facade").GetComponent<Collider>());
            int T(Renderer r) => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
            Assert.Less(T(l2), T(lods[1].renderers.Single()));
            Assert.AreEqual(10.2f, l2.GetComponent<MeshFilter>().sharedMesh.bounds.max.y + _prefab.transform.position.y, 0.01f, "LOD2 최고 = top_y");
        }

        [Test]
        public void PaletteFallsBackToTheFaceZone()
        {
            Assert.AreEqual(FacadeConfig.Pick("B07_Library/N/face", "glass"), FacadeConfig.Pick("B07_Library/N/없는구역", "glass"));
            Assert.IsNull(FacadeConfig.Pick("T96_Test/S/main", "wall"));
        }
    }
}
