using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 지면 피복(environment.json ground_cover, P0 항공사진 판독): 지형 삼각형마다 무게중심이 든 피복으로 재질을 나눈다.
    /// 규칙(ground_cover_rule): 목록 순서대로 칠하고 뒤의 항목이 앞을 덮는다. "미확인"과 어느 항목에도 들지 않은 곳은 기본값(풀 섞인 땅, 20단계).
    /// 숲은 건물 외곽선 안에서는 칠하지 않는다(그 자리는 앞 항목의 피복). 건물·길·계단은 그 위에 따로 그린다.
    /// </summary>
    public static class GroundCover
    {
        public const int Default = 0, Grass = 1, Soil = 2, Paved = 3, Forest = 4;
        public static readonly string[] Names = { "기본(풀 섞인 땅)", "잔디·관목", "맨흙", "포장", "숲 바닥" };

        /// <summary>데이터 cover 값 → 코드. "미확인"과 모르는 값은 기본값.</summary>
        public static int Code(string cover) => cover switch { "잔디·관목" => Grass, "맨흙" => Soil, "포장" => Paved, "숲" => Forest, _ => Default };

        public static Material Material(int code) => code switch
        {
            Grass => GreyboxMaterials.GroundGrass,
            Soil => GreyboxMaterials.GroundSoil,
            Paved => GreyboxMaterials.GroundPaved,
            Forest => GreyboxMaterials.GroundForest,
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

        public class Classifier
        {
            readonly List<(List<Vector2> poly, Rect r, int code)> _items = new();
            readonly List<(List<Vector2> poly, Rect r)> _bld = new();

            public Classifier(CampusModel m) : this(m.groundCover, BuildingOutlines(m)) { }

            public Classifier(IEnumerable<GroundCoverSpec> items, IEnumerable<List<Vector2>> buildings)
            {
                foreach (var g in items) { var p = Polygon2D.Clean(g.outline); if (p.Count >= 3) _items.Add((p, Polygon2D.Bounds(p), Code(g.cover))); }
                foreach (var b in buildings) _bld.Add((b, Polygon2D.Bounds(b)));
            }

            public bool InBuilding(Vector2 p) => _bld.Any(q => q.r.Contains(p) && Polygon2D.Contains(q.poly, p));

            /// <summary>점 p의 피복 코드. 뒤 항목 우선. "미확인"은 기본값을 덮어 쓴다(앞 항목을 지움).</summary>
            public int At(Vector2 p)
            {
                for (int i = _items.Count - 1; i >= 0; i--)
                {
                    var (poly, r, code) = _items[i];
                    if (!r.Contains(p) || !Polygon2D.Contains(poly, p)) continue;
                    if (code == Forest && InBuilding(p)) continue; // 숲은 건물 안에서 빼고 그 아래 항목으로
                    return code;
                }
                return Default;
            }
        }

        /// <summary>
        /// mesh의 subMesh 0(지면)을 삼각형 무게중심의 피복별로 나눈다. origin = 메시 로컬 (0,0)의 월드 XZ.
        /// 나머지 subMesh(옹벽 등)는 뒤에 그대로 붙이고 rest 재질을 쓴다. 나온 재질 배열을 돌려주고 피복별 면적(㎡)을 area에 더한다.
        /// </summary>
        public static Material[] Split(Mesh mesh, Vector2 origin, Classifier c, Material[] rest, double[] area)
        {
            var v = mesh.vertices; var t0 = mesh.GetTriangles(0);
            var by = new List<int>[Names.Length];
            for (int i = 0; i < t0.Length; i += 3)
            {
                Vector3 a = v[t0[i]], b = v[t0[i + 1]], d = v[t0[i + 2]];
                var g = new Vector2((a.x + b.x + d.x) / 3f + origin.x, (a.z + b.z + d.z) / 3f + origin.y);
                int code = c.At(g);
                (by[code] ??= new List<int>()).AddRange(new[] { t0[i], t0[i + 1], t0[i + 2] });
                if (area != null) area[code] += Mathf.Abs(Polygon2D.Cross(new Vector2(b.x - a.x, b.z - a.z), new Vector2(d.x - a.x, d.z - a.z))) * 0.5f;
            }
            var others = new List<int[]>(); for (int s = 1; s < mesh.subMeshCount; s++) others.Add(mesh.GetTriangles(s));
            var mats = new List<Material>(); var subs = new List<int[]>();
            for (int code = 0; code < by.Length; code++) if (by[code] != null) { subs.Add(by[code].ToArray()); mats.Add(Material(code)); }
            if (subs.Count == 0) { subs.Add(new int[0]); mats.Add(Material(Default)); }
            for (int s = 0; s < others.Count; s++) { subs.Add(others[s]); mats.Add(rest != null && s < rest.Length ? rest[s] : Material(Default)); }
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s, false);
            return mats.ToArray();
        }
    }
}
