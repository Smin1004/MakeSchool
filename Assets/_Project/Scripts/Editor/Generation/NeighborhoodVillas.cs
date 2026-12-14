using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 30단계(브레인, 사용자 결정 전 임시): P0 neighborhood.json coverage_cells 중 osm_sparse 칸(OSM에 빠진 빌라 지역)에 절차 빌라를 채운다.
    /// 모든 값은 추정이다. 결과 SurroundingSpec.origin = "procedural_villa"라서 나중에 다른 자료(건축물대장·항공 등)가 오면 이것만 빼고 바꿀 수 있다.
    ///  - 칸(100 m) 안에서 골목(4~6 m) → 필지 두 줄(깊이 11~15 m, 등을 맞댐) → 골목 … 을 되풀이하고, 필지 폭 8~12 m, 5~8필지마다 가로 골목.
    ///  - 건물 = 필지의 폭 80 % × 깊이 75 %(건폐 약 60 %), 골목 쪽으로 1 m 물러남. 4~5층, 층고 2.8 m.
    ///  - 방향 = 칸 중심에서 가장 가까운 도로 선분(간선도로·campus_local 도로)의 방향. 칸 경계를 넘는 건물은 만들지 않음(칸끼리 겹치지 않게).
    ///  - 피함: 간선도로 중심선에서 10 m, 동네 도로 중심선에서 4 m(서비스 3 m, 보도 1.5 m), OSM·이웃 건물에서 1.5 m, 캠퍼스 경계·학교·공원·놀이터 안과 그 3 m.
    ///  - 고정 시드(Seed), 칸 좌표로 난수를 나눠 칸 하나가 바뀌어도 다른 칸은 그대로.
    /// </summary>
    public static class NeighborhoodVillas
    {
        public const int Seed = 30;
        public const float FloorM = 2.8f, CellM = 100f, MajorRoadClear = 10f, BuildingClear = 1.5f, AreaClear = 3f;

        public sealed class Result
        {
            public List<SurroundingSpec> villas = new();
            public int cells, parcels, byRoad, byBuilding, byArea, byEdge, byCover;
            /// <summary>31단계: 골목 띠(볼록 사각형, 반시계)와 그 칸 중심. 원경 근거리 텍스처에 아스팔트로 칠함(칸 밖은 칠하지 않음).</summary>
            public List<(Vector2 cell, Vector2[] quad)> alleys = new();
        }

        static float LocalClear(string kind) => kind switch
        {
            "primary" or "secondary" or "tertiary" or "trunk" => MajorRoadClear,
            "residential" or "unclassified" or "living_street" => 4f,
            "service" => 3f,
            "footway" or "path" or "steps" or "pedestrian" or "cycleway" => 1.5f,
            _ => 0f,
        };

        public static Result Generate(JObject nb, CampusModel model)
        {
            var res = new Result();
            var segs = new List<(Vector2 a, Vector2 b, float clear, bool orient)>();
            foreach (JObject road in (nb["major_roads"] as JArray) ?? new JArray())
            {
                var pts = CampusDataLoader.Pts(road["points"]);
                for (int i = 0; i + 1 < pts.Count; i++) segs.Add((pts[i], pts[i + 1], MajorRoadClear, true));
            }
            foreach (var l in model.lines)
            {
                float c = LocalClear(l.kind); if (c <= 0) continue;
                for (int i = 0; i + 1 < l.points.Count; i++) segs.Add((l.points[i], l.points[i + 1], c, c >= 3f));
            }
            // environment.json 도로·보도(지형 모델 안): 폭이 있으면 폭/2 + 1 m, 없으면 종류 기본값
            foreach (var ps in model.paths)
            {
                if (ps.group == "stairs") continue;
                float c = ps.widthM > 0 ? ps.widthM / 2 + 1f : Mathf.Max(LocalClear(ps.kind), ps.group == "roads" ? 4f : 1.5f);
                for (int i = 0; i + 1 < ps.points.Count; i++) segs.Add((ps.P(i), ps.P(i + 1), c, ps.group == "roads"));
            }
            var cover = new GroundCover.Classifier(model);
            var blds = new List<(Rect bb, List<Vector2> p)>();
            foreach (var s in model.surroundings)
                if (s.footprint.Count >= 3) blds.Add((Grow(Polygon2D.Bounds(s.footprint), BuildingClear), s.footprint));
            foreach (var b in model.buildings) foreach (var bl in b.blocks)
                if (bl.footprint != null && bl.footprint.Count >= 3) blds.Add((Grow(Polygon2D.Bounds(bl.footprint), BuildingClear), bl.footprint));
            var areas = model.areas.Where(a => a.footprint.Count >= 3 && (a.role == "campus_boundary" || a.kind is "school" or "playground" or "park" or "pitch"))
                .Select(a => (bb: Grow(Polygon2D.Bounds(a.footprint), AreaClear), p: a.footprint)).ToList();

            foreach (JObject c in (nb["coverage_cells"] as JArray) ?? new JArray())
            {
                if (c["osm_sparse"]?.Value<bool>() != true || c["campus"]?.Value<bool>() == true) continue;
                res.cells++;
                int cx = (int)(float)c["x"], cz = (int)(float)c["z"];
                var cen = new Vector2(cx, cz);
                var rng = new System.Random(unchecked(Seed * 73856093 ^ cx * 19349663 ^ cz * 83492791));
                float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
                // 방향: 가장 가까운 도로 선분
                float best = float.MaxValue; Vector2 dir = Vector2.right;
                foreach (var sg in segs)
                {
                    if (!sg.orient || (sg.b - sg.a).sqrMagnitude < 1f) continue;
                    float d = Polygon2D.DistanceToSegment(cen, sg.a, sg.b);
                    if (d < best) { best = d; dir = (sg.b - sg.a).normalized; }
                }
                Vector2 U = dir, W = new Vector2(-dir.y, dir.x);
                Vector2[] Quad4(float a0, float a1, float b0, float b1) => new[] { cen + U * a0 + W * b0, cen + U * a1 + W * b0, cen + U * a1 + W * b1, cen + U * a0 + W * b1 };
                float half = CellM / 2, span = half * 1.415f;
                float w = -span - R(0, 20);
                int k = 0;
                while (w < span)
                {
                    float alley = R(4, 6), d1 = R(11, 15), d2 = R(11, 15);
                    res.alleys.Add((cen, Quad4(-span, span, w, w + alley)));
                    // 줄 두 개: 첫 줄은 아래 골목 쪽(앞 = -W), 둘째 줄은 다음 골목 쪽(앞 = +W)
                    var rows = new[] { (w0: w + alley, d: d1, frontLow: true), (w0: w + alley + d1, d: d2, frontLow: false) };
                    foreach (var row in rows)
                    {
                        float u = -span - R(0, 12); int since = 0, every = rng.Next(5, 9);
                        while (u < span)
                        {
                            if (since == every) { float ca = R(4, 6); res.alleys.Add((cen, Quad4(u, u + ca, row.w0, row.w0 + row.d))); u += ca; since = 0; every = rng.Next(5, 9); continue; }
                            float pw = R(8, 12); since++;
                            int floors = rng.NextDouble() < 0.5 ? 4 : 5;
                            float bw = pw * 0.8f, bd = row.d * 0.75f;
                            float u0 = u + (pw - bw) / 2, u1 = u0 + bw;
                            float v0 = row.frontLow ? row.w0 + 1f : row.w0 + row.d - 1f - bd, v1 = v0 + bd;
                            u += pw;
                            res.parcels++;
                            Vector2 P(float a, float b) => cen + U * a + W * b;
                            var rect = new List<Vector2> { P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1) }; // U×W 오른손 → 반시계
                            if (rect.Any(q => Mathf.Abs(q.x - cx) > half || Mathf.Abs(q.y - cz) > half)) { res.byEdge++; continue; }
                            var bb = Polygon2D.Bounds(rect);
                            if (segs.Any(sg => SegRectDist(sg.a, sg.b, rect) < sg.clear)) { res.byRoad++; continue; }
                            if (blds.Any(o => o.bb.Overlaps(bb) && PolyDist(rect, o.p) < BuildingClear)) { res.byBuilding++; continue; }
                            if (areas.Any(o => o.bb.Overlaps(bb) && PolyDist(rect, o.p) < AreaClear)) { res.byArea++; continue; }
                            // 지형 모델의 피복 자료(주차장·포장·잔디 등)가 있는 곳은 비워 둠: 도시 지면(기본)인 곳에만
                            if (rect.Append(Polygon2D.Centroid(rect)).Any(q => cover.At(q) != GroundCover.Urban)) { res.byCover++; continue; }
                            if (Polygon2D.SignedArea(rect) < 0) rect.Reverse();
                            res.villas.Add(new SurroundingSpec
                            {
                                id = $"villa_{cx}_{cz}_{k++}", name = "", kind = "villa", role = "procedural", origin = "procedural_villa",
                                heightSource = $"추정 (30단계 절차 빌라, osm_sparse 칸, 시드 {Seed}: {floors}층 × {FloorM} m)",
                                footprint = rect, levels = floors, heightM = floors * FloorM,
                            });
                        }
                    }
                    w += alley + d1 + d2;
                }
            }
            return res;
        }

        static Rect Grow(Rect r, float d) => new Rect(r.xMin - d, r.yMin - d, r.width + 2 * d, r.height + 2 * d);

        /// <summary>선분과 볼록 사각형 사이 거리(겹치면 0).</summary>
        static float SegRectDist(Vector2 a, Vector2 b, List<Vector2> rect)
        {
            if (Polygon2D.Contains(rect, a) || Polygon2D.Contains(rect, b)) return 0;
            float d = float.MaxValue;
            for (int i = 0; i < rect.Count; i++) d = Mathf.Min(d, SegSeg(a, b, rect[i], rect[(i + 1) % rect.Count]));
            return d;
        }

        /// <summary>두 다각형 사이 거리(한쪽이 다른 쪽 안에 있거나 겹치면 0).</summary>
        static float PolyDist(List<Vector2> A, List<Vector2> B)
        {
            if (A.Any(p => Polygon2D.Contains(B, p)) || B.Any(p => Polygon2D.Contains(A, p))) return 0;
            float d = float.MaxValue;
            for (int i = 0; i < A.Count; i++)
                for (int j = 0; j < B.Count; j++)
                    d = Mathf.Min(d, SegSeg(A[i], A[(i + 1) % A.Count], B[j], B[(j + 1) % B.Count]));
            return d;
        }

        static float SegSeg(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float d1 = Polygon2D.Cross(b - a, c - a), d2 = Polygon2D.Cross(b - a, d - a), d3 = Polygon2D.Cross(d - c, a - c), d4 = Polygon2D.Cross(d - c, b - c);
            if (d1 * d2 < 0 && d3 * d4 < 0) return 0;
            return Mathf.Min(Mathf.Min(Polygon2D.DistanceToSegment(a, c, d), Polygon2D.DistanceToSegment(b, c, d)),
                             Mathf.Min(Polygon2D.DistanceToSegment(c, a, b), Polygon2D.DistanceToSegment(d, a, b)));
        }
    }
}
