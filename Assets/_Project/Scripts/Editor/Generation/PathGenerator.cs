using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MakeSchool.Data;
using MakeSchool.EditorTools.Validation;
using MakeSchool.Geo;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 도로·보도 띠와 계단 (environment.json). 위치는 OSM, 높이는 관측 지형.
    /// 폭·단 수는 미확보라 path_widths.json의 임시값을 쓴다. 실측이 아니다.
    /// 띠는 지형 격자 삼각형을 그대로 잘라 조금 띄운 것이라 지형을 정확히 따라가고, 걷는 면은 지형·단 덮개의 충돌체다.
    /// </summary>
    public static class PathGenerator
    {
        public const string Dir = ProjectPaths.Environment + "/Paths";
        public const string Prefab = Dir + "/Campus_Paths.prefab";
        public const string Meshes = Dir + "/Campus_Paths_Generated.asset";

        public static List<string> Generate(CampusModel model, TerrainModel t)
        {
            var log = new List<string>();
            ProjectPaths.EnsureFolder(Dir);
            var bundle = BuildingGenerator.LoadOrCreateBundle(Meshes);
            var meshes = new List<Mesh>();
            var root = new GameObject("Campus_Paths");
            var heights = new Dictionary<(int, int), float>();
            int tris = 0;

            void Place(string name, Mesh mesh, Material mat, bool collider)
            {
                meshes.Add(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                else r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
            }

            foreach (var l in model.paths)
            {
                if (l.group == "stairs") continue;
                var mb = new MeshBuilder(1);
                Ribbon(mb, model, t, l, heights);
                if (mb.TriangleCount == 0) { log.Add($"경고: {l.id} 띠 없음"); continue; }
                tris += mb.TriangleCount;
                string n = $"{(l.group == "roads" ? "Road" : "Path")}_{l.kind}_{l.id.Replace('/', '_')}";
                Place(n, mb.ToMesh(n), l.group == "roads" ? GreyboxMaterials.Road : StreetPaving.UsePattern(l) ? StreetPaving.Pattern() : GreyboxMaterials.Footway, false); // 28단계: 관측 자리 근처 보행 띠는 블록 무늬
            }
            foreach (var g in t.stairs.GroupBy(s => s.id))
            {
                var mb = new MeshBuilder(1);
                foreach (var s in g) Stair(mb, t, s);
                tris += mb.TriangleCount;
                string n = "Stairs_" + g.Key.Replace('/', '_');
                Place(n, mb.ToMesh(n), g.Any(s => s.granite) ? StreetFeatures.Granite : GreyboxMaterials.Stairs, true); // 28단계: 자료 재질이 화강석·석재면 화강석(추정 질감)
            }
            // 23단계 연석·중앙선·횡단보도(추정)
            {
                var cb = new MeshBuilder(3); var mk = new MeshBuilder(2);
                var rm = RoadMarkings.Build(model, t, cb, mk, RoadMarkings.JCfg.Load());
                if (cb.TriangleCount > 0) { Place("RoadCurbs", cb.ToMesh("RoadCurbs"), null, false); root.transform.Find("RoadCurbs").GetComponent<MeshRenderer>().sharedMaterials = StreetPaving.CurbMaterials; } // 28단계: 연석 도색(노랑·빨강)
                if (mk.TriangleCount > 0)
                {
                    Place("RoadMarkings", mk.ToMesh("RoadMarkings"), null, false);
                    root.transform.Find("RoadMarkings").GetComponent<MeshRenderer>().sharedMaterials = new[] { GreyboxMaterials.Get("MarkYellow", new Color(0.86f, 0.68f, 0.12f), 0.2f), GreyboxMaterials.Get("MarkWhite", new Color(0.90f, 0.90f, 0.88f), 0.2f) };
                }
                tris += cb.TriangleCount + mk.TriangleCount;
                log.Add($"도로 부속(추정): 연석 약 {rm.curbM} m(높이 0.15 m), 중앙선 약 {rm.centerM} m(양방향·폭 5 m 이상 도로, OSM 차선 자료 없음), 횡단보도 {rm.crossings}곳(OSM crossing 위치). 주차선 없음: 지상 주차 구획 좌표 미확보(environment.json parking located=false)");
                log.AddRange(rm.notes);
            }
            // 계단 난간(공용 모듈, 가정): 23단계부터 모든 옥외 계단 양옆에(브레인 지시). 이전에는 전체 높이차 1 m 넘는 계단만
            var dm = FacadeModules.D; var railMat = GreyboxMaterials.Get("Railing", FacadeConfig.DefaultFrame, 0.3f);
            Transform rails = null; int railCount = 0, railStairs = 0;
            foreach (var g in t.stairs.GroupBy(s => s.id))
            {
                float rise = g.Max(s => Mathf.Max(s.ya, s.yb)) - g.Min(s => Mathf.Min(s.ya, s.yb));
                if (rise <= 0.05f) continue;
                if (g.Any(s => s.parapet)) continue; // 28단계: 난간벽 계단(대계단 등)은 석재 측벽 위 손잡이(StreetFeatures)만, 얇은 금속 난간 없음
                railStairs++; int si = 0;
                foreach (var s in g)
                {
                    foreach (float e in new[] { 1f, -1f })
                    {
                        float k = Mathf.Max(0, 1 - dm.railInset / Mathf.Max(s.half, 1e-3f)) * e;
                        Vector2 p0 = s.a + s.na * k, p1 = s.b + s.nb * k;
                        float len = (p1 - p0).magnitude; if (len < 0.3f) continue;
                        var dir3 = new Vector3(p1.x - p0.x, 0, p1.y - p0.y).normalized;
                        if (rails == null) { rails = new GameObject("Railings").transform; rails.SetParent(root.transform, false); }
                        FacadeModules.Place(rails, new Vector3(p0.x, s.ya, p0.y), Quaternion.LookRotation(Vector3.Cross(dir3, Vector3.up), Vector3.up), FacadeModules.Railing(len, s.yb - s.ya), new[] { railMat },
                            new MakeSchool.Buildings.FacadeModule { kind = "railing", blockId = "", floor = "", edge = -1, s = 0, width = len, height = dm.railH, basis = $"계단 {s.id}: 높이차 {rise:0.0} m, 옥외 계단 양옆 난간(가정, 23단계). 치수 추정(임시)" },
                            $"Railing_{g.Key.Replace('/', '_')}_{si}_{(e > 0 ? "L" : "R")}");
                        railCount++;
                    }
                    si++;
                }
            }
            log.Add($"계단 난간(가정): 옥외 계단 {railStairs}곳, 난간 {railCount}개 (공용 모듈, 치수 추정(임시))");
            // 28단계: 경사로(8~12%, 지형 그대로) 양옆 금속 난간(추정). 차량 진입로는 난간 없음(자료의 난간벽은 StreetFeatures)
            int rampRails = 0;
            foreach (var r in t.ramps.Where(r => r.rails))
                for (int i = 0; i + 1 < r.line.Count; i++)
                    foreach (float e in new[] { 1f, -1f })
                    {
                        var nrm = Polygon2D.OutwardNormal(r.line[i], r.line[i + 1]) * (r.half - dm.railInset) * e;
                        Vector2 p0 = r.line[i] + nrm, p1 = r.line[i + 1] + nrm; float len = (p1 - p0).magnitude; if (len < 0.3f) continue;
                        float y0 = t.SurfaceHeight(p0.x, p0.y), y1 = t.SurfaceHeight(p1.x, p1.y);
                        var dir3 = new Vector3(p1.x - p0.x, 0, p1.y - p0.y).normalized;
                        if (rails == null) { rails = new GameObject("Railings").transform; rails.SetParent(root.transform, false); }
                        FacadeModules.Place(rails, new Vector3(p0.x, y0, p0.y), Quaternion.LookRotation(Vector3.Cross(dir3, Vector3.up), Vector3.up), FacadeModules.Railing(len, y1 - y0), new[] { railMat },
                            new MakeSchool.Buildings.FacadeModule { kind = "railing", blockId = "", floor = "", edge = -1, s = 0, width = len, height = dm.railH, basis = $"경사로 {r.id}: 8~12% 경사로 양옆 난간(28단계 규칙, 추정)" },
                            $"Railing_{r.id.Replace('/', '_')}_{i}_{(e > 0 ? "L" : "R")}");
                        rampRails++;
                    }
            log.Add($"경사로(28단계): {t.ramps.Count}곳({string.Join(", ", t.ramps.Select(r => r.id))}), 난간 {rampRails}개. 경사로는 관측 지형을 그대로 걷는 면으로 둠");
            StreetFeatures.Build(root.transform, model, t, meshes, log);
            TerraceBridge.Build(root.transform, model, t, meshes, log);
            StreetPaving.Build(root.transform, model, t, meshes, log);
            UtilityPoles.Build(root.transform, t, meshes, log);

            BuildingGenerator.ReplaceMeshes(bundle, meshes, root);
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            Object.DestroyImmediate(root);
            log.Add($"길: 도로 {model.paths.Count(p => p.group == "roads")}개, 보도 {model.paths.Count(p => p.group == "paths")}개, 계단 {t.stairs.Select(s => s.id).Distinct().Count()}곳, 삼각형 {tris} (폭·단 수는 추정(임시))");
            return log;
        }

        // ---------------------------------------------------------------- 띠

        /// <summary>구간마다 사각형 + 꺾이는 점과 같은 종류의 다른 길과 만나는 끝점마다 원판 (모두 볼록). 계단이 덮는 구간은 뺀다.</summary>
        static IEnumerable<List<Vector2>> Pieces(CampusModel m, TerrainModel t, PathSpec l, float half)
        {
            foreach (int e in new[] { 0, l.points.Count - 1 })
                if (!t.IsStairSegment(l.P(e), l.P(e == 0 ? 1 : e - 1))
                    && m.paths.Any(o => o != l && o.group == l.group && Enumerable.Range(0, o.points.Count).Any(i => (o.P(i) - l.P(e)).magnitude < 0.1f)))
                    yield return Polygon2D.Circle(l.P(e), half, 12);
            for (int i = 0; i + 1 < l.points.Count; i++)
            {
                Vector2 a = l.P(i), b = l.P(i + 1);
                if ((b - a).magnitude < 1e-3f || t.IsStairSegment(a, b)) continue;
                Vector2 n = Polygon2D.OutwardNormal(a, b) * half;
                yield return new List<Vector2> { a + n, b + n, b - n, a - n }; // CCW
                if (i > 0 && !t.IsStairSegment(l.P(i - 1), a)) yield return Polygon2D.Circle(a, half, 12);
            }
        }

        static void Ribbon(MeshBuilder mb, CampusModel m, TerrainModel t, PathSpec l, Dictionary<(int, int), float> cache)
        {
            float H(int x, int z)
            {
                if (!cache.TryGetValue((x, z), out float h)) cache[(x, z)] = h = t.Height(x, z);
                return h;
            }
            Vector3 N(int x, int z) => new Vector3(H(x - 1, z) - H(x + 1, z), 2f, H(x, z - 1) - H(x, z + 1)).normalized;
            float off = t.paths.Offset(l.group);
            // 26단계: 횡단보도(crossing) 보도는 차도보다 아래에 깐다 — 차도와 겹친 곳은 아스팔트와 횡단보도 줄무늬가 보이고, 차도 밖만 포장으로 보임
            if (l.group == "paths" && l.crossing) off = Mathf.Min(off, t.paths.Offset("roads") * 0.5f);
            var blocks = m.buildings.SelectMany(b => b.blocks.Where(k => !SupportCheck.IsElevated(b, k)).Select(k => k.Outline())).ToList();
            bool Hidden(List<Vector2> p) => blocks.Any(o => p.All(q => Polygon2D.Contains(o, q)));

            foreach (var piece in Pieces(m, t, l, t.paths.Width(l) * 0.5f))
            {
                Rect r = Polygon2D.Bounds(piece);
                for (int x = Mathf.FloorToInt(r.xMin); x < r.xMax; x++)
                    for (int z = Mathf.FloorToInt(r.yMin); z < r.yMax; z++)
                    {
                        if (x < t.extent.xMin || z < t.extent.yMin || x + 1 > t.extent.xMax || z + 1 > t.extent.yMax) continue;
                        // TerrainGenerator.ChunkMesh와 같은 삼각형: (a, c, b), (b, c, d)
                        for (int k = 0; k < 2; k++)
                        {
                            var ia = k == 0 ? (x, z) : (x + 1, z); var ib = k == 0 ? (x + 1, z) : (x + 1, z + 1); var ic = (x, z + 1);
                            Vector2 A = new(ia.Item1, ia.Item2), B = new(ib.Item1, ib.Item2), C = new(ic.Item1, ic.Item2);
                            var frag = Clip(new List<Vector2> { A, B, C }, piece);
                            if (frag.Count < 3 || Hidden(frag) || frag.All(q => t.TryPlatform(q, out _))) continue;
                            float ha = H(ia.Item1, ia.Item2), hb = H(ib.Item1, ib.Item2), hc = H(ic.Item1, ic.Item2);
                            Vector3 na = N(ia.Item1, ia.Item2), nb = N(ib.Item1, ib.Item2), nc = N(ic.Item1, ic.Item2);
                            float det = Polygon2D.Cross(B - A, C - A);
                            (Vector3, Vector3) V(Vector2 q)
                            {
                                float wb = Polygon2D.Cross(q - A, C - A) / det, wc = Polygon2D.Cross(B - A, q - A) / det, wa = 1 - wb - wc;
                                return (new Vector3(q.x, wa * ha + wb * hb + wc * hc + off, q.y), (wa * na + wb * nb + wc * nc).normalized);
                            }
                            Fan(mb, frag, V);
                        }
                    }
                // 평탄 단 위는 덮개 높이로
                foreach (var pl in t.platforms)
                {
                    var tri = Polygon2D.Triangulate(pl.poly);
                    for (int i = 0; i + 2 < tri.Count; i += 3)
                    {
                        var frag = Clip(new List<Vector2> { pl.poly[tri[i]], pl.poly[tri[i + 1]], pl.poly[tri[i + 2]] }, piece);
                        if (frag.Count >= 3 && !Hidden(frag)) Fan(mb, frag, q => (new Vector3(q.x, pl.y + off, q.y), Vector3.up));
                    }
                }
            }
        }

        static void Fan(MeshBuilder mb, List<Vector2> p, System.Func<Vector2, (Vector3, Vector3)> v)
        {
            for (int i = 1; i + 1 < p.Count; i++)
            {
                if (Mathf.Abs(Polygon2D.Cross(p[i] - p[0], p[i + 1] - p[0])) < 1e-5f) continue;
                var (a, na) = v(p[0]); var (b, nb) = v(p[i]); var (c, nc) = v(p[i + 1]);
                mb.TriSmooth(0, a, b, c, na, nb, nc, p[0], p[i], p[i + 1]);
            }
        }

        /// <summary>볼록 다각형 자르기 (Sutherland–Hodgman). clip은 CCW 볼록.</summary>
        public static List<Vector2> Clip(List<Vector2> subject, List<Vector2> clip)
        {
            var r = subject;
            for (int i = 0; i < clip.Count && r.Count > 0; i++)
            {
                Vector2 a = clip[i], d = clip[(i + 1) % clip.Count] - a;
                var o = new List<Vector2>();
                for (int j = 0; j < r.Count; j++)
                {
                    Vector2 p = r[j], q = r[(j + 1) % r.Count];
                    float sp = Polygon2D.Cross(d, p - a), sq = Polygon2D.Cross(d, q - a);
                    if (sp >= 0) o.Add(p);
                    if ((sp >= 0) != (sq >= 0)) o.Add(Vector2.Lerp(p, q, sp / (sp - sq)));
                }
                r = o;
            }
            return r;
        }

        // ---------------------------------------------------------------- 계단

        static void Stair(MeshBuilder mb, TerrainModel t, TerrainModel.Stair s)
        {
            Vector2 d = s.b - s.a;
            Vector3 V(Vector2 p, float y) => new(p.x, y, p.y);
            Vector3 back = -new Vector3(d.x, 0, d.y).normalized * Mathf.Sign(s.yb - s.ya), side = new Vector3(d.y, 0, -d.x).normalized;
            for (int i = 0; i < s.steps; i++)
            {
                Vector2 p = s.a + d * i / s.steps, q = s.a + d * (i + 1) / s.steps;
                Vector2 np = Vector2.Lerp(s.na, s.nb, (float)i / s.steps), nq = Vector2.Lerp(s.na, s.nb, (i + 1f) / s.steps);
                float y = s.TreadY(i);
                float low = Mathf.Min(t.Height(p.x, p.y), t.Height(q.x, q.y));
                foreach (float e in new[] { -1f, 1f, -1.6f, 1.6f }) low = Mathf.Min(low, Mathf.Min(t.Height(p.x + np.x * e, p.y + np.y * e), t.Height(q.x + nq.x * e, q.y + nq.y * e)));
                low = Mathf.Min(low, Mathf.Min(s.ya, s.yb)) - 0.5f;
                mb.Quad(0, V(p + np, y), V(q + nq, y), V(q - nq, y), V(p - np, y), Vector3.up, p + np, q + nq, q - nq, p - np);
                foreach (float e in new[] { 1f, -1f })
                    mb.Quad(0, V(p + np * e, low), V(q + nq * e, low), V(q + nq * e, y), V(p + np * e, y), side * e,
                        new Vector2(0, low), new Vector2(1, low), new Vector2(1, y), new Vector2(0, y));
                // 챌면: 올라가는 쪽에서 낮은 디딤판을 보는 면. 양 끝은 땅속까지
                Vector2 f = s.yb >= s.ya ? p : q, n = s.yb >= s.ya ? np : nq;
                int lower = s.yb >= s.ya ? i - 1 : i + 1;
                float y0 = lower >= 0 && lower < s.steps ? s.TreadY(lower) : low;
                mb.Quad(0, V(f + n, y0), V(f - n, y0), V(f - n, y), V(f + n, y), back, new Vector2(0, y0), new Vector2(1, y0), new Vector2(1, y), new Vector2(0, y));
                Vector2 h = s.yb >= s.ya ? q : p; n = s.yb >= s.ya ? nq : np;
                bool top = s.yb >= s.ya ? i == s.steps - 1 : i == 0;
                if (top) mb.Quad(0, V(h + n, low), V(h - n, low), V(h - n, y), V(h + n, y), -back, new Vector2(0, low), new Vector2(1, low), new Vector2(1, y), new Vector2(0, y));
            }
        }

        // ---------------------------------------------------------------- 보고서

        public static void Append(StringBuilder sb, CampusModel m, TerrainModel t)
        {
            string F(float v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);
            sb.AppendLine("## 7. 길·계단 (P4 그레이박스)");
            sb.AppendLine();
            sb.AppendLine("**폭과 단 수는 실측이 아닙니다.** `environment.json`의 폭·단 수가 모두 미확보라 `Assets/_Project/Data/path_widths.json`의 임시값(추정(임시))을 썼습니다. 근거 자료가 있는 값이 아니며, 실측이 들어오면 그 파일이나 데이터의 `width_m`만 바꾸고 재생성합니다. 위치는 OSM, 높이는 관측 지형입니다.");
            sb.AppendLine();
            sb.AppendLine("| id | 종류 | 구역 | 길이 m | 폭 m (임시) | 건물 안을 지나는 길이 m | 걷는 면 − 데이터 Y 최대 m |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var l in m.paths.Where(p => p.group != "stairs"))
            {
                float len = 0, inside = 0, dy = 0; var hit = new List<string>();
                for (int i = 0; i + 1 < l.points.Count; i++)
                {
                    Vector2 a = l.P(i), b = l.P(i + 1); float s = (b - a).magnitude; len += s;
                    int n = Mathf.Max(1, Mathf.CeilToInt(s / 0.25f));
                    for (int j = 0; j < n; j++)
                    {
                        var q = Vector2.Lerp(a, b, (j + 0.5f) / n);
                        foreach (var bd in m.buildings)
                            foreach (var k in bd.blocks)
                                if (!SupportCheck.IsElevated(bd, k) && Polygon2D.Contains(k.Outline(), q)) { inside += s / n; if (!hit.Contains(k.id)) hit.Add(k.id); goto next; }
                        next:;
                    }
                }
                foreach (var p in l.points) if (!t.TryStair(new Vector2(p.x, p.z), out _)) dy = Mathf.Max(dy, Mathf.Abs(t.SurfaceHeight(p.x, p.z) - p.y));
                sb.AppendLine($"| {l.id}{(string.IsNullOrEmpty(l.name) ? "" : " " + l.name)} | {l.kind}{(l.crossing ? " (횡단)" : "")} | {l.zone} | {F(len, "0")} | {F(t.paths.Width(l))} | {(inside > 0.1f ? $"**{F(inside)}** ({string.Join(", ", hit)})" : "0")} | {F(dy, "0.00")} |");
            }
            sb.AppendLine();
            sb.AppendLine("건물 안을 지나는 길이가 있으면 OSM 선과 VWorld 블록 외곽선이 서로 어긋나거나(위치 오차) 실제로 건물 밑·안을 지나는 통로일 수 있습니다. 어느 쪽인지 알 수 없어 선을 옮기지 않았고, 건물 블록 안에 완전히 들어간 조각만 그리지 않았습니다.");
            sb.AppendLine();
            sb.AppendLine("| 계단 | 오름 m (데이터) | 구간별 단 수 × 단 높이 m (임시) | 폭 m (임시) | 비고 |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var l in m.paths.Where(p => p.group == "stairs"))
            {
                var segs = t.stairs.Where(s => s.id == l.id).ToList();
                var inB = m.buildings.SelectMany(b => b.blocks.Where(k => !SupportCheck.IsElevated(b, k))).Where(k => l.points.Any(p => Polygon2D.Contains(k.Outline(), new Vector2(p.x, p.z)))).Select(k => k.id).ToList();
                sb.AppendLine($"| {l.name} ({l.id}) | {F(l.riseM)} | {string.Join(", ", segs.Select(s => $"{s.steps} × {F(Mathf.Abs(s.yb - s.ya) / s.steps, "0.000")}"))} | {F(t.paths.Width(l))} | {(inB.Count > 0 ? "**끝점이 건물 블록 안** (" + string.Join(", ", inB) + "): OSM과 VWorld 외곽선이 어긋남, 옮기지 않음" : "–")} |");
            }
            sb.AppendLine();
            sb.AppendLine("계단은 관측 지형점 사이의 높이차를 단 높이 " + F(t.paths.riserMax, "0.00") + " m 이하로 나눈 것입니다. 실제 계단참과 단 배치는 미확보입니다.");
            sb.AppendLine();
            sb.AppendLine("만들지 않은 것: `located: false` 항목(" + string.Join(", ", m.unlocated) + "), hold·크기 미확보 구조물(아래 표). 정문은 공식 마커 위치의 빈 오브젝트 `B10_MainGate_Exterior`만 있습니다.");
            sb.AppendLine();
        }
    }
}
