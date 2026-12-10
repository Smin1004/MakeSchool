using System.Linq;
using MakeSchool.Data;
using MakeSchool.EditorTools.Generation;
using MakeSchool.EditorTools.Validation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>blocks[] 규칙: mass_status, supported_by, 지붕 슬래브 = top_y − parapet_m. 가짜 건물 T99_Test로 확인한다.</summary>
    public class BlockRulesTests
    {
        const string Sq = "[{\"x\":0,\"z\":0},{\"x\":20,\"z\":0},{\"x\":20,\"z\":20},{\"x\":0,\"z\":20}]";
        const string In = "[{\"x\":5,\"z\":5},{\"x\":10,\"z\":5},{\"x\":10,\"z\":10},{\"x\":5,\"z\":10}]";
        const string Out = "[{\"x\":40,\"z\":5},{\"x\":45,\"z\":5},{\"x\":45,\"z\":10},{\"x\":40,\"z\":10}]";

        // 관측 지붕고(슬래브) 12.0, 파라펫 1.2 → top_y 13.2
        static string Main => "{\"block_id\":\"M\",\"kind\":\"main\",\"footprint\":" + Sq + ",\"ground_floor_y\":0,\"floors_above\":4,\"floors_below\":0,\"floor_height_m\":3,\"parapet_m\":1.2,\"top_y\":13.2}";

        static string Roof(string fp, float gf, string extra) => "{\"block_id\":\"R\",\"kind\":\"rooftop\",\"footprint\":" + fp + ",\"ground_floor_y\":" + gf.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + ",\"floors_above\":1,\"floors_below\":0,\"floor_height_m\":3,\"parapet_m\":0,\"top_y\":15" + extra + "}";

        static CampusModel Load(params string[] blocks) => CampusDataLoader.Load(
            "{\"meta\":{\"elevation_datum_m\":40.0},\"buildings\":[{\"code\":\"T99_Test\",\"ground_floor_y\":0,\"blocks\":[" + string.Join(",", blocks) + "]}]}");

        [Test]
        public void MissingMassStatusMeansInclude()
        {
            var b = Load(Main, Roof(In, 12, ",\"supported_by\":\"M\"")).buildings[0];
            Assert.AreEqual(2, b.blocks.Count); Assert.AreEqual(0, b.heldBlocks.Count);
        }

        [Test]
        public void HoldIsExcludedButKeptForReport()
        {
            var b = Load(Main, Roof(In, 12, ",\"supported_by\":\"M\",\"mass_status\":\"hold\",\"hold_reason\":\"이유\"")).buildings[0];
            Assert.AreEqual("M", b.blocks.Single().id);
            Assert.AreEqual("R", b.heldBlocks.Single().id);
            Assert.AreEqual("이유", b.heldBlocks[0].holdReason);
        }

        [Test]
        public void SlabIsTopMinusParapet() => Assert.AreEqual(12f, Load(Main).buildings[0].blocks[0].RoofSlabY, 1e-4f);

        [Test]
        public void RooftopOnSlabPasses()
        {
            foreach (string by in new[] { ",\"supported_by\":\"M\"", "" })
            {
                var e = SupportCheck.Run(Load(Main, Roof(In, 12, by))).Single();
                Assert.IsTrue(e.Ok, e.ToString()); Assert.AreEqual(0f, e.levelGap, 1e-3f);
            }
        }

        [Test]
        public void RooftopOnParapetTopIsReported()
        {
            var e = SupportCheck.Run(Load(Main, Roof(In, 13.2f, ",\"supported_by\":\"M\""))).Single();
            Assert.IsFalse(e.Ok); Assert.AreEqual(1.2f, e.levelGap, 1e-3f);
        }

        [Test]
        public void UnsupportedOrDanglingIsReported()
        {
            Assert.IsFalse(SupportCheck.Run(Load(Main, Roof(Out, 12, ",\"supported_by\":\"M\""))).Single().Ok, "몸통 밖 옥탑");
            Assert.IsTrue(SupportCheck.Run(Load(Main, Roof(In, 12, ",\"supported_by\":\"X\""))).Single().supportedByMissing);
            string heldMain = Main.Replace("\"kind\":\"main\"", "\"kind\":\"main\",\"mass_status\":\"hold\"");
            Assert.IsTrue(SupportCheck.Run(Load(heldMain, Roof(In, 12, ",\"supported_by\":\"M\""))).Single().supportedByMissing, "보류 블록은 지지 블록이 될 수 없음");
        }

        [Test]
        public void AlongFollowsTheSideNearVia()
        {
            var ring = new[] { new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 10), new Vector2(0, 10) };
            Vector2 a = new Vector2(5, -1), b = new Vector2(5, 11);
            var right = TerrainModel.Along(ring, a, b, new Vector2(12, 5));
            var left = TerrainModel.Along(ring, a, b, new Vector2(-2, 5));
            CollectionAssert.AreEqual(new[] { new Vector2(5, 0), new Vector2(10, 0), new Vector2(10, 10), new Vector2(5, 10) }, right);
            CollectionAssert.AreEqual(new[] { new Vector2(5, 0), new Vector2(0, 0), new Vector2(0, 10), new Vector2(5, 10) }, left);
        }

        [Test]
        public void TerrainPassesObservedPointsAndKeepsSrtmOutOfCampus()
        {
            var m = MakeSchool.EditorTools.CampusMenu.LoadModel(); var t = MakeSchool.EditorTools.CampusMenu.LoadTerrain(m);
            Assert.Less(TerrainReport.MaxObservedError(t), 0.02f, "관측점을 지나야 함");
            var campus = m.areas.Find(a => a.role == "campus_boundary");
            for (int i = 0; i < t.controls.Count; i++)
                if (t.controlSources[i].StartsWith("SRTM"))
                    Assert.IsFalse(MakeSchool.Geo.Polygon2D.Contains(campus.footprint, new Vector2(t.controls[i].x, t.controls[i].z)), "캠퍼스 안 SRTM 점");
        }

        [Test]
        public void GeneratedPrefabFollowsData()
        {
            string dir = MakeSchool.EditorTools.ProjectPaths.Buildings + "/T99_Test";
            try
            {
                var held = Roof(Out, 12, ",\"mass_status\":\"hold\"").Replace("\"R\"", "\"H\"");
                var b = Load(Main, Roof(In, 12, ",\"supported_by\":\"M\""), held).buildings[0];
                BuildingGenerator.Generate(b, null);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MakeSchool.EditorTools.ProjectPaths.BuildingPrefab("T99_Test"));
                var lod = prefab.transform.Find("LOD0");
                Assert.AreEqual(2, lod.Cast<Transform>().Count(t => t.name != "Details" && t.name != "Signs"), "보류 블록은 만들지 않는다(외관 디테일 묶음 Details는 블록이 아님)");
                Bounds R(string n) { var r = lod.Find(n).GetComponent<MeshFilter>().sharedMesh.bounds; r.center += prefab.transform.position; return r; }
                Assert.AreEqual(12f, R("R").min.y, 1e-3f, "옥탑 바닥 = 지지 슬래브 (지면까지 내리지 않음)");
                Assert.AreEqual(15f, R("R").max.y, 1e-3f);
                Assert.AreEqual(13.2f, R("M").max.y, 1e-3f, "몸통 최고 = top_y");

                // 같은 입력으로 다시 만들면 메시·프리팹 파일이 바이트까지 같아야 한다 (LFS에 같은 형상이 쌓이지 않게)
                string[] files = { MakeSchool.EditorTools.ProjectPaths.BuildingMeshes("T99_Test"), MakeSchool.EditorTools.ProjectPaths.BuildingPrefab("T99_Test") };
                AssetDatabase.SaveAssets();
                var before = files.Select(System.IO.File.ReadAllText).ToArray();
                BuildingGenerator.Generate(b, null);
                AssetDatabase.SaveAssets();
                for (int i = 0; i < files.Length; i++)
                {
                    string after = System.IO.File.ReadAllText(files[i]);
                    if (before[i] == after) continue;
                    var x = before[i].Split('\n'); var y = after.Split('\n');
                    int d = 0; while (d < x.Length && d < y.Length && x[d] == y[d]) d++;
                    Assert.Fail($"{files[i]} 재생성 결과가 다름: {d + 1}번째 줄 \"{(d < x.Length ? x[d] : "")}\" → \"{(d < y.Length ? y[d] : "")}\"");
                }
            }
            finally { AssetDatabase.DeleteAsset(dir); }
        }
    }
}
