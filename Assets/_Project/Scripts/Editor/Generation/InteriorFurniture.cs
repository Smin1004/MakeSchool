using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 22단계 실내 가구(모두 추정(임시), 치수·간격·방 종류 규칙은 Data/furniture_defaults.json).
    /// 방 종류는 interiors.json 시설의 room_type·lab_kind(P0 데이터 0b2d736)로 정하고, room_type이 없을 때만 이름·kind 규칙을 쓴다(시설이 배정되지 않은 방은 빈 방).
    /// 같은 방의 가구는 메시 하나(재질 10개)로 합치고,
    /// LODGroup으로 화면에서 작아지면(먼 방) 그리지 않는다. 모듈 원형은 Shared/Furniture/Furniture_Modules.asset에 둔다.
    /// </summary>
    public static class InteriorFurniture
    {
        public const string Dir = ProjectPaths.Root + "/Shared/Furniture";
        public const string ModulesAsset = Dir + "/Furniture_Modules.asset";
        public const string DefaultsJson = ProjectPaths.Data + "/furniture_defaults.json";
        public const int SWood = 0, SMetal = 1, SFabric = 2, SDark = 3, SLight = 4, SBoard = 5, SBooks = 6, Subs = 10; // 6~9: 책 색 4가지
        static readonly string[] SubKeys = { "wood", "metal", "fabric", "dark", "light", "board", "books", "books2", "books3", "books4" };

        static JObject _cfg;
        public static JObject Cfg => _cfg ??= JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, DefaultsJson)));
        static float M(string mod, string k) => (float)Cfg["modules"][mod][k];
        static float Lay(string type, string k) => (float)Cfg["layout"][type][k];

        public class Room { public int side, index; public float u0, u1; public string name, kind, type = "empty"; }
        public class View { public string code, type, room; public Vector3 eye; public Vector3 look; }
        public class Stats { public Dictionary<string, int> rooms = new(), why = new(), typedNoFrame = new(); public int pieces, lights, triangles, skipped, fromData, fromRules; }

        public static readonly Dictionary<string, Stats> Last = new();
        public static readonly List<View> Views = new();
        static Dictionary<string, string> _kinds = new();
        static Dictionary<string, (string type, string lab)> _types = new(); // "층|이름" 과 "이름" → (room_type, lab_kind)
        static string _code;

        static Material[] _mats;
        public static Material[] Materials()
        {
            if (_mats != null && _mats.All(m => m != null)) return _mats;
            var col = (JObject)Cfg["colors"];
            return _mats = SubKeys.Select(k => GreyboxMaterials.Get("Furn_" + k, FacadeConfig.Hex((string)col[k]), k == "board" || k == "dark" ? 0.3f : 0.15f)).ToArray();
        }

        /// <summary>건물 하나를 시작: 시설 이름 → kind 표.</summary>
        public static void Begin(string code, JToken data)
        {
            _cfg = null; _mats = null; _code = code; Last[code] = new Stats(); Views.RemoveAll(v => v.code == code);
            _kinds = new Dictionary<string, string>(); _types = new();
            foreach (var f in data?["floors"] ?? new JArray())
                foreach (var x in f["facilities"])
                {
                    string nm = (string)x["name"]; _kinds[nm] = (string)x["kind"];
                    var rt = ((string)x["room_type"] ?? "", (string)x["lab_kind"] ?? "");
                    if (rt.Item1 == "") continue;
                    _types[(string)f["floor"] + "|" + nm] = rt; _types.TryAdd(nm, rt);
                }
        }

        public static string KindOf(string name) => name != null && _kinds.TryGetValue(name, out var k) ? k : null;

        /// <summary>
        /// 시설 → 방 종류. 데이터의 room_type(+lab_kind)이 있으면 room_type_map으로 바꾸고(lab은 lab_kind가 있으면 "lab_종류"),
        /// 없을 때만 이름·kind 규칙(위에서부터 처음 맞는 규칙). 이름이 없으면 empty.
        /// </summary>
        public static string TypeOf(string name, string kind, string floor = null) => TypeOf(name, kind, floor, out _);
        public static string TypeOf(string name, string kind, string floor, out bool fromData)
        {
            fromData = false;
            if (string.IsNullOrEmpty(name)) return "empty";
            if ((floor != null && _types.TryGetValue(floor + "|" + name, out var dt)) || _types.TryGetValue(name, out dt))
            {
                var map = (JObject)Cfg["room_type_map"];
                if (map[dt.type] != null)
                {
                    fromData = true; string t = (string)map[dt.type];
                    return t == "lab" && dt.lab != "" && Cfg["layout"]["lab_" + dt.lab] != null ? "lab_" + dt.lab : t;
                }
            }
            foreach (var r in Cfg["room_type_rules"])
            {
                bool byName = (r["name_any"] as JArray)?.Any(x => name.Contains((string)x)) ?? false;
                bool byKind = kind != null && ((r["kind_any"] as JArray)?.Any(x => (string)x == kind) ?? false);
                if (byName || byKind) return (string)r["type"];
            }
            return "empty";
        }

        public static string Summary(string code)
        {
            if (!Last.TryGetValue(code, out var s)) return null;
            string Ko(string t) => t switch
            {
                "lecture" => "강의실", "lab" => "실습실", "office" => "사무실", "stacks" => "서가", "reading" => "열람", "gym" => "헬스장", "lounge" => "휴게", "cafe" => "카페·식당", "storage" => "창고",
                "lab_computer" => "PC실", "lab_design" => "디자인실", "lab_maker" => "메이커실", "lab_cooking" => "조리실", "lab_nursing" => "간호실습실", "lab_chemistry" => "화학실험실", "lab_drafting" => "제도실", "lab_automotive" => "자동차정비실",
                _ => "빈 방"
            };
            return $"내부 {code} 가구(추정, 방 종류: 데이터 room_type {s.fromData}실, 이름 규칙 {s.fromRules}실): " + string.Join(", ", s.rooms.OrderByDescending(kv => kv.Value).Select(kv => $"{Ko(kv.Key)} {kv.Value}")) + $" / 가구 {s.pieces}점, 삼각형 {s.triangles}, 방 조명 {s.lights}개, 자리 없어 뺀 가구 {s.skipped}점"
                + (s.why.Count > 0 ? " / 방 크기 못 잼: " + string.Join(", ", s.why.Select(kv => $"{kv.Key} {kv.Value}")) : "")
                + (s.typedNoFrame.Count > 0 ? " (그중 종류 있는 방: " + string.Join(", ", s.typedNoFrame.Select(kv => $"{Ko(kv.Key)} {kv.Value}")) + ")" : "");
        }

        // ------------------------------------------------------------------ 모듈 (로컬: x 폭, z 앞(쓰는 사람이 보는 쪽), y 위, 원점 = 바닥 위 발자국 가운데)

        /// <summary>상자 하나. tilt = x축 기울기(도, 제도대 판).</summary>
        public struct Part { public int sub; public Vector3 c, size; public float tilt; public Part(int s, Vector3 c, Vector3 size, float tilt = 0) { sub = s; this.c = c; this.size = size; this.tilt = tilt; } }

        public static readonly string[] ModuleNames = { "lecture_desk", "lectern", "chalkboard", "whiteboard", "locker", "office_desk", "bookcase", "lab_bench", "stool", "sofa", "low_table", "stack", "reading_table", "chair", "gym_machine",
            "pc_desk", "work_table", "tool_wall", "cooking_island", "hospital_bed", "fume_hood", "drafting_table", "car_lift", "shelf_rack" };

        /// <summary>variant: 서가·책장 책 배치 변형(고정 난수 씨앗). 같은 변형은 같은 메시.</summary>
        public static List<Part> Module(string name, out Vector2 foot, int variant = 0)
        {
            var p = new List<Part>();
            void B(int s, float x, float y, float z, float sx, float sy, float sz) => p.Add(new Part(s, new Vector3(x, y, z), new Vector3(sx, sy, sz)));
            switch (name)
            {
                case "lecture_desk":
                case "office_desk":
                case "pc_desk":
                {
                    float w = M(name, "w"), dd = name == "lecture_desk" ? M(name, "desk_d") : M(name, "d"), h = M(name, "h"), cd = M(name, "chair_d"), seat = M(name, "seat"), sh = M(name, "seat_h"), bh = M(name, "back_h");
                    float D = dd + cd, zd = D / 2 - dd / 2, zc = -D / 2 + cd / 2;
                    B(SWood, 0, h - 0.015f, zd, w, 0.03f, dd);
                    B(SMetal, -(w / 2 - 0.02f), (h - 0.03f) / 2, zd, 0.03f, h - 0.03f, dd - 0.04f);
                    B(SMetal, w / 2 - 0.02f, (h - 0.03f) / 2, zd, 0.03f, h - 0.03f, dd - 0.04f);
                    if (name != "lecture_desk") B(SMetal, 0, h * 0.55f, D / 2 - 0.03f, w - 0.08f, h * 0.5f, 0.02f);
                    if (name == "pc_desk")
                    {
                        // 모니터 상자 + 받침 + 본체(책상 아래)
                        float mw = M(name, "monitor_w"), mh = M(name, "monitor_h"), mz = D / 2 - 0.14f;
                        B(SDark, 0, h + 0.12f + mh / 2, mz, mw, mh, 0.04f); B(SMetal, 0, h + 0.06f, mz + 0.03f, 0.05f, 0.12f, 0.05f); B(SMetal, 0, h + 0.005f, mz + 0.02f, 0.22f, 0.01f, 0.18f);
                        B(SDark, w / 2 - 0.16f, 0.23f, zd, 0.2f, 0.42f, 0.42f); B(SDark, 0, h + 0.012f, zd - 0.12f, 0.44f, 0.02f, 0.15f);
                    }
                    B(SFabric, 0, sh - 0.02f, zc, seat, 0.04f, seat);
                    B(SFabric, 0, (sh + bh) / 2, zc - seat / 2 + 0.02f, seat, bh - sh, 0.03f);
                    B(SMetal, 0, (sh - 0.04f) / 2, zc, 0.05f, sh - 0.04f, 0.05f);
                    foot = new Vector2(w, D); break;
                }
                case "chair":
                {
                    float seat = M(name, "seat"), sh = M(name, "seat_h"), bh = M(name, "back_h");
                    B(SFabric, 0, sh - 0.02f, 0.02f, seat, 0.04f, seat);
                    B(SFabric, 0, (sh + bh) / 2, -seat / 2 + 0.035f, seat, bh - sh, 0.03f);
                    B(SMetal, 0, (sh - 0.04f) / 2, 0.02f, 0.05f, sh - 0.04f, 0.05f);
                    foot = new Vector2(seat, seat + 0.05f); break;
                }
                case "lectern":
                {
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h");
                    B(SWood, 0, (h - 0.04f) / 2, 0, w, h - 0.04f, d); B(SDark, 0, h - 0.02f, 0, w + 0.04f, 0.04f, d + 0.04f);
                    foot = new Vector2(w + 0.04f, d + 0.04f); break;
                }
                case "chalkboard":
                case "whiteboard":
                {
                    float w = M(name, "w"), h = M(name, "h"), b = M(name, "bottom"), t = M(name, "t");
                    B(name == "chalkboard" ? SBoard : SLight, 0, b + h / 2, -0.05f + t / 2, w, h, t);
                    B(SMetal, 0, b + h + 0.02f, -0.05f + t / 2 + 0.005f, w + 0.06f, 0.04f, t + 0.01f);
                    B(SMetal, 0, b - 0.015f, -0.05f + t + 0.03f, w, 0.03f, 0.06f);
                    foot = new Vector2(w + 0.06f, 0.1f); break;
                }
                case "locker":
                {
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h"); int n = (int)M(name, "columns");
                    float cw = w / n;
                    for (int i = 0; i < n; i++) B(SMetal, -w / 2 + cw * (i + 0.5f), h / 2, 0, cw - 0.012f, h, d);
                    foot = new Vector2(w, d); break;
                }
                case "bookcase":
                case "stack":
                {
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h"); int n = (int)M(name, "shelves");
                    int fr = name == "stack" ? SMetal : SWood; bool two = name == "stack";
                    B(fr, -(w / 2 - 0.01f), h / 2, 0, 0.02f, h, d); B(fr, w / 2 - 0.01f, h / 2, 0, 0.02f, h, d);
                    B(fr, 0, h - 0.01f, 0, w, 0.02f, d); B(fr, 0, 0.05f, 0, w - 0.04f, 0.1f, d);
                    if (two) B(fr, 0, h / 2, 0, w - 0.04f, h - 0.1f, 0.01f); else B(fr, 0, h / 2, -d / 2 + 0.005f, w - 0.04f, h, 0.01f);
                    float step = (h - 0.12f) / n, bh = Mathf.Min(0.26f, step - 0.06f);
                    for (int k = 0; k < n; k++)
                    {
                        float y = 0.1f + k * step;
                        if (k > 0) B(fr, 0, y, 0, w - 0.04f, 0.02f, d - 0.02f);
                        // 책: 칸마다 폭·높이·색·앞뒤 깊이가 다른 묶음(한 묶음 = 같은 판형 책 여러 권, 고정 난수). 가끔 빈자리.
                        foreach (int side in two ? new[] { 1, -1 } : new[] { 0 })
                        {
                            var rng = new System.Random(variant * 7919 + k * 131 + side * 17 + (two ? 3 : 0));
                            float x = -w / 2 + 0.03f, end = w / 2 - 0.03f, depth = two ? d / 2 - 0.08f : d - 0.1f, zc0 = two ? side * d / 4 : 0.02f;
                            while (end - x > 0.04f)
                            {
                                float rw = Mathf.Min(BookRunW[rng.Next(BookRunW.Length)], end - x);
                                if (rng.NextDouble() < BookGap) { x += rw * 0.5f; continue; }
                                float hh = bh * BookH[rng.Next(BookH.Length)], dz = (float)rng.NextDouble() * 0.03f * (two ? side : 1);
                                B(SBooks + rng.Next(4), x + rw / 2, y + 0.01f + hh / 2, zc0 + dz, rw - 0.006f, hh, depth - 0.03f);
                                x += rw;
                            }
                        }
                    }
                    foot = new Vector2(w, d); break;
                }
                case "lab_bench":
                {
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h");
                    B(SDark, 0, h - 0.02f, 0, w, 0.04f, d); B(SLight, 0, 0.1f + (h - 0.14f) / 2, 0, w - 0.06f, h - 0.14f, d - 0.06f); B(SDark, 0, 0.05f, 0, w - 0.1f, 0.1f, d - 0.1f);
                    foot = new Vector2(w, d); break;
                }
                case "stool":
                {
                    float w = M(name, "w"), h = M(name, "h");
                    B(SDark, 0, h - 0.03f, 0, w, 0.06f, w); B(SMetal, 0, (h - 0.06f) / 2, 0, 0.05f, h - 0.06f, 0.05f); B(SMetal, 0, 0.015f, 0, w * 0.9f, 0.03f, w * 0.9f);
                    foot = new Vector2(w, w); break;
                }
                case "sofa":
                {
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h"), sh = M(name, "seat_h");
                    B(SFabric, 0, sh / 2, 0.1f, w - 0.36f, sh, d - 0.2f); B(SFabric, 0, h / 2, -d / 2 + 0.1f, w, h, 0.2f);
                    B(SFabric, -(w / 2 - 0.09f), 0.3f, 0.1f, 0.18f, 0.6f, d - 0.2f); B(SFabric, w / 2 - 0.09f, 0.3f, 0.1f, 0.18f, 0.6f, d - 0.2f);
                    foot = new Vector2(w, d); break;
                }
                case "low_table":
                case "reading_table":
                {
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h");
                    B(SWood, 0, h - 0.02f, 0, w, 0.04f, d);
                    if (name == "low_table") B(SMetal, 0, (h - 0.04f) / 2, 0, w - 0.1f, h - 0.04f, d - 0.1f);
                    else { B(SMetal, -(w / 2 - 0.06f), (h - 0.04f) / 2, 0, 0.04f, h - 0.04f, d - 0.1f); B(SMetal, w / 2 - 0.06f, (h - 0.04f) / 2, 0, 0.04f, h - 0.04f, d - 0.1f); }
                    foot = new Vector2(w, d); break;
                }
                case "gym_machine":
                {
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h");
                    B(SDark, 0, 0.1f, 0, w, 0.2f, d); B(SFabric, 0, 0.205f, -0.1f, w - 0.2f, 0.01f, d - 0.5f);
                    B(SMetal, -(w / 2 - 0.04f), h / 2, d / 2 - 0.12f, 0.05f, h, 0.05f); B(SMetal, w / 2 - 0.04f, h / 2, d / 2 - 0.12f, 0.05f, h, 0.05f);
                    B(SDark, 0, h, d / 2 - 0.15f, w, 0.08f, 0.3f);
                    foot = new Vector2(w, d); break;
                }
                case "work_table":
                {
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h");
                    B(SWood, 0, h - 0.025f, 0, w, 0.05f, d);
                    foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) B(SMetal, sx * (w / 2 - 0.06f), (h - 0.05f) / 2, sz * (d / 2 - 0.06f), 0.05f, h - 0.05f, 0.05f);
                    B(SMetal, 0, 0.2f, 0, w - 0.16f, 0.02f, d - 0.16f);
                    foot = new Vector2(w, d); break;
                }
                case "tool_wall":
                {
                    // 공구벽(타공판) + 아래 공구 캐비닛. 뒤(−z)가 벽
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h"), bh = M(name, "board_h");
                    B(SMetal, 0, h / 2, 0, w, h, d); B(SDark, 0, h + 0.01f, 0, w + 0.02f, 0.02f, d + 0.02f);
                    B(SLight, 0, h + 0.15f + bh / 2, -d / 2 + 0.015f, w, bh, 0.03f);
                    for (int i = 0; i < 6; i++) B(SDark, -w / 2 + w * (i + 0.5f) / 6, h + 0.15f + bh * (i % 2 == 0 ? 0.62f : 0.38f), -d / 2 + 0.05f, 0.05f, bh * (i % 3 == 0 ? 0.35f : 0.22f), 0.04f);
                    foot = new Vector2(w, d); break;
                }
                case "cooking_island":
                {
                    // 조리대: 몸체 + 스테인리스 상판 + 싱크(어두운 판) + 화구 4개 + 수전
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h");
                    B(SLight, 0, (h - 0.04f) / 2 + 0.05f, 0, w - 0.04f, h - 0.14f, d - 0.04f); B(SDark, 0, 0.05f, 0, w - 0.1f, 0.1f, d - 0.1f);
                    B(SMetal, 0, h - 0.02f, 0, w, 0.04f, d);
                    B(SDark, -w / 4, h + 0.003f, 0, 0.6f, 0.006f, 0.42f); B(SMetal, -w / 4, h + 0.15f, -d / 2 + 0.12f, 0.04f, 0.3f, 0.04f);
                    foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) B(SDark, w / 4 + sx * 0.17f, h + 0.008f, sz * 0.17f, 0.22f, 0.016f, 0.22f);
                    foot = new Vector2(w, d); break;
                }
                case "hospital_bed":
                {
                    // 실습용 병상: 길이가 z, 머리(−z)가 벽 쪽. 침대 위 커튼 레일(ㄷ자)과 모아 둔 커튼
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h"), ry = M(name, "rail_y"), m = M(name, "curtain_margin");
                    B(SMetal, 0, h - 0.17f, 0, w, 0.06f, d); B(SLight, 0, h - 0.07f, 0, w - 0.04f, 0.14f, d - 0.04f); B(SLight, 0, h + 0.04f, -d / 2 + 0.25f, w * 0.6f, 0.08f, 0.35f);
                    B(SLight, 0, (h + 0.45f) / 2, -d / 2 + 0.02f, w, h + 0.45f, 0.04f); B(SLight, 0, (h + 0.15f) / 2, d / 2 - 0.02f, w, h + 0.15f, 0.04f);
                    foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) B(SMetal, sx * (w / 2 - 0.05f), (h - 0.2f) / 2, sz * (d / 2 - 0.08f), 0.04f, h - 0.2f, 0.04f);
                    float rx = w / 2 + m, rz0 = -d / 2, rz1 = d / 2 + m;
                    B(SMetal, -rx, ry, (rz0 + rz1) / 2, 0.03f, 0.03f, rz1 - rz0); B(SMetal, rx, ry, (rz0 + rz1) / 2, 0.03f, 0.03f, rz1 - rz0); B(SMetal, 0, ry, rz1, 2 * rx, 0.03f, 0.03f);
                    B(SFabric, -rx, (ry + 0.6f) / 2, rz0 + 0.12f, 0.06f, ry - 0.6f, 0.22f); B(SFabric, rx, (ry + 0.6f) / 2, rz0 + 0.12f, 0.06f, ry - 0.6f, 0.22f);
                    foot = new Vector2(2 * rx + 0.04f, rz1 - rz0 + 0.04f); break;
                }
                case "fume_hood":
                {
                    // 흄후드 상자: 아래 캐비닛 + 작업면 + 위 후드 몸체 + 앞 새시(어두운 판). 뒤(−z)가 벽
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h");
                    B(SLight, 0, 0.45f, 0, w, 0.9f, d); B(SDark, 0, 0.92f, 0, w, 0.04f, d);
                    B(SLight, 0, (0.94f + h) / 2, -d * 0.2f, w, h - 0.94f, d * 0.6f);
                    B(SLight, -(w / 2 - 0.05f), (0.94f + h) / 2, d * 0.25f, 0.1f, h - 0.94f, d * 0.4f); B(SLight, w / 2 - 0.05f, (0.94f + h) / 2, d * 0.25f, 0.1f, h - 0.94f, d * 0.4f);
                    B(SLight, 0, h - 0.25f, d * 0.25f, w, 0.5f, d * 0.4f); B(SDark, 0, 1.35f, d * 0.44f, w - 0.2f, 0.7f, 0.02f);
                    foot = new Vector2(w, d); break;
                }
                case "drafting_table":
                {
                    // 제도대: 기울어진 판(앞이 낮음) + 다리 두 쌍
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h"), tilt = M(name, "tilt_deg");
                    p.Add(new Part(SLight, new Vector3(0, h, 0), new Vector3(w, 0.03f, d), -tilt));
                    B(SDark, 0, h - d / 2 * Mathf.Sin(tilt * Mathf.Deg2Rad) - 0.02f, d / 2 - 0.02f, w, 0.03f, 0.03f);
                    foreach (float sx in new[] { -1f, 1f }) { B(SMetal, sx * (w / 2 - 0.05f), (h - 0.1f) / 2, 0, 0.05f, h - 0.1f, 0.05f); B(SMetal, sx * (w / 2 - 0.05f), 0.02f, 0, 0.06f, 0.04f, d * 0.8f); }
                    foot = new Vector2(w, d); break;
                }
                case "car_lift":
                {
                    // 2주식 정비 리프트 상자: 기둥 2개, 위 보, 바닥판, 받침팔 4개
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h");
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        B(SDark, sx * (w / 2 - 0.2f), 0.01f, 0, 0.6f, 0.02f, 0.6f); B(SMetal, sx * (w / 2 - 0.2f), h / 2, 0, 0.3f, h, 0.35f);
                        foreach (float sz in new[] { -1f, 1f }) B(SDark, sx * (w / 2 - 0.65f), 0.22f, sz * d / 4, 0.7f, 0.08f, 0.12f);
                    }
                    B(SMetal, 0, h - 0.1f, 0, w, 0.2f, 0.25f);
                    foot = new Vector2(w, d); break;
                }
                case "shelf_rack":
                {
                    float w = M(name, "w"), d = M(name, "d"), h = M(name, "h"); int n = (int)M(name, "shelves");
                    foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) B(SMetal, sx * (w / 2 - 0.02f), h / 2, sz * (d / 2 - 0.02f), 0.04f, h, 0.04f);
                    for (int k = 0; k < n; k++)
                    {
                        float y = 0.1f + k * (h - 0.15f) / (n - 1); B(SMetal, 0, y, 0, w, 0.02f, d);
                        if (k < n - 1) for (int j = 0; j < 2; j++) B(j == 0 ? SWood : SLight, -w / 4 + j * w / 2, y + 0.16f, 0, w * 0.4f, 0.3f, d * 0.8f);
                    }
                    foot = new Vector2(w, d); break;
                }
                default: foot = Vector2.zero; break;
            }
            return p;
        }

        static float[] BookRunW => Cfg["modules"]["stack"]["book_run_w"].Select(x => (float)x).ToArray();
        static float[] BookH => Cfg["modules"]["stack"]["book_h_frac"].Select(x => (float)x).ToArray();
        static float BookGap => (float)Cfg["modules"]["stack"]["book_gap_chance"];

        static void Emit(MeshBuilder mb, string module, Vector3 pos, Quaternion rot, int variant = 0)
        {
            foreach (var part in Module(module, out _, variant)) mb.Box(part.sub, pos + rot * part.c, part.size, part.tilt != 0 ? rot * Quaternion.Euler(part.tilt, 0, 0) : rot);
        }

        /// <summary>Shared/Furniture/Furniture_Modules.asset: 모듈마다 원형 메시(원점 = 발자국 가운데 바닥).</summary>
        public static void WriteModules()
        {
            _cfg = null; _mats = null;
            ProjectPaths.EnsureFolder(Dir);
            var bundle = BuildingGenerator.LoadOrCreateBundle(ModulesAsset);
            var meshes = new List<Mesh>(); var tmp = new GameObject("__furniture_modules");
            foreach (var n in ModuleNames) { var mb = new MeshBuilder(Subs); Emit(mb, n, Vector3.zero, Quaternion.identity); meshes.Add(mb.ToMesh("Furniture_" + n)); }
            BuildingGenerator.ReplaceMeshes(bundle, meshes, tmp);
            Object.DestroyImmediate(tmp);
            Materials();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ 방 배치

        /// <summary>방 한 칸의 좌표계: a = 복도 방향(L.u), t = 복도 벽에서 바깥벽 쪽(side·L.v). 원점 = 방 안쪽 모서리.</summary>
        class Frame
        {
            public Vector2 O, A, T; public float La, Dt, doorA;
            public Vector2 W(float a, float t) => O + A * a + T * t;
        }

        static Frame RoomFrame(InteriorGenerator.Layout L, InteriorGenerator.Cfg c, Room r, Stats st)
        {
            float vw = L.vc + r.side * c.corridor / 2, t0 = c.partition / 2 + 0.03f;
            Vector2 T = L.v * r.side;
            float Ext(Vector2 p, Vector2 dir, float max)
            {
                float s = 0; while (s < max && Polygon2D.Contains(L.inner, p + dir * (s + 0.05f))) s += 0.05f;
                return s;
            }
            void Why(string k) => st.why[k] = st.why.TryGetValue(k, out int n) ? n + 1 : 1;
            float ua0 = r.u0 + c.partition / 2 + 0.03f, ua1 = r.u1 - c.partition / 2 - 0.03f;
            if (ua1 - ua0 < 1.5f) { Why("짧음"); return null; }
            float mid = (ua0 + ua1) / 2; Vector2 pm = L.W(mid, vw) + T * t0;
            if (!Polygon2D.Contains(L.inner, pm)) { Why("복도 벽 밖"); return null; }
            float Dm = Ext(pm, T, 40f); if (Dm < 1.5f) { Why("얕음"); return null; }
            Vector2 m = pm + T * (Dm / 2);
            ua0 = Mathf.Max(ua0, mid - Ext(m, -L.u, 80f) + 0.05f); ua1 = Mathf.Min(ua1, mid + Ext(m, L.u, 80f) - 0.05f);
            if (ua1 - ua0 < 1.5f) { Why("짧음"); return null; }
            float D = Dm;
            foreach (float uu in new[] { ua0 + 0.2f, ua1 - 0.2f })
            {
                var p = L.W(uu, vw) + T * t0;
                if (Polygon2D.Contains(L.inner, p)) D = Mathf.Min(D, Ext(p, T, 40f));
            }
            D -= 0.05f; if (D < 1.5f) { Why("얕음"); return null; }
            return new Frame { O = L.W(ua0, vw) + T * t0, A = L.u, T = T, La = ua1 - ua0, Dt = D, doorA = (r.u0 + r.u1) / 2 - ua0 };
        }

        /// <summary>
        /// 한 층의 방들에 가구와 조명을 놓는다. mb = 그 층 메시(천장 발광판을 넣음), sp = 발광판 서브메시.
        /// </summary>
        public static void Build(Transform root, InteriorGenerator.Layout L, InteriorGenerator.Layout main, InteriorGenerator.Cfg c, int fi, float y0, float ceil,
            List<Room> rooms, MeshBuilder mb, int sp, List<Mesh> meshes, string pre)
        {
            var st = Last.TryGetValue(_code ?? L.code, out var s0) ? s0 : Last[L.code] = new Stats();
            var lc = (JObject)Cfg["lights"]; float cull = (float)Cfg["lod_cull_screen_fraction"], doorClear = (float)Cfg["layout"]["door_clear_m"];
            var others = main.annexes.Where(x => x != L).Select(x => x.outline).ToList(); if (L != main) others.Add(main.outline);
            bool Free(Vector2 p)
            {
                if (!Polygon2D.Contains(L.inner, p) || Polygon2D.DistanceToEdges(L.inner, p) < 0.02f) return false;
                float u = L.U(p), v = L.V(p);
                foreach (var q in L.cores) if (u > Mathf.Min(q.near, q.far) - 0.1f && u < Mathf.Max(q.near, q.far) + 0.1f && v > q.v0 - 0.1f && v < q.v1 + 0.1f) return false;
                if (L.round != null && (p - L.round.center).magnitude < L.round.R + 0.3f) return false;
                return !others.Any(o => Polygon2D.Contains(o, p));
            }
            Transform parent = null;
            foreach (var r in rooms)
            {
                r.kind = KindOf(r.name); r.type = TypeOf(r.name, r.kind, L.floorNames[fi], out bool fromData);
                if (!string.IsNullOrEmpty(r.name)) { if (fromData) st.fromData++; else st.fromRules++; }
                var f = RoomFrame(L, c, r, st);
                st.rooms[r.type] = st.rooms.TryGetValue(r.type, out int n) ? n + 1 : 1;
                if (f == null) { if (r.type != "empty") st.typedNoFrame[r.type] = st.typedNoFrame.TryGetValue(r.type, out int q) ? q + 1 : 1; continue; }
                // 조명 1~2개 (그림자 없음) + 천장 발광판
                int nl = f.La >= (float)lc["second_light_room_length_m"] ? Mathf.Min(2, (int)lc["per_room_max"]) : 1;
                for (int k = 0; k < nl; k++)
                {
                    float a = f.La * (k + 0.5f) / nl, t = f.Dt / 2; var cp = f.W(a, t);
                    if (!Free(cp)) continue;
                    float pw = (float)lc["panel_w_m"] / 2, pd = (float)lc["panel_d_m"] / 2;
                    Vector3 P(float da, float dt) { var q = f.W(a + da, t + dt); return new Vector3(q.x, ceil, q.y); }
                    mb.Quad(sp, P(-pw, -pd), P(pw, -pd), P(pw, pd), P(-pw, pd), Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    var lg = new GameObject($"RoomLight_{pre}F{L.floorNames[fi]}_{r.side}_{r.index}_{k}"); lg.transform.SetParent(root, false);
                    lg.transform.position = new Vector3(cp.x, ceil - 0.3f, cp.y);
                    var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.range = (float)lc["range_m"]; li.intensity = (float)lc["intensity"]; li.shadows = LightShadows.None;
                    li.color = new Color(1f, 0.96f, 0.9f); li.lightmapBakeType = LightmapBakeType.Realtime;
                    st.lights++;
                }
                if (r.type == "empty") continue;

                // 배치: (모듈, a, t, 앞 방향(방 좌표 (da, dt)))
                var place = new List<(string m, float a, float t, Vector2 fwd)>();
                Plan(r.type, f, place);
                var fm = new MeshBuilder(Subs); var center = f.W(f.La / 2, f.Dt / 2); fm.origin = new Vector3(center.x, y0, center.y);
                int pieces = 0;
                foreach (var (m, a, t, fwd) in place)
                {
                    Module(m, out var foot);
                    bool alongT = Mathf.Abs(fwd.y) > 0.5f; // 앞이 t 방향이면 폭은 a 방향
                    float ha = (alongT ? foot.x : foot.y) / 2, ht = (alongT ? foot.y : foot.x) / 2;
                    if (a - ha < -0.01f || a + ha > f.La + 0.01f || t - ht < -0.01f || t + ht > f.Dt + 0.01f) { st.skipped++; continue; }
                    if (Mathf.Abs(a - f.doorA) < c.doorW / 2 + 0.45f + ha && t - ht < doorClear) { st.skipped++; continue; } // 문 앞과 문이 열리는 자리
                    bool ok = true;
                    foreach (var (da, dt) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f), (0f, 0f) }) if (!Free(f.W(a + da * ha, t + dt * ht))) { ok = false; break; }
                    if (!ok) { st.skipped++; continue; }
                    var w2 = f.W(a, t); var fw = f.A * fwd.x + f.T * fwd.y;
                    Emit(fm, m, new Vector3(w2.x, y0, w2.y), Quaternion.LookRotation(new Vector3(fw.x, 0, fw.y), Vector3.up), (m == "stack" || m == "bookcase") ? (pieces * 7 + r.index) % 3 : 0);
                    pieces++;
                }
                if (pieces == 0) continue;
                if (parent == null) { parent = root.Find(pre + "Furniture") ?? new GameObject(pre + "Furniture").transform; parent.SetParent(root, false); }
                var mesh = fm.ToMesh($"{L.code}_Furn_{pre}F{L.floorNames[fi]}_{(r.side > 0 ? "p" : "n")}{r.index}"); meshes.Add(mesh);
                var go = new GameObject($"Furn_F{L.floorNames[fi]}_{(r.side > 0 ? "+v" : "-v")}{r.index}_{r.type}"); go.transform.SetParent(parent, false);
                go.transform.localPosition = fm.origin;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = Materials(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                var lg2 = go.AddComponent<LODGroup>(); lg2.SetLODs(new[] { new LOD(cull, new Renderer[] { mr }) }); lg2.RecalculateBounds();
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                st.pieces += pieces; st.triangles += fm.TriangleCount;
                // 캡처 시점(종류마다 건물에서 처음 방)
                if (!Views.Any(v => v.code == L.code && v.type == r.type))
                {
                    Vector2 eye, look;
                    if (r.type == "stacks") { float pa = Lay("stacks", "pitch_m"); eye = f.W(Mathf.Min(f.La / 2, 0.8f + pa / 2), 0.35f); look = f.T + f.A * 0.15f; }
                    else { eye = f.W(f.La - 0.6f, Mathf.Max(0.5f, f.Dt * 0.7f)); look = -f.A + f.T * -0.15f; }
                    Views.Add(new View { code = L.code, type = r.type, room = $"{L.floorNames[fi]}층 {r.name}", eye = new Vector3(eye.x, y0 + 1.6f, eye.y), look = new Vector3(look.x, -0.12f, look.y).normalized });
                }
            }
        }

        static void Grid(float from, float to, float pitch, float size, List<float> outp, int aisleEvery = 0)
        {
            // from~to 안에 pitch 간격, 블록 가운데 정렬. aisleEvery > 0이면 그만큼마다 한 칸 비움
            int n = Mathf.FloorToInt((to - from - size) / pitch + 1e-3f) + 1; if (to - from < size) return;
            float span = (n - 1) * pitch, s = from + size / 2 + (to - from - size - span) / 2;
            for (int i = 0; i < n; i++) { if (aisleEvery > 0 && (i + 1) % (aisleEvery + 1) == 0) continue; outp.Add(s + i * pitch); }
        }

        static void Plan(string type, Frame f, List<(string, float, float, Vector2)> P)
        {
            Vector2 pA = new(1, 0), nA = new(-1, 0), pT = new(0, 1), nT = new(0, -1);
            var cols = new List<float>(); var rows = new List<float>();
            switch (type)
            {
                case "lecture":
                {
                    Module("chalkboard", out var bf); Module("lecture_desk", out var df); Module("locker", out var lf);
                    P.Add(("chalkboard", bf.y / 2, f.Dt / 2, pA)); // 판 앞면이 +a(학생 쪽)
                    if (f.Dt < bf.x + 0.4f) { P.RemoveAt(P.Count - 1); P.Add(("whiteboard", bf.y / 2, f.Dt / 2, pA)); }
                    P.Add(("lectern", 1.1f, f.Dt / 2, pA));
                    float back = Lay("lecture", "back_clear_m");
                    Grid(Lay("lecture", "board_gap_m"), f.La - back - lf.y, Lay("lecture", "row_pitch_m"), df.y, rows);
                    Grid(Lay("lecture", "side_clear_m"), f.Dt - Lay("lecture", "side_clear_m"), Lay("lecture", "col_pitch_m"), df.x, cols, (int)Lay("lecture", "aisle_every"));
                    foreach (var a in rows) foreach (var t in cols) P.Add(("lecture_desk", a, t, nA)); // 학생은 −a(칠판)를 봄
                    var lk = new List<float>(); Grid(0.3f, f.Dt - 0.3f, lf.x, lf.x, lk);
                    foreach (var t in lk) P.Add(("locker", f.La - lf.y / 2, t, nA));
                    break;
                }
                case "lab":
                {
                    Module("lab_bench", out var bf); Module("stool", out var sf);
                    P.Add(("whiteboard", 0.05f, f.Dt / 2, pA));
                    Grid(Lay("lab", "front_m"), f.La - 0.8f, Lay("lab", "row_pitch_m"), bf.y + 0.9f, rows);
                    Grid(Lay("lab", "side_clear_m"), f.Dt - Lay("lab", "side_clear_m"), Lay("lab", "col_pitch_m"), bf.x, cols);
                    foreach (var a0 in rows) foreach (var t in cols)
                    {
                        float a = a0 - 0.45f; P.Add(("lab_bench", a, t, nA));
                        P.Add(("stool", a + bf.y / 2 + 0.35f, t - bf.x / 4, nA)); P.Add(("stool", a + bf.y / 2 + 0.35f, t + bf.x / 4, nA));
                    }
                    break;
                }
                case "office":
                {
                    Module("office_desk", out var df); Module("bookcase", out var kf);
                    Grid(0.6f, f.La - kf.y - 0.9f, Lay("office", "row_pitch_m"), df.y, rows);
                    Grid(Lay("office", "side_clear_m"), f.Dt - Lay("office", "side_clear_m"), Lay("office", "col_pitch_m"), df.x, cols);
                    foreach (var a in rows) foreach (var t in cols) P.Add(("office_desk", a, t, nA));
                    var bk = new List<float>(); Grid(0.3f, f.Dt - 0.3f, kf.x, kf.x, bk);
                    foreach (var t in bk) P.Add(("bookcase", f.La - kf.y / 2, t, nA));
                    break;
                }
                case "stacks":
                {
                    Module("stack", out var sf); Module("reading_table", out var rf); Module("chair", out var cf);
                    float t0 = Lay("stacks", "corridor_side_m"), zone = Lay("stacks", "reading_zone_m"), t1 = f.Dt - (f.Dt > 7f ? zone : 0.9f);
                    Grid(0.6f, f.La - 0.6f, Lay("stacks", "pitch_m"), sf.y, rows);
                    var units = new List<float>(); Grid(t0, t1, sf.x, sf.x, units);
                    foreach (var a in rows) foreach (var t in units) P.Add(("stack", a, t, pA)); // 폭(0.9)이 t 방향 → 앞 = ±a
                    if (f.Dt > 7f) { var ra = new List<float>(); Grid(0.6f, f.La - 0.6f, 2.6f, rf.x, ra); foreach (var a in ra) Reading(P, a, f.Dt - zone / 2, rf, cf); }
                    break;
                }
                case "reading":
                {
                    Module("reading_table", out var rf); Module("chair", out var cf);
                    Grid(Lay("reading", "side_clear_m"), f.La - Lay("reading", "side_clear_m"), Lay("reading", "row_pitch_m"), rf.x, rows);
                    Grid(Lay("reading", "side_clear_m"), f.Dt - Lay("reading", "side_clear_m"), Lay("reading", "col_pitch_m"), rf.y + 2 * cf.y, cols);
                    foreach (var a in rows) foreach (var t in cols) Reading(P, a, t, rf, cf);
                    break;
                }
                case "gym":
                {
                    Module("gym_machine", out var gf);
                    Grid(Lay("gym", "side_clear_m"), f.La - Lay("gym", "side_clear_m"), Lay("gym", "row_pitch_m"), gf.x, rows);
                    Grid(Lay("gym", "side_clear_m"), f.Dt - Lay("gym", "side_clear_m"), Lay("gym", "col_pitch_m"), gf.y, cols);
                    foreach (var a in rows) foreach (var t in cols) P.Add(("gym_machine", a, t, pT)); // 바깥벽(창) 쪽을 봄
                    break;
                }
                case "lab_computer":
                {
                    // PC실: 앞 화이트보드, PC 책상 열(학생은 −a를 봄)
                    Module("pc_desk", out var df);
                    P.Add(("whiteboard", 0.05f, f.Dt / 2, pA));
                    Grid(Lay(type, "board_gap_m"), f.La - Lay(type, "back_clear_m"), Lay(type, "row_pitch_m"), df.y, rows);
                    Grid(Lay(type, "side_clear_m"), f.Dt - Lay(type, "side_clear_m"), Lay(type, "col_pitch_m"), df.x, cols, (int)Lay(type, "aisle_every"));
                    foreach (var a in rows) foreach (var t in cols) P.Add(("pc_desk", a, t, nA));
                    break;
                }
                case "lab_design":
                case "lab_maker":
                {
                    // 큰 작업대 + 양쪽 의자(스툴). 메이커실은 뒤 벽에 공구벽
                    Module("work_table", out var wf); Module("tool_wall", out var tf);
                    bool maker = type == "lab_maker"; float end = f.La - (maker ? tf.y + 0.9f : 0.6f);
                    if (!maker) P.Add(("whiteboard", 0.05f, f.Dt / 2, pA));
                    Grid(Lay(type, "front_m"), end, Lay(type, "row_pitch_m"), wf.y + 1.0f, rows);
                    Grid(Lay(type, "side_clear_m"), f.Dt - Lay(type, "side_clear_m"), Lay(type, "col_pitch_m"), wf.x, cols);
                    foreach (var a in rows) foreach (var t in cols)
                    {
                        P.Add(("work_table", a, t, nA));
                        foreach (float s in new[] { -1f, 1f }) foreach (float k in new[] { -0.25f, 0.25f }) P.Add(("stool", a + s * (wf.y / 2 + 0.3f), t + k * wf.x, s > 0 ? nA : pA));
                    }
                    if (maker) { var tw = new List<float>(); Grid(0.4f, f.Dt - 0.4f, tf.x + 0.2f, tf.x, tw); foreach (var t in tw) P.Add(("tool_wall", f.La - tf.y / 2, t, nA)); }
                    break;
                }
                case "lab_cooking":
                {
                    Module("cooking_island", out var cf);
                    P.Add(("whiteboard", 0.05f, f.Dt / 2, pA));
                    Grid(Lay(type, "front_m"), f.La - 0.6f, Lay(type, "row_pitch_m"), cf.y + 1.0f, rows);
                    Grid(Lay(type, "side_clear_m"), f.Dt - Lay(type, "side_clear_m"), Lay(type, "col_pitch_m"), cf.x, cols);
                    foreach (var a in rows) foreach (var t in cols) P.Add(("cooking_island", a, t, nA));
                    break;
                }
                case "lab_nursing":
                {
                    // 병상: 머리를 바깥벽(창) 쪽에, 방이 깊으면 복도 벽 쪽에도 한 줄
                    Module("hospital_bed", out var bf);
                    Grid(0.4f, f.La - 0.4f, Lay(type, "bed_pitch_m"), bf.x, rows);
                    foreach (var a in rows) P.Add(("hospital_bed", a, f.Dt - bf.y / 2 - 0.02f, nT));
                    if (f.Dt >= 2 * bf.y + Lay(type, "aisle_m")) foreach (var a in rows) P.Add(("hospital_bed", a, bf.y / 2 + 0.02f, pT));
                    break;
                }
                case "lab_chemistry":
                {
                    // 실험대 + 스툴, 뒤 벽에 흄후드
                    Module("lab_bench", out var bf); Module("fume_hood", out var hf);
                    P.Add(("whiteboard", 0.05f, f.Dt / 2, pA));
                    Grid(Lay("lab", "front_m"), f.La - hf.y - 1.0f, Lay("lab", "row_pitch_m"), bf.y + 0.9f, rows);
                    Grid(Lay("lab", "side_clear_m"), f.Dt - Lay("lab", "side_clear_m"), Lay("lab", "col_pitch_m"), bf.x, cols);
                    foreach (var a0 in rows) foreach (var t in cols)
                    {
                        float a = a0 - 0.45f; P.Add(("lab_bench", a, t, nA));
                        P.Add(("stool", a + bf.y / 2 + 0.35f, t - bf.x / 4, nA)); P.Add(("stool", a + bf.y / 2 + 0.35f, t + bf.x / 4, nA));
                    }
                    var hw = new List<float>(); Grid(0.4f, f.Dt - 0.4f, hf.x + 0.3f, hf.x, hw); foreach (var t in hw) P.Add(("fume_hood", f.La - hf.y / 2, t, nA));
                    break;
                }
                case "lab_drafting":
                {
                    Module("drafting_table", out var df); Module("stool", out var sf);
                    P.Add(("whiteboard", 0.05f, f.Dt / 2, pA));
                    Grid(Lay(type, "front_m"), f.La - 0.6f, Lay(type, "row_pitch_m"), df.y + 0.7f, rows);
                    Grid(Lay(type, "side_clear_m"), f.Dt - Lay(type, "side_clear_m"), Lay(type, "col_pitch_m"), df.x, cols);
                    foreach (var a0 in rows) foreach (var t in cols) { float a = a0 - 0.35f; P.Add(("drafting_table", a, t, nA)); P.Add(("stool", a + df.y / 2 + 0.35f, t, nA)); }
                    break;
                }
                case "lab_automotive":
                {
                    // 정비 리프트(폭이 t 방향) + 뒤 벽 공구벽
                    Module("car_lift", out var lf); Module("tool_wall", out var tf);
                    Grid(Lay(type, "front_m"), f.La - tf.y - 1.0f, Lay(type, "row_pitch_m"), lf.y + 2.0f, rows);
                    Grid(Lay(type, "side_clear_m"), f.Dt - Lay(type, "side_clear_m"), Lay(type, "col_pitch_m"), lf.x, cols);
                    foreach (var a in rows) foreach (var t in cols) P.Add(("car_lift", a, t, nA));
                    var tw = new List<float>(); Grid(0.4f, f.Dt - 0.4f, tf.x + 0.2f, tf.x, tw); foreach (var t in tw) P.Add(("tool_wall", f.La - tf.y / 2, t, nA));
                    break;
                }
                case "storage":
                {
                    Module("shelf_rack", out var rf);
                    Grid(0.6f, f.La - 0.6f, Lay(type, "pitch_m"), rf.y, rows);
                    Grid(0.6f, f.Dt - 0.6f, rf.x, rf.x, cols);
                    foreach (var a in rows) foreach (var t in cols) P.Add(("shelf_rack", a, t, pA));
                    break;
                }
                case "cafe":
                case "lounge":
                {
                    Module("sofa", out var sf); Module("low_table", out var tf);
                    Grid(0.5f, f.La - 0.5f, Lay("lounge", "pitch_m"), sf.x, rows);
                    float tc = f.Dt / 2;
                    foreach (var a in rows)
                    {
                        P.Add(("sofa", a, tc - tf.y / 2 - 0.45f - sf.y / 2, pT)); P.Add(("sofa", a, tc + tf.y / 2 + 0.45f + sf.y / 2, nT)); P.Add(("low_table", a, tc, pT));
                    }
                    break;
                }
            }
        }

        /// <summary>열람 책상 하나(폭이 a 방향)와 양쪽 의자 2개씩.</summary>
        static void Reading(List<(string, float, float, Vector2)> P, float a, float t, Vector2 rf, Vector2 cf)
        {
            P.Add(("reading_table", a, t, new Vector2(0, 1)));
            foreach (float s in new[] { -1f, 1f })
                foreach (float k in new[] { -0.25f, 0.25f })
                    P.Add(("chair", a + rf.x * k, t + s * (rf.y / 2 + cf.y / 2 - 0.05f), new Vector2(0, -s)));
        }
    }
}
