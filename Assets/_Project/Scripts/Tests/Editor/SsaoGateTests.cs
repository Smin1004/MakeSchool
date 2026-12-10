using MakeSchool.Interiors;
using MakeSchool.Lighting;
using NUnit.Framework;
using UnityEngine;

namespace MakeSchool.Tests
{
    public class SsaoGateTests
    {
        static bool Active()
        {
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            var list = rp.GetType().GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(rp) as System.Array;
            foreach (var d in list)
                if (d != null && d.GetType().GetProperty("rendererFeatures")?.GetValue(d) is System.Collections.IList feats)
                    foreach (var f in feats)
                        if (f != null && f.GetType().Name.Contains("AmbientOcclusion")) return (bool)f.GetType().GetProperty("isActive").GetValue(f);
            return false;
        }

        [Test]
        public void SsaoIsOnlyOnIndoorsAndTheAssetIsRestored()
        {
            bool original = Active();
            Assert.IsTrue(original, "PC 렌더러 자산에는 SSAO가 켜져 있음(실행 중에 게이트가 끔)");
            try
            {
                Assert.GreaterOrEqual(SsaoGate.Set(false), 1, "SSAO 기능을 찾음");
                Assert.IsFalse(Active());
                SsaoGate.Set(true); Assert.IsTrue(Active());
                SsaoGate.Set(false);
            }
            finally { SsaoGate.Restore(); }
            Assert.AreEqual(original, Active(), "끝나면 자산 상태 복원");

            var go = new GameObject("portal");
            try
            {
                var p = go.AddComponent<InteriorPortal>();
                p.inner = new() { new(0, 0), new(10, 0), new(10, 10), new(0, 10) }; p.bottomY = 0; p.topY = 6;
                p.entranceCenter = new Vector3(5, 1, -1); p.entranceSize = new Vector3(2, 2, 2);
                Assert.IsTrue(SsaoGate.Indoors(new Vector3(5, 1.6f, 5)), "안쪽 외곽선 안");
                Assert.IsTrue(SsaoGate.Indoors(new Vector3(5, 1f, -1.5f)), "출입구 상자 안");
                Assert.IsFalse(SsaoGate.Indoors(new Vector3(20, 1.6f, 5)), "밖");
                Assert.IsFalse(SsaoGate.Indoors(new Vector3(5, 20f, 5)), "층 범위 위");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
