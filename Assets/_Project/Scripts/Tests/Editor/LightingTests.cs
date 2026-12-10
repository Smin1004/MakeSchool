using System.Linq;
using MakeSchool.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MakeSchool.Tests
{
    /// <summary>P5 조명: lighting_defaults.json 값이 볼륨·하늘·조명 설정에 들어가고, Campus_Main에 환경광·반사가 구워져 있다(라이트맵 없음).</summary>
    public class LightingTests
    {
        [Test]
        public void PostFxUsesFixedExposureWhiteBalanceAndNeutralTonemapping()
        {
            var cfg = CampusLighting.Cfg();
            var p = CampusLighting.Profile();
            Assert.IsTrue(p.TryGet<Tonemapping>(out var tm)); Assert.AreEqual(TonemappingMode.Neutral, tm.mode.value);
            Assert.IsTrue(p.TryGet<ColorAdjustments>(out var ca)); Assert.IsTrue(ca.postExposure.overrideState);
            Assert.AreEqual((float)cfg["post_exposure_ev"], ca.postExposure.value, 1e-5f);
            Assert.IsTrue(p.TryGet<WhiteBalance>(out var wb)); Assert.AreEqual((float)cfg["white_balance_temperature"], wb.temperature.value, 1e-5f);
        }

        [Test]
        public void SkyGroundColourApproximatesGroundBounce()
        {
            var cfg = CampusLighting.Cfg();
            ColorUtility.TryParseHtmlString((string)cfg["sky_ground_color_srgb"], out var want);
            var got = CampusLighting.Sky().GetColor("_GroundColor");
            for (int ch = 0; ch < 3; ch++) Assert.AreEqual(want[ch], got[ch], 1e-3f);
        }

        [Test]
        public void LightingSettingsBakeNoGlobalIllumination()
        {
            var s = CampusLighting.Settings();
            Assert.IsFalse(s.bakedGI, "라이트맵 없음"); Assert.IsFalse(s.realtimeGI);
        }

        [Test]
        public void CampusSceneHasBakedEnvironmentAndReflectionProbes()
        {
            EditorSceneManager.OpenScene(ProjectPaths.CampusScene, OpenSceneMode.Single);
            Assert.AreEqual(CampusLighting.SettingsPath, AssetDatabase.GetAssetPath(Lightmapping.lightingSettings), "GI 끈 조명 설정");
            var lda = AssetDatabase.GetAssetPath(Lightmapping.lightingDataAsset);
            StringAssert.StartsWith("Assets/_Project/Scenes/Campus_Main/", lda, "환경광이 하늘로 구워짐(내장 기본값 아님)");
            Assert.AreEqual(0, LightmapSettings.lightmaps.Length, "라이트맵 없음");
            var probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            int want = ((Newtonsoft.Json.Linq.JArray)CampusLighting.Cfg()["reflection_probes"]).Count;
            Assert.AreEqual(want, probes.Length);
            Assert.IsTrue(probes.All(p => p.mode == ReflectionProbeMode.Baked && p.bakedTexture != null), "반사 프로브가 구워짐");
        }

        [Test]
        public void CampusSceneHasWeakHorizonFogAndFarCamera()
        {
            EditorSceneManager.OpenScene(ProjectPaths.CampusScene, OpenSceneMode.Single);
            var cfg = CampusLighting.Cfg();
            Assert.IsTrue(RenderSettings.fog); Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
            Assert.AreEqual((float)cfg["fog_start_m"], RenderSettings.fogStartDistance, 1e-3f);
            float Fog(float m) => Mathf.Clamp01((m - RenderSettings.fogStartDistance) / (RenderSettings.fogEndDistance - RenderSettings.fogStartDistance));
            Assert.AreEqual(0f, Fog(1500f), 1e-6f, "캠퍼스와 가까운 도시 지면(1.5 km 안)에는 안개 없음");
            Assert.Greater(Fog((float)cfg["far_ring"]["outer_m"]), 0.99f, "원경 고리 끝은 안개에 잠김");
            var f = RenderSettings.fogColor;
            Assert.GreaterOrEqual(f.b, f.r, "안개 색 = 지평선 하늘 색(푸른 쪽)");
            var cam = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => !c.orthographic).ToList();
            Assert.IsNotEmpty(cam);
            foreach (var c in cam) Assert.AreEqual((float)cfg["camera_far_clip_m"], c.farClipPlane, 1e-3f, c.name);
        }
    }
}
