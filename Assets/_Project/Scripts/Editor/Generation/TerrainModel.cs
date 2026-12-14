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

        /// <summary>계단 한 구간 (관측 지형점 두 개 사이). 디딤판 i는 구간의 [i/steps, (i+1)/steps].</summary>
        public class Stair
        {
            public string id; public Vector2 a, b; public float ya, yb, half; public int steps;
            /// <summary>28단계: 화강석 디딤판, 양옆 석재 측벽(난간벽), 자료 출처 글.</summary>
            public bool granite, parapet; public string source = "";
            /// <summary>양 끝의 옆 방향(길이 half). 이어지는 구간과 같은 벡터를 써서 이음매에 틈이 없게 한다.</summary>
            public Vector2 na, nb;
            public float TreadY(int i) => yb >= ya ? Mathf.Lerp(ya, yb, (i + 1f) / steps) : Mathf.Lerp(ya, yb, (float)i / steps);
            /// <summary>구간 안 위치 (s: 0~1, side: 중심선에서 옆 거리). 구간 밖이면 false.</summary>
            public bool Local(Vector2 p, float extra, out float s, out float side)
            {
                Vector2 d = b - a; float l = d.magnitude;
                s = Vector2.Dot(p - a, d) / (l * l); side = Mathf.Abs(Polygon2D.Cross(d / l, p - a));
                return s >= 0 && s <= 1 && side <= half + extra;
            }
        }

        /// <summary>path_widths.json: 폭·단 높이 임시값.</summary>
        public class PathConfig
        {
            public Dictionary<string, float> width = new(), offset = new(); public float riserMax;
            /// <summary>26단계 포장면 평활: 반경(m, 상자 필터 2회), 띠 밖으로 줄어드는 거리(m). 0이면 끔.</summary>
            public float smoothR, smoothFade, smoothMaxShift, smoothFarShift, smoothFarFrom;
            public float Width(PathSpec l)
            {
                if (l.widthM > 0) return l.widthM;
                foreach (var k in new[] { l.id, l.kind })
                    if (width.TryGetValue(k, out float w)) return w;
                throw new System.InvalidOperationException($"path_widths.json에 {l.kind} 폭이 없음 ({l.id})");
            }
            public float Offset(string group) => offset[group];
        }

        public readonly List<Stair> stairs = new();
        public readonly List<OutdoorStairs.Ramp> ramps = new();
        /// <summary>실내가 있는 건물의 지상 블록 외곽선. 지형 메시는 이 안을 비운다(실내 바닥을 뚫지 않게). 바깥벽이 지하층 바닥까지 내려가 틈은 보이지 않는다.</summary>
        public readonly List<List<Vector2>> cuts = new();
        public bool InCut(Vector2 p) => cuts.Any(c => Polygon2D.Contains(c, p));
        public PathConfig paths;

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
        /// <summary>계단 경사선 아래로 지형을 내리는 깊이. 경사가 바뀌는 이음매에서 1 m 격자가 곧게 이어지며 올라오는 양(대계단 약 0.13 m)보다 크게.</summary>
        public const int DispSmoothPasses = 4; // 33단계 옮김 고르기 횟수(3×3 평균, 추정)
        public const float UnderStair = 0.2f, GateMaxShift = 1.0f; // GateMaxShift: 28단계 보도 무늬 자리 평면 최대 옮김(추정)

        public static TerrainModel Build(CampusModel m, string platformsJson, string pathsJson = null)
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

            t.AddRaisedTerraces(m);

            if (!string.IsNullOrEmpty(pathsJson))
            {
                var c = JObject.Parse(pathsJson);
                t.paths = new PathConfig { riserMax = c["stair_riser_max_m"].Value<float>(), smoothR = c["pave_smooth_radius_m"]?.Value<float>() ?? 0, smoothFade = c["pave_smooth_fade_m"]?.Value<float>() ?? 0, smoothMaxShift = c["pave_smooth_max_shift_m"]?.Value<float>() ?? 0, smoothFarShift = c["pave_smooth_far_shift_m"]?.Value<float>() ?? 0, smoothFarFrom = c["pave_smooth_far_from_obs_m"]?.Value<float>() ?? float.MaxValue };
                foreach (var p in ((JObject)c["width_m"]).Properties()) t.paths.width[p.Name] = p.Value.Value<float>();
                foreach (var p in ((JObject)c["surface_offset_m"]).Properties()) t.paths.offset[p.Name] = p.Value.Value<float>();
                foreach (var l in m.paths)
                    for (int i = 0; l.group == "stairs" && i + 1 < l.points.Count; i++)
                    {
                        float ya = l.points[i].y, yb = l.points[i + 1].y, half = t.paths.Width(l) * 0.5f;
                        Vector2 Side(int k) // 점 k에서의 옆 방향: 앞뒤 구간 법선의 평균
                        {
                            Vector2 n = Vector2.zero;
                            if (k > 0) n += Polygon2D.OutwardNormal(l.P(k - 1), l.P(k));
                            if (k + 1 < l.points.Count) n += Polygon2D.OutwardNormal(l.P(k), l.P(k + 1));
                            return n.normalized * half;
                        }
                        t.stairs.Add(new Stair { id = l.id, a = l.P(i), b = l.P(i + 1), ya = ya, yb = yb, half = half, na = Side(i), nb = Side(i + 1),
                            steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(yb - ya) / t.paths.riserMax - 1e-3f)) });
                    }
            }

            // 실내 씬이 있는 건물의 주 블록만. 맨 아래에 물린 층이 있으면 그만큼 안쪽으로 줄인다(물린 벽 밖 지면은 남김)
            foreach (var code in InteriorGenerator.Codes)
            {
                var k = m.Find(code)?.blocks.Where(x => x.kind == "main").OrderByDescending(x => Polygon2D.Area(x.Outline())).FirstOrDefault();
                if (k == null) continue;
                float inset = k.recessBands.Where(r => r.y0 <= k.BottomY + 0.5f || (r.use ?? "").Contains("필로티") && r.y0 <= k.groundFloorY + 0.5f).Select(r => r.inset > 0 ? r.inset : (r.use ?? "").Contains("테라스") ? ShapeDefaults.TerraceInset : (r.use ?? "").Contains("필로티") ? ShapeDefaults.PilotisInset : ShapeDefaults.RecessInset).DefaultIfEmpty(0).Max();
                var o = Polygon2D.Clean(k.Outline());
                var pil = k.recessBands.Any(r => r.IsPilotis) ? BlockShapes.Bands(k, o, k.BottomY, k.RoofSlabY, new List<string>()).Where(b => b.pilotis || b.y0 <= k.BottomY + 0.5f).ToList() : null;
                if (pil != null && pil.Count > 0 && BlockShapes.OutlineOf(o, pil) is { Count: >= 3 } pol)
                {
                    // P0 099c097: 필로티 블록은 물린 변만 안으로(회랑 2.5 m·통로 6.5 m). 통로 바닥은 pilotis.floor_y_south → floor_y_north 완만한 면으로 고정
                    t.cuts.Add(Polygon2D.Offset(pol, -0.05f));
                    var (ys, yn) = TerraceBridge.PilotisFloor(k.id);
                    foreach (var pb in pil.Where(b => (b.src?.use ?? "").Contains("통로")))
                        if (!float.IsNaN(ys + yn) && pb.ledges.Count > 0)
                        {
                            var pts = pb.ledges.SelectMany(q => q).ToList(); float zS = pts.Min(q => q.y), zN = pts.Max(q => q.y);
                            foreach (var q in pb.ledges.Concat(pb.extra)) t.fixedFloors.Add((q.ToList(), zS, zN, ys, yn));
                            t.log.Add($"필로티 통로 바닥(P0 099c097): {k.id} 남 Y {ys:0.0}(z {zS:0.0}) → 북 Y {yn:0.0}(z {zN:0.0}) 완만한 면으로 고정, 둘레 {FixBlend} m에서 지형으로 이음");
                        }
                }
                else t.cuts.Add(inset > 0 ? Polygon2D.Offset(o, -(inset + 0.05f)) : o);
                // 다른 블록을 지나는 연결 통로(가정) 바닥 밑도 비운다
                var L = InteriorGenerator.TryPlan(m, code);
                if (L?.via != null) t.cuts.Add(InteriorGenerator.PassageRect(L, InteriorGenerator.Cfg.Load()));
                // 부속 블록 실내와 원통 계단실 밑도 비운다
                if (L != null) foreach (var A in L.annexes) t.cuts.Add(A.outline);
                if (L != null) t.cuts.AddRange(InteriorGenerator.OpeningRects(L, InteriorGenerator.Cfg.Load()));
                if (L?.round != null) t.cuts.Add(Polygon2D.Circle(L.round.center, L.round.R, 32));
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
            // 로드뷰 촬영점 지면: 같은 자리(0.5 m)에 관측이 있으면 Add가 버리고, 3 m 안 관측과 0.3 m 넘게 다르면 충돌로 보고 넣지 않는다
            foreach (var v in m.viewGround)
            {
                var near = t.controls.Select((c, i) => (c, i)).Where(q => (new Vector2(q.c.x, q.c.z) - v.pos).magnitude < 3f && Mathf.Abs(q.c.y - v.y) > 0.3f).ToList();
                if (near.Count > 0) { var q = near[0]; t.log.Add($"{v.name} 지면 ({v.pos.x:0.0}, {v.pos.y:0.0}) Y {v.y:0.0}: 3 m 안 관측 ({q.c.x:0.0}, {q.c.z:0.0}) Y {q.c.y:0.0}와 충돌 → 넣지 않음 [{t.controlSources[q.i]}]"); continue; }
                int before = t.controls.Count;
                Add(v.pos, v.y, v.name + " 지면 (VWorld)");
                t.log.Add($"{v.name} 지면 ({v.pos.x:0.0}, {v.pos.y:0.0}) Y {v.y:0.0}: {(t.controls.Count > before ? "제어점으로 넣음" : "단 안이거나 0.5 m 안에 관측이 있어 넣지 않음")}");
            }
            foreach (var b in m.buildings)
                foreach (var e in b.entrances) if (!e.IsCandidate) Add(e.pos, e.groundY, $"entrance {b.code} ({e.source})");
            if (!string.IsNullOrEmpty(platformsJson))
                foreach (JObject c in (JObject.Parse(platformsJson)["control_points"] as JArray) ?? new JArray())
                    Add(new Vector2(c["x"].Value<float>(), c["z"].Value<float>()), CampusGeo.ElevToY(c["elev_m"].Value<float>()), (string)c["basis"]);
            t.stepWalls.AddRange(m.retainingWalls.Where(w => w.step));
            t.SplitStepPoints(); // 29단계 P0 fa23ee9 point_rule: 낮은 옹벽 선 가까운 관측점을 높이로 위·아래 쪽에 나눔
            int observed = t.observedCount = t.controls.Count;
            // 고정 바닥면은 관측점을 덮지 않는다(관측점 우선): 둘레 FixBlend + 2 m 안 관측점 목록
            t._fixObs = t.fixedFloors.Count == 0 ? new List<Vector2>() : t.controls.Select(c => new Vector2(c.x, c.z)).Where(p => t.fixedFloors.Any(f => Polygon2D.Contains(f.poly, p) || Polygon2D.DistanceToEdges(f.poly, p) < FixBlend + 2f)).ToList();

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

            // 29단계: 낮은 옹벽 선 양쪽 0.3 m에 위·아래 높이 꺾임 제어점(1 m 간격, 높이는 P0 관측 top_y·bottom_y 선형 보간)
            int brk0 = t.controls.Count;
            foreach (var w in t.stepWalls)
                for (int i = 0; i + 1 < w.points.Count; i++)
                {
                    Vector2 a = w.points[i], b = w.points[i + 1]; float len = (b - a).magnitude; if (len < 0.1f) continue;
                    var nH = StepNormal(w, a, b); int k = Mathf.CeilToInt(len);
                    for (int j = 0; j <= k; j++)
                    {
                        float u = (float)j / k; var p = Vector2.Lerp(a, b, u);
                        Add(p + nH * 0.3f, Mathf.Lerp(w.topY[i], w.topY[i + 1], u), $"낮은 옹벽 {w.id} 위(꺾임선)");
                        Add(p - nH * 0.3f, Mathf.Lerp(w.bottomY[i], w.bottomY[i + 1], u), $"낮은 옹벽 {w.id} 아래(꺾임선)");
                    }
                }
            if (t.stepWalls.Count > 0) t.log.Add($"낮은 옹벽(29단계, P0 fa23ee9) {t.stepWalls.Count}개: 선 양쪽 0.3 m 꺾임 제어점 {t.controls.Count - brk0}개(위 = top_y, 아래 = bottom_y, 관측). {t.stepSplitLog}");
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
            OutdoorStairs.Merge(m, t); // 28단계: P0 outdoor_stairs.json이 environment.json 계단보다 우선. 끝 높이를 걷는 땅에 맞추려고 TIN·단 다음에 둠
            t.SmoothPaved(m);
            return t;
        }

        /// <summary>
        /// P0 9d8cc4a environment.json raised_terraces(raised_terraces_rule): 지형 격자에 없거나 경사로 번진 단. 외곽선 안을 top_y 평면으로 올리고
        /// retaining_edges 변은 옹벽(Wall). 나머지 변은 건물 외곽선 위(중점이 블록 변 0.5 m 안)면 Building(건물 우선), 아니면 Slope(바깥 지형까지 사면, 옹벽인지 미확인).
        /// </summary>
        void AddRaisedTerraces(CampusModel m)
        {
            foreach (var r in m.raisedTerraces)
            {
                var poly = r.outline.ToList();
                var walls = new HashSet<int>(r.wallEdges);
                var blocks = m.buildings.SelectMany(b => b.blocks.Where(k => string.IsNullOrEmpty(k.supportedBy)).Select(k => Polygon2D.Clean(k.Outline()))).ToList();
                var edges = new List<Edge>();
                for (int i = 0; i < poly.Count; i++)
                {
                    var mid = (poly[i] + poly[(i + 1) % poly.Count]) / 2;
                    edges.Add(walls.Contains(i) ? Edge.Wall : blocks.Any(o => Polygon2D.DistanceToEdges(o, mid) < 0.5f) ? Edge.Building : Edge.Slope);
                }
                if (Polygon2D.SignedArea(poly) < 0) // 반시계로 뒤집고 변 종류도 같이 뒤집는다(뒤집은 변 j = 원래 변 n-2-j)
                {
                    int n = poly.Count; poly.Reverse();
                    edges = Enumerable.Range(0, n).Select(j => edges[((n - 2 - j) % n + n) % n]).ToList();
                }
                var pl = new Platform { id = r.id.Replace('/', '_'), y = r.topY, poly = poly, edges = edges, basis = $"P0 raised_terraces {r.id}: {r.topConf}" };
                platforms.Add(pl);
                log.Add($"위 단 {r.id}(P0 raised_terraces): Y {pl.y:0.0}(±0.4), 외곽선 {poly.Count}점(±2~3 m), 변 종류 옹벽 {edges.Count(e => e == Edge.Wall)}·건물 {edges.Count(e => e == Edge.Building)}·사면 {edges.Count(e => e == Edge.Slope)}(옹벽 아닌 변은 미확인이라 사면)");
            }
        }

        /// <summary>단을 무시한 자연 지형 (TIN, TIN 밖이면 DEM). 포장 띠 안은 평활한 값(26단계).</summary>
        public float BaseHeight(float x, float z)
        {
            float h = RawHeight(x, z);
            if (_pave != null)
            {
                float w = Bilinear(_paveW, x, z);
                if (w > 0) { float cap = Bilinear(_paveCap, x, z); h += Mathf.Clamp(Bilinear(_pave, x, z) - h, -cap, cap) * w; }
            }
            return FixedFloor(new Vector2(x, z), h);
        }

        /// <summary>P0 099c097 고정 바닥면(필로티 통로): 조각 안은 남→북 면 높이, 둘레 FixBlend m에서 지형으로 이음.</summary>
        public readonly List<(List<Vector2> poly, float zS, float zN, float yS, float yN)> fixedFloors = new();
        // FixBlend: 고정 바닥면 둘레에서 지형으로 잇는 폭(추정. 1.5 m로는 북동쪽 출구 바깥 지형 11.8까지의 비탈이 걷기 한계를 넘어 3 m). FixObsR: 관측점 둘레에서 지형으로 돌아가는 반경(추정)
        public const float FixBlend = 3f, FixObsR = 1.5f;
        List<Vector2> _fixObs = new();
        float FixedFloor(Vector2 p, float h)
        {
            if (fixedFloors.Count == 0) return h;
            float ow = 1f; foreach (var q in _fixObs) ow = Mathf.Min(ow, Mathf.Clamp01(((q - p).magnitude - 0.2f) / FixObsR));
            if (ow <= 0) return h;
            float best = float.MaxValue, fy = h;
            foreach (var f in fixedFloors)
            {
                float dd = Polygon2D.Contains(f.poly, p) ? 0 : Polygon2D.DistanceToEdges(f.poly, p);
                if (dd < best) { best = dd; fy = Mathf.Lerp(f.yS, f.yN, Mathf.InverseLerp(f.zS, f.zN, p.y)); }
            }
            return best >= FixBlend ? h : Mathf.Lerp(h, Mathf.Lerp(fy, h, best / FixBlend), ow);
        }

        float RawHeight(float x, float z)
        {
            if (_tin.TrySample(new Vector2(x, z), controls, out float y)) return y;
            return _far != null ? FarHeight(x, z) : 0;
        }

        // ---------------------------------------------------------------- 26단계 포장면 평활
        // TIN은 가까이 있는 관측점(지점 표고·단면·로드뷰 지면) 사이를 그대로 잇기 때문에 점마다 수십 cm씩 다르면 포장 띠가 물결친다.
        // 도로·보도 띠(+ 바깥 smoothFade m에서 0으로) 안에서만 1 m 격자의 TIN 높이를 상자 필터(반경 smoothR, 2회)로 고른다.
        // 단 안·계단 1.5 m 안 격자는 필터 입력에서 빼고(옹벽 단차와 계단을 흐리지 않게), 확정 출입구 3 m 안은 원래 높이를 둔다(문턱 높이 = 관측).
        float[] _pave, _paveW, _paveCap; int _pnx, _pnz; float _px0, _pz0;
        public int paveNodes; public float paveMaxShift;

        float Bilinear(float[] g, float x, float z)
        {
            float fx = x - _px0, fz = z - _pz0;
            if (fx < 0 || fz < 0 || fx > _pnx - 1 || fz > _pnz - 1) return g == _paveW ? 0 : RawHeight(x, z);
            int ix = Mathf.Min((int)fx, _pnx - 2), iz = Mathf.Min((int)fz, _pnz - 2); float u = fx - ix, v = fz - iz;
            int i = iz * _pnx + ix;
            return Mathf.Lerp(Mathf.Lerp(g[i], g[i + 1], u), Mathf.Lerp(g[i + _pnx], g[i + _pnx + 1], u), v);
        }

        /// <summary>12부: 단 사면 변 1.5 m 안이거나 옹벽 변 0.3 m 안(옹벽 바깥 땅은 벽 아래까지 고르게 펴도 단차가 그대로 남음).</summary>
        bool NearPlatformEdge(Vector2 p)
        {
            foreach (var pl in platforms)
                for (int e = 0; e < pl.poly.Count; e++)
                {
                    if (pl.edges[e] == Edge.Building) continue;
                    float d = Polygon2D.DistanceToSegment(p, pl.poly[e], pl.poly[(e + 1) % pl.poly.Count]);
                    if (d < (pl.edges[e] == Edge.Wall ? 0.3f : 1.5f)) return true;
                }
            return false;
        }

        // ---------------------------------------------------------------- 29단계 낮은 옹벽(단)
        public readonly List<LineFeatureSpec> stepWalls = new();
        public const float StepDrop = 1.0f, StepCap = 2.0f; // 높은 쪽 내리는 띠, 벽 덮개 깊이(추정)
        string stepSplitLog = "";
        public static Vector2 StepNormal(LineFeatureSpec w, Vector2 a, Vector2 b) { var d = (b - a).normalized; var n = new Vector2(-d.y, d.x); return Vector2.Dot(n, w.highDir) >= 0 ? n : -n; }

        /// <summary>가장 가까운 낮은 옹벽 구간(투영이 구간 안 + 0.5 m): s = 높은 쪽 방향 거리(+ 위, − 아래), 그 자리 위·아래 Y.</summary>
        public bool StepLocal(Vector2 p, out LineFeatureSpec wall, out float s, out float top, out float bot, float ext = 0.5f)
        {
            wall = null; s = top = bot = 0; float best = float.MaxValue;
            foreach (var w in stepWalls)
                for (int i = 0; i + 1 < w.points.Count; i++)
                {
                    Vector2 a = w.points[i], b = w.points[i + 1]; float len = (b - a).magnitude; if (len < 0.1f) continue;
                    var d = (b - a) / len; float along = Vector2.Dot(p - a, d); if (along < -ext || along > len + ext) continue;
                    var nH = StepNormal(w, a, b); float sd = Vector2.Dot(p - a, nH);
                    float dist = Polygon2D.DistanceToSegment(p, a, b);
                    if (dist < best) { best = dist; wall = w; s = sd; float u = Mathf.Clamp01(along / len); top = Mathf.Lerp(w.topY[i], w.topY[i + 1], u); bot = Mathf.Lerp(w.bottomY[i], w.bottomY[i + 1], u); }
                }
            return wall != null;
        }

        /// <summary>point_rule: 선 1.2 m 안 관측점은 위·아래 중 가까운 높이 쪽으로, 그 쪽 0.8 m 자리로 옮긴다(위치 ±1 m 자료, 높이는 관측 그대로).</summary>
        void SplitStepPoints()
        {
            if (stepWalls.Count == 0) return;
            int moved = 0, up = 0, down = 0;
            for (int i = 0; i < controls.Count; i++)
            {
                var c = controls[i]; var p = new Vector2(c.x, c.z);
                if (!StepLocal(p, out var w, out float s, out float top, out float bot, 0f) || Mathf.Abs(s) > 1.2f) continue;
                bool high = Mathf.Abs(c.y - top) < Mathf.Abs(c.y - bot);
                if (high) up++; else down++;
                float want = high ? 0.8f : -0.8f;
                if (high ? s >= 0.8f : s <= -0.8f) continue;
                int seg = 0; float bd = float.MaxValue;
                for (int k = 0; k + 1 < w.points.Count; k++) { float dd = Polygon2D.DistanceToSegment(p, w.points[k], w.points[k + 1]); if (dd < bd) { bd = dd; seg = k; } }
                var nH = StepNormal(w, w.points[seg], w.points[seg + 1]);
                var q = p + nH * (want - s);
                controls[i] = new Vector3(q.x, c.y, q.y); controlSources[i] += $" (29단계 낮은 옹벽 {(high ? "위" : "아래")}로 {Mathf.Abs(want - s):0.0} m 옮김)";
                moved++;
            }
            stepSplitLog = $"선 1.2 m 안 관측점 {up + down}개를 높이로 나눔(위 {up}·아래 {down}), 반대쪽이나 선 0.8 m 안에 있던 {moved}개는 그 쪽 0.8 m로 옮김(높이는 그대로)";
        }

        /// <summary>평활 묶음: 낮은 옹벽 근처(투영 구간 + 3 m, 15 m 안)는 위(1)·아래(2)로 나눠 따로 고른다. 선 1.5 m 안은 −1(평활 안 함).</summary>
        int StepGroup(Vector2 p)
        {
            if (stepWalls.Count == 0 || !StepLocal(p, out _, out float s, out _, out _, 3f) || Mathf.Abs(s) > 15f) return 0;
            if (Mathf.Abs(s) < 1.5f) return -1;
            return s > 0 ? 1 : 2;
        }

        void BoxGroups(float[] num, float[] den, int R, int passes, int[] grp)
        {
            if (grp == null) { for (int k = 0; k < passes; k++) { Box(num, R); Box(den, R); } return; }
            int n = num.Length; var oN = new float[n]; var oD = new float[n];
            for (int g = 0; g <= 2; g++)
            {
                var a = new float[n]; var b = new float[n]; bool any = false;
                for (int i = 0; i < n; i++) if (grp[i] == g) { a[i] = num[i]; b[i] = den[i]; any = true; }
                if (!any) continue;
                for (int k = 0; k < passes; k++) { Box(a, R); Box(b, R); }
                for (int i = 0; i < n; i++) if (grp[i] == g) { oN[i] = a[i]; oD[i] = b[i]; }
            }
            for (int i = 0; i < n; i++) if (grp[i] < 0) { oN[i] = num[i]; oD[i] = den[i]; }
            System.Array.Copy(oN, num, n); System.Array.Copy(oD, den, n);
        }

        void SmoothPaved(CampusModel m)
        {
            if (paths == null || paths.smoothR <= 0) return;
            var lines = m.paths.Where(l => l.group != "stairs" && l.points.Count >= 2).Select(l => (l, half: paths.Width(l) / 2)).ToList();
            if (lines.Count == 0) return;
            float reach = paths.smoothFade + paths.smoothR + 1;
            // 캠퍼스 경계 + 30 m 안만(원경 도로는 고르지 않음)
            var campus = m.areas.Find(a => a.role == "campus_boundary");
            var pts = campus != null ? campus.footprint : lines.SelectMany(q => Enumerable.Range(0, q.l.points.Count).Select(i => q.l.P(i))).ToList();
            Rect r = Rect.MinMaxRect(Mathf.Max(extent.xMin, pts.Min(p => p.x) - 30), Mathf.Max(extent.yMin, pts.Min(p => p.y) - 30), Mathf.Min(extent.xMax, pts.Max(p => p.x) + 30), Mathf.Min(extent.yMax, pts.Max(p => p.y) + 30));
            if (r.width < 2 || r.height < 2) return;
            _px0 = Mathf.Floor(r.xMin); _pz0 = Mathf.Floor(r.yMin);
            _pnx = Mathf.FloorToInt(r.xMax - _px0) + 1; _pnz = Mathf.FloorToInt(r.yMax - _pz0) + 1;
            int n = _pnx * _pnz;
            var raw = new float[n]; var valid = new float[n]; var w = new float[n]; var cap = new float[n];
            var obs = controls.Take(observedCount).Select(c => new Vector2(c.x, c.z)).ToList();
            var doors = m.buildings.SelectMany(b => b.entrances).Where(e => !e.IsCandidate).Select(e => e.pos).ToList();
            // 28단계 건물 앞 포장: 땅에 닿는 블록 외곽선 3 m 안은 그 블록의 층 바닥 중 지형과 1 m 안의 높이로 평평하게(5 m까지 줄어듦, 추정)
            var aprons = m.buildings.SelectMany(b => b.blocks.Where(k => !MakeSchool.EditorTools.Validation.SupportCheck.IsElevated(b, k) && k.Outline().Count >= 3).Select(k => (o: k.Outline(), lv: k.FloorLevels()))).ToList();
            var apron = new float[n]; var apronW = new float[n];
            // 28단계 12부(브레인): 캠퍼스 안 모든 포장·도로 피복에 완만한 면. 포장 피복(ground_cover "포장") 외곽선과 캠퍼스 경계
            var pavedCover = m.groundCover.Where(g => g.cover == "포장" && g.outline.Count >= 3).Select(g => g.outline).ToList();
            var campusPoly = campus?.footprint;
            var cov = new float[n]; var computed = new bool[n];
            int[] grp = null;
            if (stepWalls.Count > 0) { grp = new int[n]; for (int i = 0; i < n; i++) grp[i] = StepGroup(new Vector2(_px0 + i % _pnx, _pz0 + i / _pnx)); }
            for (int iz = 0; iz < _pnz; iz++)
                for (int ix = 0; ix < _pnx; ix++)
                {
                    int i = iz * _pnx + ix; var p = new Vector2(_px0 + ix, _pz0 + iz);
                    float edge = float.MaxValue; // 가장 가까운 띠 가장자리까지(안이면 음수)
                    foreach (var (l, half) in lines)
                        for (int k = 0; k + 1 < l.points.Count; k++)
                        {
                            Vector2 a = l.P(k), b = l.P(k + 1);
                            if (p.x < Mathf.Min(a.x, b.x) - half - reach || p.x > Mathf.Max(a.x, b.x) + half + reach || p.y < Mathf.Min(a.y, b.y) - half - reach || p.y > Mathf.Max(a.y, b.y) + half + reach) continue;
                            edge = Mathf.Min(edge, Polygon2D.DistanceToSegment(p, a, b) - half);
                        }
                    float bd = float.MaxValue; List<float> blv = null;
                    foreach (var (o, lv) in aprons) { float dd0 = Polygon2D.Contains(o, p) ? 0 : Polygon2D.DistanceToEdges(o, p); if (dd0 < bd) { bd = dd0; blv = lv; } }
                    bool inCampus = campusPoly == null || Polygon2D.Contains(campusPoly, p);
                    bool covHere = inCampus && pavedCover.Any(o => Polygon2D.Contains(o, p));
                    if (inCampus && (covHere || edge <= 0)) cov[i] = 1;
                    if (edge > reach + 2 * paths.smoothR && bd > 5f && !covHere) { raw[i] = 0; valid[i] = 0; w[i] = 0; continue; } // 띠에서 멀어 필터에 안 쓰임
                    raw[i] = RawHeight(p.x, p.y); computed[i] = true;
                    if (bd > 0 && bd <= 5f && blv != null && blv.Count > 0)
                    {
                        float fl = blv.OrderBy(y => Mathf.Abs(y - raw[i])).First(), diff = Mathf.Abs(fl - raw[i]);
                        apron[i] = fl; apronW[i] = Mathf.Clamp01((5f - bd) / 2f) * Mathf.Clamp01((1f - diff) / 0.4f);
                    }
                    bool inPlatform = TryPlatform(p, out _) || platforms.Any(pl => Polygon2D.DistanceToEdges(pl.poly, p) < 1.5f);
                    bool nearStair = stairs.Any(s => s.Local(p, 1.5f, out _, out _));
                    valid[i] = inPlatform || nearStair || (grp != null && grp[i] < 0) ? 0 : 1;
                    float wi = edge <= 0 ? 1 : Mathf.Clamp01(1 - edge / Mathf.Max(paths.smoothFade, 1e-3f));
                    float dd = doors.Count > 0 ? doors.Min(d => (d - p).magnitude) : float.MaxValue;
                    wi *= Mathf.Clamp01((dd - 3f) / 2f);
                    cap[i] = paths.smoothMaxShift;
                    if (wi > 0)
                    {
                        float dObs = float.MaxValue; foreach (var o in obs) { float dx = o.x - p.x, dz = o.y - p.y; if (dx * dx + dz * dz < dObs) dObs = dx * dx + dz * dz; }
                        dObs = Mathf.Sqrt(dObs);
                        wi *= Mathf.Clamp01((dObs - 1.5f) / 2f); // 관측점은 그대로 지남
                        if (dObs > paths.smoothFarFrom && paths.smoothFarShift > 0) cap[i] = paths.smoothFarShift; // 27단계: 관측점에서 먼 곳은 상한을 늘림
                    }
                    w[i] = valid[i] > 0 ? wi : 0;
                }
            int R = Mathf.Max(1, Mathf.RoundToInt(paths.smoothR));
            var num = new float[n]; var den = new float[n];
            for (int i = 0; i < n; i++) { num[i] = raw[i] * valid[i]; den[i] = valid[i]; }
            BoxGroups(num, den, R, 2, grp); // 29단계: 낮은 옹벽 위·아래는 따로
            _pave = new float[n];
            for (int i = 0; i < n; i++) _pave[i] = den[i] > 1e-4f ? num[i] / den[i] : raw[i];
            // 건물 앞 평평하게: 관측점 1.5 m 안은 그대로, 단·계단 근처도 그대로
            int aproned = 0; float apronMax = 0;
            for (int i = 0; i < n; i++)
            {
                if (apronW[i] <= 0) continue;
                var p = new Vector2(_px0 + i % _pnx, _pz0 + i / _pnx);
                if (TryPlatform(p, out _) || stairs.Any(st => st.Local(p, 1.5f, out _, out _))) continue;
                float dObs = obs.Count > 0 ? obs.Min(o => (o - p).magnitude) : float.MaxValue;
                float aw = apronW[i] * Mathf.Clamp01((dObs - 1.5f) / 2f); if (aw <= 0) continue;
                float cur = w[i] > 0 ? raw[i] + Mathf.Clamp(_pave[i] - raw[i], -cap[i], cap[i]) * w[i] : raw[i];
                float target = Mathf.Lerp(cur, apron[i], aw);
                _pave[i] = target; w[i] = 1; cap[i] = Mathf.Max(cap[i], Mathf.Abs(target - raw[i]) + 0.01f);
                aproned++; apronMax = Mathf.Max(apronMax, Mathf.Abs(target - raw[i]));
            }
            log.Add($"건물 앞 포장(28단계, 추정): 땅에 닿는 블록 외곽선 3 m 안 격자 {aproned}개를 지형과 1 m 안의 층 바닥 높이로 평평하게(5 m까지 줄어듦, 관측점 1.5 m·단·계단 근처 제외). 최대 높이 변화 {apronMax:0.00} m");
            // 28단계: 보도 무늬 관측 자리(StreetPaving, 반경 14 m) 안 포장 격자는 접힘 없이 완만한 면으로 편다(브레인: 무늬가 지형 접힘을 따라 휨).
            // 면 = 포장 격자만의 상자 필터(반경 3 m, 3회) + 관측점 잔차를 가우스(σ 2 m)로 더해 관측점 높이는 지킴(관측점 우선). 옮김 최대 GateMaxShift, 바깥 3 m에서 줄임, 단·계단 근처 제외(추정)
            int gateN = 0; float gateMax = 0, obsMax = 0;
            var spots = StreetPaving.Spots(); float GR = StreetPaving.Radius;
            {
                float Cur(int i) => w[i] > 0 ? raw[i] + Mathf.Clamp(_pave[i] - raw[i], -cap[i], cap[i]) * w[i] : raw[i];
                var cur = new float[n]; var mask = new float[n]; var gw = new float[n];
                for (int i = 0; i < n; i++)
                {
                    cur[i] = Cur(i);
                    var p = new Vector2(_px0 + i % _pnx, _pz0 + i / _pnx);
                    float dS = spots.Count > 0 ? spots.Min(sp => (sp.p - p).magnitude) : float.MaxValue;
                    bool spot = dS <= GR + 4 && (w[i] > 0 || apronW[i] > 0);
                    if (!spot && cov[i] <= 0) continue; // 12부: 보도 무늬 자리 밖은 캠퍼스 안 포장·도로 피복 격자
                    if (TryPlatform(p, out _) || stairs.Any(st => st.Local(p, 1.5f, out _, out _))) continue;
                    if (!spot && NearPlatformEdge(p)) continue;
                    if (grp != null && grp[i] < 0) continue; // 낮은 옹벽 선 1.5 m 안은 꺾임 그대로
                    if (!spot && doors.Count > 0 && doors.Min(d => (d - p).magnitude) < 3f) continue; // 확정 출입구 3 m 안은 문턱 높이(관측) 그대로
                    mask[i] = 1; gw[i] = spot ? Mathf.Clamp01((GR - dS) / 3f) : 0;
                }
                // 12부: 보도 무늬 자리 밖 무게 = 포장 격자 비율(반경 2 m 상자)로 가장자리 2 m에서 0으로(포장 밖 지형과 접힘 없이 이음, 추정)
                var mb2 = (float[])mask.Clone(); Box(mb2, 2);
                for (int i = 0; i < n; i++) if (mask[i] > 0) gw[i] = Mathf.Max(gw[i], Mathf.Clamp01((mb2[i] - 0.55f) / 0.4f));
                // 관측점 우선: 관측점 1.5 m 안 격자는 원래 높이(관측을 그대로 지남), 3.5 m까지 늘림(26단계 평활과 같은 규칙). 관측점끼리 가까우면 잔차 평균이 관측 높이를 흐리기 때문
                for (int i = 0; i < n; i++)
                {
                    if (mask[i] <= 0 || gw[i] <= 0) continue;
                    var p = new Vector2(_px0 + i % _pnx, _pz0 + i / _pnx);
                    float dO = float.MaxValue; foreach (var o in obs) { float dx = o.x - p.x, dz = o.y - p.y; if (dx * dx + dz * dz < dO) dO = dx * dx + dz * dz; }
                    gw[i] *= Mathf.Clamp01((Mathf.Sqrt(dO) - 1.5f) / 2f);
                }
                var gnum = new float[n]; var gden = (float[])mask.Clone();
                for (int i = 0; i < n; i++) gnum[i] = cur[i] * mask[i];
                BoxGroups(gnum, gden, 3, 3, grp);
                var sm = new float[n]; for (int i = 0; i < n; i++) sm[i] = gden[i] > 1e-4f ? gnum[i] / gden[i] : cur[i];
                // 관측점 잔차(관측점 자리 격자의 부드러운 면과 관측 높이 차)
                var res = new List<(Vector2 p, float r)>(); var resG = new List<int>();
                foreach (var c in controls.Take(observedCount))
                {
                    var q = new Vector2(c.x, c.z);
                    int ix = Mathf.RoundToInt(q.x - _px0), iz = Mathf.RoundToInt(q.y - _pz0); if (ix < 0 || iz < 0 || ix >= _pnx || iz >= _pnz) continue;
                    int k = iz * _pnx + ix; if (mask[k] <= 0) continue;
                    res.Add((q, c.y - sm[k])); resG.Add(grp != null ? grp[k] : 0);
                }
                for (int i = 0; i < n; i++)
                {
                    if (mask[i] <= 0 || gw[i] <= 0) continue;
                    var p = new Vector2(_px0 + i % _pnx, _pz0 + i / _pnx);
                    float sg = 0, sr = 0; for (int ri = 0; ri < res.Count; ri++) { if (grp != null && resG[ri] != grp[i]) continue; var (q, rr) = res[ri]; float g = Mathf.Exp(-(q - p).sqrMagnitude / 8f); sg += g; sr += rr * g; }
                    float target = sm[i] + sr / Mathf.Max(sg, 1f);
                    float t2 = cur[i] + Mathf.Clamp(target - cur[i], -GateMaxShift, GateMaxShift) * gw[i];
                    _pave[i] = t2; w[i] = 1; cap[i] = Mathf.Max(cap[i], Mathf.Abs(t2 - raw[i]) + 0.01f);
                    gateN++; gateMax = Mathf.Max(gateMax, Mathf.Abs(t2 - cur[i]));
                }
                foreach (var (q, _) in res) { int k = Mathf.RoundToInt(q.y - _pz0) * _pnx + Mathf.RoundToInt(q.x - _px0); var c = controls.Take(observedCount).First(c2 => (new Vector2(c2.x, c2.z) - q).sqrMagnitude < 1e-6f); obsMax = Mathf.Max(obsMax, Mathf.Abs(_pave[k] - c.y)); }
                if (gateN > 0) log.Add($"포장 완만한 면(28단계 12부, 추정): 보도 무늬 자리(반경 {GR} m)와 캠퍼스 안 포장 피복·도로·보도 띠 격자 {gateN}개를(출입구 3 m 안 제외, 포장 가장자리 2 m에서 줄임) 포장 격자 상자 필터(반경 3 m·3회) + 관측점 {res.Count}곳 잔차(가우스 σ 2 m) 면으로(최대 {GateMaxShift} m, 바깥 3 m에서 줄임, 단·계단 근처 제외), 최대 옮김 {gateMax:0.00} m, 관측점 자리 격자 높이차 최대 {obsMax:0.00} m");
            }
            // 33단계: 옮김 고르기. 위 단계들(띠 평활·건물 앞·포장 완만한 면)은 칸마다 켜지거나 꺼져(무게 0/1 섬) 곡면(옹벽 끝 둑 등)에서 1 m 간격 홈을 만든다.
            // 지형에 더한 옮김 값(높이가 아니라 raw와의 차)만 이웃 3×3 평균으로 DispSmoothPasses번 편다. 관측점 1.5 m 안·단·계단 1.5 m·낮은 옹벽 선 1.5 m·확정 출입구 3 m 안은
            // 지금 옮김 그대로 고정(관측점 우선, 문턱 높이 유지). 계산하지 않은 먼 칸은 옮김 0으로 고정.
            {
                var disp = new float[n]; var fixedC = new bool[n]; int freeN = 0;
                for (int i = 0; i < n; i++)
                {
                    disp[i] = w[i] > 0 ? Mathf.Clamp(_pave[i] - raw[i], -cap[i], cap[i]) * w[i] : 0;
                    if (!computed[i]) { fixedC[i] = true; continue; }
                    var p = new Vector2(_px0 + i % _pnx, _pz0 + i / _pnx);
                    float dO = float.MaxValue; foreach (var o in obs) { float dx = o.x - p.x, dz = o.y - p.y; if (dx * dx + dz * dz < dO) dO = dx * dx + dz * dz; }
                    fixedC[i] = dO < 1.5f * 1.5f || TryPlatform(p, out _) || stairs.Any(st => st.Local(p, 1.5f, out _, out _)) || (grp != null && grp[i] < 0)
                        || (doors.Count > 0 && doors.Min(d => (d - p).sqrMagnitude) < 9f);
                    if (!fixedC[i]) freeN++;
                }
                float before = 0, after = 0;
                float Notch(float[] d) { float mx = 0; for (int iz = 1; iz < _pnz - 1; iz++) for (int ix = 1; ix < _pnx - 1; ix++) { int i = iz * _pnx + ix; if (fixedC[i]) continue; mx = Mathf.Max(mx, Mathf.Abs(d[i - 1] + d[i + 1] + d[i - _pnx] + d[i + _pnx] - 4 * d[i])); } return mx; }
                before = Notch(disp);
                var tmpD = new float[n];
                for (int pass = 0; pass < DispSmoothPasses; pass++)
                {
                    for (int iz = 0; iz < _pnz; iz++)
                        for (int ix = 0; ix < _pnx; ix++)
                        {
                            int i = iz * _pnx + ix; if (fixedC[i]) { tmpD[i] = disp[i]; continue; }
                            float sum = 0; int cnt = 0;
                            for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                            {
                                int jx = ix + dx, jz = iz + dz; if (jx < 0 || jz < 0 || jx >= _pnx || jz >= _pnz) continue;
                                int j = jz * _pnx + jx; if (!computed[j]) continue; sum += disp[j]; cnt++;
                            }
                            tmpD[i] = cnt > 0 ? sum / cnt : disp[i];
                        }
                    System.Array.Copy(tmpD, disp, n);
                }
                after = Notch(disp);
                for (int i = 0; i < n; i++)
                {
                    if (!computed[i] || fixedC[i]) continue;
                    if (Mathf.Abs(disp[i]) < 1e-4f && w[i] <= 0) continue;
                    _pave[i] = raw[i] + disp[i]; w[i] = 1; cap[i] = Mathf.Abs(disp[i]) + 0.01f;
                }
                log.Add($"포장 옮김 고르기(33단계, 추정): 평활 단계들이 지형에 더한 옮김(raw와의 차)을 이웃 3×3 평균 {DispSmoothPasses}회로 폄(칸 {freeN}개). 관측점 1.5 m·단·계단·낮은 옹벽 선 1.5 m·확정 출입구 3 m 안은 옮김 그대로. 옮김 2차 차분 최대 {before:0.00} → {after:0.00} m");
            }
            _paveW = w; _paveCap = cap;
            int capped = 0, farNodes = 0;
            for (int i = 0; i < n; i++) if (w[i] > 0) { paveNodes++; float d = Mathf.Abs(_pave[i] - raw[i]); if (d > cap[i]) capped++; if (cap[i] > paths.smoothMaxShift) farNodes++; paveMaxShift = Mathf.Max(paveMaxShift, Mathf.Min(d, cap[i]) * w[i]); }
            log.Add($"포장면 평활(26단계, 추정): 도로·보도 띠 안 격자 {paveNodes}개를 반경 {R} m 상자 필터 2회 값 쪽으로 최대 {paths.smoothMaxShift:0.00} m 옮김(관측점에서 {paths.smoothFarFrom:0} m 넘게 먼 {farNodes}개는 {paths.smoothFarShift:0.00} m까지, {capped}개는 차이가 커 상한까지만 = 실제 경사 변화로 봄). 관측점 1.5 m·단·계단 근처·확정 출입구 3 m 안은 원래 높이. 최대 높이 변화 {paveMaxShift:0.00} m");
        }

        /// <summary>제자리 분리 상자 필터 (반경 R 격자).</summary>
        void Box(float[] g, int R)
        {
            var tmp = new float[g.Length];
            for (int iz = 0; iz < _pnz; iz++)
            {
                float acc = 0; int row = iz * _pnx;
                for (int ix = -R; ix <= R; ix++) acc += g[row + Mathf.Clamp(ix, 0, _pnx - 1)];
                for (int ix = 0; ix < _pnx; ix++)
                {
                    tmp[row + ix] = acc / (2 * R + 1);
                    acc += g[row + Mathf.Min(ix + R + 1, _pnx - 1)] - g[row + Mathf.Max(ix - R, 0)];
                }
            }
            for (int ix = 0; ix < _pnx; ix++)
            {
                float acc = 0;
                for (int iz = -R; iz <= R; iz++) acc += tmp[Mathf.Clamp(iz, 0, _pnz - 1) * _pnx + ix];
                for (int iz = 0; iz < _pnz; iz++)
                {
                    g[iz * _pnx + ix] = acc / (2 * R + 1);
                    acc += tmp[Mathf.Min(iz + R + 1, _pnz - 1) * _pnx + ix] - tmp[Mathf.Max(iz - R, 0) * _pnx + ix];
                }
            }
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
        const float StairBank = 4f;
        public float Height(float x, float z)
        {
            float h = BaseHeight(x, z);
            // 29단계 낮은 옹벽: 높은 쪽 1 m 띠는 낮은 쪽 높이로 내린다(지형 메시 1 m 격자가 꺾임을 벽 앞 비탈로 번지게 하지 않게, 벽 덮개 2 m가 가림)
            if (StepLocal(new Vector2(x, z), out _, out float sH, out _, out float botY, 0f) && sH >= -0.05f && sH <= StepDrop) // 벽 끝 너머는 덮개가 없으니 내리지 않음 h = Mathf.Min(h, botY - 0.05f);
            if (TryPlatform(new Vector2(x, z), out var pl)) h = Mathf.Min(h, pl.y) - UnderCap;
            // 계단 밑과 옆 1.42 m(격자 한 칸의 대각선)는 지형이 디딤판 위로 나오지 않게 계단 경사선 아래로만 둔다.
            // 28단계: 그 바깥은 1 m당 0.6 m(약 31°, 걸을 수 있는 기울기) 비탈로 이어 붙인다. 가로 경사가 큰 곳의 계단 옆이 수직에 가까운 도랑이 되지 않게(추정)
            foreach (var s in stairs)
                if (s.Local(new Vector2(x, z), 1.42f + StairBank, out float u, out float side))
                    h = Mathf.Min(h, Mathf.Lerp(s.ya, s.yb, u) - UnderStair + Mathf.Max(0, side - s.half - 1.42f) * 0.6f);
            return h;
        }

        /// <summary>보행 표면 높이 (단은 덮개 높이, 계단은 디딤판 높이).</summary>
        public float SurfaceHeight(float x, float z)
        {
            if (TryStair(new Vector2(x, z), out float y)) return y;
            return TryPlatform(new Vector2(x, z), out var pl) ? pl.y : BaseHeight(x, z);
        }

        public bool TryStair(Vector2 p, out float y)
        {
            foreach (var s in stairs)
                if (s.Local(p, 0, out float u, out _)) { y = s.TreadY(Mathf.Min((int)(u * s.steps), s.steps - 1)); return true; }
            y = 0; return false;
        }

        /// <summary>a-b 구간이 계단 구간과 같은가 (보도 선이 계단과 겹치면 띠를 만들지 않음).</summary>
        public bool IsStairSegment(Vector2 a, Vector2 b) => stairs.Any(s =>
            ((s.a - a).magnitude < 0.1f && (s.b - b).magnitude < 0.1f) || ((s.a - b).magnitude < 0.1f && (s.b - a).magnitude < 0.1f));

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
