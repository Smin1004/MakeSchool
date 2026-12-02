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
    ///  2) 그 밖(VWorld 제어점에서 먼 곳)은 30 m DEM(SRTM)을 VWorld와의 중앙값 편차만큼 보정해 채움 (원경용)
    ///  3) 제어점으로 들로네 TIN을 만들고 선형 보간 → 측정값을 정확히 통과
    ///  4) 평탄 단(platform, terrain_platforms.json)은 다각형 안을 고정 높이로 덮어씀 → 옹벽 위치에서 수직 단차
    /// </summary>
    public class TerrainModel
    {
        public class Platform
        {
            public string id, basis; public float y; public List<Vector2> poly; public List<Vector2> inner;
            public float wallMinDiff = 1.0f;
        }

        public readonly List<Vector3> controls = new();     // x, y, z (관측)
        public readonly List<string> controlSources = new();
        public readonly List<Platform> platforms = new();
        public float demBias = float.NaN;                     // VWorld − SRTM 중앙값
        public int demPointsUsed;
        public Rect extent;
        public readonly List<string> log = new();

        Delaunay _tin;
        DemGrid _dem;

        public const float PlatformRim = 1.5f; // 단 가장자리 경사 숨김 폭 (지형 격자 1 m보다 크게)

        public static TerrainModel Build(CampusModel m, string platformsJson, float demFarDistance = 20f)
        {
            var t = new TerrainModel { _dem = m.dem };
            if (!string.IsNullOrEmpty(platformsJson))
            {
                var root = JObject.Parse(platformsJson);
                foreach (JObject p in (root["platforms"] as JArray) ?? new JArray())
                {
                    var pl = new Platform
                    {
                        id = (string)p["id"], basis = (string)p["basis"],
                        y = CampusGeo.ElevToY(p["elev_m"].Value<float>()),
                        poly = Polygon2D.Clean(CampusDataLoader.Pts(p["polygon"])),
                    };
                    if (p["wall_min_diff_m"] != null) pl.wallMinDiff = p["wall_min_diff_m"].Value<float>();
                    pl.inner = Polygon2D.Offset(pl.poly, -PlatformRim);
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
            foreach (var b in m.buildings)
                foreach (var e in b.entrances) Add(e.pos, e.groundY, $"entrance {b.code} ({e.source})");
            int observed = t.controls.Count;

            // DEM 편차 보정 + 원경 채움
            if (m.dem != null)
            {
                var diffs = new List<float>();
                for (int i = 0; i < observed; i++)
                {
                    var c = t.controls[i];
                    if (m.dem.Covers(c.x, c.z)) diffs.Add(c.y - m.dem.Sample(c.x, c.z));
                }
                diffs.Sort();
                t.demBias = diffs.Count > 0 ? diffs[diffs.Count / 2] : 0f;
                for (int iz = 0; iz < m.dem.nz; iz++)
                    for (int ix = 0; ix < m.dem.nx; ix++)
                    {
                        var p = new Vector2(m.dem.x0 + ix * m.dem.step, m.dem.z0 + iz * m.dem.step);
                        bool near = false;
                        for (int i = 0; i < observed && !near; i++)
                            near = (new Vector2(t.controls[i].x, t.controls[i].z) - p).sqrMagnitude < demFarDistance * demFarDistance;
                        if (near) continue;
                        int before = t.controls.Count;
                        Add(p, m.dem.y[iz * m.dem.nx + ix] + t.demBias, "SRTM30 + bias");
                        if (t.controls.Count > before) t.demPointsUsed++;
                    }
                t.extent = Rect.MinMaxRect(m.dem.x0, m.dem.z0, m.dem.x0 + (m.dem.nx - 1) * m.dem.step, m.dem.z0 + (m.dem.nz - 1) * m.dem.step);
            }
            else
            {
                var xs = t.controls.Select(c => c.x).ToList(); var zs = t.controls.Select(c => c.z).ToList();
                t.extent = Rect.MinMaxRect(xs.Min(), zs.Min(), xs.Max(), zs.Max());
            }

            t._tin = new Delaunay(t.controls.Select(c => new Vector2(c.x, c.z)).ToList());
            t.log.Add($"제어점: 관측 {observed}개 + SRTM {t.demPointsUsed}개 (VWorld 제어점에서 {demFarDistance} m 이상 떨어진 곳만, 편차 {t.demBias:+0.0;-0.0} m 보정)");
            t.log.Add($"TIN 삼각형 {t._tin.TriangleCount}개, 단 {t.platforms.Count}개");
            return t;
        }

        /// <summary>단을 무시한 자연 지형 (TIN, TIN 밖이면 DEM).</summary>
        public float BaseHeight(float x, float z)
        {
            if (_tin.TrySample(new Vector2(x, z), controls, out float y)) return y;
            if (_dem != null) return _dem.Sample(x, z) + (float.IsNaN(demBias) ? 0 : demBias);
            return 0;
        }

        /// <summary>최종 지형 높이. 단 안쪽(가장자리 PlatformRim 제외)은 단 높이.</summary>
        public float Height(float x, float z)
        {
            var p = new Vector2(x, z);
            foreach (var pl in platforms)
            {
                if (Polygon2D.Contains(pl.inner, p)) return pl.y;
                // 가장자리 띠는 덮개(단 높이) 아래로만 → 경사면이 덮개 밖으로 튀어나오지 않음
                if (Polygon2D.Contains(pl.poly, p)) return Mathf.Min(BaseHeight(x, z), pl.y - 0.05f);
            }
            return BaseHeight(x, z);
        }

        /// <summary>보행 표면 높이 (단 가장자리 덮개 포함).</summary>
        public float SurfaceHeight(float x, float z)
        {
            var p = new Vector2(x, z);
            foreach (var pl in platforms) if (Polygon2D.Contains(pl.poly, p)) return pl.y;
            return BaseHeight(x, z);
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
