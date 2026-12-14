using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 관측 면의 창·커튼월 메시(LOD0 전용, 충돌체 없음). 벽면에서 glass_offset_m만큼 띄운 유리판과 테두리.
    /// 치수는 모두 facade_defaults.json의 추정(임시)값이다. 벽을 뚫지 않으므로 창 깊이는 표현하지 않는다.
    /// </summary>
    public class FacadeBuilder
    {
        readonly MeshBuilder _mb; readonly int _glass, _frame;
        readonly float sill, head, margin, pier, minW, off, frame, mSpace, mWidth, mDepth;
        public int windows;
        /// <summary>만든 창·커튼월 판 (변 a→b, 변 위 s0~s1, 높이 y0~y1). 실내 벽 검사에 쓴다.</summary>
        public readonly List<(Vector2 a, Vector2 b, float s0, float s1, float y0, float y1)> spans = new();
        /// <summary>공용 모듈 배치(LOD0): 창·커튼월 한 개씩. inset = 물린 층에서 벽이 들어간 거리, glass = 벽면에서 유리까지(모듈 유리 면).</summary>
        public class Placement { public FacadePlan.Kind kind; public Vector2 a, b; public float s0, s1, y0, y1, inset; public int cols, floor; public bool curve; }
        public readonly List<Placement> modules = new();
        readonly float liteMax, stW, stH, stPitch;

        /// <summary>28단계: 변 바깥 지면(최저). 있으면 지면 위로 드러난 지하층에도 1층과 같은 입면을 단다(거리뷰 1: 흥학관 W면 B1·B2 커튼월).</summary>
        public System.Func<Vector2, Vector2, float> Ground;
        /// <summary>28단계: 이 층 높이(가운데 y)에는 입면 창·모듈을 두지 않음(필로티: 기둥만 선 열린 층, 안쪽 벽은 TerraceBridge가 그림).</summary>
        public System.Func<float, bool> SkipAt;
        public int exposedBasementFloors;
        public FacadeBuilder(MeshBuilder mb, int glassSub, int frameSub)
        {
            _mb = mb; _glass = glassSub; _frame = frameSub;
            var d = FacadeConfig.Defaults;
            float F(string k) => (float)d[k];
            sill = F("sill_m"); head = F("head_gap_m"); margin = F("edge_margin_m"); pier = F("pier_m"); minW = F("min_window_m");
            liteMax = F("window_lite_max_m");
            stW = F("staggered_window_w_m"); stH = F("staggered_window_h_m"); stPitch = F("staggered_pitch_m");
            off = F("glass_offset_m"); frame = F("frame_m"); mSpace = F("mullion_spacing_m"); mWidth = F("mullion_width_m"); mDepth = F("mullion_depth_m");
        }

        /// <summary>
        /// 관측 엇갈림 배치(facade_defaults staggered_layouts): 면 폭 W, 맨 위층 top, 층 f. 동쪽 끝에서 잰 창 동쪽 가장자리 목록과 창 폭.
        /// 동쪽 고정 열 + 나머지 묶음이 맨 위층에서 한 층 내려갈 때마다 서쪽으로 shift칸. 서쪽 여백에 닿으면 멈춤(clamped).
        /// </summary>
        public static (List<float> east, float ww, bool clamped) DiagonalPair(Newtonsoft.Json.Linq.JObject sl, float W, int topFloor, int f, float margin)
        {
            int per = (int)sl["per_floor"], fixedN = (int)sl["fixed_columns_east"], pairN = Mathf.Max(0, per - fixedN);
            float ww = (float)sl["width_ratio_of_face"] * W / Mathf.Max(1, per);
            float gap = (float)sl["pair_gap_windows"] * ww, top = (float)sl["top_offset_windows"] * ww, shift = (float)sl["shift_windows_per_floor_down"] * ww;
            float em = Mathf.Min(margin, W * 0.1f);
            var es = new List<float>();
            for (int i = 0; i < fixedN; i++) es.Add(em + i * (ww + gap));
            float pairW = pairN * ww + Mathf.Max(0, pairN - 1) * gap;
            float p0 = em + fixedN * ww + Mathf.Max(0, fixedN - 1) * gap + top + (topFloor - f) * shift;
            bool clamped = p0 + pairW > W - em;
            if (clamped) p0 = Mathf.Max(em, W - em - pairW);
            for (int i = 0; i < pairN; i++) es.Add(p0 + i * (ww + gap));
            return (es, ww, clamped);
        }

        /// <summary>벽 하나(변 a→b, 바깥 법선 n)에 층마다 창을 붙인다. inset(y)는 물린 층에서 벽이 안으로 들어간 거리.</summary>
        public void Wall(BlockSpec k, FacadePlan.Wall w, Vector2 a, Vector2 b, System.Func<float, float> inset, List<string> notes, bool segmentOfCurve = false)
        {
            var levels = k.FloorLevels(); float slab = k.RoofSlabY;
            float len = (b - a).magnitude; if (len < 0.3f) return;
            Vector2 dir = (b - a) / len, n = Polygon2D.OutwardNormal(a, b);
            float gnd = Ground != null && k.floorsBelow > 0 ? Ground(a, b) : float.MaxValue;
            for (int f = Ground != null ? 1 - k.floorsBelow : 1; f <= k.floorsAbove; f++)
            {
                int li = k.floorsBelow + f - 1;
                float y0 = levels[li], y1 = li + 1 < levels.Count ? levels[li + 1] : slab;
                if (f <= 0 && gnd > y0 + 0.5f) continue; // 묻힌 지하층은 창 없음
                var (kind, bays) = w.At(f <= 0 ? 1 : f);
                if (f <= 0 && kind != FacadePlan.Kind.None) exposedBasementFloors++;
                if (kind == FacadePlan.Kind.None || y1 - y0 < 1.5f) continue;
                if (SkipAt != null && SkipAt((y0 + y1) * 0.5f)) continue;
                if (y0 < w.minY - 0.05f) continue; // above_neighbor: 이웃 블록 꼭대기보다 낮은 층은 가려짐
                float o = off - inset((y0 + y1) * 0.5f);
                Vector3 P(float s, float y, float extra = 0) { var q = a + dir * s + n * (o + extra); return new Vector3(q.x, y, q.y); }
                Vector3 N3 = new(n.x, 0, n.y);
                if (kind == FacadePlan.Kind.Curtain)
                {
                    Quad(_glass, P(0, y0), P(len, y0), P(len, y1), P(0, y1), N3);
                    spans.Add((a, b, 0, len, y0, y1));
                    modules.Add(new Placement { kind = kind, a = a, b = b, s0 = 0, s1 = len, y0 = y0, y1 = y1, inset = inset((y0 + y1) * 0.5f), cols = Mathf.Max(1, Mathf.RoundToInt(len / mSpace)), floor = f, curve = segmentOfCurve });
                    if (segmentOfCurve) { Box(P(0, y0), P(len, y0), y0, y0 + mWidth, n, dir); continue; }
                    int cols = Mathf.Max(1, Mathf.RoundToInt(len / mSpace));
                    for (int c = 0; c <= cols; c++)
                    {
                        float s = Mathf.Clamp(len * c / cols, mWidth * 0.5f, len - mWidth * 0.5f);
                        Box(P(s - mWidth * 0.5f, y0), P(s + mWidth * 0.5f, y0), y0, y1, n, dir);
                    }
                    Box(P(0, y0), P(len, y0), y0, y0 + mWidth, n, dir);
                    continue;
                }
                if (kind == FacadePlan.Kind.Staggered && FacadeConfig.StaggeredLayout(w) is Newtonsoft.Json.Linq.JObject sl)
                {
                    // 관측 배치(호천관 N): 면 전체 W 기준. 동쪽 끝 고정 열 + 서쪽으로 층마다 옮겨 가는 묶음(맨 위층 기준)
                    float W = w.zoneLen, fh = y1 - y0;
                    float h = Mathf.Min((float)sl["height_ratio_of_floor"] * fh, fh - 0.3f);
                    var (es, sww, clamped) = DiagonalPair(sl, W, k.floorsAbove, f, margin);
                    if (h < 0.5f || sww < 0.2f) continue;
                    if (clamped && f == 1) notes.Add($"{w.building}/{w.face}/{w.zone} {k.id}: 엇갈린 묶음이 서쪽 끝 여백에 닿아 그 아래층은 멈춤(추정)");
                    float sy0 = y0 + (fh - h) * 0.5f;
                    Vector2 dd = (w.b - w.a).normalized;
                    foreach (float e0 in es)
                    {
                        float u0 = w.eastAtStart ? e0 : W - e0 - sww, u1 = u0 + sww; // 구역 좌표(데이터 변 방향)
                        Vector2 q0 = w.a + dd * (u0 - w.zoneStart), q1 = w.a + dd * (u1 - w.zoneStart);
                        float s0 = Mathf.Clamp(Mathf.Min(Vector2.Dot(q0 - a, dir), Vector2.Dot(q1 - a, dir)), 0, len), s1 = Mathf.Clamp(Mathf.Max(Vector2.Dot(q0 - a, dir), Vector2.Dot(q1 - a, dir)), 0, len);
                        if (s1 - s0 >= 0.2f) Window(s0, s1, sy0, sy0 + h); // 모서리에 걸친 창은 이 변 쪽 조각만
                    }
                    continue;
                }
                if (kind == FacadePlan.Kind.Staggered)
                {
                    // 세로로 긴 좁은 창, 층마다 반 칸(피치/2) 엇갈림. 개수는 bays(있으면) 아니면 벽에 피치로 들어가는 만큼. 치수는 추정(임시)
                    float fh = y1 - y0, h = Mathf.Min(stH, fh - 0.6f); if (h < 0.5f) continue;
                    float sy0 = y0 + (fh - h) * 0.5f, sm = segmentOfCurve ? 0 : Mathf.Min(margin, len * 0.25f), su = len - 2 * sm;
                    int sn = bays > 0 ? bays : Mathf.FloorToInt((su - stW - stPitch * 0.5f) / stPitch) + 1;
                    float sp = bays > 0 ? (su - stW) / Mathf.Max(0.5f, bays - 0.5f) : stPitch;
                    if (sn < 1 || sp < stW + 0.1f || su < stW + sp * 0.5f)
                    {
                        if (f == 1) notes.Add($"{w.building}/{w.face}/{w.zone} {k.id}: 벽 길이 {len:0.0} m에 엇갈린 세로창이 들어가지 않아 창 없음");
                        continue;
                    }
                    float st0 = sm + (su - ((sn - 1) * sp + sp * 0.5f + stW)) * 0.5f + (f % 2 == 0 ? sp * 0.5f : 0);
                    for (int c = 0; c < sn; c++) Window(st0 + c * sp, st0 + c * sp + stW, sy0, sy0 + h);
                    continue;
                }
                float wy0 = y0 + sill, wy1 = y1 - head;
                if (wy1 - wy0 < 0.3f) continue;
                float m = segmentOfCurve ? 0 : Mathf.Min(margin, len * 0.25f), usable = len - 2 * m;
                int cnt = kind == FacadePlan.Kind.Bays ? bays : 1;
                if (kind == FacadePlan.Kind.Bays && w.widthRatio > 0)
                {
                    // 기본값 칸 창(추정): 칸 간격 bayPitch, 칸마다 가운데에 칸 폭 × widthRatio 창
                    int rc = Mathf.Max(1, Mathf.RoundToInt(usable / w.bayPitch)); float bw = usable / rc, rw = bw * w.widthRatio;
                    if (rw < minW) continue;
                    for (int c = 0; c < rc; c++) Window(m + c * bw + (bw - rw) * 0.5f, m + c * bw + (bw + rw) * 0.5f, wy0, wy1);
                    continue;
                }
                float ww = (usable - (cnt - 1) * pier) / cnt;
                if (cnt > 1 && ww < minW)
                {
                    notes.Add($"{w.building}/{w.face}/{w.zone} {k.id}: {cnt}칸 창이 벽 길이 {len:0.0} m에 들어가지 않아 가로 띠창으로 단순화");
                    cnt = 1; ww = usable;
                }
                if (ww < minW) continue;
                for (int c = 0; c < cnt; c++) Window(m + c * (ww + pier), m + c * (ww + pier) + ww, wy0, wy1);

                void Window(float s0, float s1, float q0, float q1)
                {
                    float qw = s1 - s0;
                    Quad(_glass, P(s0, q0), P(s1, q0), P(s1, q1), P(s0, q1), N3);
                    spans.Add((a, b, s0, s1, q0, q1));
                    modules.Add(new Placement { kind = kind, a = a, b = b, s0 = s0, s1 = s1, y0 = q0, y1 = q1, inset = inset((y0 + y1) * 0.5f), cols = segmentOfCurve ? 1 : Mathf.Max(1, Mathf.CeilToInt(qw / liteMax - 1e-3f)), floor = f, curve = segmentOfCurve });
                    windows++;
                    if (segmentOfCurve) return;
                    // 테두리 (유리보다 조금 앞)
                    float e = 0.005f;
                    Quad(_frame, P(s0 - frame, q0 - frame, e), P(s1 + frame, q0 - frame, e), P(s1 + frame, q0, e), P(s0 - frame, q0, e), N3);
                    Quad(_frame, P(s0 - frame, q1, e), P(s1 + frame, q1, e), P(s1 + frame, q1 + frame, e), P(s0 - frame, q1 + frame, e), N3);
                    Quad(_frame, P(s0 - frame, q0, e), P(s0, q0, e), P(s0, q1, e), P(s0 - frame, q1, e), N3);
                    Quad(_frame, P(s1, q0, e), P(s1 + frame, q0, e), P(s1 + frame, q1, e), P(s1, q1, e), N3);
                }
            }
        }

        void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) =>
            _mb.Quad(s, a, b, c, d, n, new Vector2(a.x + a.z, a.y), new Vector2(b.x + b.z, b.y), new Vector2(c.x + c.z, c.y), new Vector2(d.x + d.z, d.y));

        /// <summary>벽에서 튀어나온 멀리언 (앞면 + 옆면 둘 + 윗면). p0→p1은 벽 쪽 밑변.</summary>
        void Box(Vector3 p0, Vector3 p1, float y0, float y1, Vector2 n, Vector2 dir)
        {
            Vector3 o = new Vector3(n.x, 0, n.y) * mDepth, d3 = new(dir.x, 0, dir.y);
            Vector3 A(Vector3 p, float y) => new(p.x, y, p.z);
            Quad(_frame, A(p0, y0) + o, A(p1, y0) + o, A(p1, y1) + o, A(p0, y1) + o, new Vector3(n.x, 0, n.y));
            Quad(_frame, A(p0, y0), A(p0, y0) + o, A(p0, y1) + o, A(p0, y1), -d3);
            Quad(_frame, A(p1, y0) + o, A(p1, y0), A(p1, y1), A(p1, y1) + o, d3);
            Quad(_frame, A(p0, y1), A(p0, y1) + o, A(p1, y1) + o, A(p1, y1), Vector3.up);
        }
    }
}
