using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>평지붕 압출이 아닌 모양: 박공지붕, 고리, 물린 층.</summary>
    public static class BlockShapes
    {
        // ---------------------------------------------------------------- 박공

        /// <summary>
        /// 박공지붕과 그 아래 벽. 용마루 선(외곽선까지 연장)에서 가장 먼 외곽 꼭짓점이 처마 높이가 되도록 양쪽에 평면 하나씩을 둔다.
        /// 직사각형이면 정확한 박공이고, 들쭉날쭉한 외곽선에서는 용마루에 가까운 벽이 처마보다 높아진다(notes에 남김).
        /// </summary>
        public static bool TryGable(MeshBuilder mb, BlockSpec k, List<Vector2> outline, int subWall, int subRoof, List<string> notes)
        {
            var r = k.roof;
            Vector2 d = r.ridgeTo - r.ridgeFrom;
            Vector2 mid = (r.ridgeFrom + r.ridgeTo) * 0.5f;
            if (float.IsNaN(d.x + d.y) || d.magnitude < 0.5f || r.ridgeY <= r.eaveY + 0.01f || !Polygon2D.Contains(outline, mid))
            {
                notes.Add($"경고: {k.id}: 박공 값 이상(용마루가 외곽선 밖이거나 너무 짧거나 처마보다 낮음) → 처마 높이 평지붕");
                return false;
            }
            d.Normalize();
            float S(Vector2 p) => Polygon2D.Cross(d, p - r.ridgeFrom); // 용마루에서의 부호 있는 거리
            float pos = outline.Max(S), neg = -outline.Min(S);
            if (pos < 0.05f || neg < 0.05f) { notes.Add($"경고: {k.id}: 용마루 한쪽에 지붕 면이 없음 → 처마 높이 평지붕"); return false; }
            float rise = r.ridgeY - r.eaveY;
            float Y(Vector2 p) { float s = S(p); return r.ridgeY - rise * (s >= 0 ? s / pos : -s / neg); }
            Vector3 V(Vector2 p) => new(p.x, Y(p), p.y);

            // 지붕 면: 외곽선을 삼각분할하고 용마루 선으로 자른다
            var tri = Polygon2D.Triangulate(outline);
            for (int i = 0; i + 2 < tri.Count; i += 3)
                foreach (float side in new[] { 1f, -1f })
                {
                    var f = Cut(new List<Vector2> { outline[tri[i]], outline[tri[i + 1]], outline[tri[i + 2]] }, p => S(p) * side);
                    Vector3 n = new Vector3(-d.y, 0, d.x) * side * rise / (side > 0 ? pos : neg) + Vector3.up;
                    for (int j = 1; j + 1 < f.Count; j++) mb.Tri(subRoof, V(f[0]), V(f[j]), V(f[j + 1]), n, f[0], f[j], f[j + 1]);
                }

            // 처마 위 벽 (박공벽 포함)
            float maxEave = 0;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Count];
                var pts = new List<Vector2> { a };
                float sa = S(a), sb = S(b);
                if (sa * sb < 0) pts.Add(Vector2.Lerp(a, b, sa / (sa - sb)));
                pts.Add(b);
                if (sa * sb > 0) maxEave = Mathf.Max(maxEave, Mathf.Min(Y(a), Y(b)) - r.eaveY);
                Vector2 on = Polygon2D.OutwardNormal(a, b);
                for (int j = 0; j + 1 < pts.Count; j++)
                {
                    Vector2 p = pts[j], q = pts[j + 1];
                    mb.Quad(subWall, new Vector3(p.x, r.eaveY, p.y), new Vector3(q.x, r.eaveY, q.y), V(q), V(p), new Vector3(on.x, 0, on.y),
                        new Vector2(0, r.eaveY), new Vector2(1, r.eaveY), new Vector2(1, Y(q)), new Vector2(0, Y(p)));
                }
            }
            if (maxEave > 0.3f) notes.Add($"{k.id}: 외곽선이 용마루와 나란한 직사각형이 아니라 벽 일부가 처마보다 최대 {maxEave:0.0} m 높음 (확인 필요)");
            return true;
        }

        /// <summary>f(p) ≥ 0인 쪽만 남긴다 (볼록 다각형).</summary>
        static List<Vector2> Cut(List<Vector2> poly, System.Func<Vector2, float> f)
        {
            var o = new List<Vector2>();
            for (int j = 0; j < poly.Count; j++)
            {
                Vector2 p = poly[j], q = poly[(j + 1) % poly.Count]; float a = f(p), b = f(q);
                if (a >= 0) o.Add(p);
                if ((a >= 0) != (b >= 0)) o.Add(Vector2.Lerp(p, q, a / (a - b)));
            }
            return o;
        }

        // ---------------------------------------------------------------- 고리

        public static void Ring(MeshBuilder mb, BlockSpec k, float inner, int subWall, int subRoof, int subBottom)
        {
            var o = k.Outline(); var i = Polygon2D.Circle(k.center, inner, o.Count);
            float y0 = k.groundFloorY, y1 = k.TopY;
            mb.Walls(subWall, o, y0, y1);
            mb.Walls(subWall, i, y0, y1, outward: false);
            mb.Ring(subRoof, o, i, y1, up: true);
            mb.Ring(subBottom, o, i, y0, up: false);
        }

        // ---------------------------------------------------------------- 물린 층

        public class Band
        {
            public float y0, y1; public List<Vector2> outline; public float inset; public bool provisional; public int edges;
            /// <summary>물린 변 번호 (외곽선 기준).</summary>
            public HashSet<int> sel = new();
            /// <summary>물린 변마다 원래 변과 안으로 들어간 벽 사이의 수평면 (a, b, b', a').</summary>
            public List<Vector2[]> ledges = new();
            public bool terrace;
            /// <summary>필로티(use에 "필로티"): 기둥만 있는 열린 아래층(P0 e8c5d78 누리관).</summary>
            public bool pilotis;
        }

        /// <summary>recess_bands를 실제 외곽선에 맞춘다. 변을 못 찾거나 모양이 깨지면 그 변·구간을 만들지 않고 경고한다.</summary>
        public static List<Band> Bands(BlockSpec k, List<Vector2> outline, float bottom, float slab, List<string> notes)
        {
            var res = new List<Band>();
            foreach (var rb in k.recessBands)
            {
                string id = $"{k.id} 물린 층 Y {rb.y0:0.0}~{rb.y1:0.0}";
                float y0 = Mathf.Max(rb.y0, bottom), y1 = Mathf.Min(rb.y1, slab);
                if (float.IsNaN(y0 + y1) || y1 - y0 < 0.05f) { notes.Add($"경고: {id}: 블록 높이 {bottom:0.0}~{slab:0.0} 밖이라 만들지 않음"); continue; }
                if (y0 > rb.y0 + 0.05f || y1 < rb.y1 - 0.05f) notes.Add($"경고: {id}: 블록 높이에 맞춰 {y0:0.0}~{y1:0.0}으로 자름");
                if (res.Any(o => o.y0 < y1 - 1e-3f && y0 < o.y1 - 1e-3f)) { notes.Add($"경고: {id}: 다른 물린 구간과 Y가 겹쳐 만들지 않음"); continue; }
                bool prov = rb.inset <= 0;
                // 28단계: 옥외 테라스로 쓰는 물린 층(use에 "테라스")은 깊이 미확보면 걸을 수 있는 폭(shape_defaults terrace_inset_m, 추정)
                bool terrace = (rb.use ?? "").Contains("테라스");
                bool pilotis = (rb.use ?? "").Contains("필로티");
                float inset = prov ? (terrace ? ShapeDefaults.TerraceInset : pilotis ? ShapeDefaults.PilotisInset : ShapeDefaults.RecessInset) : rb.inset;
                var sel = new HashSet<int>();
                foreach (var e in rb.edges)
                {
                    string en = $"{id} 변 '{e.label}' ({e.a.x:0.0}, {e.a.y:0.0})→({e.b.x:0.0}, {e.b.y:0.0})";
                    if (!EdgeFinder.TryFind(outline, e.a, e.b, true, out int i, out float ma, out float mb, out string err)) notes.Add($"경고: {en}: {err} → 이 변은 물리지 않음");
                    else if (Mathf.Max(ma, mb) > EdgeFinder.MaxCornerMove) notes.Add($"경고: {en}: 한쪽 모서리만 맞음(다른 쪽 {Mathf.Max(ma, mb):0.0} m 차이) → 이 변은 물리지 않음");
                    else sel.Add(i);
                }
                if (sel.Count == 0) continue;
                var band = Inset(outline, sel, inset);
                if (band == null) { notes.Add($"경고: {id}: {inset:0.0} m 물리면 외곽선이 꼬임 → 만들지 않음"); continue; }
                band.y0 = y0; band.y1 = y1; band.inset = inset; band.provisional = prov; band.edges = sel.Count; band.sel = sel; band.terrace = terrace; band.pilotis = pilotis;
                if (prov) notes.Add($"{id}: 물린 깊이 미확보 → 추정(임시) {inset:0.00} m");
                res.Add(band);
            }
            res.Sort((a, b) => a.y0.CompareTo(b.y0));
            return res;
        }

        /// <summary>선택한 변만 d만큼 안으로 옮긴 외곽선. 이웃 변과 거의 나란하면 단차(점 2개)를 만든다. 모양이 깨지면 null.</summary>
        static Band Inset(List<Vector2> o, HashSet<int> sel, float d)
        {
            int n = o.Count; var band = new Band { outline = new List<Vector2>() };
            var start = new Vector2[n]; var end = new Vector2[n]; // 변 i의 새 양 끝
            for (int v = 0; v < n; v++)
            {
                int e0 = (v - 1 + n) % n, e1 = v;
                Vector2 p = o[v], d0 = (p - o[e0]).normalized, d1 = (o[(v + 1) % n] - p).normalized;
                Vector2 m0 = sel.Contains(e0) ? -Polygon2D.OutwardNormal(o[e0], p) * d : Vector2.zero, m1 = sel.Contains(e1) ? -Polygon2D.OutwardNormal(p, o[(v + 1) % n]) * d : Vector2.zero;
                float cr = Polygon2D.Cross(d0, d1);
                if (m0 == Vector2.zero && m1 == Vector2.zero) end[e0] = start[e1] = p;
                else if (Mathf.Abs(cr) < 0.3f) { end[e0] = p + m0; start[e1] = p + m1; }
                else end[e0] = start[e1] = p + m0 + d0 * (Polygon2D.Cross(m1 - m0, d1) / cr);
                band.outline.Add(end[e0]);
                if ((end[e0] - start[e1]).magnitude > 1e-3f) band.outline.Add(start[e1]);
            }
            float moved = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % n];
                if (Vector2.Dot(end[i] - start[i], b - a) <= 0.01f) return null; // 변이 뒤집히거나 사라짐
                if (!sel.Contains(i)) continue;
                var q = new[] { a, b, end[i], start[i] };
                band.ledges.Add(q); moved += Polygon2D.SignedArea(q);
            }
            float want = Polygon2D.SignedArea(o) - moved;
            return want > 0 && Mathf.Abs(Polygon2D.SignedArea(band.outline) - want) < 0.05f + 0.001f * want && Simple(band.outline) ? band : null;
        }

        static bool Simple(List<Vector2> p)
        {
            int n = p.Count;
            for (int i = 0; i < n; i++)
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue;
                    Vector2 a = p[i], b = p[(i + 1) % n], c = p[j], e = p[(j + 1) % n];
                    if (Polygon2D.Cross(b - a, c - a) * Polygon2D.Cross(b - a, e - a) < 0 && Polygon2D.Cross(e - c, a - c) * Polygon2D.Cross(e - c, b - c) < 0) return false;
                }
            return true;
        }

        /// <summary>벽 띠. 물린 구간에서는 안으로 들어간 외곽선을 쓴다.</summary>
        public static void Walls(MeshBuilder mb, int sub, List<Vector2> outline, List<Band> bands, float y0, float y1)
        {
            foreach (var b in bands)
            {
                if (b.y1 <= y0 || b.y0 >= y1) continue;
                if (b.y0 > y0) mb.Walls(sub, outline, y0, b.y0);
                mb.Walls(sub, b.outline, Mathf.Max(y0, b.y0), Mathf.Min(y1, b.y1));
                y0 = Mathf.Min(y1, b.y1);
            }
            if (y1 > y0) mb.Walls(sub, outline, y0, y1);
        }

        public static void Ledges(MeshBuilder mb, int sub, List<Band> bands)
        {
            foreach (var b in bands)
                foreach (var q in b.ledges)
                    foreach (bool top in new[] { false, true }) // 아래 바닥은 위를, 천장은 아래를 본다
                    {
                        float y = top ? b.y1 : b.y0;
                        Vector3 V(int i) => new(q[i].x, y, q[i].y);
                        mb.Quad(sub, V(0), V(1), V(2), V(3), top ? Vector3.down : Vector3.up, q[0], q[1], q[2], q[3]);
                    }
        }
    }
}
