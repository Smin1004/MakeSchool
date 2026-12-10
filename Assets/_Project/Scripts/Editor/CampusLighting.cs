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
            return Lightmapping.Bake();
        }

        public static void EnablePost(Camera c)
        {
            var d = c.GetComponent<UniversalAdditionalCameraData>() ?? c.gameObject.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = true;
        }
    }
}
