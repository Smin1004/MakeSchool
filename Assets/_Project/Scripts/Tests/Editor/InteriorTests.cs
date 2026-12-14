using System.IO;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.EditorTools;
using MakeSchool.EditorTools.Generation;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>세종관 내부 배치: 층 레벨이 외관과 같고, 계단실이 옥탑 블록 자리에 있고, 관측 입면의 창이 실내 벽에 막히지 않는다.</summary>
    public class InteriorTests
    {
        static InteriorGenerator.Layout Plan(string code)
        {
            var m = CampusMenu.LoadModel();
            string p = Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data, "interiors.json");
            if (m.Find(code) == null || !File.Exists(p)) Assert.Ignore("데이터 없음");
            return InteriorGenerator.Plan(m, code, InteriorGenerator.Cfg.Load(), JObject.Parse(File.ReadAllText(p)), FacadePlan.Load());
        }

        /// <summary>출입구의 문 층(floor)이 있으면 그 층이 로비 층. 후보 출입구는 문 층이 있을 때만 쓴다.</summary>
        [Test]
        public void EntranceFloorFieldPicksTheLobbyFloor()
        {
            var m = CampusMenu.LoadModel();
            foreach (var b in m.buildings)
                foreach (var e in b.entrances.Where(e => !string.IsNullOrEmpty(e.floor) && e.floor.EndsWith("F")))
                {
                    var L = InteriorGenerator.TryPlan(m, b.code);
                    if (L == null || L.lobbyFloor < 0) continue;
                    bool used = (L.via == null ? L.entrance : L.outer) == e.pos;
                    if (used) Assert.AreEqual(e.floor.TrimEnd('F'), L.floorNames[L.lobbyFloor], $"{b.code} 출입구 ({e.pos.x}, {e.pos.y})의 문 층");
                }
            var club = Plan("B09_Club");
            // 29단계 P0 3a63bd3: 동아리관 #0(W벽 B1)에 문 층이 생김 → 그 확정 출입구를 씀
            var conf = CampusMenu.LoadModel().Find("B09_Club").entrances.Find(e => !e.IsCandidate && !string.IsNullOrEmpty(e.floor));
            if (conf != null)
            {
                Assert.Less((conf.pos - club.entrance).magnitude, 1.5f, "확정 출입구의 문 층이 있으면 그 출입구를 씀");
                Assert.AreEqual(conf.floor.TrimEnd('F'), club.floorNames[club.lobbyFloor]);
                return;
            }
            var cand = CampusMenu.LoadModel().Find("B09_Club").entrances.Find(e => e.IsCandidate && e.floor == "2F");
            if (cand == null) Assert.Ignore("B09 후보 출입구(2F) 없음");
            Assert.AreEqual(cand.pos, club.entrance, "확정 출입구의 문 층이 미확인이면 문 층이 있는 후보를 씀");
            Assert.AreEqual("2", club.floorNames[club.lobbyFloor]);
        }

        /// <summary>부속 블록 연결 개구부는 양쪽 층 높이가 같을 때만 둔다. 배양관은 1층 위로 층 높이가 달라 막힌 층이 있다.</summary>
        [Test]
        public void AnnexOpeningsOnlyAtEqualLevels()
        {
            var L = Plan("B08_Baeyang");
            Assert.Greater(L.annexes.Count, 0, "배양관 부속 블록 실내");
            int n = 0; bool shut = false;
            foreach (var X in L.annexes.Prepend(L))
                foreach (var g in X.openings.Where(o => o.other != null).GroupBy(o => o.other))
                {
                    foreach (var o in g)
                    {
                        Assert.AreEqual(X.levels[o.floor], o.other.levels[o.otherFloor], 0.05f, $"{X.main.id} ↔ {o.other.main.id} {X.floorNames[o.floor]}층");
                        n++;
                    }
                    // 이 블록의 층 중 상대 블록에 같은 높이가 없는 층에는 개구부가 없어야 함
                    for (int f = 0; f + 1 < X.levels.Count; f++)
                        if (!g.Key.levels.Take(g.Key.levels.Count - 1).Any(y => Mathf.Abs(y - X.levels[f]) < 0.05f))
                        { shut = true; Assert.IsFalse(g.Any(o => o.floor == f), $"{X.main.id} {X.floorNames[f]}층은 {g.Key.main.id}와 높이가 달라 막아야 함"); }
                }
            Assert.Greater(n, 0);
            Assert.IsTrue(shut, "배양관에는 층 높이가 달라 막힌 층이 있음");
        }

        /// <summary>출입구 점이 부속 블록 외곽선 안이면 그 블록의 맞닿지 않은 바깥 벽을 문으로 보고 개구부를 따라 주 블록에 들어간다(호천관 #290, 가정).</summary>
        [Test]
        public void EntranceInsideAnAnnexEntersThroughThatAnnex()
        {
            var L = Plan("B02_Hocheon");
            Assert.Greater(L.chain.Count, 0, "부속 블록을 거쳐 진입");
            Assert.AreEqual("B02_Hocheon#290", L.chainStart.main.id);
            Assert.IsFalse(Polygon2D.Contains(L.outline, L.chainEntry + L.chainEntryOut * 0.3f), "문 밖은 주 블록이 아님(맞닿은 벽이 아님)");
            Assert.AreSame(L, L.chain[^1].other, "개구부를 따라 주 블록에 닿음");
        }

        /// <summary>도서관 원통 계단실(가정): 원통 1층이 출입구 홀이고, 참이 출입구 각도와 주 블록 쪽 문 각도를 함께 덮는다.</summary>
        [Test]
        public void LibraryRoundLandingCoversEntryAndDoor()
        {
            var L = Plan("B07_Library");
            Assert.IsNotNull(L.round, "원통 계단실");
            var R = L.round;
            Assert.IsFalse(float.IsNaN(R.entryA), "원통 벽의 출입구로 진입");
            bool In(float a) { float x = Mathf.Repeat(a - R.land0, 360f); return x <= R.land1 - R.land0 + 1e-3f; }
            Assert.IsTrue(In(R.entryA), $"출입구 각도 {R.entryA:0} ∈ 참 {R.land0:0}~{R.land1:0}");
            Assert.IsTrue(In(R.doorA), $"주 블록 쪽 문 각도 {R.doorA:0} ∈ 참");
            Assert.Greater(R.Sweep, 180f, "계단은 참 밖으로 감김");
            Assert.Greater(R.doorFloors.Count, 0);
            CollectionAssert.Contains(R.doorFloors, R.levels.FindIndex(y => Mathf.Abs(y - L.levels[L.lobbyFloor]) < 0.05f), "1층에 주 블록 쪽 개구부");
        }

        /// <summary>지덕관: door_*(N벽 1층 문)로 들어가는 보행 경로가 출입구 점 지면에서 시작해 문 층 바닥으로 올라간다.</summary>
        [Test]
        public void JideokRouteStartsAtTheEntranceAndClimbsToTheNorthDoor()
        {
            string rp = "Assets/_Project/Data/interior_route_B05_Jideok.json";
            Assert.IsTrue(File.Exists(rp), "지덕관 보행 경로 없음(전체 재생성 필요)");
            var b = CampusDataLoader.Load(File.ReadAllText("Assets/_Project/Data/campus_local.json")).Find("B05_Jideok");
            var e = b.entrances.First(x => x.HasDoor);
            var pts = JObject.Parse(File.ReadAllText(rp))["points"].Select(t => new Vector3((float)t["x"], (float)t["y"], (float)t["z"])).ToList();
            // 31단계: 북문 앞이 경사로(벽을 따라, 방향 추정)면 경로는 경사로 아래 시작점(그 지면)에서 시작할 수 있다
            var ap = MakeSchool.EditorTools.Generation.EntranceApproach.LoadSaved().FirstOrDefault(a => a.code == "B05_Jideok" && (a.door - e.doorPos).magnitude < 1f);
            bool atEntrance = new Vector2(pts[0].x - e.pos.x, pts[0].z - e.pos.y).magnitude < 0.05f;
            bool atRamp = ap != null && ap.ramp && new Vector2(pts[0].x - ap.start.x, pts[0].z - ap.start.y).magnitude < 0.05f;
            Assert.IsTrue(atEntrance || atRamp, $"시작 ({pts[0].x:0.00}, {pts[0].z:0.00}) = 출입구 점 또는 경사로 시작점");
            Assert.AreEqual(atRamp ? ap.startY : e.groundY, pts[0].y, 0.3f, "시작 = 그 자리 지면");
            var atDoor = pts.First(p => Mathf.Abs(p.y - e.doorFloorY) < 0.01f);
            Assert.Less(new Vector2(atDoor.x - e.doorPos.x, atDoor.z - e.doorPos.y).magnitude, 1.5f, "문 층 바닥에 처음 닿는 곳 = 벽 위 문 앞");
        }

        /// <summary>창 깊이: 외관 모듈 창의 유리와 실내 쪽 유리가 같은 자리에 있고, 두 면 사이가 벽 두께(안쪽 마감 + 유리 띄움)와 맞는다.</summary>
        [Test]
        public void ExteriorWindowModulesMatchTheInteriorGlass()
        {
            var c = InteriorGenerator.Cfg.Load(); var fp = FacadePlan.Load(); int total = 0;
            foreach (var code in InteriorGenerator.Codes)
            {
                var L = Plan(code);
                foreach (var X in L.annexes.Prepend(L))
                {
                    var (n, ok, bad) = InteriorGenerator.CheckWindowDepth(X, c, fp);
                    total += n;
                    CollectionAssert.IsEmpty(bad, $"{X.main.id}: 외관 창 {n}개 중 맞음 {ok}개");
                }
            }
            Assert.Greater(total, 100, "관측 면의 창이 검사됨");
        }

        static InteriorGenerator.Layout Plan()
        {
            var m = CampusMenu.LoadModel();
            string p = Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data, "interiors.json");
            if (!File.Exists(p)) Assert.Ignore("interiors.json 없음");
            return InteriorGenerator.Plan(m, "B03_Sejong", InteriorGenerator.Cfg.Load(), JObject.Parse(File.ReadAllText(p)), FacadePlan.Load());
        }

        [Test]
        public void FloorLevelsMatchTheExterior()
        {
            var L = Plan();
            var ext = L.main.FloorLevels();
            Assert.AreEqual(L.main.floorsAbove + L.main.floorsBelow, L.levels.Count - 1);
            for (int i = 0; i < ext.Count; i++) Assert.AreEqual(ext[i], L.levels[i], 1e-4f);
            Assert.AreEqual(L.main.RoofSlabY, L.levels[^1], 1e-4f);
            Assert.AreEqual("1", L.floorNames[L.lobbyFloor], "로비 = 1층");
            Assert.AreEqual(L.entranceGround, L.levels[L.lobbyFloor], 0.35f, "출입구 지면과 1층 바닥이 한 단 안");
        }

        [Test]
        public void StairCoresSitUnderTheRooftopCoreBlocks()
        {
            var L = Plan();
            var b = CampusMenu.LoadModel().Find("B03_Sejong");
            Assert.AreEqual(2, L.cores.Count);
            foreach (var q in L.cores)
            {
                var o = b.blocks.Find(k => k.id == q.id).Outline();
                var mid = L.W((q.near + q.far) / 2, (q.v0 + q.v1) / 2);
                Assert.IsTrue(Polygon2D.Contains(o, mid), $"{q.id}: 계단 가운데가 옥탑 블록 외곽선 안");
                Assert.IsTrue(Polygon2D.Contains(L.inner, mid));
            }
        }

        [Test]
        public void ObservedWindowsAreNotBlocked()
        {
            var L = Plan();
            Assert.Greater(L.windows.Count, 0, "세종관 W면은 관측 입면(창 4칸)");
            // 벽 목록은 생성 때 채워지므로 생성기를 한 번 돌린 결과로 확인
            InteriorGenerator.GenerateAll(CampusMenu.LoadModel());
            var G = InteriorGenerator.Last["B03_Sejong"];
            Assert.Greater(G.walls.Count, 0);
            CollectionAssert.IsEmpty(InteriorGenerator.CheckWindows(G, InteriorGenerator.Cfg.Load()));
        }
    }
}
