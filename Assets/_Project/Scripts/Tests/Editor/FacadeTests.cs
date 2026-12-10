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
    /// <summary>입면 v2: facade_rules 해석, 창·커튼월 메시(LOD1 평면 입면), 공용 모듈(LOD0), 문·캐노피. 시험용 건물 T96_Test와 시험용 규칙만 쓴다.</summary>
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
        static BuildingSpec Load(string blocks = Main, string entrances = "") => CampusDataLoader.Load("{\"meta\":{\"elevation_datum_m\":40.0},\"buildings\":[{\"code\":\"" + Code + "\",\"ground_floor_y\":0,\"blocks\":[" + blocks + "],\"entrances\":[" + entrances + "]}]}").buildings[0];

        BuildingGenerator.Result _res; GameObject _prefab;

        [SetUp] public void SetUp() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        [TearDown] public void TearDown() { AssetDatabase.DeleteAsset(Dir); FacadeModules.DiscardScratch(); }

        static Mesh Shared(MakeSchool.Buildings.FacadeModule m) => AssetDatabase.LoadAllAssetsAtPath(FacadeModules.BundlePath).OfType<Mesh>().FirstOrDefault(x => x.name == m.module);

        /// <summary>생성하고 LOD1의 평면 입면 메시를 돌려준다(없으면 null).</summary>
        Mesh Make(FacadePlan plan, string blocks = Main, string entrances = "")
        {
            _res = BuildingGenerator.Generate(Load(blocks, entrances), null, plan);
            _prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectPaths.BuildingPrefab(Code));
            return _prefab.transform.Find("LOD1/M_Facade")?.GetComponent<MeshFilter>().sharedMesh;
        }

        MakeSchool.Buildings.FacadeModule[] Modules() => _prefab.GetComponentsInChildren<MakeSchool.Buildings.FacadeModule>(true);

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

        static FacadePlan PlanWithPlaceholder(string zone, string exposure = "outer", string neighbor = "") => FacadePlan.Parse("{\"meta\":{\"version\":\"시험\"},\"buildings\":[{\"code\":\"" + Code
            + "\",\"faces\":[" + (zone == null ? "" : "{\"face\":\"S\",\"status\":\"observed\",\"zones\":[" + zone + "]},")
            + "{\"face\":\"N\",\"status\":\"placeholder\",\"zones\":[],\"walls\":[{\"block_id\":\"M\",\"edge\":2,\"x0\":20,\"z0\":10,\"x1\":0,\"z1\":10,\"exposure\":\"" + exposure + "\",\"neighbor_block_id\":\"" + neighbor + "\"}]}]}]}");

        [Test]
        public void PlaceholderWallsUseTheBuildingsObservedPatternScaledToLength()
        {
            // 관측 S: 3칸 / 20 m → N 20 m에도 3칸, 추정 표시
            var plan = PlanWithPlaceholder(Zone("main", 3, "격자 창", ""));
            var n = plan.walls.Single(w => w.face == "N");
            Assert.IsTrue(n.estimated); Assert.AreEqual(FacadePlan.Kind.Bays, n.kind); Assert.AreEqual(3, n.bays);
            StringAssert.StartsWith("추정(같은 건물 관측 패턴 적용", n.why);
            Make(plan);
            Assert.AreEqual(18, _res.windows, "S 3층×3 + N 3층×3");
            Assert.IsTrue(Modules().Where(m => m.edge == 2).All(m => m.basis.StartsWith("추정 면")));

            // 관측 패턴이 없으면 강의동 기본값(칸 3.6 m, 폭 비율 0.45)
            var d = PlanWithPlaceholder(null).walls.Single();
            Assert.AreEqual(0.45f, d.widthRatio, 1e-5f); StringAssert.Contains("강의동 기본값", d.why);
            Make(PlanWithPlaceholder(null));
            Assert.AreEqual(3 * 5, _res.windows, "(20 − 2×여백) / 3.6 m ≈ 5칸 × 3층");

            // 가려진 벽은 창 없음
            Assert.IsEmpty(PlanWithPlaceholder(Zone("main", 3, "격자 창", ""), "hidden").walls.Where(w => w.face == "N"));
        }

        /// <summary>관측 면인데 색만 남은 구역(22단계): 메모에 유리 → 커튼월(추정), 정보 없음 → 같은 건물 패턴(추정), 패널 → 그대로 색만.</summary>
        [Test]
        public void ColourOnlyObservedZonesGetEstimatedWindowsUnlessPanel()
        {
            string Z(string material, string bands) => "{\"zone_id\":\"main\",\"bays\":-1,\"window_type\":\"\",\"curtain_wall\":\"\",\"material\":\"" + material + "\",\"edges\":[" + South + "],\"bands\":[" + bands + "]}";
            var g = Plan(Z("금속 프레임 격자 + 유리", "")).walls.Single(w => w.face == "S");
            Assert.AreEqual(FacadePlan.Kind.Curtain, g.kind); Assert.IsTrue(g.estimated); StringAssert.StartsWith("추정(관측 메모에 유리", g.why);
            Assert.AreEqual(FacadePlan.Kind.Curtain, Plan(Z("", Band(-1, -1, "", "맨 아래층 유리 로비"))).walls.Single(w => w.face == "S").kind, "층 미확보 띠의 유리");
            var n = Plan(Z("", "")).walls.Single(w => w.face == "S");
            Assert.AreEqual(FacadePlan.Kind.Bays, n.kind); Assert.IsTrue(n.estimated); StringAssert.Contains("강의동 기본값", n.why);
            var p = Plan(Z("금속 패널", "")).walls.Single(w => w.face == "S");
            Assert.AreEqual(FacadePlan.Kind.None, p.kind); Assert.IsFalse(p.estimated);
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
            // 22단계(브레인 결정): 위치를 모르는 유리 메모만 있으면 관측으로 만들지 않고 "추정" 커튼월로 표시해 채운다
            var est = Plan(Zone("main", -1, "", "저층 유리")).walls.Single();
            Assert.IsTrue(est.estimated); StringAssert.StartsWith("추정(관측 메모에 유리", est.why);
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
        public void LodsAreModulesThenFlatFacadeThenMassOnly()
        {
            Make(Plan(Zone("main", 3, "격자 창", "")));
            var lods = _prefab.GetComponent<LODGroup>().GetLODs();
            Assert.AreEqual(3, lods.Length);
            var mod = lods[0].renderers.Single(r => r.name == "M_Modules");
            Assert.AreEqual(9, mod.GetComponentsInChildren<MakeSchool.Buildings.FacadeModule>().Length, "LOD0 = 매스 + 창 모듈 9개(합친 메시 하나)");
            Assert.IsFalse(lods[0].renderers.Any(r => r.name == "M_Facade"));
            Assert.IsTrue(lods[1].renderers.Any(r => r.name == "M_Facade"), "LOD1 = 매스 + 평면 입면");
            Assert.IsFalse(lods[1].renderers.Any(r => r.name == "M_Modules"));
            var l2 = lods[2].renderers.Single();
            Assert.AreEqual("LOD2", l2.transform.parent.name);
            Assert.IsNull(l2.GetComponent<Collider>()); Assert.IsNull(_prefab.transform.Find("LOD1/M_Facade").GetComponent<Collider>());
            int T(Renderer r) => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
            Assert.Less(T(l2), T(lods[1].renderers.Single(r => r.name == "M")));
            Assert.AreEqual(10.2f, l2.GetComponent<MeshFilter>().sharedMesh.bounds.max.y + _prefab.transform.position.y, 0.01f, "LOD2 최고 = top_y");
        }

        /// <summary>창 모듈: 같은 크기는 Shared/Facade의 메시 하나를 같이 쓰고, 앵커(블록·층·변)가 있고, 유리 면은 평면 입면과 같은 자리, 테두리는 벽에서 frame_depth_m 돌출.</summary>
        [Test]
        public void WindowModulesShareMeshesAndSitOnTheirAnchors()
        {
            Make(Plan(Zone("main", 3, "격자 창", "")));
            var ms = Modules();
            Assert.AreEqual(9, ms.Length);
            Assert.AreEqual(1, ms.Select(m => m.module).Distinct().Count(), "같은 크기 창은 공용 메시 하나");
            Assert.IsNotNull(Shared(ms[0]), "공용 메시는 공용 묶음에");
            // 그리기는 블록마다 합친 메시 하나(재질별 하위 메시): 인스턴스에는 렌더러가 없음
            var merged = _prefab.transform.Find("LOD0/M_Modules");
            Assert.IsNotNull(merged.GetComponent<MeshRenderer>());
            Assert.AreEqual(merged.GetComponent<MeshRenderer>().sharedMaterials.Length, merged.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
            Assert.AreEqual(9 * Shared(ms[0]).triangles.Length, merged.GetComponent<MeshFilter>().sharedMesh.triangles.Length, "합친 메시 = 인스턴스 9개");
            Assert.IsTrue(ms.All(m => m.GetComponent<MeshRenderer>() == null));
            CollectionAssert.AreEquivalent(new[] { "1", "2", "3" }, ms.Select(m => m.floor).Distinct());
            Assert.IsTrue(ms.All(m => m.blockId == "M" && m.edge == 0 && m.kind == "window"));
            Assert.IsTrue(ms.All(m => m.GetComponent<Collider>() == null));
            Assert.IsTrue(GameObjectUtility.GetStaticEditorFlags(merged.gameObject).HasFlag(StaticEditorFlags.BatchingStatic), "정적 배칭");
            // 25단계 들인 창. 남쪽 벽(z = 0, 바깥 = −z): 창 뒷면 z = +recess, 유리 z = recess − 테두리 두께/2, 창턱 앞 끝 z = −sill_out
            float rc = FacadeConfig.D("window_recess_m"), wfd = FacadeConfig.D("window_frame_depth_m"), so = FacadeConfig.D("window_sill_out_m");
            foreach (var m in ms)
            {
                var mesh = Shared(m); var tr = m.transform;
                var zs = mesh.vertices.Select(v => tr.TransformPoint(v).z).ToList();
                Assert.AreEqual(-so, zs.Min(), 0.01f, "창턱이 벽 밖으로"); Assert.AreEqual(rc, zs.Max(), 0.01f, "벽 안쪽 recess");
                Assert.IsTrue(zs.Any(z => Mathf.Abs(z - (rc - wfd / 2)) < 0.01f), "유리 면");
            }
            // 매스 벽에 창 개구부가 뚫리고, 충돌체는 막아 둔 별도 메시
            var mass = _prefab.GetComponentsInChildren<MeshCollider>().First(c => c.name == "M");
            Assert.AreNotEqual(mass.sharedMesh, mass.GetComponent<MeshFilter>().sharedMesh, "개구부를 막은 충돌체 메시");
            Assert.Greater(mass.sharedMesh.triangles.Length, mass.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 2);
        }

        [Test]
        public void ModulesFollowARecessedWall()
        {
            string recessed = Main.Substring(0, Main.Length - 1) + ",\"recess_bands\":[{\"y0\":3,\"y1\":6,\"edges\":[{\"edge\":\"S\",\"x0\":0,\"z0\":0,\"x1\":20,\"z1\":0}],\"inset_m\":2}]}";
            Make(Plan(Zone("main", 1, "창", "")), recessed);
            foreach (var m in Modules())
                Assert.AreEqual(m.floor == "2" ? 2f : FacadeConfig.D("window_recess_m"), m.transform.position.z, 0.01f, $"{m.floor}층 창 모듈: 물린 층은 그 벽면에(들이지 않음), 나머지는 벽면에서 recess 안쪽");
        }

        /// <summary>door_*: 벽에서 떨어진 출입구는 데이터의 문 점에 문을 두고, 문 바닥이 지면보다 한 단 넘게 높으면 문 앞 외부 계단(추정)과 1 m 넘으면 양옆 난간.</summary>
        [Test]
        public void DoorFieldsPutTheDoorOnTheWallWithApproachStairs()
        {
            string e = "{\"x\":10,\"z\":-8,\"ground_y\":-1.5,\"note\":\"유리 출입구\",\"door_block_id\":\"M\",\"door_edge\":0,\"door_x\":12,\"door_z\":0,\"door_floor\":\"1F\",\"door_floor_y\":0,\"door_rise_m\":1.5,\"door_basis\":\"시험\"}";
            EntranceApproach.Last.Clear();
            Make(Plan(Zone("main", -1, "", "")), Main, e);
            var door = Modules().Single(m => m.kind == "door_glass");
            var mid = door.transform.TransformPoint(Shared(door).bounds.center);
            Assert.AreEqual(12f, mid.x, 0.01f, "문 = 데이터의 문 점(출입구 점 x 10이 아님)");
            var ap = EntranceApproach.Last[Code];
            Assert.AreEqual(9, ap.steps, "1.5 m / 최대 단 0.17 m");
            Assert.AreEqual(-1.5f, ap.footY, 1e-3f, "지형이 없으면 출입구 지면");
            var go = _prefab.transform.Find("LOD0/Doors/Approach_0");
            Assert.IsNotNull(go.GetComponent<MeshCollider>());
            Assert.AreEqual(0f, go.GetComponent<MeshFilter>().sharedMesh.bounds.max.y + _prefab.transform.position.y, 0.01f, "참 윗면 = 문 바닥");
            Assert.AreEqual(2, go.GetComponentsInChildren<MakeSchool.Buildings.FacadeModule>().Count(m => m.kind == "railing"), "1 m 넘으면 양옆 난간");
        }

        /// <summary>패턴 vertical_staggered(호천관 N면 관측 "세로로 긴 좁은 창이 층마다 엇갈려 배치"): 좁고 긴 창, 층마다 피치/2 엇갈림. 띠창으로 바꾸지 않는다.</summary>
        [Test]
        public void VerticalStaggeredWindowsShiftHalfAPitchEveryOtherFloor()
        {
            const string text = "세로로 긴 좁은 창이 층마다 엇갈려 배치";
            Assert.AreEqual(FacadePlan.Kind.Staggered, FacadePlan.Classify(text, "", -1, out string why));
            StringAssert.Contains("패턴은 관측", why);
            Make(Plan(Zone("main", -1, text, "")));
            float pitch = FacadeConfig.D("staggered_pitch_m"), w = FacadeConfig.D("staggered_window_w_m");
            float[] S(string fl) => Modules().Where(m => m.kind == "window" && m.floor == fl).Select(m => m.s).OrderBy(x => x).ToArray();
            var f1 = S("1"); var f2 = S("2"); var f3 = S("3");
            Assert.Greater(f1.Length, 1);
            Assert.AreEqual(f1.Length, f2.Length);
            Assert.AreEqual(pitch / 2, f2[0] - f1[0], 0.01f, "2층은 반 칸 엇갈림");
            Assert.AreEqual(f1[0], f3[0], 0.01f, "3층은 1층과 같은 자리");
            Assert.AreEqual(pitch, f1[1] - f1[0], 0.01f);
            Assert.IsTrue(Modules().Where(m => m.kind == "window").All(m => Mathf.Abs(m.width - w) < 0.01f && m.height > m.width * 2), "세로로 긴 좁은 창");
        }

        /// <summary>호천관 N면(8e582b8 관측): 층마다 3개, 동쪽 1열 고정, 나머지 묶음은 한 층 내려갈 때마다 서쪽으로 1칸, 창 폭 합 = 면 폭 20%. 면 = #286 변 4·5 전체.</summary>
        [Test]
        public void HocheonNorthUsesTheObservedDiagonalPair()
        {
            var ws = FacadePlan.Load().walls.Where(x => x.colorKey == "B02_Hocheon/N/tower").ToList();
            Assert.AreEqual(2, ws.Count, "변 4·5");
            Assert.IsTrue(ws.All(x => x.kind == FacadePlan.Kind.Staggered && FacadeConfig.StaggeredLayout(x) != null));
            float W = ws.Sum(x => (x.b - x.a).magnitude);
            Assert.AreEqual(W, ws[0].zoneLen, 0.01f); Assert.AreEqual((ws[0].b - ws[0].a).magnitude, ws[1].zoneStart, 0.01f);
            Assert.IsTrue(ws[0].eastAtStart, "변이 동→서");
            StringAssert.Contains("관측 배치", ws[0].why); StringAssert.Contains("추정", ws[0].why);
            var sl = FacadeConfig.StaggeredLayout(ws[0]);
            var (top, ww, _) = FacadeBuilder.DiagonalPair(sl, W, 10, 10, 0.6f);
            var (below, _, _) = FacadeBuilder.DiagonalPair(sl, W, 10, 9, 0.6f);
            Assert.AreEqual(3, top.Count);
            Assert.AreEqual(0.2f * W, 3 * ww, 1e-3f, "창 폭 합 = 면 폭 × 0.2");
            Assert.AreEqual(top[0], below[0], 1e-4f, "동쪽 열은 같은 자리");
            Assert.AreEqual(ww, below[1] - top[1], 1e-4f); Assert.AreEqual(ww, below[2] - top[2], 1e-4f, "묶음은 한 층 내려가면 서쪽으로 1칸");
            // 데이터 문장이 바뀌어 '사선'이 없으면 관측 배치를 쓰지 않음
            Assert.IsNull(FacadeConfig.StaggeredLayout(new FacadePlan.Wall { colorKey = "B02_Hocheon/N/tower", zoneLen = W, windowText = "세로로 긴 좁은 창이 층마다 엇갈려 배치" }));
        }

        /// <summary>출입구 점이 벽 법선에서 30° 넘게 옆이면 계단은 참에서 꺾어 벽을 따라 그쪽으로 내려간다(참 깊이 = 계단 폭, 계단은 벽에 붙음).</summary>
        [Test]
        public void ApproachStairsTurnAlongTheWallWhenTheEntranceIsToTheSide()
        {
            string e = "{\"x\":4,\"z\":-6,\"ground_y\":-1.5,\"note\":\"유리 출입구\",\"door_block_id\":\"M\",\"door_edge\":0,\"door_x\":12,\"door_z\":0,\"door_floor\":\"1F\",\"door_floor_y\":0,\"door_rise_m\":1.5,\"door_basis\":\"시험\"}";
            EntranceApproach.Last.Clear();
            Make(Plan(Zone("main", -1, "", "")), Main, e);
            var ap = EntranceApproach.Last[Code];
            Assert.AreEqual(0f, Vector2.Dot(ap.dir, ap.n), 1e-3f, "벽을 따라");
            Assert.Less(ap.dir.x, 0f, "출입구 점(x 4) 쪽");
            Assert.AreEqual(ap.width, ap.landing, 1e-3f, "참 깊이 = 계단 폭");
            Assert.AreEqual(ap.width / 2, Vector2.Dot(ap.foot - ap.door, ap.n), 1e-3f, "계단 가운데 줄은 벽에서 폭/2(벽에 붙음)");
            Assert.AreEqual(9, ap.steps);
        }

        /// <summary>문·캐노피: 데이터 문장의 "유리"/"캐노피"를 따르고, 자료가 없는 출입구에도 유리문·캐노피를 추정으로 둔다(22단계).</summary>
        [Test]
        public void DoorsAndCanopiesFromTheDataOrEstimated()
        {
            string e1 = "{\"x\":5,\"z\":-0.5,\"ground_y\":0,\"note\":\"유리 출입구 + 캐노피\"}", e2 = "{\"x\":15,\"z\":-0.5,\"ground_y\":0,\"note\":\"출입구\"}";
            Make(Plan(Zone("main", -1, "", "")), Main, e1 + "," + e2);
            var ms = Modules();
            var doors = ms.Where(m => m.kind.StartsWith("door")).OrderBy(m => m.s).ToArray();
            Assert.AreEqual(2, doors.Length); var door = doors[0];
            Assert.AreEqual("door_glass", door.kind); Assert.AreEqual("1", door.floor);
            StringAssert.DoesNotContain("추정(문 종류", door.basis);
            var c = (door.GetComponent<MeshFilter>()?.sharedMesh ?? Shared(door)).bounds; var mid = door.transform.TransformPoint(c.center);
            Assert.AreEqual(5f, mid.x, 0.01f, "출입구 위치에 문 가운데"); Assert.AreEqual(0f, door.transform.position.y, 0.01f, "문 바닥 = 1층 바닥");
            Assert.AreEqual("door_glass", doors[1].kind); StringAssert.Contains("추정(문 종류 자료 없음", doors[1].basis);
            var canopies = ms.Where(m => m.kind == "canopy").ToArray();
            Assert.AreEqual(2, canopies.Length);
            Assert.IsTrue(canopies.All(cn => cn.transform.position.y > door.height), "캐노피는 문 위");
            Assert.AreEqual(1, canopies.Count(cn => cn.basis.Contains("추정(캐노피 자료 없음")));
            Assert.IsTrue(_res.notes.Any(n => n.Contains("(15.0, -0.5)") && n.Contains("문 종류 자료 없음")));
        }

        [Test]
        public void PaletteFallsBackToTheFaceZone()
        {
            Assert.AreEqual(FacadeConfig.Pick("B07_Library/N/face", "glass"), FacadeConfig.Pick("B07_Library/N/없는구역", "glass"));
            Assert.IsNull(FacadeConfig.Pick("T96_Test/S/main", "wall"));
        }
    }
}
