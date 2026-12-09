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
        public int placeholderFaces, observedFaces;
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
            foreach (var b in root["buildings"])
                foreach (var f in b["faces"])
                {
                    string code = S(b, "code"), face = S(f, "face");
                    if (S(f, "status") != "observed") { plan.placeholderFaces++; continue; }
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
                        if (edges.Count == 0) { plan.rows.Add(new Row { building = code, face = face, zone = zid, edge = "–", result = "벽 미확보 → 적용 안 함 (" + full + ")" }); continue; }
                        foreach (var e in edges)
                        {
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
                            };
                            plan.walls.Add(w);
                            plan.rows.Add(new Row { building = code, face = face, zone = zid, edge = en, result = full, wall = w });
                        }
                    }
                }
            return plan;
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
