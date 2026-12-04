using System.IO;
using System.Linq;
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
            var cand = CampusMenu.LoadModel().Find("B09_Club").entrances.Find(e => e.IsCandidate && e.floor == "2F");
            if (cand == null) Assert.Ignore("B09 후보 출입구(2F) 없음");
            Assert.AreEqual(cand.pos, club.entrance, "확정 출입구의 문 층이 미확인이면 문 층이 있는 후보를 씀");
            Assert.AreEqual("2", club.floorNames[club.lobbyFloor]);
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
