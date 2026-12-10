using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 25단계 캠퍼스 소품(모두 위치·크기 **추정**, 캠퍼스 안 벤치·휴지통·볼라드는 OSM·항공사진에 없음):
    ///  - 벤치: 보행로(campus 구역 OSM footway, 길이 prop_bench_min_path_len_m 이상)의 가로등 반대쪽 가장자리에 간격마다, 길을 보게.
    ///  - 휴지통: 벤치 두 개에 하나꼴로 벤치 옆, 그리고 확정 출입구마다 문 옆 하나.
    ///  - 볼라드: OSM footway 끝이 도로(OSM road) 가장자리에 닿는 곳에서 보도 안쪽으로 조금 들어간 자리에 보도 폭을 가로질러.
    /// 건물 블록·다른 길·도로 띠·가로등과 겹치는 자리는 건너뛴다. 사람·차량은 넣지 않는다(D8). 충돌체 없음(가로등과 같음).
    /// 치수·간격은 shape_defaults.json outdoor의 prop_* 값(추정(임시)).
    /// </summary>
    public static class CampusProps
    {
        public const int SubWood = 0, SubMetal = 1, SubBin = 2, SubBollard = 3;

        public class Cfg
        {
            public float benchSpacing, benchMinPath, benchOffset, benchLen, benchDepth, seatH, backH, binR, binH, binEntranceOut, binEntranceSide, bollardD, bollardH, bollardSpacing, bollardInset;
            public static Cfg Load()
            {
                var o = (JObject)JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.ShapeDefaultsJson)))["outdoor"];
                float F(string k) => (float)o[k];
                return new Cfg
                {
                    benchSpacing = F("prop_bench_spacing_m"), benchMinPath = F("prop_bench_min_path_len_m"), benchOffset = F("prop_bench_offset_m"), benchLen = F("prop_bench_length_m"), benchDepth = F("prop_bench_depth_m"),
                    seatH = F("prop_bench_seat_h_m"), backH = F("prop_bench_back_h_m"), binR = F("prop_bin_d_m") / 2, binH = F("prop_bin_h_m"),
                    binEntranceOut = F("prop_bin_entrance_out_m"), binEntranceSide = F("prop_bin_entrance_side_m"),
                    bollardD = F("prop_bollard_d_m"), bollardH = F("prop_bollard_h_m"), bollardSpacing = F("prop_bollard_spacing_m"), bollardInset = F("prop_bollard_inset_m"),
                };
            }
        }

        public class Result { public Mesh mesh; public int benches, bins, entranceBins, bollards, bollardSites; }

        public static Material[] Materials() => new[]
        {
            GreyboxMaterials.Get("PropWood", new Color(0.55f, 0.42f, 0.29f), 0.25f),
            GreyboxMaterials.Get("PropMetal", new Color(0.24f, 0.25f, 0.26f), 0.4f),
            GreyboxMaterials.Get("PropBin", new Color(0.33f, 0.38f, 0.35f), 0.3f),
            GreyboxMaterials.Get("PropBollard", new Color(0.62f, 0.63f, 0.64f), 0.45f),
        };

        public static Result Build(CampusModel m, TerrainModel t, List<List<Vector2>> blocks, List<(Vector2 p, Vector2 side)> lights, float minPathLen)
        {
            var c = Cfg.Load(); var res = new Result(); var mb = new MeshBuilder(4);
            var all = m.paths.Where(l => l.group != "stairs").ToList();
            var roads = m.paths.Where(l => l.group == "roads" && l.points.Count >= 2).ToList();
            var placed = new List<Vector2>();
            float Len(PathSpec l) => Enumerable.Range(0, l.points.Count - 1).Sum(i => (l.P(i + 1) - l.P(i)).magnitude);
            float DistTo(PathSpec o, Vector2 p) => Enumerable.Range(0, o.points.Count - 1).Min(j => Polygon2D.DistanceToSegment(p, o.P(j), o.P(j + 1)));
            bool InBlock(Vector2 p, float clear) => blocks.Any(o => Polygon2D.Contains(o, p) || Polygon2D.DistanceToEdges(o, p) < clear);
            bool Clear(Vector2 p, float r, bool pathsToo) =>
                !InBlock(p, 1f) && !(pathsToo ? all : roads).Any(o => DistTo(o, p) < t.paths.Width(o) / 2 + r)
                && !lights.Any(q => (q.p - p).magnitude < 2.5f) && !placed.Any(q => (q - p).magnitude < 2f);

            // ---------------------------------------------------------------- 벤치 (+ 두 개에 하나꼴 휴지통)
            foreach (var l in all.Where(l => l.group == "paths" && l.kind == "footway" && l.zone == "campus" && Len(l) >= c.benchMinPath).OrderBy(l => l.id, System.StringComparer.Ordinal))
            {
                float w = t.paths.Width(l), next = c.benchSpacing / 2, acc = 0;
                for (int i = 0; i + 1 < l.points.Count; i++)
                {
                    Vector2 a = l.P(i), b = l.P(i + 1); float len = (b - a).magnitude; if (len < 1e-3f) continue;
                    Vector2 d = (b - a) / len, side = new Vector2(-d.y, d.x);
                    while (next <= acc + len)
                    {
                        float at = next - acc; next += c.benchSpacing;
                        if (at < c.benchLen || at > len - c.benchLen) continue; // 꺾이는 곳 근처는 피함
                        // 가로등은 side 쪽 → 벤치는 반대쪽(−side) 가장자리 바깥, 길(+side)을 본다
                        var p = a + d * at - side * (w / 2 + c.benchOffset + c.benchDepth / 2);
                        if (!Clear(p, c.benchDepth / 2 + 0.2f, true)) continue;
                        Bench(mb, t, p, d, side, c); placed.Add(p); res.benches++;
                        if (res.benches % 2 == 1)
                        {
                            var q = p + d * (c.benchLen / 2 + 0.5f + c.binR);
                            if (Clear(q, c.binR + 0.1f, true)) { Bin(mb, t, q, c); res.bins++; }
                        }
                    }
                    acc += len;
                }
            }

            // ---------------------------------------------------------------- 출입구 휴지통 (확정 출입구마다 문 옆 하나)
            foreach (var bd in m.buildings)
                foreach (var e in bd.entrances.Where(e => !e.IsCandidate))
                {
                    var door = e.DoorPoint;
                    // 문이 놓인 벽: 이 건물 블록 외곽선 중 가장 가까운 변
                    Vector2 n = Vector2.zero, tg = Vector2.zero; float best = float.MaxValue;
                    foreach (var k in bd.blocks)
                    {
                        var o = Polygon2D.Clean(k.Outline());
                        for (int i = 0; i < o.Count; i++)
                        {
                            Vector2 a = o[i], b = o[(i + 1) % o.Count]; float dd = Polygon2D.DistanceToSegment(door, a, b);
                            if (dd < best) { best = dd; tg = (b - a).normalized; n = Polygon2D.OutwardNormal(a, b); if (Polygon2D.SignedArea(o) < 0) n = -n; }
                        }
                    }
                    if (best > 3f) continue;
                    foreach (float sgn in new[] { 1f, -1f })
                    {
                        var q = door + n * c.binEntranceOut + tg * (c.binEntranceSide * sgn);
                        if (InBlock(q, 0.3f) || roads.Any(o => DistTo(o, q) < t.paths.Width(o) / 2 + 0.5f) || placed.Any(x => (x - q).magnitude < 1.5f) || lights.Any(x => (x.p - q).magnitude < 1f)) continue;
                        Bin(mb, t, q, c); placed.Add(q); res.entranceBins++; break;
                    }
                }

            // ---------------------------------------------------------------- 볼라드 (보도 끝이 도로에 닿는 곳)
            foreach (var l in all.Where(l => l.group == "paths" && l.kind == "footway" && !l.crossing && l.points.Count >= 2).OrderBy(l => l.id, System.StringComparer.Ordinal))
            {
                float w = t.paths.Width(l);
                foreach (bool start in new[] { true, false })
                {
                    Vector2 e = start ? l.P(0) : l.P(l.points.Count - 1), e2 = start ? l.P(1) : l.P(l.points.Count - 2);
                    var road = roads.FirstOrDefault(o => DistTo(o, e) < t.paths.Width(o) / 2 + 1.0f);
                    if (road == null) continue;
                    float seg = (e2 - e).magnitude; if (seg < 2f) continue;
                    Vector2 d = (e2 - e) / seg, tgn = new Vector2(-d.y, d.x);
                    // 도로 가장자리에서 보도 안쪽으로 bollardInset 들어간 곳
                    float s = 0; while (s < seg - 0.5f && DistTo(road, e + d * s) < t.paths.Width(road) / 2 + c.bollardInset) s += 0.1f;
                    if (s >= seg - 0.5f) continue;
                    var mid = e + d * s;
                    if (InBlock(mid, 0.5f) || placed.Any(x => (x - mid).magnitude < 2f)) continue;
                    int cnt = Mathf.Max(2, Mathf.FloorToInt((w - 0.4f) / c.bollardSpacing) + 1);
                    float span = (cnt - 1) * c.bollardSpacing;
                    for (int i = 0; i < cnt; i++) Bollard(mb, t, mid + tgn * (-span / 2 + i * c.bollardSpacing), c);
                    placed.Add(mid); res.bollards += cnt; res.bollardSites++;
                }
            }
            res.mesh = mb.ToMesh("CampusProps");
            return res;
        }

        static float Ground(TerrainModel t, IEnumerable<Vector2> pts) => pts.Min(p => t.SurfaceHeight(p.x, p.y));

        /// <summary>벤치: 나무 좌판·등판 + 금속 다리 두 짝·등받이 기둥. 앞(+z) = face 방향.</summary>
        static void Bench(MeshBuilder mb, TerrainModel t, Vector2 p, Vector2 along, Vector2 face, Cfg c)
        {
            float hl = c.benchLen / 2, hd = c.benchDepth / 2;
            float g = Ground(t, new[] { p + along * hl + face * hd, p - along * hl + face * hd, p + along * hl - face * hd, p - along * hl - face * hd });
            var rot = Quaternion.LookRotation(new Vector3(face.x, 0, face.y), Vector3.up);
            Vector3 O(float x, float y, float z) => new Vector3(p.x, g, p.y) + rot * new Vector3(x, y, z);
            float legH = c.seatH + 0.1f; // 비탈에서도 땅에 닿게 0.1 m 묻음
            mb.Box(SubWood, O(0, c.seatH - 0.03f, 0.02f), new Vector3(c.benchLen, 0.06f, c.benchDepth - 0.04f), rot, bottom: true);
            mb.Box(SubWood, O(0, c.seatH + (c.backH - c.seatH) * 0.6f, -hd + 0.04f), new Vector3(c.benchLen, (c.backH - c.seatH) * 0.55f, 0.04f), rot, bottom: true);
            foreach (float x in new[] { -hl + 0.15f, hl - 0.15f })
            {
                mb.Box(SubMetal, O(x, (c.seatH - 0.06f - 0.1f) / 2, 0), new Vector3(0.05f, legH - 0.06f, c.benchDepth - 0.08f), rot);
                mb.Box(SubMetal, O(x, (c.seatH + c.backH) / 2, -hd + 0.015f), new Vector3(0.05f, c.backH - c.seatH, 0.03f), rot);
            }
        }

        /// <summary>휴지통: 원통 몸통 + 금속 뚜껑 테.</summary>
        static void Bin(MeshBuilder mb, TerrainModel t, Vector2 p, Cfg c)
        {
            var ring = Polygon2D.Circle(p, c.binR, 12);
            float g = Ground(t, ring);
            mb.Walls(SubBin, ring, g - 0.1f, g + c.binH - 0.06f); mb.Cap(SubBin, ring, g + c.binH - 0.06f, up: true);
            var lid = Polygon2D.Circle(p, c.binR + 0.015f, 12);
            mb.Walls(SubMetal, lid, g + c.binH - 0.06f, g + c.binH); mb.Cap(SubMetal, lid, g + c.binH, up: true);
        }

        /// <summary>볼라드: 원기둥 + 윗부분 짙은 띠.</summary>
        static void Bollard(MeshBuilder mb, TerrainModel t, Vector2 p, Cfg c)
        {
            var ring = Polygon2D.Circle(p, c.bollardD / 2, 10);
            float g = Ground(t, ring);
            mb.Walls(SubBollard, ring, g - 0.1f, g + c.bollardH - 0.1f);
            mb.Walls(SubMetal, ring, g + c.bollardH - 0.1f, g + c.bollardH); mb.Cap(SubMetal, ring, g + c.bollardH, up: true);
        }
    }
}
