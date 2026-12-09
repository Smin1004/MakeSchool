using System.IO;
using System.Linq;
using MakeSchool.EditorTools;
using MakeSchool.EditorTools.Generation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>CC0 표면 텍스처: 출처 기록, 이미지만 있음, 1K 이하, 평균색이 지정 색과 같게 틴트됨.</summary>
    public class SurfaceTextureTests
    {
        [Test]
        public void EveryTextureFolderIsLoggedWithSourceAndLicense()
        {
            string log = File.ReadAllText(SurfaceTextures.Dir + "/LICENSES.md");
            foreach (var k in SurfaceTextures.Kinds.Values)
            {
                Assert.IsTrue(SurfaceTextures.EnsureLuminance(k) && File.Exists(k.source) && File.Exists(k.color), k.color);
                StringAssert.Contains($"https://ambientcg.com/view?id={k.asset}", log, k.asset);
            }
            foreach (var d in Directory.GetDirectories(SurfaceTextures.Dir))
            {
                string id = Path.GetFileName(d);
                StringAssert.Contains($"| {id} |", log, $"{id}: LICENSES.md에 줄이 없음");
                StringAssert.Contains("CC0", log);
                // 이미지만 (Unity .meta 제외)
                var other = Directory.GetFiles(d).Where(f => !f.EndsWith(".meta") && !f.EndsWith(".jpg") && !f.EndsWith(".png")).ToList();
                Assert.IsEmpty(other, $"{id}: 이미지가 아닌 파일 {string.Join(", ", other)}");
            }
        }

        [Test]
        public void TexturesStayWithinTheBudget()
        {
            foreach (var k in SurfaceTextures.Kinds.Values)
                foreach (var p in new[] { k.color, k.normalMap })
                {
                    var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                    Assert.IsNotNull(ti, p);
                    Assert.LessOrEqual(ti.maxTextureSize, 1024, p);
                    Assert.AreNotEqual(TextureImporterCompression.Uncompressed, ti.textureCompression, p);
                }
        }

        [Test]
        public void TintMakesTheAverageEqualTheGivenColour()
        {
            var want = new Color(0.30f, 0.30f, 0.32f);
            foreach (var k in SurfaceTextures.Kinds.Values)
            {
                var m = SurfaceTextures.Mean(k); var t = SurfaceTextures.Tint(k, want).linear;
                var got = new Color(m.r * t.r, m.g * t.g, m.b * t.b).gamma;
                Assert.AreEqual(want.r, got.r, 0.005f, k.asset); Assert.AreEqual(want.g, got.g, 0.005f, k.asset); Assert.AreEqual(want.b, got.b, 0.005f, k.asset);
            }
        }

        [Test]
        public void GreyboxMaterialsGetTheirTextureAndFacadeKeywordsMapToKinds()
        {
            var road = GreyboxMaterials.Road;
            Assert.IsNotNull(road.GetTexture("_BaseMap"), "도로에 텍스처가 없음");
            Assert.IsTrue(road.IsKeywordEnabled("_NORMALMAP"));
            Assert.AreEqual(0.5f, road.GetTextureScale("_BaseMap").x, 1e-4f); // 2 m 한 장
            Assert.IsNull(GreyboxMaterials.Wall.GetTexture("_BaseMap"), "재질 데이터가 없는 기본 벽은 단색");
            Assert.AreEqual("stone", SurfaceTextures.ForFacade("석재풍 패널"));
            Assert.AreEqual("concrete", SurfaceTextures.ForFacade("노출콘크리트 또는 시멘트 패널(미확인)"));
            Assert.IsNull(SurfaceTextures.ForFacade("금속 패널"));
            Assert.IsNull(SurfaceTextures.ForFacade(""));
        }
    }
}
