using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 지면 피복(environment.json ground_cover, P0 항공사진 판독): 지형 삼각형마다 피복 재질을 나눈다.
    /// 규칙(ground_cover_rule): 목록 순서대로 칠하고 뒤의 항목이 앞을 덮는다. "미확인"과 어느 항목에도 들지 않은 캠퍼스 안 = 기본값(풀 섞인 땅, 20단계).
    /// 캠퍼스 경계(OSM campus_boundary) 밖 = 도시 지면(회색, 추정(임시), 21단계). 숲은 건물 외곽선 안에서 칠하지 않는다(그 자리는 앞 항목의 피복).
    /// 경계에 걸친 삼각형은 피복 다각형으로 잘라 나눈다(1 m 계단 모양 대신 데이터 외곽선 그대로).
    /// </summary>
    public static class GroundCover
    {
        public const int Default = 0, Grass = 1, Soil = 2, Paved = 3, Forest = 4, Urban = 5, GatePaved = 6;
        public static readonly string[] Names = { "기본(풀 섞인 땅)", "잔디·관목", "맨흙", "포장", "숲 바닥", "도시 지면(캠퍼스 밖)", "블록 무늬 포장(거리뷰 관측 자리 근처)" };

        /// <summary>데이터 cover 값 → 코드. "미확인"과 모르는 값은 기본값.</summary>
        public static int Code(string cover) => cover switch { "잔디·관목" => Grass, "맨흙" => Soil, "포장" => Paved, "숲" => Forest, _ => Default };

        public static Material Material(int code) => code switch
        {
            Grass => GreyboxMaterials.GroundGrass,
            Soil => GreyboxMaterials.GroundSoil,
            Paved => GreyboxMaterials.GroundPaved,
            Forest => GreyboxMaterials.GroundForest,
            Urban => GreyboxMaterials.GroundUrban,
            GatePaved => StreetPaving.Pattern(),
            _ => GreyboxMaterials.Ground,
        };

        /// <summary>건물 외곽선: 모든 블록(떠 있는 블록 포함 — 그 밑에도 나무를 두지 않음) + OSM 건물 외곽선.</summary>
        public static List<List<Vector2>> BuildingOutlines(CampusModel m)
        {
            var r = new List<List<Vector2>>();
            foreach (var b in m.buildings)
            {
                foreach (var k in b.blocks) { var o = Polygon2D.Clean(k.Outline()); if (o.Count >= 3) r.Add(o); }
                if (b.footprintOsm != null && b.footprintOsm.Count >= 3) r.Add(Polygon2D.Clean(b.footprintOsm));
            }
            return r;
        }

        /// <summary>다각형 한 겹: 외곽선, 볼록 삼각형(CCW), 범위, 코드.</summary>
        class Layer
        {
            public List<Vector2> poly; public List<List<Vector2>> tris; public List<Rect> tr = new(); public Rect r; public int code;
            public Layer(List<Vector2> p, int c)
            {
                poly = p; code = c; r = Polygon2D.Bounds(p);
                var idx = Polygon2D.Triangulate(p); tris = new List<List<Vector2>>();
                for (int i = 0; i + 2 < idx.Count; i += 3)
                {
                    var t = new List<Vector2> { p[idx[i]], p[idx[i + 1]], p[idx[i + 2]] };
                    if (Polygon2D.SignedArea(t) < 0) t.Reverse();
                    if (Polygon2D.Area(t) > 1e-6f) { tris.Add(t); tr.Add(Polygon2D.Bounds(t)); }
                }
            }
            public bool Contains(Vector2 q) => r.Contains(q) && Polygon2D.Contains(poly, q);

            /// <summary>볼록 조각 p를 이 겹의 안쪽 조각들과 바깥 조각들로 나눈다.</summary>
            public (List<List<Vector2>> ins, List<List<Vector2>> outs) Clip(List<Vector2> p, Rect pr)
            {
                var ins = new List<List<Vector2>>(); var outs = new List<List<Vector2>> { p };
                for (int ti = 0; ti < tris.Count; ti++)
                {
                    if (!tr[ti].Overlaps(pr)) continue;
                    var t = tris[ti];
                    var cut = p;
                    for (int e = 0; e < 3 && cut.Count >= 3; e++) cut = Polygon2D.HalfPlane(cut, t[e], t[(e + 1) % 3], true);
                    if (cut.Count >= 3 && Polygon2D.Area(cut) > 1e-5f) { ins.Add(cut); outs = Polygon2D.SubtractConvex(outs, t); }
                }
                return (ins, outs.Where(o => o.Count >= 3 && Polygon2D.Area(o) > 1e-5f).ToList());
            }
        }

        public class Classifier
        {
            readonly Layer _campus;
            readonly List<Layer> _items = new();
            readonly List<Layer> _bld = new();

            public Classifier(CampusModel m) : this(m.groundCover, BuildingOutlines(m), m.areas.Find(a => a.role == "campus_boundary")?.footprint) { }

            /// <summary>campus = 캠퍼스 경계(null이면 모든 곳을 캠퍼스 안으로 봄).</summary>
            public Classifier(IEnumerable<GroundCoverSpec> items, IEnumerable<List<Vector2>> buildings, List<Vector2> campus = null)
            {
                if (campus != null && campus.Count >= 3) _campus = new Layer(Polygon2D.Clean(campus), Default);
                foreach (var g in items) { var p = Polygon2D.Clean(g.outline); if (p.Count >= 3) _items.Add(new Layer(p, Code(g.cover))); }
                foreach (var b in buildings) if (b.Count >= 3) _bld.Add(new Layer(b, -1));
            }

            public bool InBuilding(Vector2 p) => _bld.Any(q => q.Contains(p));

            int Base(Vector2 p) => _campus == null || _campus.Contains(p) ? Default : Urban;

            /// <summary>점 p의 피복 코드. 뒤 항목 우선. "미확인"은 기본값으로 앞 항목을 덮는다. 캠퍼스 밖 바탕은 도시 지면.</summary>
            public int At(Vector2 p)
            {
                for (int i = _items.Count - 1; i >= 0; i--)
                {
                    var it = _items[i];
                    if (!it.Contains(p)) continue;
                    if (it.code == Forest && InBuilding(p)) continue; // 숲은 건물 안에서 빼고 그 아래 항목으로
                    return it.code;
                }
                return Base(p);
            }

            /// <summary>볼록 다각형 tri를 피복별 볼록 조각으로 자른다(칠하는 순서 그대로).</summary>
            public List<(List<Vector2> poly, int code)> Pieces(List<Vector2> tri)
            {
                var pieces = new List<(List<Vector2> poly, int code)> { (tri, _campus == null ? Default : Urban) };
                var layers = new List<Layer>(); if (_campus != null) layers.Add(_campus); layers.AddRange(_items);
                var tr = Polygon2D.Bounds(tri);
                foreach (var L in layers)
                {
                    if (!L.r.Overlaps(tr)) continue;
                    var next = new List<(List<Vector2>, int)>();
                    foreach (var (p, code) in pieces)
                    {
                        var pr = Polygon2D.Bounds(p);
                        var (ins, outs) = L.Clip(p, pr);
                        foreach (var o in outs) next.Add((o, code));
                        if (L.code != Forest) { foreach (var q in ins) next.Add((q, L.code)); continue; }
                        // 숲: 건물 외곽선 안 조각은 앞 피복 그대로
                        var rest = ins;
                        foreach (var b in _bld)
                        {
                            if (rest.Count == 0) break;
                            var nr = new List<List<Vector2>>();
                            foreach (var q in rest)
                            {
                                var qr = Polygon2D.Bounds(q);
                                if (!b.r.Overlaps(qr)) { nr.Add(q); continue; }
                                var (bi, bo) = b.Clip(q, qr);
                                foreach (var x in bi) next.Add((x, code));
                                nr.AddRange(bo);
                            }
                            rest = nr;
                        }
                        foreach (var q in rest) next.Add((q, Forest));
                    }
                    pieces = next;
                }
                return pieces;
            }
        }

        /// <summary>
        /// mesh의 subMesh 0(지면)을 피복별로 나눈다. origin = 메시 로컬 (0,0)의 월드 XZ.
        /// 세 꼭짓점의 피복이 같으면 삼각형 그대로, 다르면 피복 다각형으로 잘라 새 꼭짓점(높이·법선·UV는 무게중심 좌표로 보간)을 만든다.
        /// 나머지 subMesh(옹벽 등)는 뒤에 그대로 붙이고 rest 재질을 쓴다. 나온 재질 배열을 돌려주고 피복별 면적(㎡)·자른 삼각형 수를 더한다.
        /// </summary>
        public static Material[] Split(Mesh mesh, Vector2 origin, Classifier c, Material[] rest, double[] area, ref int clipped)
        {
            var v = new List<Vector3>(mesh.vertices); var nrm = new List<Vector3>(mesh.normals); var uv = new List<Vector2>(); mesh.GetUVs(0, uv);
            var t0 = mesh.GetTriangles(0);
            var code = new int[v.Count]; for (int i = 0; i < v.Count; i++) code[i] = -2;
            int Cv(int i) => code[i] != -2 ? code[i] : (code[i] = c.At(new Vector2(v[i].x + origin.x, v[i].z + origin.y)));
            var by = new List<int>[Names.Length];
            void Add(int k, int a, int b, int d, float ar) { (by[k] ??= new List<int>()).AddRange(new[] { a, b, d }); if (area != null) area[k] += ar; }
            for (int i = 0; i < t0.Length; i += 3)
            {
                int ia = t0[i], ib = t0[i + 1], ic = t0[i + 2];
                Vector3 A = v[ia], B = v[ib], C = v[ic];
                float ar = Mathf.Abs(Polygon2D.Cross(new Vector2(B.x - A.x, B.z - A.z), new Vector2(C.x - A.x, C.z - A.z))) * 0.5f;
                int ka = Cv(ia), kb = Cv(ib), kc = Cv(ic);
                // 28단계: 관측 자리 반경 안 포장 = 블록 무늬(삼각형 무게중심으로 판정, 반경 추정)
                int Gate(int k, Vector2 cen) => k == Paved && StreetPaving.Near(cen) != null || StreetPaving.InZone(cen) ? GatePaved : k;
                if (ka == kb && kb == kc) { Add(Gate(ka, new Vector2((A.x + B.x + C.x) / 3 + origin.x, (A.z + B.z + C.z) / 3 + origin.y)), ia, ib, ic, ar); continue; }
                // 경계 삼각형: 월드 XZ로 잘라 조각마다 꼭짓점 보간
                Vector2 a2 = new(A.x + origin.x, A.z + origin.y), b2 = new(B.x + origin.x, B.z + origin.y), c2 = new(C.x + origin.x, C.z + origin.y);
                float det = Polygon2D.Cross(b2 - a2, c2 - a2);
                if (Mathf.Abs(det) < 1e-8f) { Add(ka, ia, ib, ic, ar); continue; }
                clipped++;
                foreach (var (poly, k) in c.Pieces(new List<Vector2> { a2, b2, c2 }))
                {
                    int i0 = v.Count;
                    foreach (var s in poly)
                    {
                        float wb = Polygon2D.Cross(s - a2, c2 - a2) / det, wc = Polygon2D.Cross(b2 - a2, s - a2) / det, wa = 1 - wb - wc;
                        v.Add(new Vector3(s.x - origin.x, wa * A.y + wb * B.y + wc * C.y, s.y - origin.y));
                        nrm.Add((wa * nrm[ia] + wb * nrm[ib] + wc * nrm[ic]).normalized);
                        uv.Add(uv.Count > ia ? wa * uv[ia] + wb * uv[ib] + wc * uv[ic] : s);
                    }
                    float pa = Polygon2D.Area(poly);
                    var cen = poly.Aggregate(Vector2.zero, (q, w) => q + w) / poly.Count;
                    for (int j = 1; j + 1 < poly.Count; j++) Add(Gate(k, cen), i0, i0 + j, i0 + j + 1, j == 1 ? pa : 0); // 원래 삼각형과 같은 감기(조각은 입력 순서를 유지)
                }
            }
            var others = new List<int[]>(); for (int s = 1; s < mesh.subMeshCount; s++) others.Add(mesh.GetTriangles(s));
            var mats = new List<Material>(); var subs = new List<int[]>();
            for (int k = 0; k < by.Length; k++) if (by[k] != null) { subs.Add(by[k].ToArray()); mats.Add(Material(k)); }
            if (subs.Count == 0) { subs.Add(new int[0]); mats.Add(Material(Default)); }
            for (int s = 0; s < others.Count; s++) { subs.Add(others[s]); mats.Add(rest != null && s < rest.Length ? rest[s] : Material(Default)); }
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetNormals(nrm); mesh.SetUVs(0, uv);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s, false);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            return mats.ToArray();
        }
    }
}
