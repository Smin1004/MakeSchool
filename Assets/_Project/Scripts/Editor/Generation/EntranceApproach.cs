using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 벽에서 떨어진 출입구(P0 door_*)의 문 앞 외부 계단(추정): 문 층 바닥과 문 앞 지면의 차가 한 단(0.35 m)보다 크면
    /// 문 앞에 참(landing)을 두고 벽에 수직으로 곧은 계단을 내린다. 단 높이·디딤 폭·참 깊이·옆 여유는 facade_defaults.json의 추정(임시)값.
    /// 실제로는 경사로일 수도 있다(지덕관: 항공사진의 벽을 따라 22 m 띠). 방향·형태 자료가 없어 곧은 계단으로 단순화한 가정.
    /// </summary>
    public static class EntranceApproach
    {
        [System.Serializable]
        public class Plan
        {
            public string code, blockId; public int entrance;
            public Vector2 door, n, dir, top, foot, start; public float doorY, footY, startY, run, width; public int steps; public float riser, tread, landing;
            public string note;
        }

        /// <summary>이번 재생성의 건물별 문 앞 계단 (실내 보행 경로의 시작점으로 쓴다).</summary>
        public static readonly Dictionary<string, Plan> Last = new();
        /// <summary>28단계 규칙 f: 이번 재생성에서 놓은 문 앞 계단 전부(캡처용). Last와 함께 비운다.</summary>
        public static readonly List<Plan> All = new();

        [System.Serializable] class Store { public List<Plan> plans = new(); }
        static string CachePath => System.IO.Path.Combine(ProjectPaths.RepoRoot, "Library", "MakeSchool", "entrance_approach.json");

        /// <summary>외관 생성 뒤 계획을 Library에 남긴다(커밋 안 함). 실내만 다시 만들 때(테스트 등) 보행 경로가 같은 계단을 쓰게.</summary>
        public static void Save()
        {
            var path = CachePath; System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllText(path, JsonUtility.ToJson(new Store { plans = Last.Values.Concat(All.Where(a => a.entrance < 100)).Distinct().ToList() }, true));
        }

        /// <summary>마지막 전체 외관 생성이 남긴 계획(Save). 외관 테스트가 Last를 따로 채워도 실내 보행 경로는 실제 외관과 같은 계단을 쓴다.</summary>
        /// <summary>30단계: 건물마다 하나가 아니라 문 앞 계단 전부(한 건물에 계단 있는 문이 둘이면 실내 경로가 자기 문의 계단을 찾게).</summary>
        public static List<Plan> LoadSaved()
        {
            if (!System.IO.File.Exists(CachePath)) return new List<Plan>();
            return JsonUtility.FromJson<Store>(System.IO.File.ReadAllText(CachePath)).plans;
        }

        /// <summary>문 점(벽 위)과 바깥 법선, 문 바닥 높이로 계단을 계획한다. 지면은 생성 지형(없으면 출입구 지면값).</summary>
        public static Plan Make(BuildingSpec b, int ei, Vector2 door, Vector2 n, float doorY, TerrainModel terrain, float width, List<Vector2> outline)
        {
            var e = b.entrances[ei];
            float riserMax = FacadeConfig.D("approach_riser_max_m"), tread = FacadeConfig.D("approach_tread_m"), landing = FacadeConfig.D("approach_landing_m");
            float Ground(Vector2 p) => terrain != null ? terrain.SurfaceHeight(p.x, p.y) : (float.IsNaN(e.groundY) ? doorY : e.groundY);
            // 참은 벽에 수직. 계단은 출입구 점(데이터의 도착점) 쪽으로 내려간다(가정):
            //  - 출입구 점이 건물 안이거나 벽 쪽이거나, 벽 법선에서 30° 안이면 벽에 수직으로 곧게
            //  - 그보다 옆이면 참에서 꺾어 벽을 따라 그쪽으로(참은 계단 폭만큼 깊게, 계단은 벽에 붙음). 비스듬한 계단은 참과 단 사이에 틈이 생겨 쓰지 않음
            Vector2 dir = n, top = door + n * landing; float L = landing;
            Vector2 toE = e.pos - (door + n * landing);
            if (toE.magnitude > 1f && !Polygon2D.Contains(outline, e.pos) && Vector2.Dot(toE.normalized, n) > 0.3f && Vector2.Dot(toE.normalized, n) < Mathf.Cos(30f * Mathf.Deg2Rad))
            {
                Vector2 t = new Vector2(-n.y, n.x); if (Vector2.Dot(t, toE) < 0) t = -t;
                L = Mathf.Max(landing, width); dir = t; top = door + n * (L / 2) + t * (width / 2);
            }
            float gy = Ground(top + dir * 0.5f); int steps = 0; Vector2 foot = top;
            for (int it = 0; it < 4; it++)
            {
                float rise = doorY - gy;
                steps = rise > FacadeConfig.D("approach_min_rise_m") ? Mathf.CeilToInt(rise / riserMax) : 0; // 28단계 규칙 b: 0.1 m 넘으면 계단(이전 0.35 m)
                foot = top + dir * (steps * tread);
                gy = Ground(foot + dir * 0.3f);
            }
            if (steps == 0) return null;
            Vector2 start = dir == n || (e.pos - foot).magnitude < 1.5f || Vector2.Dot(e.pos - foot, dir) < 0 ? foot + dir * 1.5f : e.pos;
            var p = new Plan
            {
                code = b.code, blockId = e.doorBlock, entrance = ei, door = door, n = n, dir = dir, top = top, doorY = doorY, footY = gy, foot = foot, steps = steps, start = start, startY = Ground(start),
                riser = (doorY - gy) / steps, tread = tread, landing = L, run = steps * tread, width = width,
            };
            p.note = $"문 앞 외부 계단(추정): 문 ({door.x:0.0}, {door.y:0.0}) {e.doorFloor} 바닥 Y {doorY:0.00}, 계단 아래 지면 Y {gy:0.00} → {steps}단(단 {p.riser:0.000} m, 디딤 {tread:0.00} m, {(dir == n ? "벽에 수직" : "참에서 꺾어 벽을 따라 출입구 점 쪽")}), 참 {L:0.0} m, 폭 {width:0.0} m"
                + (float.IsNaN(e.doorRise) ? "" : $". 데이터의 오르는 높이(출입구 점 기준) {e.doorRise:0.0} m, 근거: {e.doorBasis}");
            return p;
        }

        /// <summary>계단·참 메시(바닥은 지면 아래 0.5 m까지 채움). 원점 = origin.</summary>
        public static Mesh Build(Plan p, Vector3 origin, string name)
        {
            var mb = new MeshBuilder(1) { origin = origin };
            float bottom = p.footY - 0.5f;
            void Block(Vector2 a, Vector2 z, float top)
            {
                // a→z: 깊이 방향, 폭은 그 수직
                Vector2 dd = (z - a).normalized, side = new Vector2(-dd.y, dd.x) * (p.width / 2);
                var poly = new List<Vector2> { a - side, z - side, z + side, a + side };
                if (Polygon2D.SignedArea(poly) < 0) poly.Reverse();
                mb.Cap(0, poly, top, up: true);
                mb.Walls(0, poly, bottom, top);
            }
            Block(p.door, p.door + p.n * p.landing, p.doorY);
            for (int i = 0; i < p.steps - 1; i++)
            {
                Vector2 a = p.top + p.dir * (i * p.tread), z = a + p.dir * p.tread;
                Block(a, z, p.doorY - (i + 1) * p.riser);
            }
            return mb.ToMesh(name);
        }

        /// <summary>건물 프리팹 아래에 계단(충돌체 포함)과, 계단이면 양옆 난간(23단계, 이전에는 1 m 넘을 때만)(공용 모듈)을 둔다.</summary>
        public static void Place(Plan p, Transform parent, Vector3 pivot, List<Mesh> meshes, int idx)
        {
            var mesh = Build(p, pivot, $"{p.code}_Approach_{idx}"); meshes.Add(mesh); All.RemoveAll(q => q.code == p.code && q.entrance == p.entrance); All.Add(p);
            var go = new GameObject($"Approach_{idx}"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = GreyboxMaterials.Stairs;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            if (p.steps <= 0) return; // 23단계: 문 앞 계단은 모두 양옆 난간(가정, 이전에는 1 m 넘을 때만)
            var dm = FacadeModules.D; var railMat = GreyboxMaterials.Get("Railing", FacadeConfig.DefaultFrame, 0.3f);
            Vector2 sideN = new Vector2(-p.dir.y, p.dir.x);
            foreach (float s in new[] { 1f, -1f })
            {
                // 계단 아래 끝(바깥) → 참 끝(문 쪽)으로 오르는 난간. 로컬 +x = 오르는 방향
                Vector2 off = sideN * s * (p.width / 2 - dm.railInset);
                Vector2 p0 = p.foot + off, p1 = p.top + off;
                var dir3 = new Vector3(p1.x - p0.x, 0, p1.y - p0.y).normalized;
                FacadeModules.Place(go.transform, new Vector3(p0.x, p.footY, p0.y) - pivot, Quaternion.LookRotation(Vector3.Cross(dir3, Vector3.up), Vector3.up), FacadeModules.Railing(p.run, p.doorY - p.footY), new[] { railMat },
                    new MakeSchool.Buildings.FacadeModule { kind = "railing", blockId = p.blockId, floor = "", edge = -1, s = 0, width = p.run, height = dm.railH, basis = $"{(p.entrance >= 100 ? "문 안 실내 단차 계단" : "문 앞 외부 계단")}(추정): 높이 {p.doorY - p.footY:0.0} m, 계단 양옆 난간(가정, 23단계). 치수 추정(임시)" },
                    $"Railing_{(s > 0 ? "L" : "R")}");
            }
        }
    }
}
