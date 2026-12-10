using System.Collections.Generic;
using UnityEngine;

namespace MakeSchool.Geo
{
    /// <summary>
    /// (x, z) 평면 다각형 유틸. Vector2.x = 동(X), Vector2.y = 북(Z).
    /// 데이터 규약: 열린 링, 위(+Y)에서 볼 때 반시계(CCW) → SignedArea &gt; 0.
    /// </summary>
    public static class Polygon2D
    {
        public static float SignedArea(IList<Vector2> p)
        {
            double a = 0;
            for (int i = 0, n = p.Count; i < n; i++)
            {
                Vector2 c = p[i], d = p[(i + 1) % n];
                a += (double)c.x * d.y - (double)d.x * c.y;
            }
            return (float)(a * 0.5);
        }

        public static float Area(IList<Vector2> p) => Mathf.Abs(SignedArea(p));

        public static Vector2 Centroid(IList<Vector2> p)
        {
            double a = 0, cx = 0, cz = 0;
            for (int i = 0, n = p.Count; i < n; i++)
            {
                Vector2 c = p[i], d = p[(i + 1) % n];
                double cr = (double)c.x * d.y - (double)d.x * c.y;
                a += cr; cx += (c.x + d.x) * cr; cz += (c.y + d.y) * cr;
            }
            if (System.Math.Abs(a) < 1e-9)
            {
                Vector2 s = Vector2.zero; foreach (var q in p) s += q; return s / Mathf.Max(1, p.Count);
            }
            a *= 0.5;
            return new Vector2((float)(cx / (6 * a)), (float)(cz / (6 * a)));
        }

        /// <summary>중복 점·닫는 점·일직선 점 제거 후 CCW로 맞춘 사본.</summary>
        public static List<Vector2> Clean(IList<Vector2> src, float eps = 0.02f)
        {
            var p = new List<Vector2>();
            foreach (var v in src)
                if (p.Count == 0 || (v - p[p.Count - 1]).sqrMagnitude > eps * eps) p.Add(v);
            if (p.Count > 1 && (p[0] - p[p.Count - 1]).sqrMagnitude <= eps * eps) p.RemoveAt(p.Count - 1);
            bool removed = true;
            while (removed && p.Count > 3)
            {
                removed = false;
                for (int i = 0; i < p.Count; i++)
                {
                    Vector2 a = p[(i - 1 + p.Count) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                    float cross = Cross(b - a, c - b);
                    if (Mathf.Abs(cross) < 1e-4f * Mathf.Max(1f, (b - a).magnitude * (c - b).magnitude))
                    {
                        p.RemoveAt(i); removed = true; break;
                    }
                }
            }
            if (p.Count >= 3 && SignedArea(p) < 0) p.Reverse();
            return p;
        }

        public static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        public static bool Contains(IList<Vector2> poly, Vector2 pt)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if ((a.y > pt.y) != (b.y > pt.y) &&
                    pt.x < (b.x - a.x) * (pt.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        public static float DistanceToEdges(IList<Vector2> poly, Vector2 pt)
        {
            float best = float.MaxValue;
            for (int i = 0; i < poly.Count; i++)
                best = Mathf.Min(best, DistanceToSegment(pt, poly[i], poly[(i + 1) % poly.Count]));
            return best;
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float l2 = ab.sqrMagnitude;
            float t = l2 < 1e-9f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return (a + ab * t - p).magnitude;
        }

        /// <summary>CCW 다각형의 바깥 법선 (x,z). 진행 방향의 오른쪽.</summary>
        public static Vector2 OutwardNormal(Vector2 a, Vector2 b)
        {
            Vector2 d = (b - a).normalized;
            return new Vector2(d.y, -d.x);
        }

        /// <summary>
        /// 마이터 오프셋. d &gt; 0 바깥, d &lt; 0 안쪽. 뾰족한 각은 마이터 길이를 제한한다.
        /// 그레이박스 파라펫 두께(0.2~0.3 m)처럼 작은 값 전용.
        /// </summary>
        public static List<Vector2> Offset(IList<Vector2> p, float d, float miterLimit = 3f)
        {
            int n = p.Count; var r = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[(i - 1 + n) % n], b = p[i], c = p[(i + 1) % n];
                Vector2 n1 = OutwardNormal(a, b), n2 = OutwardNormal(b, c);
                Vector2 bis = (n1 + n2);
                if (bis.sqrMagnitude < 1e-8f) bis = n1; else bis.Normalize();
                float cos = Mathf.Max(Vector2.Dot(bis, n1), 1f / miterLimit);
                r.Add(b + bis * (d / cos));
            }
            return r;
        }

        /// <summary>
        /// 귀 자르기 삼각분할. 입력은 CCW 단순 다각형. 반환: 인덱스 3개씩 (CCW 순서, x-z 평면 기준).
        /// </summary>
        public static List<int> Triangulate(IList<Vector2> poly)
        {
            var tris = new List<int>();
            int n = poly.Count;
            if (n < 3) return tris;
            var idx = new List<int>(n);
            bool ccw = SignedArea(poly) > 0;
            for (int i = 0; i < n; i++) idx.Add(ccw ? i : n - 1 - i);

            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i - 1 + idx.Count) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    Vector2 a = poly[ia], b = poly[ib], c = poly[ic];
                    if (Cross(b - a, c - b) <= 1e-7f) continue; // reflex or degenerate
                    bool contains = false;
                    for (int j = 0; j < idx.Count; j++)
                    {
                        int k = idx[j];
                        if (k == ia || k == ib || k == ic) continue;
                        if (PointInTri(poly[k], a, b, c)) { contains = true; break; }
                    }
                    if (contains) continue;
                    tris.Add(ia); tris.Add(ib); tris.Add(ic);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped)
                {
                    // 자기교차 등 비정상 입력: 남은 것을 부채꼴로 처리 (경고는 호출자가 면적 비교로 판단)
                    for (int i = 1; i + 1 < idx.Count; i++) { tris.Add(idx[0]); tris.Add(idx[i]); tris.Add(idx[i + 1]); }
                    return tris;
                }
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            return tris;
        }

        static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
            return d1 >= -1e-6f && d2 >= -1e-6f && d3 >= -1e-6f;
        }

        /// <summary>볼록 다각형들(pieces)에서 볼록 다각형 hole(CCW)을 뺀 조각들. 각 변의 바깥 쪽을 차례로 떼어 낸다.</summary>
        public static List<List<Vector2>> SubtractConvex(List<List<Vector2>> pieces, IList<Vector2> hole)
        {
            var res = new List<List<Vector2>>();
            foreach (var p in pieces)
            {
                var rest = p;
                for (int e = 0; e < hole.Count && rest.Count >= 3; e++)
                {
                    Vector2 a = hole[e], b = hole[(e + 1) % hole.Count];
                    var outside = HalfPlane(rest, a, b, false); if (outside.Count >= 3 && Area(outside) > 1e-6f) res.Add(outside);
                    rest = HalfPlane(rest, a, b, true);
                }
            }
            return res;
        }

        /// <summary>a→b의 왼쪽(inside=true) 또는 오른쪽만 남긴 볼록 다각형.</summary>
        public static List<Vector2> HalfPlane(List<Vector2> poly, Vector2 a, Vector2 b, bool inside)
        {
            var o = new List<Vector2>(); Vector2 d = b - a;
            for (int j = 0; j < poly.Count; j++)
            {
                Vector2 p = poly[j], q = poly[(j + 1) % poly.Count];
                float sp = Cross(d, p - a) * (inside ? 1 : -1), sq = Cross(d, q - a) * (inside ? 1 : -1);
                if (sp >= 0) o.Add(p);
                if ((sp >= 0) != (sq >= 0)) o.Add(Vector2.Lerp(p, q, sp / (sp - sq)));
            }
            return o;
        }

        public static List<Vector2> Circle(Vector2 center, float radius, int segments = 32)
        {
            var r = new List<Vector2>(segments);
            for (int i = 0; i < segments; i++)
            {
                float t = i * Mathf.PI * 2f / segments;
                r.Add(center + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * radius); // CCW
            }
            return r;
        }

        public static Rect Bounds(IList<Vector2> p)
        {
            Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = -mn;
            foreach (var v in p) { mn = Vector2.Min(mn, v); mx = Vector2.Max(mx, v); }
            return Rect.MinMaxRect(mn.x, mn.y, mx.x, mx.y);
        }
    }
}
