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
    /// 22단계 건물명 간판. 자리(블록·벽 면·윗끝에서 내려온 거리·글자 색 문장)는 Data/signage.json(P0 0b2d736, 공식 사진 관찰),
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
        public class Placed { public string code, text, face, block, basis; public Vector3 center; public Vector3 normal; public float width, height; public Color color; }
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

        /// <summary>signage.json의 건물명 간판이 있는 건물이면 간판을 LOD0·LOD1에 넣는다.</summary>
        public static void Place(BuildingSpec b, Vector3 pivot, Transform lod0, List<Renderer>[] lods, List<Mesh> meshes, List<string> notes)
        {
            _cfg = null; Last.Remove(b.code);
            var s = Signs().FirstOrDefault(x => (string)x["code"] == b.code && (string)x["kind"] == "name");
            if (s == null || string.IsNullOrEmpty(b.name)) return;
            var k = b.blocks.FirstOrDefault(x => x.id == (string)s["block_id"]);
            if (k == null) { notes.Add($"간판: 블록 {(string)s["block_id"]} 없음 → 간판 없음"); return; }
            string text = b.name, face = (string)s["face"], pos = (string)s["position"] ?? "";
            var atlas = Atlas(text, out var tex);
            if (atlas == null || text.Any(c => !atlas.ContainsKey(c))) { notes.Add("간판: 글꼴 아틀라스에 글자가 없음 → 간판 없음"); return; }

            // 글자 배치(가로 x = 보는 사람의 오른쪽, 세로 y = 위). 크기 = 글자 높이 / 이 글자들의 최대 높이(px)
            float letterH = D("letter_h_m"), px = text.Max(c => atlas[c].maxY - atlas[c].minY), sc = letterH / px, track = D("tracking_ratio") * letterH;
            float width = text.Sum(c => atlas[c].advance * sc) + track * (text.Length - 1);
            float top = k.TopY - (float)s["top_below_wall_top_m"], baseY = top - text.Max(c => atlas[c].maxY) * sc;

            // 벽 면: 원통이면 그 방향의 원호, 아니면 그 방향을 가장 잘 향하는 가장 긴 변
            Vector2 F = FaceDir(face);
            System.Func<float, (Vector2 p, Vector2 n)> Surf; float halfLen; string where; int edgeKey = -2;
            float off = D("standoff_m");
            if (k.shape == "cylinder" || k.shape == "ring")
            {
                var o = k.Outline(); var cc = k.radius > 0 ? k.center : Polygon2D.Centroid(o); float R = (k.radius > 0 ? k.radius : o.Average(q => (q - cc).magnitude));
                float th0 = Mathf.Atan2(F.y, F.x);
                Surf = x => { float th = th0 + x / R; var n = new Vector2(Mathf.Cos(th), Mathf.Sin(th)); return (cc + n * R, n); };
                halfLen = Mathf.PI * R / 2; where = $"원통 {face}쪽 원호(반지름 {R:0.0} m)";
            }
            else
            {
                var o = k.Outline(); int best = -1; float bestLen = 0; Vector2 bn = default;
                // 간판 높이까지 다른 블록이 맞붙어 가린 변은 뺀다(바깥 0.5 m 점이 그 블록 안)
                float signTop = k.TopY - (float)s["top_below_wall_top_m"];
                var cover = b.blocks.Where(x => x != k && x.Outline().Count >= 3 && x.TopY > signTop - letterH).Select(x => x.Outline()).ToList();
                for (int i = 0; i < o.Count; i++)
                {
                    Vector2 a = o[i], c = o[(i + 1) % o.Count]; var n = Polygon2D.OutwardNormal(a, c);
                    if (Polygon2D.Contains(o, (a + c) / 2 + n * 0.2f)) n = -n;
                    float len = (c - a).magnitude;
                    if (cover.Any(x => Polygon2D.Contains(x, (a + c) / 2 + n * 0.5f))) continue;
                    if (Vector2.Dot(n, F) > Mathf.Cos(50f * Mathf.Deg2Rad) && len > bestLen) { best = i; bestLen = len; bn = n; }
                }
                if (best < 0) { notes.Add($"간판: {k.id}에 {face}쪽을 향한 벽 없음 → 간판 없음"); return; }
                Vector2 e0 = o[best], e1 = o[(best + 1) % o.Count], mid = (e0 + e1) / 2;
                var right = Right(bn); var nn = bn;
                Surf = x => (mid + right * x, nn); halfLen = bestLen / 2; where = $"{k.id} 변 {best}({bestLen:0.0} m)"; edgeKey = best;
            }
            // 32단계: 글자가 벽 폭(양 끝 여유 포함)에 안 들어가면 letter_h_min_m까지 줄인다
            float fitW = 2 * halfLen - 0.4f - 2 * D("end_margin_m");
            if (width > fitW && Cfg["letter_h_min_m"] != null)
            {
                float k2 = Mathf.Max(D("letter_h_min_m") / letterH, fitW / width);
                letterH *= k2; sc *= k2; track *= k2; width *= k2; baseY = top - text.Max(c => atlas[c].maxY) * sc;
                notes.Add($"간판: 벽 폭에 맞춰 글자 높이 {letterH:0.00} m로 줄임");
            }
            if (width > 2 * halfLen - 0.4f) { notes.Add($"간판: 글자 폭 {width:0.0} m가 벽({2 * halfLen:0.0} m)보다 넓음 → 간판 없음"); return; }

            // 가로 자리: 위치 문장(관측)의 방위·끝 → 끝(여유 end_margin_m)·4분의 1·가운데 (추정)
            var (dirWord, mode) = ParsePosition(pos);
            float cx = 0; string how = "가운데";
            if (mode != "center")
            {
                var (p0, n0) = Surf(0); var rgt = Right(n0);
                float sgn = dirWord != null ? Mathf.Sign(Vector2.Dot(FaceDir(dirWord), rgt)) : mode == "quarter_right" ? 1 : -1;
                if (dirWord != null && Mathf.Abs(Vector2.Dot(FaceDir(dirWord), rgt)) < 0.3f) sgn = 0;
                float lim = halfLen - D("end_margin_m") - width / 2;
                cx = sgn * (mode == "end" ? Mathf.Max(0, lim) : Mathf.Min(halfLen / 2, Mathf.Max(0, lim)));
                how = sgn == 0 ? "가운데(방위가 면과 나란하지 않음)" : (mode == "end" ? "끝" : "4분의 1") + $" ({(dirWord ?? (sgn > 0 ? "오른쪽" : "왼쪽"))} 쪽)";
            }

            var col = ColorOf((string)s["color"], out string colWhy);
            // 23단계: 글자와 그 벽(관측 팔레트 색)의 명도 대비가 낮으면 밝은 금속 톤(추정)으로
            if (WallColors.TryGetValue((k.id, edgeKey), out var wc))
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
            if (s["color_note"] != null || ((string)s["color"] ?? "").Contains("사진에서는")) colWhy += " / 사진마다 글자·띠 색 기록이 다름: \"" + (string)s["color"] + "\"";
            var mesh = new Mesh { name = $"{b.code}_Sign" }; var V = new List<Vector3>(); var N = new List<Vector3>(); var UV = new List<Vector2>(); var T = new List<int>();
            int layers = Mathf.Max(1, (int)D("layers")); float thick = D("thickness_m");
            float pen = cx - width / 2;
            foreach (char ch in text)
            {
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
                pen += g.advance * sc + track;
            }
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetUVs(0, UV); mesh.SetTriangles(T, 0); mesh.RecalculateBounds(); meshes.Add(mesh);
            var go = new GameObject("Signs"); go.transform.SetParent(lod0, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Material(col, tex);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            lods[0].Add(mr); if (lods.Length > 1) lods[1].Add(mr);

            var (cp, cn) = Surf(cx);
            string basis = $"글자 '{text}'(공식 명칭; 사진 글자 {(int)s["char_count"]}자는 판독 불가) / 자리: {where}, 윗끝 {k.TopY:0.0}에서 {(float)s["top_below_wall_top_m"]} m 아래(관측·{(string)s["height_conf"]}), 가로 {how}(위치 문장 \"{pos}\"에서 추정)"
                + $" / 글자 높이 {letterH} m·자간·두께 {thick} m·벽에서 {off} m는 추정(임시) / 색 {colWhy} / 근거 {(string)s["source_url"]}";
            Last[b.code] = new Placed { code = b.code, text = text, face = face, block = k.id, basis = basis, center = new Vector3(cp.x, top - letterH / 2, cp.y), normal = new Vector3(cn.x, 0, cn.y), width = width, height = letterH, color = col };
            notes.Add("간판: " + basis);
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
