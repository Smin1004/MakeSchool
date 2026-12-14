using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 22단계 건물명 간판(33단계: P0 f061871 자료 — 변·t_center·center_y·글자 높이·폭·한글/영문·엠블럼, 한 건물에 여럿). 자리·색 문장은 Data/signage.json,
    /// 글자는 campus_local.json의 공식 명칭(사진의 글자는 판독 불가라 비어 있음). 글자 크기·자간·두께·벽에서 띄운 거리·색 값은 추정(임시, signage_defaults.json).
    /// 글꼴은 정적 아틀라스(Shared/Signs/BuildingName_Atlas.png + .json)를 쓴다: 필요한 글자가 바뀔 때만 다시 굽고,
    /// 그 밖에는 저장된 PNG를 그대로 써서 캡처가 매번 같다. 글자는 알파 클립 Lit 사각형을 앞뒤로 겹친 얇은 입체 글자.
    /// </summary>
    public static class BuildingSigns
    {
        public const string Dir = ProjectPaths.Root + "/Shared/Signs";
        public const string AtlasPng = Dir + "/BuildingName_Atlas.png";
        public const string AtlasJson = Dir + "/BuildingName_Atlas.json";
        public const string SignageJson = ProjectPaths.Data + "/signage.json";
        public const string DefaultsJson = ProjectPaths.Data + "/signage_defaults.json";

        public class Glyph { public char ch; public int x, y, w, h; public float minX, maxX, minY, maxY, advance; }
        public class Placed { public string code, key, text, face, block, basis; public Vector3 center; public Vector3 normal; public float width, height; public Color color; }
        /// <summary>마지막 생성의 간판(캡처용). 키: 건물에 간판이 하나면 코드, 여럿이면 코드_면.</summary>
        public static readonly Dictionary<string, Placed> Last = new();
        /// <summary>생성 중인 건물의 (블록, 변) → 관측 벽 색(팔레트). 원통 = 변 −2. 간판 대비 검사용.</summary>
        public static readonly Dictionary<(string, int), Color> WallColors = new();

        static JObject _cfg;
        static JObject Cfg => _cfg ??= JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, DefaultsJson)));
        static float D(string k) => (float)Cfg[k];

        static JArray Signs()
        {
            string p = Path.Combine(ProjectPaths.RepoRoot, SignageJson);
            return File.Exists(p) ? (JArray)JObject.Parse(File.ReadAllText(p))["signs"] : new JArray();
        }

        /// <summary>간판 글자: 자료 text_ko(관측·추정)가 있으면 그것, 없으면 공식 명칭.</summary>
        public static string TextOf(JToken s, string officialName) { string ko = (string)s["text_ko"]; return string.IsNullOrEmpty(ko) ? officialName : ko; }

        /// <summary>
        /// signage.json의 간판(kind name)을 모두 LOD0·LOD1에 넣는다(33단계: 한 건물에 여럿, P0 f061871).
        /// LOD0/Signs 아래 간판마다 Sign_면(+엠블럼 Emblem_면).
        /// </summary>
        public static void Place(BuildingSpec b, Vector3 pivot, Transform lod0, List<Renderer>[] lods, List<Mesh> meshes, List<string> notes)
        {
            _cfg = null;
            foreach (var key in Last.Where(kv => kv.Value.code == b.code).Select(kv => kv.Key).ToList()) Last.Remove(key);
            var list = Signs().Where(x => (string)x["code"] == b.code && (string)x["kind"] == "name").ToList();
            if (list.Count == 0 || string.IsNullOrEmpty(b.name)) return;
            var root = new GameObject("Signs"); root.transform.SetParent(lod0, false);
            int made = 0;
            for (int i = 0; i < list.Count; i++)
            {
                string face = (string)list[i]["face"], key = list.Count == 1 ? b.code : $"{b.code}_{face}";
                string child = list.Count(x => (string)x["face"] == face) > 1 ? $"{face}{i}" : face;
                if (PlaceOne(b, list[i], key, child, pivot, lod0, root.transform, lods, meshes, notes)) made++;
            }
            if (made == 0) Object.DestroyImmediate(root);
        }

        static bool PlaceOne(BuildingSpec b, JToken s, string key, string child, Vector3 pivot, Transform lod0, Transform root, List<Renderer>[] lods, List<Mesh> meshes, List<string> notes)
        {
            string face = (string)s["face"], tag = $"간판 {face}";
            var k = b.blocks.FirstOrDefault(x => x.id == (string)s["block_id"]);
            if (k == null) { notes.Add($"{tag}: 블록 {(string)s["block_id"]} 없음 → 간판 없음"); return false; }
            string text = TextOf(s, b.name), en = (string)s["text_en"] ?? "";
            var atlas = Atlas(text + en, out var tex);
            if (atlas == null || (text + en).Any(c => c != ' ' && !atlas.ContainsKey(c))) { notes.Add($"{tag}: 글꼴 아틀라스에 글자가 없음 → 간판 없음"); return false; }

            // 크기(자료 letter_height_m·width_m, 추정). 없으면 signage_defaults
            float letterH = (float?)s["letter_height_m"] ?? D("letter_h_m");
            float? wantW = (float?)s["width_m"];
            float enRatio = D("en_height_ratio"), gapRatio = D("en_gap_ratio");
            (float w, float px) Natural(string line) { var g = line.Where(c => c != ' ').Select(c => atlas[c]).ToList(); float px = g.Max(x => x.maxY - x.minY); return (g.Sum(x => x.advance) / px, px); } // 글자 높이 1일 때 폭(자간 0)
            float Track(string line, float h, float? want) { int gaps = line.Length - 1; if (gaps <= 0) return 0; float w0 = Natural(line).w * h + line.Count(c => c == ' ') * D("space_ratio") * h; return want != null ? Mathf.Clamp((want.Value - w0) / gaps, 0, h) : D("tracking_ratio") * h; }
            float LineW(string line, float h, float tr) => Natural(line).w * h + line.Count(c => c == ' ') * D("space_ratio") * h + tr * (line.Length - 1);
            float track = Track(text, letterH, wantW), width = LineW(text, letterH, track);
            float enH = en.Length > 0 ? letterH * enRatio : 0, enTrack = en.Length > 0 ? Track(en, enH, width) : 0, enW = en.Length > 0 ? LineW(en, enH, enTrack) : 0;
            float BlockH() => letterH + (en.Length > 0 ? letterH * gapRatio + enH : 0);
            float BlockW() => Mathf.Max(width, enW);

            // 벽 면: 원통이면 그 방향의 원호. 아니면 자료 변(edge), 변이 없으면(-1) 그 방향을 가장 잘 향하는 가장 긴 변
            Vector2 F = FaceDir(face);
            System.Func<float, (Vector2 p, Vector2 n)> Surf; float halfLen; string where; int edgeKey = -2; float cx = 0; string how;
            float t = (float?)s["t_center"] ?? 0.5f; int dataEdge = (int?)s["edge"] ?? -1;
            Vector2 ea = default, ec = default, emid = default, eright = default; Vector2 cc0 = default; float R = 0, th0 = 0;
            float off = D("standoff_m");
            if (k.shape == "cylinder" || k.shape == "ring")
            {
                var o = k.Outline(); cc0 = k.radius > 0 ? k.center : Polygon2D.Centroid(o); R = k.radius > 0 ? k.radius : o.Average(q => (q - cc0).magnitude);
                th0 = Mathf.Atan2(F.y, F.x); var c0 = cc0; float r0 = R, t0 = th0;
                Surf = x => { float th = t0 + x / r0; var n = new Vector2(Mathf.Cos(th), Mathf.Sin(th)); return (c0 + n * r0, n); };
                halfLen = Mathf.PI * R / 2; where = $"원통 {face}쪽 원호(반지름 {R:0.0} m)"; how = "원호 가운데";
            }
            else
            {
                var o = k.Outline(); int best = -1; float bestLen = 0; Vector2 bn = default;
                Vector2 Out(int i) { Vector2 a = o[i], c = o[(i + 1) % o.Count]; var n = Polygon2D.OutwardNormal(a, c); if (Polygon2D.Contains(o, (a + c) / 2 + n * 0.2f)) n = -n; return n; }
                if (dataEdge >= 0 && dataEdge < o.Count)
                {
                    best = dataEdge; bn = Out(best); bestLen = (o[(best + 1) % o.Count] - o[best]).magnitude;
                    if (Vector2.Dot(bn, F) < 0.3f) notes.Add($"{tag}: 자료 변 {best}의 바깥 방향이 {face}와 다름(내적 {Vector2.Dot(bn, F):0.00}) → 자료 변 그대로");
                }
                else
                {
                    // 간판 높이까지 다른 블록이 맞붙어 가린 변은 뺀다(바깥 0.5 m 점이 그 블록 안)
                    float signTop = k.TopY - ((float?)s["top_below_wall_top_m"] ?? 0);
                    var cover = b.blocks.Where(x => x != k && x.Outline().Count >= 3 && x.TopY > signTop - letterH).Select(x => x.Outline()).ToList();
                    for (int i = 0; i < o.Count; i++)
                    {
                        Vector2 a = o[i], c = o[(i + 1) % o.Count]; var n = Out(i); float len = (c - a).magnitude;
                        if (cover.Any(x => Polygon2D.Contains(x, (a + c) / 2 + n * 0.5f))) continue;
                        if (Vector2.Dot(n, F) > Mathf.Cos(50f * Mathf.Deg2Rad) && len > bestLen) { best = i; bestLen = len; bn = n; }
                    }
                    if (best < 0) { notes.Add($"{tag}: {k.id}에 {face}쪽을 향한 벽 없음 → 간판 없음"); return false; }
                }
                ea = o[best]; ec = o[(best + 1) % o.Count]; emid = (ea + ec) / 2; eright = Right(bn); var nn = bn; var m0 = emid; var r1 = eright;
                Surf = x => (m0 + r1 * x, nn); halfLen = bestLen / 2; edgeKey = best;
                where = $"{k.id} 변 {best}({bestLen:0.0} m){(dataEdge >= 0 ? "(자료)" : $"(자료 변 없음 → {face}쪽 가장 긴 변)")}";
                cx = Vector2.Dot(Vector2.Lerp(ea, ec, t) - emid, eright); how = $"t_center {t}";
            }
            // 벽 폭(양 끝 여유 포함)에 안 들어가면 letter_h_min_m까지 줄인다(키우지는 않음)
            float fitW = 2 * halfLen - 0.4f - 2 * D("end_margin_m");
            if (BlockW() > fitW)
            {
                float k2 = Mathf.Min(1f, Mathf.Max(D("letter_h_min_m") / letterH, fitW / BlockW()));
                letterH *= k2; track *= k2; width *= k2; enH *= k2; enTrack *= k2; enW *= k2;
                notes.Add($"{tag}: 벽 폭에 맞춰 글자 높이 {letterH:0.00} m로 줄임");
            }
            if (BlockW() > 2 * halfLen - 0.4f) { notes.Add($"{tag}: 글자 폭 {BlockW():0.0} m가 벽({2 * halfLen:0.0} m)보다 넓음 → 간판 없음"); return false; }
            // 글자 줄이 벽 끝을 넘으면 안으로 민다
            float lim = Mathf.Max(0, halfLen - 0.2f - BlockW() / 2);
            if (Mathf.Abs(cx) > lim) { how += $" → 벽 끝을 넘어 {Mathf.Sign(cx) * lim:0.00} m로 밀어 넣음"; cx = Mathf.Sign(cx) * lim; }

            // 세로: 자료 center_y(한글 줄 가운데). 없으면 윗끝에서 내려온 거리
            float top = k.TopY - ((float?)s["top_below_wall_top_m"] ?? 0);
            float koC = (float?)s["center_y"] ?? top - letterH / 2;
            string vhow = s["center_y"] != null ? $"center_y {koC:0.00}" : $"윗끝 {k.TopY:0.0}에서 {top - k.TopY:0.0}";
            // 33단계: 창·커튼월 띠에 걸치면 그 사이 벽면(창 위·아래 여유 window_margin_m)에 맞게 글자를 줄이고 띠 안으로 옮긴다
            var band = FreeBand(lod0, pivot, k, edgeKey, ea, ec, emid, eright, cc0, R, th0, cx - BlockW() / 2 - 0.1f, cx + BlockW() / 2 + 0.1f, koC - letterH / 2 - (BlockH() - letterH) / 2);
            if (band.hit)
            {
                float m = D("window_margin_m"), room = band.hi - band.lo - 2 * m, bh = BlockH();
                if (bh > room)
                {
                    float k3 = room / bh;
                    if (letterH * k3 < D("window_fit_min_m")) notes.Add($"{tag}: 창 사이 벽 {band.hi - band.lo:0.00} m가 좁아 글자를 {D("window_fit_min_m")} m 밑으로 못 줄임 → 창 띠에 걸침");
                    else
                    {
                        letterH *= k3; track *= k3; width *= k3; enH *= k3; enTrack *= k3; enW *= k3;
                        vhow += $" → 창 띠 사이 벽(Y {band.lo:0.00}~{band.hi:0.00})에 맞춰 글자 높이 {letterH:0.00} m";
                    }
                }
                // 블록(한글+영문) 전체를 띠 안에 둔다
                float blockTop = koC + letterH / 2, blockBot = blockTop - BlockH();
                float lo2 = band.lo + m, hi2 = band.hi - m, shift = 0;
                if (blockTop > hi2) shift = hi2 - blockTop; else if (blockBot < lo2) shift = lo2 - blockBot;
                if (BlockH() <= hi2 - lo2 + 1e-3f && Mathf.Abs(shift) > 1e-3f) { koC += shift; vhow += $", 가운데 {shift:+0.00;-0.00} m 옮김"; }
            }

            var col = ColorOf((string)s["color"], out string colWhy);
            // 23·32단계: 글자와 그 벽(관측 팔레트 색)의 명도 대비가 낮으면 대비가 큰 쪽(추정)
            // 33단계: 관측 입면 색이 없는 변은 그레이박스 기본 벽 색(GreyboxMaterials.Wall)과 견줌(누리관 탑 면: 흰 글자가 밝은 기본 벽에 묻힘)
            bool wallKnown = WallColors.TryGetValue((k.id, edgeKey), out var wc);
            if (!wallKnown) { wc = GreyboxMaterials.Wall.color; colWhy += $" / 이 변은 관측 벽 색이 없어 기본 벽 #{ColorUtility.ToHtmlStringRGB(wc)}과 견줌"; }
            {
                float ratio = Contrast(col, wc);
                if (ratio < D("min_contrast_ratio"))
                {
                    var lm = FacadeConfig.Hex((string)Cfg["low_contrast_color"]);
                    var dk = Cfg["high_contrast_dark"] != null ? FacadeConfig.Hex((string)Cfg["high_contrast_dark"]) : lm;
                    var pick = Contrast(dk, wc) > Contrast(lm, wc) ? dk : lm;
                    // 둘 다 기준에 못 미치면 관측 색의 밝음·어두움 쪽을 지킨다(작은 대비 차이로 관측과 반대 색이 되지 않게)
                    if (Mathf.Max(Contrast(dk, wc), Contrast(lm, wc)) < D("min_contrast_ratio"))
                        pick = Contrast(col, Color.black) > Contrast(col, Color.white) ? lm : dk;
                    colWhy += $" → 벽 #{ColorUtility.ToHtmlStringRGB(wc)}과 대비 {ratio:0.0}:1 < {D("min_contrast_ratio")}:1이라 #{ColorUtility.ToHtmlStringRGB(pick)}(추정, 대비 {Contrast(pick, wc):0.0}:1)";
                    col = pick;
                }
            }
            // 엠블럼 자리(자료 문장 "지름 약 D m", "t 약 T"; 곧은 벽만). 글자 줄과 0.2 m 떼고, 벽 끝에 막히면 글자 줄을 반대쪽으로 민다
            string em = (string)s["emblem"] ?? "", emNote = "";
            var dm = System.Text.RegularExpressions.Regex.Match(em, @"지름 약 ([0-9.]+)"); var tm = System.Text.RegularExpressions.Regex.Match(em, @"t 약 ([0-9.]+)");
            bool hasEm = dm.Success && edgeKey >= 0; float r = 0, ex = 0;
            if (hasEm)
            {
                r = float.Parse(dm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) / 2;
                ex = tm.Success ? Vector2.Dot(Vector2.Lerp(ea, ec, float.Parse(tm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)) - emid, eright) : cx - BlockW() / 2 - r - 0.3f;
                bool left = ex < cx;
                float tl = cx - BlockW() / 2, tr2 = cx + BlockW() / 2;
                if (left && ex + r > tl - 0.2f) ex = tl - 0.2f - r; else if (!left && ex - r < tr2 + 0.2f) ex = tr2 + 0.2f + r;
                float exC = Mathf.Clamp(ex, -halfLen + 0.1f + r, halfLen - 0.1f - r), push = exC - ex; ex = exC;
                if (Mathf.Abs(push) > 1e-3f)
                {
                    float ncx = Mathf.Clamp(cx + push, -lim, lim);
                    how += $", 엠블럼이 벽 끝에 막혀 글자 줄을 {ncx - cx:+0.00;-0.00} m 옮김"; cx = ncx;
                }
            }
            var mesh = new Mesh { name = $"{b.code}_Sign_{child}" }; var V = new List<Vector3>(); var N = new List<Vector3>(); var UV = new List<Vector2>(); var T = new List<int>();
            int layers = Mathf.Max(1, (int)D("layers")); float thick = D("thickness_m");
            void Line(string line, float h, float tr, float lineW, float centerY)
            {
                float px = Natural(line).px, sc = h / px, pen = cx - lineW / 2;
                var gl = line.Where(c => c != ' ').Select(c => atlas[c]).ToList();
                float baseY = centerY + h / 2 - gl.Max(g => g.maxY) * sc;
                foreach (char ch in line)
                {
                    if (ch == ' ') { pen += D("space_ratio") * h + tr; continue; }
                    var g = atlas[ch];
                    float x0 = pen + g.minX * sc, x1 = pen + g.maxX * sc, y0 = baseY + g.minY * sc, y1 = baseY + g.maxY * sc;
                    var (pa, na) = Surf(x0); var (pb, nb) = Surf(x1); var (pm, nm) = Surf((x0 + x1) / 2);
                    for (int l = 0; l < layers; l++)
                    {
                        float d = off + (layers == 1 ? 0 : thick * l / (layers - 1));
                        Vector3 W(Vector2 p, Vector2 n, float y) => new Vector3(p.x + n.x * d, y, p.y + n.y * d) - pivot;
                        int v0 = V.Count;
                        V.Add(W(pa, na, y0)); V.Add(W(pa, na, y1)); V.Add(W(pb, nb, y1)); V.Add(W(pb, nb, y0));
                        for (int q = 0; q < 4; q++) N.Add(new Vector3(nm.x, 0, nm.y));
                        float u0 = g.x / (float)tex.width, u1 = (g.x + g.w) / (float)tex.width, w0 = g.y / (float)tex.height, w1 = (g.y + g.h) / (float)tex.height;
                        UV.Add(new Vector2(u0, w0)); UV.Add(new Vector2(u0, w1)); UV.Add(new Vector2(u1, w1)); UV.Add(new Vector2(u1, w0));
                        T.AddRange(new[] { v0, v0 + 1, v0 + 2, v0, v0 + 2, v0 + 3 });
                    }
                    pen += g.advance * sc + tr;
                }
            }
            Line(text, letterH, track, width, koC);
            float enC = koC - letterH / 2 - letterH * gapRatio - enH / 2;
            if (en.Length > 0) Line(en, enH, enTrack, enW, enC);
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV); mesh.SetTriangles(T, 0); mesh.RecalculateBounds(); meshes.Add(mesh);
            var go = new GameObject($"Sign_{child}"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Material(col, tex);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            lods[0].Add(mr); if (lods.Length > 1) lods[1].Add(mr);

            if (hasEm)
            {
                float ey = koC + letterH / 2 - BlockH() / 2;
                var mb = new MeshBuilder(2) { origin = pivot };
                void Disc(int sub, float rad, float d)
                {
                    const int seg = 40; var (pc, nc) = Surf(ex); var n3 = new Vector3(nc.x, 0, nc.y);
                    for (int q = 0; q < seg; q++)
                    {
                        float a0 = q * Mathf.PI * 2 / seg, a1 = (q + 1) * Mathf.PI * 2 / seg;
                        Vector3 P(float a) { var (pp, _) = Surf(ex + rad * Mathf.Cos(a)); return new Vector3(pp.x, ey + rad * Mathf.Sin(a), pp.y) + n3 * d; }
                        mb.Tri(sub, new Vector3(pc.x, ey, pc.y) + n3 * d, P(a1), P(a0), n3, Vector2.zero, Vector2.zero, Vector2.zero);
                    }
                }
                Disc(0, r, off); Disc(1, r * D("emblem_inner_ratio"), off + 0.02f);
                var emesh = mb.ToMesh($"{b.code}_Emblem_{child}"); meshes.Add(emesh);
                var eg = new GameObject($"Emblem_{child}"); eg.transform.SetParent(root, false);
                eg.AddComponent<MeshFilter>().sharedMesh = emesh;
                var er = eg.AddComponent<MeshRenderer>(); er.sharedMaterials = new[] { SolidMaterial(FacadeConfig.Hex((string)Cfg["emblem_ring_color"])), SolidMaterial(FacadeConfig.Hex((string)Cfg["emblem_disc_color"])) };
                GameObjectUtility.SetStaticEditorFlags(eg, StaticEditorFlags.BatchingStatic);
                lods[0].Add(er); if (lods.Length > 1) lods[1].Add(er);
                emNote = $" / 엠블럼: \"{em}\" → 지름 {2 * r:0.0} m, 가로 {ex:0.00}, 남색 테두리 {(string)Cfg["emblem_ring_color"]}·흰 원판 {(string)Cfg["emblem_disc_color"]}(색값·문양 없음은 추정)";
            }

            var (cp, cn) = Surf(cx);
            string tconf = (string)s["text_ko_conf"] ?? (string)s["text_conf"] ?? "";
            string basis = $"글자 '{text}'{(en.Length > 0 ? $" / '{en}'" : "")}({(string.IsNullOrEmpty((string)s["text_ko"]) ? "공식 명칭" : tconf)}) / 자리: {where}, 가로 {how}, 세로 {vhow}(자료 {(string)s["position_conf"] ?? (string)s["height_conf"]})"
                + $" / 글자 높이 {letterH:0.00} m(자료 {(float?)s["letter_height_m"]}, {(string)s["size_conf"]}), 폭 {width:0.0} m(자료 {wantW}), 자간 {track:0.00} m{(en.Length > 0 ? $", 영문 높이 {enH:0.00} m(한글의 {enRatio}, 추정)" : "")}·두께 {thick} m·벽에서 {off} m는 추정 / 색 {colWhy}{emNote}";
            Last[key] = new Placed { code = b.code, key = key, text = text, face = face, block = k.id, basis = basis, center = new Vector3(cp.x, koC + letterH / 2 - BlockH() / 2, cp.y), normal = new Vector3(cn.x, 0, cn.y), width = BlockW(), height = BlockH(), color = col };
            notes.Add($"{tag}: " + basis);
            return true;
        }

        /// <summary>
        /// 간판 가로 범위(벽 좌표 x0~x1)에 걸친 창·커튼월·유리문 모듈을 피한 벽 세로 구간 중 y(간판 가운데)를 품거나 가장 가까운 것.
        /// hit = 그 가로 범위에 창이 하나라도 있음. 모듈 Y는 LOD0 좌표 + pivot(= 월드 Y).
        /// </summary>
        static (bool hit, float lo, float hi) FreeBand(Transform lod0, Vector3 pivot, BlockSpec k, int edgeKey, Vector2 ea, Vector2 ec, Vector2 emid, Vector2 eright, Vector2 cc, float R, float th0, float x0, float x1, float y)
        {
            var spans = new List<(float lo, float hi)>();
            foreach (var fm in lod0.GetComponentsInChildren<MakeSchool.Buildings.FacadeModule>(true))
            {
                if (fm.blockId != k.id || fm.edge != edgeKey || !(fm.kind == "window" || fm.kind == "curtain" || fm.kind == "door_glass")) continue;
                float m0, m1;
                if (edgeKey >= 0)
                {
                    var dir = (ec - ea).normalized;
                    float a = Vector2.Dot(ea + dir * fm.s - emid, eright), c = Vector2.Dot(ea + dir * (fm.s + fm.width) - emid, eright);
                    m0 = Mathf.Min(a, c); m1 = Mathf.Max(a, c);
                }
                else
                {
                    var wp = lod0.InverseTransformPoint(fm.transform.position) + pivot; var v = new Vector2(wp.x, wp.z) - cc;
                    float dth = Mathf.DeltaAngle(th0 * Mathf.Rad2Deg, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    m0 = R * dth - fm.width; m1 = R * dth + fm.width;
                }
                if (m1 < x0 || m0 > x1) continue;
                float yb = lod0.InverseTransformPoint(fm.transform.position).y + pivot.y;
                spans.Add((yb, yb + fm.height));
            }
            if (spans.Count == 0) return (false, k.BottomY, k.TopY);
            var free = new List<(float lo, float hi)> { (k.BottomY, k.TopY) };
            foreach (var sp in spans)
                free = free.SelectMany(f => sp.hi <= f.lo || sp.lo >= f.hi ? new[] { f } : new (float lo, float hi)[] { (f.lo, sp.lo), (sp.hi, f.hi) }).Where(f => f.hi - f.lo > 0.05f).ToList();
            if (free.Count == 0) return (true, y, y);
            var pick = free.OrderBy(f => y >= f.lo && y <= f.hi ? 0 : Mathf.Min(Mathf.Abs(y - f.lo), Mathf.Abs(y - f.hi))).ThenByDescending(f => f.lo).First();
            return (true, pick.lo, pick.hi);
        }

        static Vector2 FaceDir(string f) => f switch { "N" or "북쪽" => new Vector2(0, 1), "S" or "남쪽" => new Vector2(0, -1), "E" or "동쪽" => new Vector2(1, 0), "W" or "서쪽" => new Vector2(-1, 0), _ => new Vector2(0, 1) };
        /// <summary>바깥 법선 n인 벽을 밖에서 볼 때 오른쪽.</summary>
        public static Vector2 Right(Vector2 n) => new Vector2(-n.y, n.x);

        /// <summary>위치 문장 → (방위 낱말, 방식). 방식: end(그 방위 끝), quarter(그 방위로 4분의 1), center, quarter_right/quarter_left(방위 없이 "가운데보다 오른쪽/왼쪽").</summary>
        public static (string dir, string mode) ParsePosition(string pos)
        {
            pos ??= "";
            var hits = new[] { "북쪽", "동쪽", "남쪽", "서쪽" }.Select(w => (w, i: pos.IndexOf(w))).Where(h => h.i >= 0).OrderBy(h => h.i).ToList();
            if (hits.Count > 0)
            {
                var (w, i) = hits[0]; string after = System.Text.RegularExpressions.Regex.Replace(pos.Substring(i + w.Length), @"^[)\s]*(\([^)]*\))?\s*", "");
                if (after.StartsWith("끝")) return (w, "end");
                if (after.StartsWith("블록")) return (null, "center");
                return (w, "quarter");
            }
            if (pos.Contains("오른쪽")) return (null, "quarter_right");
            if (pos.Contains("왼쪽")) return (null, "quarter_left");
            return (null, "center");
        }

        /// <summary>색 문장에서 글자 색: "글자"가 든 첫 마디에서 color_words 순서대로 처음 맞는 낱말(추정 색값).</summary>
        public static Color ColorOf(string text, out string why)
        {
            text ??= "";
            var seg = text.Split(',').FirstOrDefault(x => x.Contains("글자")) ?? text;
            foreach (var cw in Cfg["color_words"])
                if (seg.Contains((string)cw[0])) { why = $"\"{seg.Trim()}\" → '{(string)cw[0]}' {(string)cw[1]}(추정)"; return FacadeConfig.Hex((string)cw[1]); }
            why = $"\"{text}\"에서 글자 색 낱말 없음 → 기본 {(string)Cfg["default_color"]}(추정)"; return FacadeConfig.Hex((string)Cfg["default_color"]);
        }

        /// <summary>WCAG 상대 명도 대비(1~21).</summary>
        public static float Contrast(Color a, Color b)
        {
            float L(Color c) => 0.2126f * c.linear.r + 0.7152f * c.linear.g + 0.0722f * c.linear.b;
            float x = L(a), y = L(b); return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }

        /// <summary>엠블럼 같은 무늬 없는 판(불투명 Lit).</summary>
        static Material SolidMaterial(Color c)
        {
            ProjectPaths.EnsureFolder(Dir);
            string path = $"{Dir}/Sign_Solid_{ColorUtility.ToHtmlStringRGB(c)}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.color = c; if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        static Material Material(Color c, Texture2D tex)
        {
            ProjectPaths.EnsureFolder(Dir);
            string path = $"{Dir}/Sign_{ColorUtility.ToHtmlStringRGB(c)}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex); m.mainTexture = tex; m.SetColor("_BaseColor", c); m.color = c;
            m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
            m.enableInstancing = true; EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ 정적 글꼴 아틀라스

        /// <summary>
        /// 저장된 아틀라스에 필요한 글자가 다 있으면 그대로 쓰고, 없으면 signage.json 모든 건물 이름 + 이 글자로 다시 굽는다.
        /// 굽기: 내장 동적 글꼴(LegacyRuntime, 한글은 OS 대체 글꼴)의 글자를 한 번 그려 PNG로 저장(글리프 사각형·치수는 .json).
        /// </summary>
        public static Dictionary<char, Glyph> Atlas(string need, out Texture2D tex)
        {
            tex = null;
            string jp = Path.Combine(ProjectPaths.RepoRoot, AtlasJson);
            if (File.Exists(jp) && File.Exists(Path.Combine(ProjectPaths.RepoRoot, AtlasPng)))
            {
                var j = JObject.Parse(File.ReadAllText(jp));
                var gl = j["glyphs"].ToObject<List<Glyph>>().ToDictionary(g => g.ch);
                if (need.All(gl.ContainsKey) && (int)j["size"] == (int)D("atlas_px")) { tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPng); if (tex != null) return gl; }
            }
            var names = new HashSet<char>(need);
            // 모든 간판 건물의 공식 명칭을 한 번에 굽는다(건물마다 다시 구우면 앞 건물의 UV가 어긋남)
            var campus = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.CampusJson)));
            var codes = new HashSet<string>(Signs().Select(x => (string)x["code"]));
            foreach (var b in campus["buildings"]) if (codes.Contains((string)b["code"])) foreach (char c in (string)b["name"] ?? "") names.Add(c);
            foreach (var sg in Signs()) foreach (char c in ((string)sg["text_ko"] ?? "") + ((string)sg["text_en"] ?? "")) names.Add(c); // 33단계: 자료 글자(학교 이름·영문)
            string chars = new string(names.Where(c => !char.IsWhiteSpace(c)).OrderBy(c => c).ToArray());
            var res = Bake(chars, (int)D("atlas_px"));
            if (res == null) return null;
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPng);
            return res;
        }

        static Dictionary<char, Glyph> Bake(string chars, int size)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            font.RequestCharactersInTexture(chars, size, FontStyle.Normal);
            var infos = new Dictionary<char, CharacterInfo>();
            foreach (char c in chars) if (font.GetCharacterInfo(c, out var ci, size, FontStyle.Normal) && ci.glyphWidth > 0) infos[c] = ci;
            if (infos.Count == 0) return null;
            var src = font.material.mainTexture;
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var full = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, true); full.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); full.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            // 글자 덮임 값이 든 채널(보통 알파)
            var px = full.GetPixels(); bool useA = px.Max(p => p.a) > 0.5f && px.Min(p => p.a) < 0.1f;

            int pad = 4, cell = size + 2 * pad, cols = Mathf.CeilToInt(Mathf.Sqrt(infos.Count)), rows = Mathf.CeilToInt(infos.Count / (float)cols);
            int W = Mathf.NextPowerOfTwo(cols * cell), H = Mathf.NextPowerOfTwo(rows * cell);
            var outp = new Color32[W * H]; for (int i = 0; i < outp.Length; i++) outp[i] = new Color32(255, 255, 255, 0);
            var glyphs = new List<Glyph>(); int idx = 0;
            foreach (var (c, ci) in infos.OrderBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value)))
            {
                int gw = ci.maxX - ci.minX, gh = ci.maxY - ci.minY, ox = (idx % cols) * cell + pad, oy = (idx / cols) * cell + pad; idx++;
                for (int y = 0; y < gh; y++)
                    for (int x = 0; x < gw; x++)
                    {
                        float u = (x + 0.5f) / gw, v = (y + 0.5f) / gh;
                        var uv = Vector2.Lerp(Vector2.Lerp(ci.uvBottomLeft, ci.uvBottomRight, u), Vector2.Lerp(ci.uvTopLeft, ci.uvTopRight, u), v);
                        var p = full.GetPixelBilinear(uv.x, uv.y); float a = useA ? p.a : p.r;
                        outp[(oy + y) * W + ox + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255));
                    }
                glyphs.Add(new Glyph { ch = c, x = ox, y = oy, w = gw, h = gh, minX = ci.minX, maxX = ci.maxX, minY = ci.minY, maxY = ci.maxY, advance = ci.advance });
            }
            Object.DestroyImmediate(full);
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false); t.SetPixels32(outp); t.Apply();
            ProjectPaths.EnsureFolder(Dir);
            File.WriteAllBytes(Path.Combine(ProjectPaths.RepoRoot, AtlasPng), t.EncodeToPNG()); Object.DestroyImmediate(t);
            var j = new JObject
            {
                ["note"] = "22단계 건물명 간판 정적 아틀라스. 내장 동적 글꼴(LegacyRuntime.ttf, 한글은 OS 대체 글꼴)로 한 번 그려 저장. 글자가 바뀔 때만 다시 굽는다(BuildingSigns.Atlas).",
                ["size"] = size, ["chars"] = chars, ["glyphs"] = JArray.FromObject(glyphs)
            };
            File.WriteAllText(Path.Combine(ProjectPaths.RepoRoot, AtlasJson), j.ToString());
            AssetDatabase.ImportAsset(AtlasPng, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(AtlasPng);
            ti.textureType = TextureImporterType.Default; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = true; ti.sRGBTexture = true;
            ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Trilinear; ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport();
            AssetDatabase.ImportAsset(AtlasJson);
            return glyphs.ToDictionary(g => g.ch);
        }
    }
}
