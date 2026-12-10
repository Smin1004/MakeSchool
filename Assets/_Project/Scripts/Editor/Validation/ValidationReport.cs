using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MakeSchool.Data;
using MakeSchool.EditorTools.Generation;
using MakeSchool.Geo;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Validation
{
    /// <summary>
    /// 생성 결과 ↔ 데이터 수치 대조 보고서 (Docs/P1/validation_report.md).
    ///  - 높이: 생성 메시의 최고점 vs 데이터 top_y
    ///  - 평면: 생성 메시 꼭짓점 vs 블록 외곽선, 블록 합 vs footprint_corrected / OSM footprint
    ///  - 레벨: 출입구 지형 vs 관측 지면, 건물 외곽 따라 지형 vs 1층 바닥
    /// </summary>
    public static class ValidationReport
    {
        static string F(float v, string fmt = "0.00") => float.IsNaN(v) ? "–" : v.ToString(fmt, CultureInfo.InvariantCulture);

        /// <summary>입면 적용 표 (관측 면만)와 건물별 LOD 삼각형 수.</summary>
        public static void FacadeRows(StringBuilder sb, CampusModel m)
        {
            sb.AppendLine("### 입면 (P3 v2, 관측 면만)");
            sb.AppendLine();
            var plan = FacadePlan.Load();
            if (plan == null) { sb.AppendLine("facade_rules.json 없음."); sb.AppendLine(); return; }
            string src = Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data, "facade_rules_source.json");
            sb.AppendLine($"입력: `facade_rules.json` ({plan.source}, P0 `{(File.Exists(src) ? (string)Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(src))["commit"] : "?")}`). 관측 면 {plan.observedFaces}개를 적용하고, placeholder 면 {plan.placeholderFaces}개(벽 {plan.estimatedWalls}개)에는 같은 건물 관측 패턴(없으면 강의동 기본값)을 추정으로 적용합니다(22단계, 아래 표 \"추정\" 줄).");
            sb.AppendLine();
            sb.AppendLine("창 크기·간격·창턱 높이·멀리언 간격·유리 띄움과 색은 사진에서 재지 않은 값입니다: `facade_defaults.json`, `material_palette.json`의 **추정(임시)**. 벽을 뚫지 않아 창 깊이는 없습니다.");
            sb.AppendLine();
            sb.AppendLine("| 건물 | 면 | 구역 | 벽 | 처리 |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var r in plan.rows)
            {
                string res = r.result;
                var w = r.wall;
                if (w != null)
                {
                    var k = m.Find(w.building)?.blocks.Find(q => q.id == w.blockId);
                    if (k == null) res = "**블록 없음 → 적용 안 함**; " + res;
                    else if (FacadePlan.Resolve(w, k, Polygon2D.Clean(k.Outline()), out string err) == -1) res = $"**벽을 못 찾음({err}) → 적용 안 함**; " + res;
                }
                sb.AppendLine($"| {r.building} | {r.face} | {r.zone} | {r.edge} | {res} |");
            }
            sb.AppendLine();
            sb.AppendLine("| 건물 | LOD0 삼각형 (매스 + 창) | LOD1 (매스 + 층 구분선) | LOD2 (매스만) |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var b in m.buildings)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectPaths.BuildingPrefab(b.code));
                var lg = prefab != null ? prefab.GetComponent<LODGroup>() : null;
                if (lg == null) { sb.AppendLine($"| {b.code} | – | – | – |"); continue; }
                int T(int i) => lg.GetLODs()[i].renderers.Where(x => x != null).Sum(x => x.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
                sb.AppendLine($"| {b.code} | {T(0)} | {T(1)} | {T(2)} |");
            }
            sb.AppendLine();
        }

        /// <summary>박공·고리·물린 층 표. 임시 치수를 쓴 블록이 있으면 true.</summary>
        public static bool ShapeRows(StringBuilder sb, CampusModel m)
        {
            sb.AppendLine("### 박공·고리·물린 층");
            sb.AppendLine();
            var ks = m.buildings.SelectMany(b => b.blocks).Where(k => k.roof != null || k.IsRing || k.recessBands.Count > 0).ToList();
            if (ks.Count == 0) { sb.AppendLine("해당 블록 없음."); sb.AppendLine(); return false; }
            bool temp = false;
            sb.AppendLine("미확보 치수는 `Assets/_Project/Data/shape_defaults.json`의 임시값을 쓴다. **실측이 아니다.**");
            sb.AppendLine();
            sb.AppendLine("| 블록 | 모양 | 값 | 임시 치수 | 근거 |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var k in ks)
            {
                if (k.roof != null) sb.AppendLine($"| {k.id} | 박공 | 처마 Y {F(k.roof.eaveY)}, 용마루 Y {F(k.roof.ridgeY)} | – | {k.roof.conf} |");
                if (k.IsRing) { bool t = k.innerRadius <= 0; temp |= t; sb.AppendLine($"| {k.id} | 고리 | 바깥 반지름 {F(k.radius)}, 안쪽 {F(ShapeDefaults.InnerRadius(k))} | {(t ? $"**두께 {F(ShapeDefaults.RingThickness)} m 추정(임시)**" : "–")} | {k.conf} |"); }
                if (k.recessBands.Count == 0) continue;
                var notes = new List<string>(); var o = Polygon2D.Clean(k.Outline());
                var made = BlockShapes.Bands(k, o, k.BottomY, k.RoofSlabY, notes);
                foreach (var r in k.recessBands)
                {
                    bool t = r.inset <= 0; temp |= t;
                    var g = made.Find(x => x.y0 >= r.y0 - 0.01f && x.y1 <= r.y1 + 0.01f);
                    sb.AppendLine($"| {k.id} | 물린 층 | Y {F(r.y0)}~{F(r.y1)}, 변 {(g == null ? 0 : g.edges)}/{r.edges.Count}개 적용 | {(t ? $"**깊이 {F(ShapeDefaults.RecessInset)} m 추정(임시)**" : $"– (데이터 {F(r.inset)} m)")} | {r.conf} {r.source} |");
                }
            }
            sb.AppendLine();
            return temp;
        }

        public static string Write(CampusModel m, TerrainModel t, List<string> log)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# P1 검증 보고서 (자동 생성)");
            sb.AppendLine();
            sb.AppendLine("메뉴 `MakeSchool/전체 재생성` 또는 `MakeSchool/검증/보고서 작성`이 이 파일을 다시 씁니다. 손으로 고치지 마세요.");
            sb.AppendLine();
            string srcPath = Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.DataSource);
            sb.AppendLine("- 데이터 출처: " + (File.Exists(srcPath) ? "`" + (string)Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(srcPath))["commit"] + "` (`Assets/_Project/Data/data_source.json`)" : "**기록 없음**"));
            sb.AppendLine($"- 데이터 기준고도 {F(m.dataDatumM, "0.0")} m → 프로젝트 Y = 해발 − {CampusGeo.DatumM:0.0} (보정 {F(m.yCorrection, "+0.0;-0.0")})");
            sb.AppendLine($"- 건물 {m.buildings.Count}개, 블록 {m.buildings.Sum(b => b.blocks.Count)}개, 주변 건물 {m.surroundings.Count}개 (높이 있는 것 {m.surroundings.Count(s => !float.IsNaN(s.heightM))}개)");
            sb.AppendLine();

            sb.AppendLine("@@SUMMARY@@");
            var osmMax = new List<(string code, float max)>();
            // ---------------------------------------------------------------- 높이
            sb.AppendLine("## 1. 블록 높이: 생성 메시 vs 데이터");
            sb.AppendLine();
            sb.AppendLine("| 건물 | 블록 | kind | 지상/지하 | 1층 Y | 지붕 슬래브 Y | 데이터 top_y | 메시 최고 Y | Δ | 메시 바닥 Y | 평면 오차 max (m) |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            float worstH = 0, worstPlan = 0;
            foreach (var b in m.buildings)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectPaths.BuildingPrefab(b.code));
                foreach (var k in b.blocks)
                {
                    string id = k.id.Replace('#', '_').Replace('/', '_').Replace(' ', '_');
                    MeshFilter mf = null;
                    if (prefab != null) { var tr = prefab.transform.Find("LOD0/" + id); if (tr != null) mf = tr.GetComponent<MeshFilter>(); }
                    float meshTop = float.NaN, meshBottom = float.NaN, plan = float.NaN;
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var o = prefab.transform.position;
                        var verts = mf.sharedMesh.vertices;
                        meshTop = verts.Max(v => v.y) + o.y;
                        meshBottom = verts.Min(v => v.y) + o.y;
                        // 지붕 위(슬래브 이상) 바깥 꼭짓점이 데이터 외곽선 위에 있는지: 각 꼭짓점의 외곽선까지 최소 거리 중 최댓값
                        var outline = Polygon2D.Clean(k.Outline());
                        plan = 0;
                        foreach (var v in verts)
                        {
                            float d = Polygon2D.DistanceToEdges(outline, new Vector2(v.x + o.x, v.z + o.z));
                            bool inside = Polygon2D.Contains(outline, new Vector2(v.x + o.x, v.z + o.z));
                            // 파라펫 안쪽면(0.25 m 안쪽)·지붕 캡 꼭짓점은 안쪽이므로 바깥으로 벗어난 거리만 오차로 본다
                            if (!inside) plan = Mathf.Max(plan, d);
                        }
                        // 반대 방향: 데이터 외곽선 꼭짓점마다 메시 꼭짓점이 있어야 한다 (줄어들거나 빠진 메시 검출)
                        foreach (var q in outline)
                        {
                            float near = verts.Min(v => (new Vector2(v.x + o.x, v.z + o.z) - q).magnitude);
                            plan = Mathf.Max(plan, near);
                        }
                        if (SupportCheck.IsElevated(b, k))
                        {
                            var sup = SupportCheck.Supporters(b, k);
                            float slab = sup.Count > 0 ? sup.Min(q => q.RoofSlabY) : k.groundFloorY;
                            if (meshBottom < slab - 0.05f)
                            {
                                string w = $"경고: {b.code}/{k.id} 올라선 블록의 메시 바닥 {meshBottom:0.00}이 지지 슬래브 {slab:0.00}보다 낮음";
                                log.Add(w); Debug.LogWarning("[MakeSchool] " + w);
                            }
                        }
                        worstH = Mathf.Max(worstH, Mathf.Abs(meshTop - k.TopY));
                        worstPlan = Mathf.Max(worstPlan, plan);
                    }
                    sb.AppendLine($"| {b.code} | {k.id} | {k.kind} | {k.floorsAbove}/{k.floorsBelow} | {F(k.groundFloorY)} | {F(k.RoofSlabY)} | {F(k.topY)} | {F(meshTop)} | {F(meshTop - k.TopY, "+0.00;-0.00")} | {F(meshBottom)} | {F(plan, "0.000")} |");
                }
            }
            sb.AppendLine();
            sb.AppendLine($"**최대 높이 차 {worstH:0.00} m, 메시↔블록 외곽선 최대 거리(양방향) {worstPlan:0.000} m.** (메시 바닥이 1층·지하보다 낮은 것은 기초 스커트)");
            sb.AppendLine();

            // ---------------------------------------------------------------- 평면
            sb.AppendLine("## 2. 평면: 블록 합 vs 외곽선 데이터");
            sb.AppendLine();
            sb.AppendLine("보정안(VWorld)·OSM 외곽선의 각 꼭짓점에서 가장 가까운 블록 외곽선 변까지의 거리. 블록은 P0가 보정안과 함께 정리한 것이라 보정안과는 0에 가까워야 한다. OSM과의 차는 데이터 간 차이(참고).");
            sb.AppendLine();
            sb.AppendLine("| 건물 | 블록 합 면적 ㎡ | 보정안 ㎡ | OSM ㎡ | 보정안 꼭짓점→블록 평균/최대 m | OSM 꼭짓점→블록 평균/최대 m | OSM↔보정안 중심 차 m |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var b in m.buildings)
            {
                var outs = b.blocks.Where(k => !SupportCheck.IsElevated(b, k)).Select(k => Polygon2D.Clean(k.Outline())).Where(p => p.Count >= 3).ToList();
                float area = outs.Sum(p => Polygon2D.Area(p));
                (float mean, float max) Dist(List<Vector2> pts)
                {
                    if (pts.Count == 0 || outs.Count == 0) return (float.NaN, float.NaN);
                    var ds = pts.Select(p => outs.Min(o => Polygon2D.DistanceToEdges(o, p))).ToList();
                    return (ds.Average(), ds.Max());
                }
                var dc = Dist(b.footprintCorrected); var dosm = Dist(b.footprintOsm);
                if (!float.IsNaN(dosm.max) && b.code != "B11_Kindergarten") osmMax.Add((b.code, dosm.max)); // B11은 OSM 외곽선이 없음
                float cdiff = b.footprintCorrected.Count >= 3 && b.footprintOsm.Count >= 3
                    ? (Polygon2D.Centroid(b.footprintCorrected) - Polygon2D.Centroid(b.footprintOsm)).magnitude : float.NaN;
                sb.AppendLine($"| {b.code} | {F(area, "0")} | {F(b.footprintCorrected.Count >= 3 ? Polygon2D.Area(b.footprintCorrected) : float.NaN, "0")} | {F(b.footprintOsm.Count >= 3 ? Polygon2D.Area(b.footprintOsm) : float.NaN, "0")} | {F(dc.mean)} / {F(dc.max)} | {F(dosm.mean)} / {F(dosm.max)} | {F(cdiff)} |");
            }
            sb.AppendLine();

            sb.AppendLine("### 정리한 외곽선 vs 측정 외곽선 (footprint vs footprint_measured)");
            sb.AppendLine();
            sb.AppendLine("생성은 `footprint`만 쓴다. `footprint_measured`(1.5 m 칸 경계)는 여기서 비교만 한다. 거리는 양방향 꼭짓점→변 최대값. 보류 블록 제외.");
            sb.AppendLine();
            sb.AppendLine("| 블록 | footprint_status | 꼭짓점 수 측정→정리 | 최대 거리 m | 면적 측정→정리 ㎡ |");
            sb.AppendLine("|---|---|---|---|---|");
            var meas = new List<(string id, float d)>();
            foreach (var b in m.buildings)
                foreach (var k in b.blocks)
                {
                    if (k.footprint.Count < 3 || k.footprintMeasured.Count < 3) { sb.AppendLine($"| {k.id} | {k.footprintStatus} | – | – | – |"); continue; }
                    float d = Mathf.Max(k.footprint.Max(p => Polygon2D.DistanceToEdges(k.footprintMeasured, p)), k.footprintMeasured.Max(p => Polygon2D.DistanceToEdges(k.footprint, p)));
                    meas.Add((k.id, d));
                    sb.AppendLine($"| {k.id} | {k.footprintStatus} | {k.footprintMeasured.Count}→{k.footprint.Count} | {F(d)} | {F(Polygon2D.Area(k.footprintMeasured), "0")}→{F(Polygon2D.Area(k.footprint), "0")} |");
                }
            sb.AppendLine();

            // ---------------------------------------------------------------- 레벨
            sb.AppendLine("## 3. 지형 ↔ 건물 레벨");
            sb.AppendLine();
            sb.AppendLine("출입구: 지형 표면 Y(생성) vs 관측 지면 Y, 그리고 가장 가까운 층 바닥과의 차 (계단·경사로가 필요한 높이). 출입구 지면 표고는 지형 제어점이기도 하므로, 단 밖에서 Δ≈0은 구성상 당연하며 독립 검증이 아니다.");
            sb.AppendLine();
            sb.AppendLine("| 건물 | 출입구 (x, z) | 관측 지면 Y | 생성 지형 Y | Δ | 가장 가까운 층 | 층 바닥 Y | 층과의 차 | 상태 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (var b in m.buildings)
                foreach (var e in b.entrances)
                {
                    float ty = t.SurfaceHeight(e.pos.x, e.pos.y);
                    string fl = "–"; float fy = float.NaN;
                    var main = b.blocks.FirstOrDefault(k => k.kind == "main") ?? b.blocks.FirstOrDefault();
                    if (main != null)
                    {
                        var lv = main.FloorLevels();
                        int bi = 0; float best = float.MaxValue;
                        for (int i = 0; i < lv.Count; i++) if (Mathf.Abs(lv[i] - ty) < best) { best = Mathf.Abs(lv[i] - ty); bi = i; }
                        fy = lv[bi]; int idx = bi - main.floorsBelow;
                        fl = idx >= 0 ? $"{idx + 1}F" : $"B{-idx}";
                    }
                    sb.AppendLine($"| {b.code} | ({e.pos.x:0.0}, {e.pos.y:0.0}) | {F(e.groundY)} | {F(ty)} | {F(ty - e.groundY, "+0.00;-0.00")} | {fl} | {F(fy)} | {F(ty - fy, "+0.00;-0.00")} | {(e.IsCandidate ? "후보 (마커만, 지형 제어점 아님)" : Mathf.Abs(ty - fy) <= 0.35f ? "한 단 이내" : "**확인 필요**")} |");
                }
            sb.AppendLine();
            sb.AppendLine("\"확인 필요\"는 지면과 가장 가까운 층 바닥이 0.35 m 넘게 다른 곳입니다. 계단·경사로가 있는지, 출입구 위치나 층 레벨이 틀렸는지 알 수 없어 값을 맞추지 않고 남겨 둡니다.");
            sb.AppendLine();
            sb.AppendLine("외곽선을 따라 1 m 간격 지형 표면: 1층 바닥 대비 최저/최고 (음수 = 지형이 1층보다 낮음 → 지하층 노출 또는 계단).");
            sb.AppendLine();
            sb.AppendLine("| 건물 | 블록 | 1층 Y | 지형 최저 Y | 지형 최고 Y | 최저−1층 | 최고−1층 | 데이터 lowest_ground_y |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var b in m.buildings)
                foreach (var k in b.blocks.Where(k => k.kind != "rooftop" && k.groundFloorY < b.groundFloorY + 1f))
                {
                    var o = Polygon2D.Clean(k.Outline()); if (o.Count < 3) continue;
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (int i = 0; i < o.Count; i++)
                    {
                        Vector2 a = o[i], c = o[(i + 1) % o.Count];
                        int n = Mathf.Max(1, Mathf.CeilToInt((c - a).magnitude));
                        for (int s = 0; s < n; s++)
                        {
                            // 외곽선에서 0.8 m 바깥 지점 (건물 바로 앞 지면)
                            Vector2 p = Vector2.Lerp(a, c, (float)s / n) + Polygon2D.OutwardNormal(a, c) * 0.8f;
                            float y = t.SurfaceHeight(p.x, p.y); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                        }
                    }
                    sb.AppendLine($"| {b.code} | {k.id} | {F(k.groundFloorY)} | {F(lo)} | {F(hi)} | {F(lo - k.groundFloorY, "+0.0;-0.0")} | {F(hi - k.groundFloorY, "+0.0;-0.0")} | {F(k.lowestGroundY)} |");
                }
            sb.AppendLine();

            sb.AppendLine("## 4. 옥탑 지지 검사");
            sb.AppendLine();
            sb.AppendLine($"옥탑·계단실처럼 다른 블록 위에 서는 블록의 면적 중 아래 몸통 외곽선이 받치는 비율 (0.5 m 표본). {SupportCheck.MinCoverage * 100:0}% 미만이면 몸통에 구멍이 있다는 뜻이며 데이터(P0)를 고쳐야 한다.");
            sb.AppendLine();
            sb.AppendLine("| 건물 | 블록 | kind | 면적 ㎡ | supported_by | 받침 비율 | 1층 Y − 지지 슬래브 Y | 판정 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var e in SupportCheck.Run(m))
                sb.AppendLine($"| {e.building} | {e.block} | {e.kind} | {F(e.areaM2, "0")} | {(string.IsNullOrEmpty(e.supportedBy) ? "–" : e.supportedBy)} | {F(e.coverage * 100, "0")}% | {F(e.levelGap, "+0.00;-0.00;0.00")} | {(e.Ok ? "통과" : "**경고**")} |");
            sb.AppendLine();

            bool tempShape = ShapeRows(sb, m);
            FacadeRows(sb, m);
            sb.AppendLine("### 보류 블록 (mass_status = hold)");
            sb.AppendLine();
            var held = m.buildings.SelectMany(b => b.heldBlocks.Select(k => (b, k))).ToList();
            if (held.Count == 0) sb.AppendLine("없음.");
            else
            {
                sb.AppendLine("매스를 만들지 않았고 아래 수치·평면 검사에서도 빠져 있습니다.");
                sb.AppendLine();
                sb.AppendLine("| 건물 | 블록 | kind | 면적 ㎡ | 1층 Y | top_y | 보류 이유 |");
                sb.AppendLine("|---|---|---|---|---|---|---|");
                foreach (var (b, k) in held)
                    sb.AppendLine($"| {b.code} | {k.id} | {k.kind} | {F(k.areaM2, "0")} | {F(k.groundFloorY)} | {F(k.topY)} | {k.holdReason} |");
            }
            sb.AppendLine();

            SceneCheck.Append(sb, m, t);
            TerrainReport.Append(sb, m, t);
            PathGenerator.Append(sb, m, t);
            OutdoorGenerator.Append(sb);
            AttachmentSync.Append(sb, m);
            InteriorGenerator.Append(sb, m);
            sb.AppendLine("## 10. 생성 로그");
            sb.AppendLine();
            sb.AppendLine("```");
            foreach (var l in log) sb.AppendLine(l);
            sb.AppendLine("```");

            osmMax.Sort((x, y) => y.max.CompareTo(x.max));
            var sum = new StringBuilder();
            sum.AppendLine("## 0. 요약: 이 수치가 말하는 것과 말하지 않는 것");
            sum.AppendLine();
            sum.AppendLine($"- 높이 차 {worstH:0.00} m, 평면 오차 {worstPlan:0.000} m는 **생성 메시가 입력 블록 데이터와 같다는 뜻일 뿐, 현실과의 오차가 아닙니다.**");
            sum.AppendLine("- 현실과의 오차는 이 보고서로 알 수 없습니다. 블록 데이터는 VWorld 3D에서 뽑은 1.5 m 격자 측정(높이 ±2 m)을 P0가 건물 주축에 맞춰 정리한 외곽선입니다. 생성기는 외곽선을 바꾸지 않습니다.");
            if (meas.Count > 0)
            {
                var big = meas.Where(x => x.d > 1.51f).ToList();
                sum.AppendLine($"- 정리한 외곽선과 측정 외곽선의 거리: 최대 {F(meas.Max(x => x.d))} m. 1.5 m를 넘는 블록: {(big.Count == 0 ? "없음" : string.Join(", ", big.Select(x => $"{x.id} {F(x.d)} m")))}. (도서관 #31은 측정 외곽선이 원통 계단 타워를 포함해서 차이가 큼)");
            }
            sum.AppendLine("- 독립 자료인 OSM 외곽선과의 차이(OSM 꼭짓점에서 블록 외곽선까지 최대 거리): " + string.Join(", ", osmMax.Select(o => $"{o.code} {o.max:0.0} m")) + ". 어느 쪽이 맞는지는 이 수치로 판단할 수 없습니다.");
            sum.AppendLine("- **도로·보도 폭과 계단 단 수는 실측이 아니라 임시값(추정(임시))입니다** (7절).");
            sum.AppendLine("- **입면의 창 치수·간격·색과 LOD 전환값은 실측이 아니라 임시값(추정(임시))입니다** (4절 입면).");
            if (tempShape) sum.AppendLine("- **고리 두께나 물린 층 깊이에 실측이 아닌 임시값(추정(임시))을 쓴 블록이 있습니다** (4절).");
            sum.AppendLine("- 위성사진·로드뷰와의 대조는 아직 하지 않았습니다.");
            sb.Replace("@@SUMMARY@@", sum.ToString());

            Directory.CreateDirectory(ProjectPaths.DocsP1);
            string path = Path.Combine(ProjectPaths.DocsP1, "validation_report.md");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Debug.Log("[MakeSchool] 보고서: " + path);
            return path;
        }
    }
}
