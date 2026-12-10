using System.Collections.Generic;
using MakeSchool.Geo;
using UnityEngine;
using UnityEngine.Rendering;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 플랫 셰이딩 메시 빌더. 면마다 원하는 법선을 주면 감기 방향을 자동으로 맞춘다
    /// (Unity 앞면 = Cross(b−a, c−a) 방향). 데이터 외곽선 감기(CCW)에 의존하지 않도록 하기 위함.
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> _v = new();
        readonly List<Vector3> _n = new();
        readonly List<Vector2> _uv = new();
        readonly List<int>[] _sub;
        public Vector3 origin; // 이 값을 빼서 로컬 좌표로 저장
        /// <summary>Walls에서 변(a, b)마다 서브메시를 바꾼다 (입면 색). null이면 그대로.</summary>
        public System.Func<Vector2, Vector2, int, int> SubFor;
        /// <summary>BuriedSub(지하 재질) 벽을 변마다 이 높이에서 나눠, 위(밖에서 보이는 부분)는 ExposedSub로 칠한다. null이면 나누지 않음.</summary>
        public System.Func<Vector2, Vector2, float> ExposedFrom;
        public int BuriedSub = -1, ExposedSub = -1;
        /// <summary>흙에 묻히는 변(earth_bermed)의 지면 높이. 그 변의 지상 벽(ExposedSub)도 이 높이 아래는 BuriedSub로 칠한다. 해당 없으면 NaN.</summary>
        public System.Func<Vector2, Vector2, float> BermFrom;

        public MeshBuilder(int submeshes)
        {
            _sub = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++) _sub[i] = new List<int>();
        }

        public int VertexCount => _v.Count;

        int V(Vector3 p, Vector3 n, Vector2 uv) { _v.Add(p - origin); _n.Add(n); _uv.Add(uv); return _v.Count - 1; }

        public void Tri(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 desiredNormal, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            Vector3 cr = Vector3.Cross(b - a, c - a);
            if (cr.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(cr, desiredNormal) < 0) { (b, c) = (c, b); (ub, uc) = (uc, ub); }
            Vector3 n = desiredNormal.normalized;
            int i0 = V(a, n, ua), i1 = V(b, n, ub), i2 = V(c, n, uc);
            _sub[s].Add(i0); _sub[s].Add(i1); _sub[s].Add(i2);
        }

        /// <summary>꼭짓점 법선을 주는 윗면 삼각형 (지형을 따라가는 띠). 감기는 +Y를 향하도록 맞춘다.</summary>
        public void TriSmooth(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            if (Vector3.Cross(b - a, c - a).y < 0) { (b, c) = (c, b); (nb, nc) = (nc, nb); (ub, uc) = (uc, ub); }
            int i0 = V(a, na, ua), i1 = V(b, nb, ub), i2 = V(c, nc, uc);
            _sub[s].Add(i0); _sub[s].Add(i1); _sub[s].Add(i2);
        }

        /// <summary>a-b-c-d 순서의 사각형 (둘레 순서).</summary>
        public void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            Tri(s, a, b, c, normal, ua, ub, uc);
            Tri(s, a, c, d, normal, ua, uc, ud);
        }

        /// <summary>회전한 상자(가운데 center, 크기 size, 회전 rot). 윗면과 옆 4면, bottom이면 밑면도. 법선은 항상 바깥.</summary>
        public void Box(int s, Vector3 center, Vector3 size, Quaternion rot, bool bottom = false)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + rot * new Vector3(x * h.x, y * h.y, z * h.z);
            void F(Vector3 n, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float su, float sv) => Quad(s, a, b, c, d, rot * n, Vector2.zero, new Vector2(su, 0), new Vector2(su, sv), new Vector2(0, sv));
            F(Vector3.up, P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), size.x, size.z);
            F(Vector3.back, P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), size.x, size.y);
            F(Vector3.forward, P(1, -1, 1), P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), size.x, size.y);
            F(Vector3.left, P(-1, -1, 1), P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), size.z, size.y);
            F(Vector3.right, P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), size.z, size.y);
            if (bottom) F(Vector3.down, P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), P(-1, -1, -1), size.x, size.z);
        }

        /// <summary>외곽선 벽 띠. y0/y1은 꼭짓점별 높이가 같다고 가정. outward=false면 안쪽을 향함.</summary>
        public void Walls(int s, IList<Vector2> poly, float y0, float y1, bool outward = true)
        {
            if (y1 - y0 < 1e-3f) return;
            float u = 0;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                float len = (b - a).magnitude; if (len < 1e-4f) continue;
                Vector2 on = Polygon2D.OutwardNormal(a, b);
                if (Polygon2D.SignedArea(poly) < 0) on = -on;
                if (!outward) on = -on;
                Vector3 n = new Vector3(on.x, 0, on.y);
                float y0w = y0;
                float g = s == BuriedSub && ExposedFrom != null ? Mathf.Clamp(ExposedFrom(a, b), y0, y1) : y1;
                if (s == ExposedSub && BermFrom != null && BuriedSub >= 0)
                {
                    float gb = BermFrom(a, b);
                    if (!float.IsNaN(gb) && gb > y0 + 1e-3f)
                    {
                        float top = Mathf.Min(gb, y1);
                        Quad(BuriedSub, new Vector3(a.x, y0, a.y), new Vector3(b.x, y0, b.y), new Vector3(b.x, top, b.y), new Vector3(a.x, top, a.y), n,
                            new Vector2(u, y0), new Vector2(u + len, y0), new Vector2(u + len, top), new Vector2(u, top));
                        if (top >= y1 - 1e-3f) { u += len; continue; }
                        y0w = top;
                    }
                }
                if (g > y0w + 1e-3f) Quad(SubFor != null ? SubFor(a, b, s) : s, new Vector3(a.x, y0w, a.y), new Vector3(b.x, y0w, b.y), new Vector3(b.x, g, b.y), new Vector3(a.x, g, a.y), n,
                    new Vector2(u, y0w), new Vector2(u + len, y0w), new Vector2(u + len, g), new Vector2(u, g));
                if (g < y1 - 1e-3f) Quad(SubFor != null ? SubFor(a, b, ExposedSub) : ExposedSub, new Vector3(a.x, g, a.y), new Vector3(b.x, g, b.y), new Vector3(b.x, y1, b.y), new Vector3(a.x, y1, a.y), n,
                    new Vector2(u, g), new Vector2(u + len, g), new Vector2(u + len, y1), new Vector2(u, y1));
                u += len;
            }
        }

        /// <summary>수평 캡 (지붕·바닥). up=true면 위를 향함.</summary>
        public bool Cap(int s, IList<Vector2> poly, float y, bool up)
        {
            var tris = Polygon2D.Triangulate(poly);
            Vector3 n = up ? Vector3.up : Vector3.down;
            float area = 0;
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector2 a = poly[tris[i]], b = poly[tris[i + 1]], c = poly[tris[i + 2]];
                area += Mathf.Abs(Polygon2D.Cross(b - a, c - a)) * 0.5f;
                Tri(s, new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y), new Vector3(c.x, y, c.y), n, a, b, c);
            }
            // 삼각분할 면적이 다각형 면적과 다르면 입력 이상 (자기교차 등)
            return Mathf.Abs(area - Polygon2D.Area(poly)) < 0.02f * Mathf.Max(1f, Polygon2D.Area(poly));
        }

        /// <summary>외곽 outer와 같은 꼭짓점 수의 inner 사이 수평 링 (파라펫 상단 등).</summary>
        public void Ring(int s, IList<Vector2> outer, IList<Vector2> inner, float y, bool up)
        {
            Vector3 n = up ? Vector3.up : Vector3.down;
            for (int i = 0; i < outer.Count; i++)
            {
                int j = (i + 1) % outer.Count;
                Quad(s, new Vector3(outer[i].x, y, outer[i].y), new Vector3(outer[j].x, y, outer[j].y),
                        new Vector3(inner[j].x, y, inner[j].y), new Vector3(inner[i].x, y, inner[i].y), n,
                        outer[i], outer[j], inner[j], inner[i]);
            }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (_v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(_v); m.SetNormals(_n); m.SetUVs(0, _uv);
            m.subMeshCount = _sub.Length;
            for (int i = 0; i < _sub.Length; i++) m.SetTriangles(_sub[i], i, false);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        public int TriangleCount { get { int t = 0; foreach (var s in _sub) t += s.Count / 3; return t; } }
    }
}
