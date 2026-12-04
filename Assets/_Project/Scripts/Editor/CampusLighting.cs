using MakeSchool.Lighting;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MakeSchool.EditorTools
{
    /// <summary>
    /// 씬 조명: 태양(SunController), Procedural Skybox, 하늘 기반 주변광, 후처리 볼륨(Neutral 톤매핑만).
    /// 베이크 GI는 쓰지 않는다(실시간 직사광 + 하늘 주변광 + 렌더러의 SSAO).
    /// </summary>
    public static class CampusLighting
    {
        public const string Dir = ProjectPaths.Root + "/Shared/Lighting";
        public const string SkyPath = Dir + "/Sky_Procedural.mat";
        public const string ProfilePath = Dir + "/Campus_PostFX.asset";

        public static Material Sky()
        {
            ProjectPaths.EnsureFolder(Dir);
            var m = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if (m == null) { m = new Material(Shader.Find("Skybox/Procedural")) { name = "Sky_Procedural" }; AssetDatabase.CreateAsset(m, SkyPath); }
            return m;
        }

        /// <summary>Neutral 톤매핑만 켠 볼륨 프로필. 블룸·비네팅·모션 블러·노출 보정은 넣지 않는다.</summary>
        public static VolumeProfile Profile()
        {
            ProjectPaths.EnsureFolder(Dir);
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, ProfilePath); }
            if (!p.TryGet<Tonemapping>(out var tm)) { tm = p.Add<Tonemapping>(); AssetDatabase.AddObjectToAsset(tm, p); }
            tm.mode.overrideState = true; tm.mode.value = TonemappingMode.Neutral;
            EditorUtility.SetDirty(p);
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

        public static void EnablePost(Camera c)
        {
            var d = c.GetComponent<UniversalAdditionalCameraData>() ?? c.gameObject.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = true;
        }
    }
}
