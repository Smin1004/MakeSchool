using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using MakeSchool.EditorTools.Validation;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 23단계 도로 부속(모두 추정(임시), 치수는 shape_defaults.json outdoor.road_*):
    ///  - 연석: OSM 도로 띠 양쪽 가장자리. 높이 0.15 m. 다른 도로와 만나는 곳(교차로), 횡단 보도 자리, 건물 안, 계단, 지형 밖은 뺀다. 충돌체 없음(걷기에 걸리지 않게).
    ///  - 중앙선: 양방향 도로(oneway 아님)이고 폭이 road_centerline_min_width_m 이상일 때만, 노란 실선 한 줄(위치 관측 아님, 추정).
    ///  - 횡단보도: OSM 보도 중 crossing=true인 길이 도로 중심선과 만나는 점에 흰 줄무늬(관측 위치). 없으면 넣지 않음.
    ///  - 주차선: environment.json parking의 지상 구획 좌표가 미확보(located=false)라 긋지 않는다.
    /// </summary>
    public static class RoadMarkings
    {
        public class Result { public int curbM, centerM, crossings; public List<string> notes = new(); }

        public static Result Build(CampusModel m, TerrainModel t, MeshBuilder curb, MeshBuilder marks, JCfg cfg)
        {
            var res = new Result();
            var roads = m.paths.Where(p => p.group == "roads" && p.points.Count >= 2).ToList();
            var cross = m.paths.Where(p => p.group == "paths" && p.crossing && p.points.Count >= 2).ToList();
            var blocks = m.buildings.SelectMany(b => b.blocks.Where(k => !SupportCheck.IsElevated(b, k)).Select(k => k.Outline())).Where(o => o.Count >= 3).ToList();
            float off = t.paths.Offset("roads");
            float Y(Vector2 p) => t.SurfaceHeight(p.x, p.y) + off;
            bool Ok(Vector2 p) => t.extent.Contains(p) && !t.TryStair(p, out _) && !blocks.Any(o => Polygon2D.Contains(o, p));
            // 26단계: 보도 띠(차도보다 0.025 m 위)가 차도 띠와 겹치는 곳은 겉으로 보도 포장이므로 표시를 긋지 않는다(횡단보도 자신의 보도는 제외)
            var walks = m.paths.Where(p => p.group == "paths" && !p.crossing && p.points.Count >= 2).ToList();
            bool Paved(Vector2 p) => walks.Any(w => DistToLine(w, p) < t.paths.Width(w) / 2 + 0.05f);

            // 횡단보도 점: crossing 보도 선분 × 도로 중심선 선분 교차
            var zebra = new List<(Vector2 p, Vector2 dir, float roadW, float walkW, string id, string road)>();
            foreach (var c in cross)
                foreach (var r in roads)
                    for (int i = 0; i + 1 < c.points.Count; i++)
                        for (int j = 0; j + 1 < r.points.Count; j++)
                            if (Seg(c.P(i), c.P(i + 1), r.P(j), r.P(j + 1), out var x) && !zebra.Any(z => (z.p - x).magnitude < 1f)) // 공유 꼭짓점에서 이웃 선분이 같은 점을 또 내지 않게
                                zebra.Add((x, (r.P(j + 1) - r.P(j)).normalized, t.paths.Width(r), Mathf.Max(cfg.zebraLen, t.paths.Width(c)), c.id, r.id));

            foreach (var r in roads)
            {
                float w = t.paths.Width(r), half = w / 2;
                var others = roads.Where(o => o != r).ToList();
                bool NearOtherRoad(Vector2 p) => others.Any(o => DistToLine(o, p) < t.paths.Width(o) / 2 + cfg.curbGap);
                bool NearZebra(Vector2 p) => zebra.Any(z => (p - z.p).magnitude < z.walkW / 2 + half + 0.5f);
                bool center = !r.oneway && w >= cfg.centerMinW;
                for (int j = 0; j + 1 < r.points.Count; j++)
                {
                    Vector2 a = r.P(j), b = r.P(j + 1); float len = (b - a).magnitude; if (len < 0.2f) continue;
                    Vector2 d = (b - a) / len, nrm = new Vector2(-d.y, d.x);
                    int n = Mathf.Max(1, Mathf.CeilToInt(len / cfg.step));
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 p0 = a + d * (len * k / n), p1 = a + d * (len * (k + 1) / n), pm = (p0 + p1) / 2;
                        // 연석 (양쪽)
                        foreach (float s in new[] { 1f, -1f })
                        {
                            Vector2 q0 = p0 + nrm * s * (half + cfg.curbW / 2), q1 = p1 + nrm * s * (half + cfg.curbW / 2), qm = (q0 + q1) / 2;
                            if (!Ok(qm) || NearOtherRoad(qm) || NearZebra(qm)) continue;
                            Vector3 A = new(q0.x, Y(q0), q0.y), B = new(q1.x, Y(q1), q1.y);
                            var dir = B - A; float l3 = dir.magnitude; if (l3 < 1e-3f) continue;
                            curb.Box(StreetPaving.CurbSub(qm), (A + B) / 2 + Vector3.up * (cfg.curbH / 2 - 0.05f), new Vector3(cfg.curbW, cfg.curbH + 0.1f, l3 + 0.02f), Quaternion.LookRotation(dir, Vector3.up));
                            res.curbM++;
                        }
                        // 중앙선 (노란 실선)
                        if (center && Ok(pm) && !NearOtherRoad(pm) && !NearZebra(pm))
                        {
                            res.centerM += Strip(marks, 0, p0, p1, cfg.lineW, Y, cfg.lift, keep: q => !Paved(q)) > 0 ? 1 : 0;
                        }
                    }
                }
            }
            // 횡단보도 줄무늬: 도로 방향으로 폭 stripe, 간격 gap, 길이 = 보도 폭(최소 zebra_len)
            foreach (var z in zebra)
            {
                if (!Ok(z.p)) continue;
                var road = roads.First(r => r.id == z.road);
                // 줄은 차도 띠 안(가장자리 0.1 m 안쪽)이고 보도 포장 밖인 조각만
                // 27단계: 아스팔트 위만 = 어느 차도 띠 안(가장자리 0.1 m 안쪽)이고 보도 포장 밖. (항공사진 포장 구역 ground/01은 캠퍼스 중앙 전체라 교차로도 안에 듦 — 그것으로 자르면 줄이 모두 사라짐)
                bool OnRoad(Vector2 q) => (DistToLine(road, q) < z.roadW / 2 - 0.1f || roads.Any(o => DistToLine(o, q) < t.paths.Width(o) / 2 - 0.1f)) && !Paved(q);
                var across = new Vector2(-z.dir.y, z.dir.x); int ns = Mathf.FloorToInt((z.roadW - 0.4f) / (cfg.stripe + cfg.gap)) + 1;
                float span = ns * cfg.stripe + (ns - 1) * cfg.gap;
                for (int i = 0; i < ns; i++)
                {
                    float o = -span / 2 + cfg.stripe / 2 + i * (cfg.stripe + cfg.gap);
                    Vector2 c = z.p + across * o;
                    Strip(marks, 1, c - z.dir * z.walkW / 2, c + z.dir * z.walkW / 2, cfg.stripe, Y, cfg.lift, alongDir: true, keep: OnRoad);
                }
                res.crossings++; res.notes.Add($"횡단보도: {z.id} × {z.road} ({z.p.x:0.0}, {z.p.y:0.0}), 줄 {ns}개 (위치 OSM crossing, 줄 치수 추정)");
            }
            return res;
        }

        /// <summary>p0→p1 띠(폭 w)를 지면 위 lift에. alongDir이면 띠의 긴 쪽이 p0→p1(횡단보도 줄: 보도 방향).</summary>
        /// <summary>keep이 있으면 조각 네 모서리가 모두 keep인 조각만 긋는다. 그은 조각 수를 돌려준다.</summary>
        static int Strip(MeshBuilder mb, int sub, Vector2 p0, Vector2 p1, float w, System.Func<Vector2, float> Y, float lift, bool alongDir = false, System.Func<Vector2, bool> keep = null)
        {
            int drawn = 0;
            // 지면이 굽은 곳에서 띠가 묻히지 않게 0.5 m 이하 조각으로 나눠 각 꼭짓점을 지면 높이에 둔다
            var d = (p1 - p0).normalized; var nr = new Vector2(-d.y, d.x) * w / 2;
            Vector3 V(Vector2 q) => new(q.x, Y(q) + lift, q.y);
            int n = Mathf.Max(1, Mathf.CeilToInt((p1 - p0).magnitude / (keep != null ? 0.25f : 0.5f)));
            for (int i = 0; i < n; i++)
            {
                Vector2 s0 = Vector2.Lerp(p0, p1, (float)i / n), s1 = Vector2.Lerp(p0, p1, (i + 1f) / n);
                Vector2 a = s0 + nr, b = s1 + nr, c = s1 - nr, e = s0 - nr;
                if (keep != null && !(keep(a) && keep(b) && keep(c) && keep(e))) continue;
                mb.Quad(sub, V(a), V(b), V(c), V(e), Vector3.up, a, b, c, e); drawn++;
            }
            return drawn;
        }

        static float DistToLine(PathSpec l, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < l.points.Count; i++) best = Mathf.Min(best, Polygon2D.DistanceToSegment(p, l.P(i), l.P(i + 1)));
            return best;
        }

        static bool Seg(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 x)
        {
            x = default; Vector2 r = b - a, s = d - c; float den = r.x * s.y - r.y * s.x; if (Mathf.Abs(den) < 1e-6f) return false;
            float u = ((c.x - a.x) * s.y - (c.y - a.y) * s.x) / den, v = ((c.x - a.x) * r.y - (c.y - a.y) * r.x) / den;
            if (u < 0 || u > 1 || v < 0 || v > 1) return false; x = a + r * u; return true;
        }

        public class JCfg
        {
            public float curbH, curbW, curbGap, step, lineW, centerMinW, stripe, gap, zebraLen, lift;
            public static JCfg Load()
            {
                var o = (Newtonsoft.Json.Linq.JObject)Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.ShapeDefaultsJson)))["outdoor"];
                float F(string k) => (float)o[k];
                return new JCfg { curbH = F("road_curb_height_m"), curbW = F("road_curb_width_m"), curbGap = F("road_curb_junction_gap_m"), step = 1f, lineW = F("road_centerline_width_m"), centerMinW = F("road_centerline_min_width_m"), stripe = F("crosswalk_stripe_m"), gap = F("crosswalk_gap_m"), zebraLen = F("crosswalk_length_min_m"), lift = 0.03f };
            }
        }
    }
}
