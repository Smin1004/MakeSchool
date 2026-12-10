using System.IO;
using System.Linq;
using MakeSchool.EditorTools;
using MakeSchool.EditorTools.Generation;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>22단계: 건물명 간판(signage.json 자리, 공식 명칭, 정적 아틀라스)과 데이터 room_type·lab_kind로 정하는 방 종류.</summary>
    public class SignageAndRoomTypeTests
    {
        [Test]
        public void PositionSentencesBecomeEndQuarterOrCenter()
        {
            Assert.AreEqual(("북쪽", "end"), BuildingSigns.ParsePosition("위쪽 돌출 박스의 맨 윗단 띠, 면 왼쪽(북쪽) 끝에서 시작"));
            Assert.AreEqual(("서쪽", "end"), BuildingSigns.ParsePosition("면 서쪽(사진 오른쪽) 끝, 최상층 창 바로 위"));
            Assert.AreEqual(("남쪽", "end"), BuildingSigns.ParsePosition("맨 위 흰 띠(최상층 창 위), 면 남쪽 끝 곡면 쪽에 가까운 자리"));
            Assert.AreEqual(((string)null, "center"), BuildingSigns.ParsePosition("서쪽(사진 오른쪽) 블록의 맨 위 난간 벽"), "블록을 가리키는 방위는 블록 안 가운데");
            Assert.AreEqual(("동쪽", "quarter"), BuildingSigns.ParsePosition("마당 쪽 가운데 박공 탑의 동쪽(사진 왼쪽) 본관 난간 벽"));
            Assert.AreEqual(((string)null, "quarter_right"), BuildingSigns.ParsePosition("타워 맨 위 띠(최상층 창 위), 면 가운데보다 오른쪽"));
            Assert.AreEqual(((string)null, "center"), BuildingSigns.ParsePosition("원통 계단실 맨 위 띠(띠창 위)"));
            // 북쪽 면을 밖에서 보면 오른쪽은 서쪽
            Assert.AreEqual(new Vector2(-1, 0), BuildingSigns.Right(new Vector2(0, 1)));
        }

        [Test]
        public void LetterColourComesFromTheFirstPhraseWithLetters()
        {
            Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;
            Assert.AreEqual(Hex("#C9B27C"), BuildingSigns.ColorOf("밝은 금색·베이지 글자, 회색 금속 띠 위", out _));
            Assert.AreEqual(Hex("#F1F1EE"), BuildingSigns.ColorOf("흰 글자, 파란 원통 벽 위", out _));
            Assert.AreEqual(Hex("#36475C"), BuildingSigns.ColorOf("어두운 회청색 글자, 흰 벽 위", out _), "벽 색 '흰'이 아니라 글자 색");
            Assert.AreEqual(Hex("#2F3236"), BuildingSigns.ColorOf("흰 원형 엠블럼 + 글자 한 줄. 정문 사진에서는 밝은 띠 위 어두운 글자로, 학생회관 사진(배경)에서는 짙은 띠 위 흰 글자로 보임", out _), "엠블럼 색이 아니라 정문 사진의 글자 색");
            Assert.Less(BuildingSigns.Contrast(Hex("#2F3236"), Hex("#3B3E42")), 2f, "흥학관: 어두운 글자 + 짙은 띠 → 대비 낮음(밝은 금속 톤으로 바꿈)");
            Assert.Greater(BuildingSigns.Contrast(Hex("#C9CDD2"), Hex("#3B3E42")), 4f);
        }

        [Test]
        public void EverySignedBuildingHasStaticAtlasLettersOnItsPrefab()
        {
            var signs = (JArray)JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, BuildingSigns.SignageJson)))["signs"];
            var campus = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.CampusJson)));
            var atlas = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, BuildingSigns.AtlasJson)));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Texture2D>(BuildingSigns.AtlasPng), "정적 아틀라스 PNG");
            foreach (var s in signs.Where(x => (string)x["kind"] == "name"))
            {
                string code = (string)s["code"], name = (string)campus["buildings"].First(b => (string)b["code"] == code)["name"];
                Assert.IsTrue(name.All(c => ((string)atlas["chars"]).Contains(c)), $"{code} {name}: 아틀라스에 글자");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectPaths.BuildingPrefab(code));
                var go = prefab.transform.Find("LOD0/Signs");
                Assert.IsNotNull(go, $"{code}: LOD0/Signs");
                var mr = go.GetComponent<MeshRenderer>();
                Assert.AreEqual(BuildingSigns.AtlasPng, AssetDatabase.GetAssetPath(mr.sharedMaterial.GetTexture("_BaseMap")), code);
                Assert.AreEqual(name.Length * 3 * 2, go.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3, $"{code}: 글자마다 사각형 3겹");
                Assert.IsTrue(prefab.GetComponent<LODGroup>().GetLODs()[1].renderers.Contains(mr), $"{code}: LOD1에서도 보임");
            }
        }

        [Test]
        public void RoomTypeComesFromDataBeforeNameRules()
        {
            var data = JObject.Parse(@"{""floors"":[
                {""floor"":""3"",""facilities"":[{""name"":""실습실"",""kind"":""실습"",""room_type"":""lab"",""lab_kind"":""cooking""}]},
                {""floor"":""4"",""facilities"":[{""name"":""실습실"",""kind"":""실습"",""room_type"":""lab"",""lab_kind"":""""}]},
                {""floor"":""5"",""facilities"":[{""name"":""학생식당"",""kind"":""편의"",""room_type"":""cafe"",""lab_kind"":""""},{""name"":""박물관"",""kind"":""행정·기타"",""room_type"":""other"",""lab_kind"":""""},{""name"":""제2강의실"",""kind"":""강의"",""room_type"":"""",""lab_kind"":""""}]}]}");
            InteriorFurniture.Begin("T_Test", data);
            Assert.AreEqual("lab_cooking", InteriorFurniture.TypeOf("실습실", "실습", "3"), "같은 이름도 층마다 lab_kind");
            Assert.AreEqual("lab", InteriorFurniture.TypeOf("실습실", "실습", "4"), "lab_kind 없으면 일반 실험대");
            Assert.AreEqual("cafe", InteriorFurniture.TypeOf("학생식당", "편의", "5"));
            Assert.AreEqual("empty", InteriorFurniture.TypeOf("박물관", "행정·기타", "5"), "other → 빈 방 (이름 규칙의 office보다 데이터가 먼저)");
            InteriorFurniture.TypeOf("제2강의실", "강의", "5", out bool fromData);
            Assert.IsFalse(fromData); Assert.AreEqual("lecture", InteriorFurniture.TypeOf("제2강의실", "강의", "5"), "room_type이 없으면 이름 규칙");
            foreach (var m in InteriorFurniture.ModuleNames) { InteriorFurniture.Module(m, out var foot); Assert.Greater(foot.x * foot.y, 0f, m); }
        }
    }
}
