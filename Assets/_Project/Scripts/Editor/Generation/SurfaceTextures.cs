using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// CC0 표면 텍스처(ambientCG, `Shared/Textures/`, 출처는 LICENSES.md)를 재질 종류별로 그레이박스 재질에 붙인다.
    /// 색은 텍스처 원색을 쓰지 않는다: 텍스처 평균색(선형)에 채널별 배율을 곱해 평균이 지정 색(팔레트·그레이박스 대표색)과 같아지게 틴트한다.
    /// UV는 미터 단위라 타일링 = 1 / 텍스처 한 장이 덮는 크기(`Data/texture_defaults.json`, 추정(임시)).
    /// </summary>
    public static class SurfaceTextures
    {
        public const string Dir = "Assets/_Project/Shared/Textures";
        public const string ConfigPath = "Assets/_Project/Data/texture_defaults.json";

        /// <summary>source = 받은 색 이미지, color = 거기서 만든 밝기(무채색) 이미지. 색상은 틴트(지정 색)로만 준다.</summary>
        public class Kind { public string kind, asset; public float size, sizeY; public float normal; public float? smooth; public float contrast = 1f; public string source, color, normalMap; }

        static Dictionary<string, Kind> _kinds; static JObject _cfg;
        static readonly Dictionary<string, Color> _mean = new();

        static JObject Cfg => _cfg ??= JObject.Parse(File.ReadAllText(ConfigPath));

        public static Dictionary<string, Kind> Kinds
        {
            get
            {
                if (_kinds != null) return _kinds;
                _kinds = new Dictionary<string, Kind>();
                foreach (var p in (JObject)Cfg["kinds"])
                {
                    var o = (JObject)p.Value; string a = (string)o["asset"]; float ct = (float?)o["contrast"] ?? 1f;
                    string lum = ct < 0.999f ? $"{Dir}/{a}/{a}_1K_Luminance_c{Mathf.RoundToInt(ct * 100)}.png" : $"{Dir}/{a}/{a}_1K_Luminance.png";
                    _kinds[p.Key] = new Kind
                    {
                        kind = p.Key, asset = a, size = (float)o["size_m"], sizeY = (float?)o["size_y_m"] ?? (float)o["size_m"], normal = (float?)o["normal_strength"] ?? 1f, smooth = (float?)o["smoothness"], contrast = ct,
                        source = $"{Dir}/{a}/{a}_1K-JPG_Color.jpg", color = lum, normalMap = $"{Dir}/{a}/{a}_1K-JPG_NormalGL.jpg",
                    };
                }
                return _kinds;
            }
        }

        /// <summary>그레이박스 재질 이름 → 재질 종류 (없으면 null).</summary>
        public static string ForGreybox(string name) => (string)Cfg["greybox"]?[name];

        /// <summary>입면 구역의 material 글 → 재질 종류. 키워드가 없으면 facade_default_kind(25단계, 도장 콘크리트 추정).</summary>
        public static string ForFacade(string material)
        {
            if (!string.IsNullOrEmpty(material))
                foreach (var r in (JArray)Cfg["facade_keywords"])
                    if (material.Contains((string)r["contains"])) return (string)r["kind"];
            return (string)Cfg["facade_default_kind"];
        }

        public const string FacadeMaterialsPath = "Assets/_Project/Data/facade_materials.json";
        static Dictionary<string, (string kind, string status, string material)> _fm; static bool _fmRead;

        /// <summary>P0 자료의 재질 이름 → 텍스처 종류. curtain_wall(유리 벽)은 뒤 벽이 거의 안 보이므로 격자 프레임 재질(accents frame, 없으면 metal_panel). 모르는 이름은 null.</summary>
        static string MapP0(string mat, JToken face)
        {
            switch (mat)
            {
                case "exposed_concrete": return "concrete";
                case "painted_concrete": case "tile": case "brick": case "stone": case "metal_panel": return mat;
                case "curtain_wall":
                    var fr = face?["accents"]?.FirstOrDefault(x => (string)x["part"] == "frame");
                    var fm = fr == null ? null : MapP0((string)fr["material"], null);
                    return fm ?? "metal_panel";
                default: return null; // glass_block 등: 텍스처 없음 → 기본값
            }
        }

        /// <summary>
        /// P0 면별 재질 자료(Data/facade_materials.json, 50474dd): 건물 코드 + 면(N/E/S/W) → (텍스처 종류, 관측/추정, 자료의 재질 이름). 자료·면이 없으면 null.
        /// </summary>
        public static (string kind, string status, string material)? FaceData(string building, string face)
        {
            if (!_fmRead)
            {
                _fmRead = true;
                if (File.Exists(FacadeMaterialsPath))
                {
                    _fm = new Dictionary<string, (string, string, string)>();
                    foreach (var f in (JArray)JObject.Parse(File.ReadAllText(FacadeMaterialsPath))["faces"])
                    {
                        string mat = (string)f["material"];
                        _fm[$"{f["code"]}/{f["face"]}"] = (MapP0(mat, f), (string)f["status"], mat);
                    }
                }
            }
            if (_fm == null || face == null || !_fm.TryGetValue($"{building}/{face}", out var v) || v.kind == null) return null;
            return v;
        }

        /// <summary>바깥 법선(평면 x = 동, y = 북) → 가장 가까운 방위 N/E/S/W.</summary>
        public static string Compass(Vector2 outward)
        {
            if (Mathf.Abs(outward.x) > Mathf.Abs(outward.y)) return outward.x > 0 ? "E" : "W";
            return outward.y > 0 ? "N" : "S";
        }

        /// <summary>벽 재질 종류: P0 면별 자료 → 입면 구역 material 글의 키워드 → 기본값(도장 콘크리트, 추정).</summary>
        public static string ForWall(string building, string face, string material) => FaceData(building, face)?.kind ?? ForFacade(material);

        /// <summary>재질 종류의 실제 색(texture_defaults.json real_color_srgb, 추정(임시)). 바닥(그레이박스 경로)에만 쓴다. 없으면 null.</summary>
        public static Color? RealColor(string kind)
        {
            var hex = kind == null ? null : (string)Cfg["kinds"]?[kind]?["real_color_srgb"];
            return hex != null && ColorUtility.TryParseHtmlString(hex, out var c) ? c : (Color?)null;
        }

        /// <summary>모든 종류의 밝기 이미지를 만들고 가져오기 설정(1K, 압축)을 맞춘다. 아직 어느 재질도 쓰지 않는 종류(예: 타일·벽돌)도 같은 설정이 되게.</summary>
        public static void PrepareAll()
        {
            foreach (var k in Kinds.Values) if (EnsureLuminance(k)) { Import(k.color, false); Import(k.normalMap, true); }
        }

        public static void Reset() { _kinds = null; _cfg = null; _mean.Clear(); _fm = null; _fmRead = false; }

        /// <summary>재질에 텍스처를 붙이고 평균색이 color가 되게 틴트한다. kind가 null이면 텍스처를 떼고 단색으로 둔다.</summary>
        public static void Apply(Material mat, string kind, Color color)
        {
            if (kind == null || !Kinds.TryGetValue(kind, out var k) || !EnsureLuminance(k))
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
                if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
                mat.mainTexture = null; mat.DisableKeyword("_NORMALMAP");
                return;
            }
            var albedo = Import(k.color, false); var nrm = Import(k.normalMap, true);
            Vector2 tiling = new Vector2(1f / k.size, 1f / k.sizeY);
            mat.SetTexture("_BaseMap", albedo); mat.mainTexture = albedo;
            mat.SetTextureScale("_BaseMap", tiling); mat.mainTextureScale = tiling;
            if (nrm != null) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", k.normal); mat.EnableKeyword("_NORMALMAP"); }
            if (k.smooth is float sm && mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", sm);
            var tint = Tint(k, color);
            mat.SetColor("_BaseColor", tint); mat.color = tint;
        }

        /// <summary>평균이 color가 되는 틴트(감마 공간 Color로 돌려줌; 셰이더에서 선형으로 바뀐 뒤 텍스처 선형값과 곱해진다).</summary>
        public static Color Tint(Kind k, Color color)
        {
            var m = Mean(k);
            var c = color.linear;
            var t = new Color(c.r / Mathf.Max(m.r, 1e-3f), c.g / Mathf.Max(m.g, 1e-3f), c.b / Mathf.Max(m.b, 1e-3f), 1f);
            return t.gamma;
        }

        /// <summary>색 텍스처의 선형 평균색 (파일을 직접 읽어 계산, 4픽셀마다 표본).</summary>
        public static Color Mean(Kind k)
        {
            if (_mean.TryGetValue(k.kind, out var c)) return c;
            EnsureLuminance(k);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            tex.LoadImage(File.ReadAllBytes(k.color));
            var px = tex.GetPixels32(); double r = 0, g = 0, b = 0; int n = 0;
            for (int i = 0; i < px.Length; i += 4)
            {
                r += Mathf.GammaToLinearSpace(px[i].r / 255f); g += Mathf.GammaToLinearSpace(px[i].g / 255f); b += Mathf.GammaToLinearSpace(px[i].b / 255f); n++;
            }
            Object.DestroyImmediate(tex);
            return _mean[k.kind] = new Color((float)(r / n), (float)(g / n), (float)(b / n), 1f);
        }

        /// <summary>받은 색 이미지에서 밝기만 남긴 무채색 이미지를 만든다(없을 때만, 같은 입력이면 같은 결과). 텍스처 원래 색상이 남지 않게 하려는 것.</summary>
        public static bool EnsureLuminance(Kind k)
        {
            if (File.Exists(k.color)) return true;
            if (!File.Exists(k.source)) return false;
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            src.LoadImage(File.ReadAllBytes(k.source));
            var px = src.GetPixels32(); var lin = new float[px.Length]; double sum = 0;
            for (int i = 0; i < px.Length; i++)
            {
                lin[i] = 0.2126f * Mathf.GammaToLinearSpace(px[i].r / 255f) + 0.7152f * Mathf.GammaToLinearSpace(px[i].g / 255f) + 0.0722f * Mathf.GammaToLinearSpace(px[i].b / 255f);
                sum += lin[i];
            }
            // 25단계: contrast < 1이면 평균 쪽으로 눌러 얼룩·점무늬를 약하게(평균은 그대로)
            float mean = (float)(sum / px.Length);
            for (int i = 0; i < px.Length; i++)
            {
                float l = mean + (lin[i] - mean) * k.contrast;
                byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Max(0, l)) * 255f), 0, 255);
                px[i] = new Color32(g, g, g, 255);
            }
            var dst = new Texture2D(src.width, src.height, TextureFormat.RGB24, false, false);
            dst.SetPixels32(px); File.WriteAllBytes(k.color, dst.EncodeToPNG());
            Object.DestroyImmediate(src); Object.DestroyImmediate(dst);
            AssetDatabase.ImportAsset(k.color);
            return true;
        }

        static Texture2D Import(string path, bool normal)
        {
            if (!File.Exists(path)) return null;
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = false;
                void Set<T>(T cur, T want, System.Action<T> set) { if (!EqualityComparer<T>.Default.Equals(cur, want)) { set(want); dirty = true; } }
                Set(ti.textureType, normal ? TextureImporterType.NormalMap : TextureImporterType.Default, v => ti.textureType = v);
                Set(ti.sRGBTexture, !normal, v => ti.sRGBTexture = v);
                Set(ti.maxTextureSize, 1024, v => ti.maxTextureSize = v);
                Set(ti.mipmapEnabled, true, v => ti.mipmapEnabled = v);
                Set(ti.anisoLevel, 4, v => ti.anisoLevel = v);
                Set(ti.wrapMode, TextureWrapMode.Repeat, v => ti.wrapMode = v);
                Set(ti.textureCompression, TextureImporterCompression.Compressed, v => ti.textureCompression = v);
                Set(ti.isReadable, false, v => ti.isReadable = v);
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
