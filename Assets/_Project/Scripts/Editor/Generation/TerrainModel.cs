using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 관측 기반 지형 높이 함수.
    ///  1) 제어점: VWorld 주요 지점 표고 + VWorld 단면(10 m) + 건물 출입구 지면 표고 (모두 관측)
    ///  2) 캠퍼스 밖 원경은 30 m DEM(SRTM)을 부드럽게 만든 뒤, 가까운 관측과의 편차를 이어받아 채움 (추정, FarHeight)
    ///  3) 제어점으로 들로네 TIN을 만들고 선형 보간 → 측정값을 정확히 통과
    ///  4) 평탄 단(platform, terrain_platforms.json)은 다각형 안을 고정 높이로 덮어씀 → 옹벽 위치에서 수직 단차
    /// </summary>
    public class TerrainModel
    {
        public class Platform
        {
            public string id, basis; public float y; public List<Vector2> poly = new();
            /// <summary>edges[i] = poly[i] → poly[i+1] 구간의 처리.</summary>
            public List<Edge> edges = new();
        }

        /// <summary>Wall: 관측으로 설명되는 옹벽(수직). Slope: 바깥 관측 지형까지 사면. Building: 건물 벽에 맞닿음(벽·사면 없음).</summary>
        public enum Edge { Wall, Slope, Building }

        public readonly List<Vector3> controls = new();     // x, y, z (관측)
        public readonly List<string> controlSources = new();
        public readonly List<Platform> platforms = new();
        public float demBias = float.NaN;                     // VWorld − SRTM 중앙값 (비교 표시용)
        public int demPointsUsed;
        /// <summary>controls의 앞 observedCount개가 관측점.</summary>
        public int observedCount;

        /// <summary>캠퍼스 경계 +30 m 안에서 이전 규칙(관측에서 20 m 이상, 편차 하나로 보정)이 쓰던 SRTM 점과 관측만의 보간값 비교.</summary>
        public class SrtmRow { public Vector2 p; public float oldY, obsY = float.NaN, farY, nearest; public bool used; }
        public readonly List<SrtmRow> srtmRows = new();

        // 원경(SRTM) 규칙. 관측만의 보간을 우선하고 SRTM은 관측이 없는 바깥에만 쓴다.
        public const float SmoothSigma = 30f;    // SRTM 평활 (m). 원자료 해상도 30 m, 값은 1 m 단위라 그대로 쓰면 계단이 생김
        public const float NearInHull = 40f;     // 관측점들의 볼록 범위 안에서는 관측에서 이 거리 이상만 SRTM 사용
        public const float NearOutside = 20f;    // 볼록 범위 밖
        const float ResidualL = 20f, ResidualPow = 8f; // 편차 보간: 가장 가까운 관측의 편차를 거의 그대로 이어받음
        DemGrid _far; readonly List<Vector3> _residual = new(); // x, 관측 − 평활 SRTM, z
        public Rect extent;
        public readonly List<string> log = new();

        Delaunay _tin;

        /// <summary>단 덮개 아래로 지형 메시를 내리는 깊이 (z-fighting 방지).</summary>
        public const float UnderCap = 0.05f;

        public static TerrainModel Build(CampusModel m, string platformsJson)
        {
            var t = new TerrainModel();
            if (!string.IsNullOrEmpty(platformsJson))
            {
                var root = JObject.Parse(platformsJson);
                foreach (JObject p in (root["platforms"] as JArray) ?? new JArray())
                {
                    var pl = new Platform { id = (string)p["id"], basis = (string)p["basis"], y = CampusGeo.ElevToY(p["elev_m"].Value<float>()) };
                    BuildOutline(m, (JArray)p["outline"], pl);
                    if (pl.poly.Count < 3) { t.log.Add($"경고: 단 {pl.id} 외곽선 없음 → 생략"); continue; }
                    t.platforms.Add(pl);
                }
            }

            void Add(Vector2 p, float y, string src)
            {
                if (float.IsNaN(y) || float.IsNaN(p.x)) return;
                foreach (var pl in t.platforms) if (Polygon2D.Contains(pl.poly, p)) return; // 단 안의 점은 단 높이가 대신함
                foreach (var c in t.controls) if ((new Vector2(c.x, c.z) - p).sqrMagnitude < 0.25f) return; // 0.5 m 내 중복
                t.controls.Add(new Vector3(p.x, y, p.y)); t.controlSources.Add(src);
            }
            foreach (var s in m.spots) Add(s.pos, s.y, "VWorld spot: " + s.name);
            foreach (var s in m.profilePoints) Add(s.pos, s.y, "VWorld profile: " + s.name);
            int env0 = t.controls.Count;
            foreach (var s in m.envPoints)
                if (!m.buildings.Any(b => b.blocks.Any(k => !Validation.SupportCheck.IsElevated(b, k) && Polygon2D.Contains(k.Outline(), s.pos)))) Add(s.pos, s.y, "environment: " + s.name);
            t.log.Add($"environment.json 지형점 {m.envPoints.Count}개 중 {t.controls.Count - env0}개 사용 (단·건물 안, 0.5 m 안 중복 제외)");
            foreach (var b in m.buildings)
                foreach (var e in b.entrances) Add(e.pos, e.groundY, $"entrance {b.code} ({e.source})");
            if (!string.IsNullOrEmpty(platformsJson))
                foreach (JObject c in (JObject.Parse(platformsJson)["control_points"] as JArray) ?? new JArray())
                    Add(new Vector2(c["x"].Value<float>(), c["z"].Value<float>()), CampusGeo.ElevToY(c["elev_m"].Value<float>()), (string)c["basis"]);
            int observed = t.observedCount = t.controls.Count;

            // DEM 편차 보정 + 원경 채움
            if (m.dem != null)
            {
                var diffs = new List<float>();
                t._far = m.dem.Smoothed(SmoothSigma);
                for (int i = 0; i < observed; i++)
                {
                    var c = t.controls[i];
                    if (!m.dem.Covers(c.x, c.z)) continue;
                    diffs.Add(c.y - m.dem.Sample(c.x, c.z));
                    t._residual.Add(new Vector3(c.x, c.y - t._far.Sample(c.x, c.z), c.z));
                }
                var obsTin = new Delaunay(t.controls.Select(c => new Vector2(c.x, c.z)).ToList());
                var campus = m.areas.Find(a => a.role == "campus_boundary");
                diffs.Sort();
                t.demBias = diffs.Count > 0 ? diffs[diffs.Count / 2] : 0f;
                for (int iz = 0; iz < m.dem.nz; iz++)
                    for (int ix = 0; ix < m.dem.nx; ix++)
                    {
                        var p = new Vector2(m.dem.x0 + ix * m.dem.step, m.dem.z0 + iz * m.dem.step);
                        float near = float.MaxValue;
                        for (int i = 0; i < observed; i++) near = Mathf.Min(near, (new Vector2(t.controls[i].x, t.controls[i].z) - p).magnitude);
                        bool inHull = obsTin.TrySample(p, t.controls, out float obsY);
                        bool inCampus = campus != null && Polygon2D.Contains(campus.footprint, p);
                        int before = t.controls.Count;
                        if (!inCampus && near >= (inHull ? NearInHull : NearOutside)) Add(p, t.FarHeight(p.x, p.y), "SRTM30 평활 + 편차(추정)");
                        bool used = t.controls.Count > before;
                        if (used) t.demPointsUsed++;
                        if (near >= 20f && campus != null && (inCampus || Polygon2D.DistanceToEdges(campus.footprint, p) <= 30f) && !t.TryPlatform(p, out _))
                            t.srtmRows.Add(new SrtmRow { p = p, oldY = m.dem.y[iz * m.dem.nx + ix] + t.demBias, obsY = inHull ? obsY : float.NaN, farY = t.FarHeight(p.x, p.y), nearest = near, used = used });
                    }
                t.extent = Rect.MinMaxRect(m.dem.x0, m.dem.z0, m.dem.x0 + (m.dem.nx - 1) * m.dem.step, m.dem.z0 + (m.dem.nz - 1) * m.dem.step);
            }
            else
            {
                var xs = t.controls.Select(c => c.x).ToList(); var zs = t.controls.Select(c => c.z).ToList();
                t.extent = Rect.MinMaxRect(xs.Min(), zs.Min(), xs.Max(), zs.Max());
            }

            t._tin = new Delaunay(t.controls.Select(c => new Vector2(c.x, c.z)).ToList());
            foreach (var pl in t.platforms)
                for (int i = 0; i < pl.poly.Count; i++)
                    if (pl.edges[i] == Edge.Wall)
                        for (int c = 0; c < observed; c++)
                            if (t.controls[c].y > pl.y - 3f && Polygon2D.DistanceToSegment(new Vector2(t.controls[c].x, t.controls[c].z), pl.poly[i], pl.poly[(i + 1) % pl.poly.Count]) < 5f)
                                t.log.Add($"경고: 단 {pl.id} 옹벽 바깥 5 m 안에 단 높이에 가까운 관측점 ({t.controls[c].x:0.0}, {t.controls[c].z:0.0}) Y {t.controls[c].y:0.0} — 옹벽 선 위치가 관측과 안 맞음 [{t.controlSources[c]}]");
            t.TiePlatformEdges();
            t.log.Add($"제어점: 관측 {observed}개 + SRTM {t.demPointsUsed}개 (캠퍼스 밖, 관측에서 {NearInHull} m 이상 또는 관측 범위 밖 {NearOutside} m 이상. 평활 {SmoothSigma} m + 가까운 관측의 편차, 추정)");
            t.log.Add($"TIN 삼각형 {t._tin.TriangleCount}개, 단 {t.platforms.Count}개");
            return t;
        }

        /// <summary>단을 무시한 자연 지형 (TIN, TIN 밖이면 DEM).</summary>
        public float BaseHeight(float x, float z)
        {
            if (_tin.TrySample(new Vector2(x, z), controls, out float y)) return y;
            return _far != null ? FarHeight(x, z) : 0;
        }

        /// <summary>관측이 없는 원경 높이(추정): 평활한 SRTM + 가까운 관측과의 편차. 편차를 하나의 값으로 쓰면 산 쪽에서 관측 단면 끝이 봉우리처럼 튀어나온다.</summary>
        public float FarHeight(float x, float z)
        {
            double w = 0, s = 0;
            foreach (var r in _residual)
            {
                double d2 = (r.x - x) * (r.x - x) + (r.z - z) * (r.z - z) + ResidualL * ResidualL;
                double k = System.Math.Pow(d2 / 1e4, -ResidualPow / 2);
                w += k; s += k * r.y;
            }
            return _far.Sample(x, z) + (w > 0 ? (float)(s / w) : 0f);
        }

        /// <summary>
        /// 단 외곽선을 데이터 참조로 만든다. 항목:
        ///  {"along": "B09_Club" | "way/…", "from", "to", "via", "edge"} — 건물 main 블록 외곽선이나 OSM 선을 from에서 to까지(via를 지나는 방향) 따라감
        ///  {"point": {x, z}, "edge"} — 점 하나
        /// edge는 그 항목 안의 구간, "next_edge"는 다음 항목으로 이어지는 구간의 처리.
        /// </summary>
        static void BuildOutline(CampusModel m, JArray items, Platform pl)
        {
            var pts = new List<(Vector2 p, Edge e)>();
            Vector2 P(JToken t) => new Vector2(t["x"].Value<float>(), t["z"].Value<float>());
            Edge E(JToken t) => (Edge)System.Enum.Parse(typeof(Edge), (string)t, true);
            foreach (JObject it in items)
            {
                var next = E(it["next_edge"]);
                if (it["point"] != null) { pts.Add((P(it["point"]), next)); continue; }
                string id = (string)it["along"];
                var line = m.lines.Find(l => l.id == id);
                var src = line != null ? line.points : m.Find(id)?.blocks.Find(k => k.kind == "main")?.Outline();
                if (src == null) throw new System.InvalidOperationException($"단 {pl.id}: along 대상 {id} 없음");
                var path = Along(src, P(it["from"]), P(it["to"]), P(it["via"]));
                for (int i = 0; i < path.Count; i++) pts.Add((path[i], i < path.Count - 1 ? E(it["edge"]) : next));
            }
            for (int i = pts.Count - 1; i >= 0; i--) // 겹치는 점 제거
                if ((pts[i].p - pts[(i + 1) % pts.Count].p).magnitude < 0.05f) pts.RemoveAt(i);
            if (Polygon2D.SignedArea(pts.Select(q => q.p).ToList()) <= 0) throw new System.InvalidOperationException($"단 {pl.id}: outline은 위에서 볼 때 반시계여야 함");
            pl.poly = pts.Select(q => q.p).ToList();
            pl.edges = pts.Select(q => q.e).ToList();
        }

        /// <summary>닫힌 선 위에서 from→to 경로. 두 방향 중 via에 더 가까이 지나는 쪽. 끝점은 선 위 가장 가까운 점.</summary>
        public static List<Vector2> Along(IList<Vector2> ring0, Vector2 from, Vector2 to, Vector2 via)
        {
            var ring = new List<Vector2>(ring0);
            if ((ring[0] - ring[ring.Count - 1]).magnitude < 0.05f) ring.RemoveAt(ring.Count - 1);
            (int seg, Vector2 p) Snap(Vector2 q)
            {
                int bi = 0; float best = float.MaxValue; Vector2 bp = q;
                for (int i = 0; i < ring.Count; i++)
                {
                    Vector2 a = ring[i], d = ring[(i + 1) % ring.Count] - a;
                    Vector2 c = a + d * Mathf.Clamp01(Vector2.Dot(q - a, d) / Mathf.Max(d.sqrMagnitude, 1e-9f));
                    if ((c - q).magnitude < best) { best = (c - q).magnitude; bi = i; bp = c; }
                }
                return (bi, bp);
            }
            var f = Snap(from); var t = Snap(to); int n = ring.Count;
            List<Vector2> Forward((int seg, Vector2 p) s, (int seg, Vector2 p) e)
            {
                var r = new List<Vector2> { s.p };
                bool sameAhead = s.seg == e.seg && (e.p - ring[s.seg]).magnitude >= (s.p - ring[s.seg]).magnitude;
                if (!sameAhead)
                {
                    int i = s.seg;
                    do { i = (i + 1) % n; r.Add(ring[i]); } while (i != e.seg);
                }
                r.Add(e.p);
                return r;
            }
            var fw = Forward(f, t);
            var bw = Forward(t, f); bw.Reverse();
            float D(List<Vector2> path) { float b = float.MaxValue; for (int i = 0; i + 1 < path.Count; i++) b = Mathf.Min(b, Polygon2D.DistanceToSegment(via, path[i], path[i + 1])); return b; }
            return D(fw) <= D(bw) ? fw : bw;
        }

        /// <summary>단 경계 제어점. Slope는 단 높이를 고정해 바깥 관측점까지 사면이 되고, Wall은 바깥 지형 높이를 고정해 수직 단차가 남는다.</summary>
        void TiePlatformEdges()
        {
            var add = new List<Vector3>();
            foreach (var pl in platforms)
                for (int i = 0; i < pl.poly.Count; i++)
                {
                    if (pl.edges[i] == Edge.Building) continue;
                    Vector2 a = pl.poly[i], b = pl.poly[(i + 1) % pl.poly.Count];
                    Vector2 on = Polygon2D.OutwardNormal(a, b);
                    int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 2f));
                    for (int s = 0; s <= n; s++)
                    {
                        Vector2 p = Vector2.Lerp(a, b, (float)s / n), o = p + on * 0.6f;
                        bool Near(Vector3 c) => (new Vector2(c.x, c.z) - p).sqrMagnitude < 0.25f;
                        if (add.Any(Near)) continue;
                        add.Add(new Vector3(p.x, pl.edges[i] == Edge.Slope ? pl.y : Mathf.Min(BaseHeight(o.x, o.y), pl.y), p.y));
                    }
                }
            foreach (var c in add) { controls.Add(c); controlSources.Add("platform edge"); }
            _tin = new Delaunay(controls.Select(c => new Vector2(c.x, c.z)).ToList());
        }

        /// <summary>지형 메시 높이. 단 안쪽은 덮개 메시가 표면이므로 지형은 그 아래로만 둔다.</summary>
        public float Height(float x, float z)
        {
            float h = BaseHeight(x, z);
            if (TryPlatform(new Vector2(x, z), out var pl)) h = Mathf.Min(h, pl.y) - UnderCap;
            return h;
        }

        /// <summary>보행 표면 높이 (단은 덮개 높이).</summary>
        public float SurfaceHeight(float x, float z) => TryPlatform(new Vector2(x, z), out var pl) ? pl.y : BaseHeight(x, z);

        /// <summary>p를 덮는 단 (경계선 위 포함).</summary>
        public bool TryPlatform(Vector2 p, out Platform hit)
        {
            foreach (var pl in platforms)
                if (Polygon2D.Contains(pl.poly, p) || Polygon2D.DistanceToEdges(pl.poly, p) < 0.01f) { hit = pl; return true; }
            hit = null; return false;
        }

        // ------------------------------------------------------------------ Delaunay (Bowyer–Watson)

        class Delaunay
        {
            readonly List<Vector2> _p;
            readonly List<int> _t = new(); // 3개씩
            // 점 위치 찾기용 버킷
            Rect _b; float _cell = 10f; int _nx, _nz; List<int>[] _bins;

            public int TriangleCount => _t.Count / 3;

            public Delaunay(List<Vector2> pts)
            {
                _p = new List<Vector2>(pts);
                int n = _p.Count;
                Rect r = Polygon2D.Bounds(_p);
                float d = Mathf.Max(r.width, r.height) * 20f;
                Vector2 c = r.center;
                _p.Add(c + new Vector2(-d, -d)); _p.Add(c + new Vector2(d, -d)); _p.Add(c + new Vector2(0, d));
                var tris = new List<(int a, int b, int c, Vector2 cc, float r2)> { Make(n, n + 1, n + 2) };
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = _p[i];
                    var bad = new List<int>();
                    for (int k = 0; k < tris.Count; k++)
                        if ((p - tris[k].cc).sqrMagnitude < tris[k].r2) bad.Add(k);
                    var edges = new Dictionary<(int, int), int>();
                    foreach (int k in bad)
                    {
                        var tr = tris[k];
                        AddEdge(edges, tr.a, tr.b); AddEdge(edges, tr.b, tr.c); AddEdge(edges, tr.c, tr.a);
                    }
                    for (int j = bad.Count - 1; j >= 0; j--) tris.RemoveAt(bad[j]);
                    foreach (var e in edges) if (e.Value == 1) tris.Add(Make(e.Key.Item1, e.Key.Item2, i));
                }
                foreach (var tr in tris)
                    if (tr.a < n && tr.b < n && tr.c < n) { _t.Add(tr.a); _t.Add(tr.b); _t.Add(tr.c); }
                _p.RemoveRange(n, 3);
                BuildBins();
            }

            static void AddEdge(Dictionary<(int, int), int> e, int a, int b)
            {
                var k = a < b ? (a, b) : (b, a);
                e[k] = e.TryGetValue(k, out int v) ? v + 1 : 1;
            }

            (int, int, int, Vector2, float) Make(int a, int b, int c)
            {
                Vector2 A = _p[a], B = _p[b], C = _p[c];
                double d = 2 * (A.x * (double)(B.y - C.y) + B.x * (double)(C.y - A.y) + C.x * (double)(A.y - B.y));
                if (System.Math.Abs(d) < 1e-12) return (a, b, c, A, 0f);
                double ux = ((A.sqrMagnitude) * (double)(B.y - C.y) + (B.sqrMagnitude) * (double)(C.y - A.y) + (C.sqrMagnitude) * (double)(A.y - B.y)) / d;
                double uy = ((A.sqrMagnitude) * (double)(C.x - B.x) + (B.sqrMagnitude) * (double)(A.x - C.x) + (C.sqrMagnitude) * (double)(B.x - A.x)) / d;
                var cc = new Vector2((float)ux, (float)uy);
                return (a, b, c, cc, (A - cc).sqrMagnitude);
            }

            void BuildBins()
            {
                _b = Polygon2D.Bounds(_p);
                _nx = Mathf.Max(1, Mathf.CeilToInt(_b.width / _cell) + 1); _nz = Mathf.Max(1, Mathf.CeilToInt(_b.height / _cell) + 1);
                _bins = new List<int>[_nx * _nz];
                for (int t = 0; t < _t.Count; t += 3)
                {
                    Rect r = Polygon2D.Bounds(new[] { _p[_t[t]], _p[_t[t + 1]], _p[_t[t + 2]] });
                    int x0 = Bx(r.xMin), x1 = Bx(r.xMax), z0 = Bz(r.yMin), z1 = Bz(r.yMax);
                    for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                        (_bins[z * _nx + x] ??= new List<int>()).Add(t);
                }
            }
            int Bx(float x) => Mathf.Clamp((int)((x - _b.xMin) / _cell), 0, _nx - 1);
            int Bz(float z) => Mathf.Clamp((int)((z - _b.yMin) / _cell), 0, _nz - 1);

            public bool TrySample(Vector2 p, List<Vector3> values, out float y)
            {
                y = 0;
                if (!_b.Contains(p)) return false;
                var bin = _bins[Bz(p.y) * _nx + Bx(p.x)];
                if (bin == null) return false;
                foreach (int t in bin)
                {
                    Vector2 a = _p[_t[t]], b = _p[_t[t + 1]], c = _p[_t[t + 2]];
                    float det = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    float l1 = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / det;
                    float l2 = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / det;
                    float l3 = 1 - l1 - l2;
                    if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                    y = l1 * values[_t[t]].y + l2 * values[_t[t + 1]].y + l3 * values[_t[t + 2]].y;
                    return true;
                }
                return false;
            }
        }
    }
}
