using System.Linq;
using System.Text.RegularExpressions;
using MakeSchool.Buildings;
using MakeSchool.Data;
using MakeSchool.EditorTools;
using MakeSchool.EditorTools.Generation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace MakeSchool.Tests
{
    /// <summary>부착 부품: 재생성 뒤에도 남아 있고, 값이 바뀌면 벽·층을 따라가며, 기준점이 없으면 경고만 낸다. 가짜 건물 T98_Test와 시험용 상자로 확인한다.</summary>
    public class AttachmentTests
    {
        const string Code = "T98_Test", Dir = ProjectPaths.Buildings + "/" + Code, BoxPath = Dir + "/Attachments/TestBox.prefab";

        // 동쪽 변 (20,0)→(20,20)의 5 m 지점이 기준
        const string Square = "[0,0],[20,0],[20,20],[0,20]";

        static CampusModel Load(string outline = Square, int floors = 4, float fh = 3f, string id = "M", string extra = "")
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            return CampusDataLoader.Load("{\"meta\":{\"elevation_datum_m\":40.0},\"buildings\":[{\"code\":\"" + Code + "\",\"ground_floor_y\":0,\"blocks\":[{\"block_id\":\"" + id
                + "\",\"kind\":\"main\",\"footprint\":[" + outline + "],\"ground_floor_y\":0,\"floors_above\":" + floors + ",\"floors_below\":1,\"floor_height_m\":" + fh.ToString(ci)
                + ",\"basement_floor_height_m\":3,\"parapet_m\":1.2,\"top_y\":" + (floors * fh + 1.2f).ToString(ci) + extra + "}]}]}");
        }

        GameObject _box; BuildingAttachment _att;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ProjectPaths.EnsureFolder(Dir + "/Attachments");
            var src = GameObject.CreatePrimitive(PrimitiveType.Cube); src.name = "TestBox";
            var prefab = PrefabUtility.SaveAsPrefabAsset(src, BoxPath);
            Object.DestroyImmediate(src);
            _box = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            _box.transform.SetPositionAndRotation(new Vector3(20.5f, 6.5f, 5), Quaternion.Euler(0, 90, 0)); // 3F(Y 6)에서 0.5 위, 벽 밖 0.5
            _att = _box.AddComponent<BuildingAttachment>();
            _att.building = Code;
            AttachmentSync.Capture(_att, Load());
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(Dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        void Expect(CampusModel m, Vector3 pos)
        {
            var log = AttachmentSync.Sync(new[] { _att }, m);
            Assert.IsFalse(log.Any(l => l.StartsWith("경고")), string.Join("\n", log));
            Assert.Less((pos - _box.transform.position).magnitude, 0.01f, $"기대 {pos}, 실제 {_box.transform.position}");
        }

        [Test]
        public void CaptureRecordsBlockFloorEdgeDistance()
        {
            Assert.AreEqual("M", _att.blockId); Assert.AreEqual("3F", _att.floor);
            Assert.AreEqual(new Vector2(20, 0), _att.edgeStart); Assert.AreEqual(new Vector2(20, 20), _att.edgeEnd);
            Assert.AreEqual(5f, _att.distance, 1e-3f); Assert.AreEqual(0.5f, _att.height, 1e-3f); Assert.AreEqual(0.5f, _att.outward, 1e-3f); Assert.AreEqual(0f, _att.yaw, 1e-2f);
            Assert.IsEmpty(AttachmentSync.Sync(new[] { _att }, Load()), "바뀐 것이 없으면 건드리지 않는다");
        }

        [Test]
        public void SurvivesRegenerationAndFollowsNewValues()
        {
            BuildingGenerator.Generate(Load().buildings[0], null);
            string before = System.IO.File.ReadAllText(BoxPath), guid = AssetDatabase.AssetPathToGUID(BoxPath);
            var m = Load("[0,0],[21.5,0],[21.5,20],[0,20]", 5, 3.4f); // 동쪽 벽 1.5 m 이동, 5층, 층고 3.4
            BuildingGenerator.Generate(m.buildings[0], null);
            Assert.IsTrue(_box != null, "씬의 부품이 남아 있어야 함");
            Assert.AreEqual(before, System.IO.File.ReadAllText(BoxPath), "부품 프리팹을 덮어쓰지 않아야 함");
            Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(BoxPath));
            Expect(m, new Vector3(22f, 7.3f, 5)); // 3F = 6.8, +0.5
            Expect(Load(), new Vector3(20.5f, 6.5f, 5)); // 데이터를 되돌리면 정확히 돌아옴
        }

        [Test]
        public void FindsEdgeWhenIndexChanges() =>
            Expect(Load("[0,20],[0,10],[-1,10],[-1,0],[10,0],[10,-0.8],[20,-0.8],[20,20]"), new Vector3(20.5f, 6.5f, 5)); // 변 번호·시작 모서리 0.8 m 변화. 끝 모서리가 그대로라 그쪽에서 잰 거리 유지

        [Test]
        public void SplitEdgeKeepsDistanceFromUnmovedCorner()
        {
            // 동쪽 벽이 z=12에서 1 m 들어가며 둘로 나뉨. 시작 모서리가 그대로인 아래쪽 변을 고른다
            Expect(Load("[0,0],[20,0],[20,12],[19,12],[19,20],[0,20]"), new Vector3(20.5f, 6.5f, 5));
        }

        void ExpectMissing(CampusModel m, string why)
        {
            Vector3 p = _box.transform.position;
            LogAssert.Expect(LogType.Warning, new Regex("기준점을 못 찾음.*" + why));
            var log = AttachmentSync.Sync(new[] { _att }, m);
            Assert.AreEqual(1, log.Count(l => l.StartsWith("경고")));
            Assert.IsTrue(_box != null, "지우지 않아야 함"); Assert.AreEqual(p, _box.transform.position, "그 자리에 두어야 함");
        }

        [Test] public void MissingBlockWarns() => ExpectMissing(Load(id: "X"), "블록 'M' 없음");
        [Test] public void HeldBlockWarns() => ExpectMissing(Load(extra: ",\"mass_status\":\"hold\""), "보류");
        [Test] public void MissingFloorWarns() => ExpectMissing(Load(floors: 2), "층 '3F' 없음");
        [Test] public void MovedEdgeWarns() => ExpectMissing(Load("[0,0],[30,-5],[30,25],[0,20]"), "맞는 변 없음");
        [Test] public void ShortenedEdgeWarns() => ExpectMissing(Load("[0,0],[20,0],[20,4],[10,4],[10,20],[0,20]"), "변이 짧아져");
    }
}
