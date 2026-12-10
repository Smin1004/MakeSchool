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
    /// facade_rules.json(P0)을 벽마다 적용할 규칙으로 바꾼다. 관측(observed) 면만 쓰고 placeholder 면은 건드리지 않는다.
    /// 문장으로 된 관측(window_type, curtain_wall)을 다음 규칙으로만 읽는다. 지어내지 않기 위해 위치·층을 모르는 것은 적용하지 않는다.
    ///  - curtain_wall이 있고 위치를 한정하는 말(저층, 중앙, 모서리 등)이 없으면 그 벽 전체 커튼월
    ///  - 아니면 window_type이 있으면 층마다 창: bays가 있으면 bays개로 나눈 창, 없으면(-1) 가로 띠창 하나
    ///  - 단 window_type에 "세로"와 "엇갈"이 함께 있거나 window_pattern이 vertical_staggered면 세로로 긴 좁은 창을 층마다 반 칸 엇갈림(패턴은 관측, 개수·치수는 추정)
    ///  - 둘 다 없으면 창 없음(색만)
    ///  - bands: 층 번호가 있는 띠만 그 층에 적용(띠 자체 값이 없으면 구역 값). 층 번호가 없는 띠는 적용 안 함
    ///  - 한 변에 위치를 모르는 구역이 둘 이상이면(zone_id "face" 제외) 그 변에는 그 구역들을 적용 안 함
    /// </summary>
    public class FacadePlan
    {
        public enum Kind { None, Ribbon, Bays, Curtain, Staggered }

        public class FloorRule { public int from, to; public Kind kind; public int bays; public string why; }

        public class Wall
        {
            public string building, face, zone, blockId, colorKey, why, entrance, material;
            public Vector2 a, b; public bool cylinder;
            /// <summary>구역 안에서 이 변이 시작하는 거리와 구역(이어진 변들) 전체 길이. 이어지지 않으면 zoneLen = -1. zoneDir = 이 변의 방향(데이터 a→b).</summary>
            public float zoneStart, zoneLen = -1; public bool eastAtStart;
            /// <summary>구역의 창 문장(window_type).</summary>
            public string windowText = "";
            /// <summary>22단계 placeholder 면(추정): 창 폭 합 비율(> 0이면 칸 창을 이 비율로), 이웃 블록 위로만(above_neighbor), 원본 관측 구역.</summary>
            public float widthRatio = -1, bayPitch = -1; public string aboveBlock, source; public bool estimated; [System.NonSerialized] public float minY = float.NegativeInfinity;
            public Kind kind; public int bays;
            public List<FloorRule> bands = new();
            /// <summary>층 f(1부터)에 적용할 처리.</summary>
            public (Kind kind, int bays) At(int f)
            {
                foreach (var r in bands) if (f >= r.from && f <= r.to) return (r.kind, r.bays);
                return (kind, bays);
            }
        }

        public class Row { public string building, face, zone, edge, result; public Wall wall; }

        public readonly List<Wall> walls = new();
        public readonly List<Row> rows = new();
        public int placeholderFaces, observedFaces, estimatedWalls;
        /// <summary>건물마다 관측 구역 요약(placeholder 면에 쓸 대표 패턴 고르기).</summary>
        public class ZonePattern { public string colorKey, why, material, window; public Kind kind; public int bays; public List<FloorRule> bands; public float length; public int edges; }
        public readonly Dictionary<string, List<ZonePattern>> patterns = new();
        public string source;

        static readonly string[] Partial = { "저층", "중앙", "가운데", "모서리", "남쪽", "북쪽", "현관", "맨 아래", "일부", "안쪽", "최상" };

        /// <summary>패턴 'vertical_staggered': 세로로 긴 좁은 창이 층마다 엇갈려 배치(호천관 N면 관측 문장).</summary>
        public static bool IsVerticalStaggered(string window, string pattern = "") =>
            pattern == "vertical_staggered" || (!string.IsNullOrEmpty(window) && window.Contains("세로") && window.Contains("엇갈"));

        public static Kind Classify(string window, string curtain, int bays, out string why, string pattern = "")
        {
            bool hasCw = !string.IsNullOrEmpty(curtain), hasWin = !string.IsNullOrEmpty(window);
            bool partial = hasCw && Partial.Any(curtain.Contains);
            if (hasCw && !partial) { why = $"커튼월 \"{curtain}\""; return Kind.Curtain; }
            string cwNote = hasCw ? $" (커튼월 \"{curtain}\"은 위치를 몰라 적용 안 함)" : "";
            if (hasWin && IsVerticalStaggered(window, pattern) || pattern == "vertical_staggered")
            {
                why = $"패턴 vertical_staggered(세로로 긴 좁은 창, 층마다 반 칸 엇갈림) \"{window}\" — 패턴은 관측, " + (bays > 0 ? $"개수 {bays}칸(데이터), 치수는 추정(임시)" : "개수와 치수는 추정(임시)") + cwNote;
                return Kind.Staggered;
            }
            if (hasWin)
            {
                why = (bays > 0 ? $"창 {bays}칸" : "베이 미확보 → 가로 띠창") + $" \"{window}\"" + cwNote;
                return bays > 0 ? Kind.Bays : Kind.Ribbon;
            }
            why = hasCw ? "창 정보 없음" + cwNote : "창·커튼월 정보 없음 → 색만";
            return Kind.None;
        }

        static string S(JToken o, string k) => (string)o[k] ?? "";
        static int I(JToken o, string k) => o[k] == null ? -1 : o[k].Value<int>();

        public static FacadePlan Load()
        {
            string p = Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.FacadeRulesJson);
            return File.Exists(p) ? Parse(File.ReadAllText(p)) : null;
        }

        public static FacadePlan Parse(string json)
        {
            var plan = new FacadePlan();
            var root = JObject.Parse(json);
            plan.source = S(root["meta"], "version");
            var pending = new List<(string code, JToken face)>(); var colourOnly = new List<(string, string, Wall, JToken)>();
            foreach (var b in root["buildings"])
                foreach (var f in b["faces"])
                {
                    string code = S(b, "code"), face = S(f, "face");
                    if (S(f, "status") != "observed") { plan.placeholderFaces++; pending.Add((code, f)); continue; }
                    plan.observedFaces++;
                    var zones = (JArray)f["zones"];
                    // 변마다 위치를 모르는 구역 수
                    var perEdge = new Dictionary<string, int>();
                    string Key(JToken e) => $"{S(e, "block_id")}#{I(e, "edge")}";
                    foreach (var z in zones) if (S(z, "zone_id") != "face") foreach (var e in z["edges"]) perEdge[Key(e)] = perEdge.TryGetValue(Key(e), out int n) ? n + 1 : 1;
                    foreach (var z in zones)
                    {
                        string zid = S(z, "zone_id"); int bays = I(z, "bays");
                        var kind = Classify(S(z, "window_type"), S(z, "curtain_wall"), bays, out string why, S(z, "window_pattern"));
                        var bandRules = new List<FloorRule>(); var bandNotes = new List<string>();
                        foreach (var bd in z["bands"] ?? new JArray())
                        {
                            int fr = I(bd, "floor_from"), to = I(bd, "floor_to");
                            string label = S(bd, "label");
                            if (fr < 1 || to < fr) { bandNotes.Add($"띠 \"{label}\": 층 미확보 → 적용 안 함"); continue; }
                            bool own = S(bd, "window_type") != "" || S(bd, "curtain_wall") != "";
                            string bw = "";
                            var bk = own ? Classify(S(bd, "window_type"), S(bd, "curtain_wall"), bays, out bw, S(bd, "window_pattern")) : kind;
                            bandNotes.Add($"띠 \"{label}\" {fr}~{to}층: " + (own ? bw : "띠 값 없음 → 구역 값"));
                            bandRules.Add(new FloorRule { from = fr, to = to, kind = bk, bays = bays });
                        }
                        var edges = z["edges"].ToList();
                        string full = why + (bandNotes.Count > 0 ? "; " + string.Join("; ", bandNotes) : "");
                        if (!plan.patterns.TryGetValue(code, out var pl)) plan.patterns[code] = pl = new List<ZonePattern>();
                        pl.Add(new ZonePattern { colorKey = $"{code}/{face}/{zid}", why = full, material = S(z, "material"), window = S(z, "window_type"), kind = kind, bays = bays, bands = bandRules, edges = edges.Count,
                            length = edges.Where(e => e["x0"] != null && e["x1"] != null).Sum(e => new Vector2(e["x1"].Value<float>() - e["x0"].Value<float>(), e["z1"].Value<float>() - e["z0"].Value<float>()).magnitude) });
                        if (edges.Count == 0) { plan.rows.Add(new Row { building = code, face = face, zone = zid, edge = "–", result = "벽 미확보 → 적용 안 함 (" + full + ")" }); continue; }
                        // 구역 안 변들이 이어져 있으면(앞 변 끝 = 다음 변 시작, 0.5 m 안) 구역 좌표를 둔다(면 전체에 창을 고르게 놓을 때)
                        Vector2 EA(JToken e) => new(e["x0"].Value<float>(), e["z0"].Value<float>());
                        Vector2 EB(JToken e) => new(e["x1"].Value<float>(), e["z1"].Value<float>());
                        bool chained = edges.All(e => e["x0"] != null && e["x1"] != null);
                        for (int ci = 1; chained && ci < edges.Count; ci++) chained = (EB(edges[ci - 1]) - EA(edges[ci])).magnitude < 0.5f;
                        float zoneLen = chained ? edges.Sum(e => (EB(e) - EA(e)).magnitude) : -1, zoneAt = 0;
                        bool eastAtStart = chained && EA(edges[0]).x > EB(edges[edges.Count - 1]).x;
                        foreach (var e in edges)
                        {
                            float thisStart = zoneAt; if (chained) zoneAt += (EB(e) - EA(e)).magnitude;
                            string en = $"{S(e, "block_id")} 변 {I(e, "edge")}";
                            if (zid != "face" && perEdge[Key(e)] > 1)
                            {
                                plan.rows.Add(new Row { building = code, face = face, zone = zid, edge = en, result = $"같은 변에 위치를 모르는 구역 {perEdge[Key(e)]}개 → 적용 안 함" });
                                continue;
                            }
                            var w = new Wall
                            {
                                building = code, face = face, zone = zid, blockId = S(e, "block_id"), cylinder = I(e, "edge") < 0,
                                a = new Vector2(e["x0"].Value<float>(), e["z0"].Value<float>()), b = new Vector2(e["x1"].Value<float>(), e["z1"].Value<float>()),
                                kind = kind, bays = bays, bands = bandRules, colorKey = $"{code}/{face}/{zid}", why = full, entrance = S(z, "entrance"), material = S(z, "material"),
                                zoneStart = thisStart, zoneLen = zoneLen, eastAtStart = eastAtStart, windowText = S(z, "window_type") ?? "",
                            };
                            if (kind == Kind.Staggered && FacadeConfig.StaggeredLayout(w) is JObject sl)
                                w.why = full = $"패턴 vertical_staggered — 관측 배치({(string)sl["source"]}): 층마다 {(int)sl["per_floor"]}개, 동쪽 {(int)sl["fixed_columns_east"]}열 고정, 나머지 묶음이 층마다 서쪽으로 {(float)sl["shift_windows_per_floor_down"]}칸(관측), 창 폭 합 = 면 폭 × {(float)sl["width_ratio_of_face"]}(관측), 높이 = 층 높이 × {(float)sl["height_ratio_of_floor"]}(관측, 층 연결은 추정), 묶음 간격·아래층 연장은 추정(임시)";
                            plan.walls.Add(w);
                            plan.rows.Add(new Row { building = code, face = face, zone = zid, edge = en, result = full, wall = w });
                            if (kind == Kind.None) colourOnly.Add((code, face, w, z));
                        }
                    }
                }
            foreach (var (code, face, w, z) in colourOnly) plan.ColourOnly(code, face, w, z);
            foreach (var (code, f) in pending) plan.Placeholder(code, f);
            return plan;
        }

        /// <summary>
        /// 22단계(브레인 결정, 이전의 "다른 면을 복사하지 않음" 규칙을 바꿈): placeholder 면에도 창을 낸다. 모두 추정이다.
        /// 같은 건물 관측 구역 중 대표 패턴 = 창이 있는 구역(띠창·칸 창·세로 엇갈림) → 벽 좌표가 있는 구역 → 벽 길이가 긴 구역 순.
        /// 창 구역이 없고 커튼월 구역만 있으면 커튼월. 아무것도 없으면 강의동 기본값(facade_defaults placeholder_default: 층마다 칸 창, 폭 비율 0.45).
        /// 칸 창은 관측 구역 길이당 칸 수를 이 벽 길이에 맞춰 늘리거나 줄인다(구역 길이를 모르면 기본값 칸 간격과 폭 비율).
        /// exposure: hidden = 창 없음, above_neighbor = 이웃 블록 꼭대기보다 높은 층만, outer·partial = 전체.
        /// </summary>
        void Placeholder(string code, JToken f)
        {
            string face = S(f, "face");
            foreach (var e in f["walls"] ?? new JArray())
            {
                string ex = S(e, "exposure"), en = $"{S(e, "block_id")} 변 {I(e, "edge")}";
                if (ex == "hidden") { rows.Add(new Row { building = code, face = face, zone = "placeholder", edge = en, result = "가려진 벽(hidden) → 창 없음" }); continue; }
                var a = new Vector2(e["x0"].Value<float>(), e["z0"].Value<float>()); var b = new Vector2(e["x1"].Value<float>(), e["z1"].Value<float>());
                float len = (b - a).magnitude;
                var w = new Wall
                {
                    building = code, face = face, zone = "placeholder", blockId = S(e, "block_id"), cylinder = I(e, "edge") < 0, a = a, b = b, estimated = true,
                    aboveBlock = ex == "above_neighbor" ? S(e, "neighbor_block_id") : null, entrance = "",
                };
                string tail = ex == "above_neighbor" ? $", 이웃 {S(e, "neighbor_block_id")} 꼭대기보다 높은 층만" : "";
                Estimate(w, code, face, len, tail);
                walls.Add(w); estimatedWalls++;
                rows.Add(new Row { building = code, face = face, zone = "placeholder", edge = en, result = w.why, wall = w });
            }
        }

        /// <summary>
        /// 22단계(브레인 검토): 관측 면인데 창·커튼월이 없어(층 미확보 띠 등) 색만 남은 구역.
        /// 관찰 메모(재질·띠)에 "유리"가 있으면 면 전체 커튼월(추정), 재질 정보도 없으면 같은 건물 관측 패턴(추정), 패널 등 재질이 관측됐으면 그대로 색만.
        /// </summary>
        void ColourOnly(string code, string face, Wall w, JToken z)
        {
            var texts = new List<string> { S(z, "material"), S(z, "curtain_wall"), S(z, "window_type") };
            foreach (var bd in z["bands"] ?? new JArray()) { texts.Add(S(bd, "curtain_wall")); texts.Add(S(bd, "window_type")); texts.Add(S(bd, "material")); }
            string glass = texts.FirstOrDefault(t => t.Contains("유리")), obs = w.why;
            if (glass != null) { w.kind = Kind.Curtain; w.estimated = true; w.why = $"추정(관측 메모에 유리 \"{glass}\"가 있으나 층·위치 미확보 → 면 전체 커튼월); 관측: {obs}"; }
            else if (S(z, "material") == "") { Estimate(w, code, face, (w.b - w.a).magnitude, ""); w.why += $"; 관측 면이지만 창·재질 정보 없음({obs})"; }
            else return;
            estimatedWalls++;
            foreach (var r in rows.Where(r => r.wall == w)) r.result = w.why;
        }

        /// <summary>같은 건물 관측 패턴(창 구역 → 커튼월 → 강의동 기본값)을 벽 w에 추정으로 넣는다. len = 벽 길이.</summary>
        void Estimate(Wall w, string code, string face, float len, string tail)
        {
            var d = FacadeConfig.Defaults["placeholder_default"];
            float dRatio = (float)d["width_ratio"], dPitch = (float)d["bay_pitch_m"];
            patterns.TryGetValue(code, out var pl); pl ??= new List<ZonePattern>();
            bool Win(Kind k) => k == Kind.Ribbon || k == Kind.Bays || k == Kind.Staggered;
            var src = pl.Where(z => Win(z.kind)).OrderByDescending(z => z.edges > 0).ThenByDescending(z => z.length).FirstOrDefault()
                      ?? pl.Where(z => z.kind == Kind.Curtain).OrderByDescending(z => z.edges > 0).ThenByDescending(z => z.length).FirstOrDefault();
            w.estimated = true;
            if (src == null)
            {
                w.kind = Kind.Bays; w.bays = 1; w.widthRatio = dRatio; w.bayPitch = dPitch; w.colorKey = $"{code}/{face}/placeholder"; w.material = "";
                w.source = "기본값"; w.why = $"추정(관측 패턴 없음 → 강의동 기본값: 층마다 칸 창, 칸 {dPitch} m, 창 폭 비율 {dRatio}){tail}";
            }
            else
            {
                w.kind = src.kind; w.bays = src.bays; w.bands = src.bands; w.colorKey = src.colorKey; w.material = src.material; w.windowText = src.window; w.source = src.colorKey;
                string how = src.kind.ToString();
                if (src.kind == Kind.Bays)
                {
                    if (src.length > 0.5f) { w.bays = Mathf.Max(1, Mathf.RoundToInt(src.bays * len / src.length)); how = $"칸 창 {src.bays}칸/{src.length:0.0} m → 이 벽 {len:0.0} m에 {w.bays}칸"; }
                    else { w.widthRatio = dRatio; w.bayPitch = dPitch; how = $"칸 창(관측 구역 길이 미확보 → 칸 {dPitch} m, 폭 비율 {dRatio} 기본값)"; }
                }
                else if (src.kind == Kind.Ribbon) how = "층마다 띠창";
                else if (src.kind == Kind.Curtain) how = "커튼월";
                else if (src.kind == Kind.Staggered) how = "세로 엇갈림 창(반 칸)";
                w.why = $"추정(같은 건물 관측 패턴 적용: {src.colorKey} {how}){tail}";
            }
        }

        /// <summary>block의 외곽선에서 이 벽의 변 번호. 원통이면 -2. 못 찾으면 -1과 이유.</summary>
        public static int Resolve(Wall w, BlockSpec k, List<Vector2> outline, out string error)
        {
            error = null;
            if (w.cylinder) { if (k.shape == "cylinder") return -2; error = "원통 벽인데 블록이 원통이 아님"; return -1; }
            return EdgeFinder.TryFind(outline, w.a, w.b, false, out int i, out _, out _, out error) ? i : -1;
        }
    }

    /// <summary>facade_defaults.json(창 치수 등 임시값)과 material_palette.json(대표색 임시값).</summary>
    public static class FacadeConfig
    {
        static JObject Read(string p) => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, p)));
        public static JObject Defaults => Read(ProjectPaths.FacadeDefaultsJson);
        public static float D(string k) => (float)Defaults[k];

        /// <summary>facade_defaults staggered_layouts에서 이 면(colorKey)의 관측 배치. 창 문장에 check 글이 없거나 구역 좌표가 없으면 null.</summary>
        public static JObject StaggeredLayout(FacadePlan.Wall w)
        {
            if (w.zoneLen <= 0 || Defaults["staggered_layouts"]?[w.colorKey] is not JObject sl) return null;
            string check = (string)sl["check"] ?? "";
            return check == "" || (w.windowText ?? "").Contains(check) ? sl : null;
        }

        public static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;

        /// <summary>key("코드/면/구역")의 색. 없으면 같은 면의 face 구역, 그것도 없으면 null.</summary>
        public static Color? Pick(string key, string part)
        {
            var pal = Read(ProjectPaths.MaterialPaletteJson)["colors"] as JObject;
            foreach (string k in new[] { key, key.Substring(0, key.LastIndexOf('/')) + "/face" })
                if (pal[k]?[part] != null) return Hex((string)pal[k][part]);
            return null;
        }

        public static Color DefaultGlass => Hex((string)Read(ProjectPaths.MaterialPaletteJson)["default_glass"]);
        public static Color DefaultFrame => Hex((string)Read(ProjectPaths.MaterialPaletteJson)["default_frame"]);
    }
}
