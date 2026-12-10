using System.IO;
using MakeSchool.Lighting;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MakeSchool.EditorTools
{
    /// <summary>
    /// 씬 조명: 태양(SunController), Procedural Skybox, 하늘 기반 주변광, 후처리 볼륨(Neutral 톤매핑 + 고정 노출 + 화이트 밸런스).
    /// 베이크 GI는 쓰지 않는다(실시간 직사광 + 하늘 주변광 + 렌더러의 SSAO). 환경광과 Reflection Probe만 굽는다(BakeEnvironment).
    /// 값은 Data/lighting_defaults.json(추정(임시)).
    /// </summary>
    public static class CampusLighting
    {
        public const string Dir = ProjectPaths.Root + "/Shared/Lighting";
        public const string SkyPath = Dir + "/Sky_Procedural.mat";
        public const string ProfilePath = Dir + "/Campus_PostFX.asset";
        public const string SettingsPath = Dir + "/Campus_Lighting.lighting";
        public const string ConfigPath = ProjectPaths.Data + "/lighting_defaults.json";
        public const string ProbeRoot = "[Lighting]";

        public static JObject Cfg() => JObject.Parse(File.ReadAllText(ConfigPath));
        static Color Srgb(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.grey;

        public static Material Sky()
        {
            ProjectPaths.EnsureFolder(Dir);
            var m = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if (m == null) { m = new Material(Shader.Find("Skybox/Procedural")) { name = "Sky_Procedural" }; AssetDatabase.CreateAsset(m, SkyPath); }
            // 아래 반구 색 = 지면 반사(바운스) 근사. 베이크 GI가 없어 그늘진 벽이 하늘 주변광만 받는 것을 보완
            m.SetColor("_GroundColor", Srgb((string)Cfg()["sky_ground_color_srgb"]));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// 24단계 정적 구름층(추정): 타일 노이즈 텍스처(고정 난수 값 노이즈 fBm, 편집기에서 생성) + 큰 원판 메시 + MakeSchool/CloudLayer 재질을 go에 붙인다.
        /// </summary>
        public static void SetupClouds(GameObject go)
        {
            ProjectPaths.EnsureFolder(Dir);
            var cfg = Cfg();
            string texPath = Dir + "/CloudNoise.png", meshPath = Dir + "/CloudDisc.asset", matPath = Dir + "/CloudLayer.mat";
            if (!File.Exists(texPath))
            {
                const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, false, true); var px = new Color32[N * N];
                float Hash(int x, int y, int p) { x = ((x % p) + p) % p; y = ((y % p) + p) % p; uint h = (uint)(x * 374761393 + y * 668265263 + p * 982451653); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
                float Val(float x, float y, int p) { int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                    return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, p), Hash(ix + 1, iy, p), fx), Mathf.Lerp(Hash(ix, iy + 1, p), Hash(ix + 1, iy + 1, p), fx), fy); }
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float v = 0, a = 0.5f, sum = 0; int p = 6;
                        for (int o = 0; o < 5; o++, a *= 0.5f, p *= 2) { v += a * Val(x * p / (float)N, y * p / (float)N, p); sum += a; }
                        byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(v / sum * 255), 0, 255); px[y * N + x] = new Color32(b, b, b, 255);
                    }
                t.SetPixels32(px); File.WriteAllBytes(texPath, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(texPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(texPath); ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true; ti.SaveAndReimport();
            }
            float R = (float)cfg["cloud_radius_m"];
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "CloudDisc" }; const int rings = 16, seg = 48;
                var v = new System.Collections.Generic.List<Vector3> { Vector3.zero }; var tri = new System.Collections.Generic.List<int>();
                for (int r = 1; r <= rings; r++) for (int s = 0; s < seg; s++) { float a = s * Mathf.PI * 2 / seg, rr = R * r / rings; v.Add(new Vector3(Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr)); }
                int I(int r, int s) => r == 0 ? 0 : 1 + (r - 1) * seg + (s % seg);
                for (int s = 0; s < seg; s++) tri.AddRange(new[] { 0, I(1, s), I(1, s + 1) });
                for (int r = 1; r < rings; r++) for (int s = 0; s < seg; s++) tri.AddRange(new[] { I(r, s), I(r + 1, s), I(r + 1, s + 1), I(r, s), I(r + 1, s + 1), I(r, s + 1) });
                mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("MakeSchool/CloudLayer")) { name = "CloudLayer" }; AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_Noise", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetFloat("_Radius", R); mat.SetFloat("_Cover", (float)cfg["cloud_cover"]); mat.SetFloat("_Opacity", (float)cfg["cloud_opacity"]);
            EditorUtility.SetDirty(mat);
            go.transform.SetPositionAndRotation(new Vector3(0, (float)cfg["cloud_height_m"], 0), Quaternion.identity);
            var mf = go.GetComponent<MeshFilter>(); if (mf == null) mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>(); if (mr == null) mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>톤매핑(Neutral) + 고정 노출(post exposure) + 화이트 밸런스. 블룸·비네팅·모션 블러는 넣지 않는다.</summary>
        public static VolumeProfile Profile()
        {
            ProjectPaths.EnsureFolder(Dir);
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, ProfilePath); }
            if (!p.TryGet<Tonemapping>(out var tm)) { tm = p.Add<Tonemapping>(); AssetDatabase.AddObjectToAsset(tm, p); }
            var cfg = Cfg();
            tm.mode.overrideState = true; tm.mode.value = (string)cfg["tonemapping"] == "ACES" ? TonemappingMode.ACES : TonemappingMode.Neutral;
            if (!p.TryGet<ColorAdjustments>(out var ca)) { ca = p.Add<ColorAdjustments>(); AssetDatabase.AddObjectToAsset(ca, p); }
            ca.postExposure.overrideState = true; ca.postExposure.value = (float)cfg["post_exposure_ev"];
            if (!p.TryGet<WhiteBalance>(out var wb)) { wb = p.Add<WhiteBalance>(); AssetDatabase.AddObjectToAsset(wb, p); }
            wb.temperature.overrideState = true; wb.temperature.value = (float)cfg["white_balance_temperature"];
            EditorUtility.SetDirty(ca); EditorUtility.SetDirty(wb); EditorUtility.SetDirty(p);
            return p;
        }

        /// <summary>씬의 태양을 프리셋으로 돌리고 하늘 주변광을 다시 계산한다.</summary>
        public static void SetSun(SunController.Preset p)
        {
            var s = Object.FindFirstObjectByType<SunController>();
            if (s == null) return;
            s.SetPreset(p);
            DynamicGI.UpdateEnvironment();
            Fog();
        }

        /// <summary>
        /// 먼 거리 안개(약하게): 지수 제곱 안개(가까이는 거의 없고 수 km에서 짙어짐), 밀도는 설정값. 색 = 지금 하늘의 지평선 바로 위 색(후처리 전 선형 값을 8방위에서 렌더해 평균).
        /// 원경 고리의 먼 끝이 하늘과 같은 색으로 녹아 지형 끝·하늘 아래 반구가 보이지 않게 한다. 캠퍼스 안(500 m 안)은 2% 이하.
        /// </summary>
        public static Color Fog()
        {
            var cfg = Cfg();
            var go = new GameObject("~SkySample") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(16, 16, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var tex = new Texture2D(16, 16, TextureFormat.RGBAHalf, false, true);
            var sum = Color.black;
            try
            {
                var c = go.AddComponent<Camera>();
                c.clearFlags = CameraClearFlags.Skybox; c.cullingMask = 0; c.fieldOfView = 4f; c.allowHDR = true; c.targetTexture = rt;
                var d = go.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = false;
                for (int a = 0; a < 8; a++)
                {
                    go.transform.rotation = Quaternion.Euler(-(float)cfg["fog_sample_elevation_deg"], a * 45f, 0);
                    c.Render();
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 16, 16), 0, 0); tex.Apply();
                    RenderTexture.active = prev;
                    sum += tex.GetPixel(8, 8) / 8f;
                }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt); }
            sum.a = 1;
            RenderSettings.fog = true;
            RenderSettings.fogMode = (string)cfg["fog_mode"] switch { "Exponential" => FogMode.Exponential, "Linear" => FogMode.Linear, _ => FogMode.ExponentialSquared };
            RenderSettings.fogDensity = (float)cfg["fog_density"];
            if (cfg["fog_start_m"] != null) { RenderSettings.fogStartDistance = (float)cfg["fog_start_m"]; RenderSettings.fogEndDistance = (float)cfg["fog_end_m"]; }
            RenderSettings.fogColor = sum.gamma; // 선형 색공간: fogColor는 감마 값으로 받아 선형으로 바꿔 씀
            return sum;
        }

        /// <summary>GI를 끈 조명 설정(환경광과 Reflection Probe만 굽는다).</summary>
        public static LightingSettings Settings()
        {
            ProjectPaths.EnsureFolder(Dir);
            var s = AssetDatabase.LoadAssetAtPath<LightingSettings>(SettingsPath);
            if (s == null) { s = new LightingSettings { name = "Campus_Lighting" }; AssetDatabase.CreateAsset(s, SettingsPath); }
            s.bakedGI = false; s.realtimeGI = false;
            EditorUtility.SetDirty(s);
            return s;
        }

        /// <summary>[Lighting] 아래 Reflection Probe를 설정 목록과 같게 맞춘다(눈높이 3 m 아래 지면 기준은 surface(x, z)).</summary>
        public static void Probes(GameObject root, System.Func<float, float, float> surface)
        {
            var cfg = Cfg(); var box = (JArray)cfg["reflection_probe_box_m"]; int res = (int)cfg["reflection_probe_resolution"];
            var want = new System.Collections.Generic.HashSet<string>();
            foreach (var j in (JArray)cfg["reflection_probes"])
            {
                string n = "ReflectionProbe_" + (string)j["name"]; want.Add(n);
                var t = root.transform.Find(n); var go = t != null ? t.gameObject : new GameObject(n);
                go.transform.SetParent(root.transform, false);
                float x = (float)j["x"], z = (float)j["z"];
                go.transform.position = new Vector3(x, surface(x, z) + 3f, z);
                var rp = go.TryGetComponent<ReflectionProbe>(out var c) ? c : go.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Baked; rp.resolution = res; rp.hdr = true;
                rp.size = new Vector3((float)box[0], (float)box[1], (float)box[2]); rp.boxProjection = false; rp.blendDistance = 5f;
            }
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                if (!want.Contains(root.transform.GetChild(i).name)) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
        }

        /// <summary>열린 씬의 환경광(하늘 → 주변광·기본 반사)과 Reflection Probe를 굽는다. 라이트맵은 만들지 않는다.</summary>
        public static bool BakeEnvironment()
        {
            Lightmapping.lightingSettings = Settings();
            DynamicGI.UpdateEnvironment();
            Fog();
            return Lightmapping.Bake();
        }

        public static void EnablePost(Camera c)
        {
            var d = c.GetComponent<UniversalAdditionalCameraData>() ?? c.gameObject.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = true;
        }
    }
}
