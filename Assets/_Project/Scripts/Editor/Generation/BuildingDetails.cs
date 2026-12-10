using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.EditorTools.Validation;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 22단계 외관 디테일(모두 추정, 치수는 facade_defaults.json "details"):
    ///  - 옥탑·계단실 블록: 철문 1개(가장 긴 바깥 벽, 블록 바닥) + 환기구(루버 상자) 1개(다음으로 긴 벽)
    ///  - 주동(main) 평지붕: 실외기 묶음·물탱크 상자(지붕 넓이에 비례한 개수, 고정 난수 격자, 옥탑과 파라펫에서 띄움)
    ///  - 걸레받이: 지면에 닿는 블록 바깥 벽 밑단을 따라 지형 높이에 맞춘 석재 톤 띠(문·1층 커튼월 구간은 뺌)
    /// 한 건물의 디테일을 메시 하나(재질 3개)로 합쳐 LOD0에만 둔다. 충돌체 없음.
    /// </summary>
    public static class BuildingDetails
    {
        public const int SubEquip = 0, SubDark = 1, SubPlinth = 2;
        public static JObject Cfg => (JObject)FacadeConfig.Defaults["details"];

        public class Counts { public int roofDoors, vents, acUnits, tanks, plinthM, coping; }

        public static Material[] Materials()
        {
            var c = Cfg;
            return new[]
            {
                GreyboxMaterials.Get("RoofEquip", FacadeConfig.Hex((string)c["equip_color"]), 0.25f),
                GreyboxMaterials.Get("RoofDoor", FacadeConfig.Hex((string)c["door_color"]), 0.2f),
                GreyboxMaterials.Get("Plinth", FacadeConfig.Hex((string)c["plinth_color"]), 0.15f, "stone"),
            };
        }

        /// <summary>u 방향 반폭 hw, 그에 수직 반깊이 hd, 높이 y0~y1인 상자(밑면 없음).</summary>
        static void Box(MeshBuilder mb, int s, Vector2 c, Vector2 u, float hw, float hd, float y0, float y1) =>
            mb.Box(s, new Vector3(c.x, (y0 + y1) / 2, c.y), new Vector3(hw * 2, y1 - y0, hd * 2), Quaternion.LookRotation(new Vector3(-u.y, 0, u.x), Vector3.up));

        /// <summary>벽 앞 판(변 a→b 위 s0~s1, 높이 y0~y1, 바깥으로 depth). 앞면·윗면·옆면.</summary>
        static void Slab(MeshBuilder mb, int s, Vector2 a, Vector2 b, float s0, float s1, float y0, float y1, float depth)
        {
            Vector2 d = (b - a).normalized, n = Polygon2D.OutwardNormal(a, b);
            Vector2 p0 = a + d * s0, p1 = a + d * s1;
            Box(mb, s, (p0 + p1) / 2 + n * depth / 2, d, (s1 - s0) / 2, depth / 2, y0, y1);
        }

        static List<int> FreeEdges(BuildingSpec b, BlockSpec k, List<Vector2> o)
        {
            var others = b.blocks.Where(x => x != k && x.Outline().Count >= 3).Select(x => (x, o: Polygon2D.Clean(x.Outline()))).ToList();
            return Enumerable.Range(0, o.Count).Where(j =>
            {
                Vector2 p0 = o[j], p1 = o[(j + 1) % o.Count]; var mid = (p0 + p1) / 2 + Polygon2D.OutwardNormal(p0, p1) * 0.3f;
                // 그 높이에서 다른 블록 안이면(맞닿은 벽) 뺀다
                return !others.Any(x => Polygon2D.Contains(x.o, mid) && x.x.RoofSlabY > k.BottomY + 0.5f && x.x.BottomY < k.BottomY + 2f); // 받치는 블록(지붕이 이 블록 바닥)은 이웃 벽이 아님
            }).ToList();
        }

        /// <summary>옥탑·계단실 문과 환기구, 주동 지붕 설비, 파라펫 캡.</summary>
        public static void Roof(MeshBuilder mb, BuildingSpec b, Counts n, List<string> notes)
        {
            var c = Cfg;
            // 파라펫 금속 캡: 블록 메시(닫힌 겉면)와 따로, 생성기의 파라펫과 같은 조건·같은 안쪽 선
            foreach (var k in b.blocks)
            {
                if (k.IsRing || k.roof != null || k.TopY - k.RoofSlabY <= 0.05f) continue;
                var o = Polygon2D.Clean(k.Outline()); if (o.Count < 3) continue;
                if (Polygon2D.SignedArea(o) < 0) o.Reverse();
                var inner = Polygon2D.Offset(o, -BuildingGenerator.ParapetThickness);
                if (inner.Count != o.Count) continue;
                for (int i = 0; i < inner.Count; i++) if (!Polygon2D.Contains(o, inner[i])) inner[i] = o[i];
                Coping(mb, SubEquip, o, inner, k.TopY); n.coping++;
            }
            float dw = (float)c["roof_door_w_m"], dh = (float)c["roof_door_h_m"], vw = (float)c["vent_w_m"], vh = (float)c["vent_h_m"], vd = (float)c["vent_d_m"];
            foreach (var k in b.blocks)
            {
                var o = Polygon2D.Clean(k.Outline()); if (o.Count < 3 || k.IsRing || k.shape == "cylinder") continue;
                bool onRoof = (k.kind == "rooftop" || k.kind == "stair_core") && b.blocks.Any(x => x != k && Mathf.Abs(x.RoofSlabY - k.BottomY) < 0.6f);
                if (onRoof && k.TopY - k.BottomY >= dh + 0.3f)
                {
                    var free = FreeEdges(b, k, o).OrderByDescending(j => (o[(j + 1) % o.Count] - o[j]).magnitude).ToList();
                    if (free.Count > 0)
                    {
                        int j = free[0]; Vector2 a = o[j], e = o[(j + 1) % o.Count]; float len = (e - a).magnitude;
                        if (len >= dw + 0.6f) { Slab(mb, SubDark, a, e, len / 2 - dw / 2, len / 2 + dw / 2, k.BottomY, k.BottomY + dh, 0.04f); n.roofDoors++; }
                        if (free.Count > 1)
                        {
                            int j2 = free[1]; Vector2 a2 = o[j2], e2 = o[(j2 + 1) % o.Count]; float l2 = (e2 - a2).magnitude;
                            float vy = Mathf.Min(k.BottomY + (float)c["vent_y_m"], k.RoofSlabY - vh - 0.2f);
                            if (l2 >= vw + 0.4f && vy > k.BottomY + 0.3f) { Slab(mb, SubDark, a2, e2, l2 / 2 - vw / 2, l2 / 2 + vw / 2, vy, vy + vh, vd); n.vents++; }
                        }
                    }
                }
                if (k.kind != "main" || k.roof != null || SupportCheck.IsElevated(b, k)) continue;
                // 주동 지붕 설비: 파라펫 안쪽 + 여유, 지붕 위 블록(옥탑 등) 밖
                float area = Polygon2D.Area(o);
                int acN = Mathf.Clamp(Mathf.RoundToInt(area / (float)c["ac_cluster_per_m2"]), 1, (int)c["ac_cluster_max"]);
                int tankN = area >= (float)c["tank_min_roof_m2"] ? 1 : 0;
                var inner = Polygon2D.Offset(o, -(float)c["roof_edge_clear_m"]);
                if (inner.Count < 3 || Polygon2D.Area(inner) < 4f) continue;
                var above = b.blocks.Where(x => x != k && Mathf.Abs(x.BottomY - k.RoofSlabY) < 0.6f && x.Outline().Count >= 3).Select(x => Polygon2D.Offset(Polygon2D.Clean(x.Outline()), 1.2f)).ToList();
                var r = Polygon2D.Bounds(inner); var u = (o[1] - o[0]).normalized; // 상자 방향 = 첫 변
                var cands = new List<Vector2>();
                for (float x = r.xMin; x <= r.xMax; x += 2.5f)
                    for (float z = r.yMin; z <= r.yMax; z += 2.5f)
                    {
                        var p = new Vector2(x, z);
                        if (Polygon2D.Contains(inner, p) && Polygon2D.DistanceToEdges(inner, p) > 1.3f && !above.Any(q => Polygon2D.Contains(q, p))) cands.Add(p);
                    }
                // 고정 난수(블록 id)로 섞기
                var rng = new System.Random(k.id.Aggregate(17, (h, ch) => h * 31 + ch));
                cands = cands.OrderBy(_ => rng.Next()).ToList();
                var used = new List<Vector2>(); float y = k.RoofSlabY;
                foreach (var p in cands)
                {
                    if (tankN == 0 && acN == 0) break;
                    if (used.Any(q => (q - p).magnitude < 3.2f)) continue;
                    if (tankN > 0)
                    {
                        float tw = (float)c["tank_w_m"], th = (float)c["tank_h_m"];
                        Box(mb, SubEquip, p, u, tw / 2, tw / 2, y, y + 0.3f); // 받침
                        Box(mb, SubEquip, p, u, tw / 2 - 0.1f, tw / 2 - 0.1f, y + 0.3f, y + 0.3f + th);
                        tankN--; n.tanks++; used.Add(p); continue;
                    }
                    // 실외기 묶음: 한 줄에 units개
                    int units = (int)c["ac_units_per_cluster"]; float aw = (float)c["ac_w_m"], ad = (float)c["ac_d_m"], ah = (float)c["ac_h_m"];
                    for (int i = 0; i < units; i++) Box(mb, SubEquip, p + u * ((i - (units - 1) / 2f) * (aw + 0.15f)), u, aw / 2, ad / 2, y, y + ah);
                    n.acUnits += units; acN--; used.Add(p);
                }
            }
        }

        /// <summary>
        /// 걸레받이: 지면에 닿는(떠 있지 않은, 옥탑이 아닌) 블록의 바깥 벽 밑단. 1 m 조각마다 양 끝 지형 높이를 따라 −0.2 ~ +height.
        /// skip(블록, 변) = 1층 커튼월 변, doors = 문 중심·반폭(그 구간 뺌).
        /// </summary>
        public static void Plinth(MeshBuilder mb, BuildingSpec b, TerrainModel t, HashSet<(string, int)> skip, List<(Vector2 c, float hw)> doors, Counts n)
        {
            if (t == null) return;
            var c = Cfg; float h = (float)c["plinth_h_m"], dp = (float)c["plinth_d_m"];
            foreach (var k in b.blocks)
            {
                if (k.kind == "rooftop" || SupportCheck.IsElevated(b, k) || k.IsRing) continue;
                var o = Polygon2D.Clean(k.Outline()); if (o.Count < 3) continue;
                foreach (int j in FreeEdges(b, k, o))
                {
                    if (skip.Contains((k.id, j)) || (k.shape == "cylinder" && skip.Contains((k.id, -2)))) continue;
                    Vector2 a = o[j], e = o[(j + 1) % o.Count]; float len = (e - a).magnitude; if (len < 0.3f) continue;
                    Vector2 d = (e - a) / len;
                    int segs = Mathf.Max(1, Mathf.CeilToInt(len / 1f));
                    for (int s = 0; s < segs; s++)
                    {
                        float s0 = len * s / segs, s1 = len * (s + 1) / segs;
                        Vector2 m = a + d * ((s0 + s1) / 2);
                        if (doors.Any(q => (q.c - m).magnitude < q.hw + (s1 - s0) / 2 + 0.1f && Polygon2D.DistanceToSegment(q.c, a, e) < 0.5f)) continue;
                        float g = t.SurfaceHeight(m.x, m.y);
                        if (g > k.RoofSlabY - 0.5f || g + h < k.BottomY - 0.05f) continue; // 묻힌 블록 위쪽이나 블록 밑
                        // 조각 양 끝의 지형 높이를 따라 기울어진 띠(앞면 + 윗면). 이웃 조각과 끝 높이가 같아 계단처럼 보이지 않음
                        Vector2 q0 = a + d * s0, q1 = a + d * s1, nn = Polygon2D.OutwardNormal(a, e);
                        float g0 = t.SurfaceHeight(q0.x, q0.y), g1 = t.SurfaceHeight(q1.x, q1.y);
                        Vector3 V(Vector2 q, float y) => new(q.x, y, q.y);
                        Vector2 f0 = q0 + nn * dp, f1 = q1 + nn * dp; var n3 = new Vector3(nn.x, 0, nn.y);
                        mb.Quad(SubPlinth, V(f0, g0 - 0.2f), V(f1, g1 - 0.2f), V(f1, g1 + h), V(f0, g0 + h), n3, new Vector2(s0, 0), new Vector2(s1, 0), new Vector2(s1, h + 0.2f), new Vector2(s0, h + 0.2f));
                        mb.Quad(SubPlinth, V(q0, g0 + h), V(f0, g0 + h), V(f1, g1 + h), V(q1, g1 + h), Vector3.up, new Vector2(s0, 0), new Vector2(s0, dp), new Vector2(s1, dp), new Vector2(s1, 0));
                        n.plinthM += Mathf.RoundToInt(s1 - s0);
                    }
                }
            }
        }

        /// <summary>파라펫 위 금속 캡(coping): 파라펫 상단을 바깥·안쪽으로 overhang만큼 덮는 판. 높이는 데이터 꼭대기 그대로(위로 올리지 않음).</summary>
        public static void Coping(MeshBuilder mb, int sub, List<Vector2> outline, List<Vector2> inner, float top)
        {
            var c = Cfg; float ov = (float)c["coping_overhang_m"], th = (float)c["coping_t_m"];
            var outer = Polygon2D.Offset(outline, ov);
            var inn = Polygon2D.Offset(inner, -ov);
            for (int i = 0; i < inn.Count && i < inner.Count; i++) if (!Polygon2D.Contains(outline, inn[i])) inn[i] = inner[i];
            if (outer.Count != outline.Count || inn.Count != inner.Count) return;
            mb.Walls(sub, outer, top - th, top);
            mb.Walls(sub, inn, top - th, top, outward: false);
            mb.Ring(sub, outer, inn, top + 0.002f, up: true);
            mb.Ring(sub, outer, outline, top - th, up: false);
        }
    }
}
