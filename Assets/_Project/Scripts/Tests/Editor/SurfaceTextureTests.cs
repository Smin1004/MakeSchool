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
            // 25단계: 재질 데이터가 없는 기본 벽도 도장 콘크리트(추정) 텍스처, 색은 그레이박스 벽 회색 그대로
            Assert.IsNotNull(GreyboxMaterials.Wall.GetTexture("_BaseMap"), "기본 벽에 도장 콘크리트 텍스처가 없음");
            Assert.AreEqual("stone", SurfaceTextures.ForFacade("석재풍 패널"));
            Assert.AreEqual("concrete", SurfaceTextures.ForFacade("노출콘크리트 또는 시멘트 패널(미확인)"));
            Assert.AreEqual("metal_panel", SurfaceTextures.ForFacade("금속 패널"));
            Assert.AreEqual("metal_panel", SurfaceTextures.ForFacade("짙은 회색 패널"));
            Assert.AreEqual("painted_concrete", SurfaceTextures.ForFacade("패널 또는 도장(미확인)"), "도장이 패널보다 먼저");
            Assert.AreEqual("painted_concrete", SurfaceTextures.ForFacade(""), "키워드 없으면 기본값(도장 콘크리트)");
            Assert.AreEqual("brick", SurfaceTextures.ForFacade("붉은 벽돌"));
            Assert.AreEqual("tile", SurfaceTextures.ForFacade("외장 타일"));
            // P0 면별 재질(facade_materials.json 50474dd): 이름 → 텍스처 종류, 관측/추정 유지
            Assert.AreEqual("stone", SurfaceTextures.FaceData("B04_Seoil", "N")?.kind);
            Assert.AreEqual("관측", SurfaceTextures.FaceData("B04_Seoil", "N")?.status);
            Assert.AreEqual("추정", SurfaceTextures.FaceData("B04_Seoil", "E")?.status);
            Assert.AreEqual("concrete", SurfaceTextures.FaceData("B06_Nuri", "N")?.kind, "exposed_concrete → 노출 콘크리트");
            Assert.AreEqual("metal_panel", SurfaceTextures.FaceData("B01_Heunghak", "N")?.kind, "커튼월 면은 격자 프레임 재질");
            Assert.AreEqual("painted_concrete", SurfaceTextures.ForWall("B03_Sejong", "S", "석재풍 벽"), "자료가 키워드보다 우선");
            Assert.AreEqual("stone", SurfaceTextures.ForWall("B99_None", "N", "석재풍 벽"), "자료 없으면 키워드");
            Assert.AreEqual("N", SurfaceTextures.Compass(new Vector2(0.2f, 0.9f))); Assert.AreEqual("W", SurfaceTextures.Compass(new Vector2(-0.9f, 0.3f)));
            Assert.AreEqual(1f / 1.2f, SurfaceTextures.Kinds["brick"].sizeY > 0 ? 1f / SurfaceTextures.Kinds["brick"].sizeY : 0, 1e-4f, "벽돌은 세로 크기 따로");
        }

        /// <summary>바닥은 그레이박스 대표색이 아니라 실제 색(real_color_srgb, 추정(임시))으로 틴트: 아스팔트는 무채색 중간 회색, 잔디는 녹색, 흙은 갈색, 미확인 지형(Ground)은 풀 섞인 땅(녹갈색).</summary>
        [Test]
        public void GroundMaterialsAreTintedToTheRealColourNotTheGreyboxColour()
        {
            foreach (var (name, kind) in new[] { ("Road", "asphalt"), ("Pitch", "grass"), ("Ground", "grass_mixed") })
            {
                var mat = GreyboxMaterials.Get(name, Color.magenta); // 그레이박스 색을 넘겨도
                var real = SurfaceTextures.RealColor(kind).Value;
                var want = SurfaceTextures.Tint(SurfaceTextures.Kinds[kind], real);
                var got = mat.GetColor("_BaseColor");
                for (int ch = 0; ch < 3; ch++) Assert.AreEqual(want[ch], got[ch], 1e-4f, $"{name}: 실제 색으로 틴트 ({want} / {got})");
            }
            var asphalt = SurfaceTextures.RealColor("asphalt").Value; Assert.Less(Mathf.Abs(asphalt.r - asphalt.b), 0.03f, "아스팔트는 무채색(남색 아님)");
            var grass = SurfaceTextures.RealColor("grass").Value; Assert.Greater(grass.g, grass.r); Assert.Greater(grass.g, grass.b);
            var soil = SurfaceTextures.RealColor("soil").Value; Assert.Greater(soil.r, soil.g); Assert.Greater(soil.g, soil.b);
            var mixed = SurfaceTextures.RealColor("grass_mixed").Value; Assert.Greater(mixed.g, mixed.r, "풀 섞인 땅은 녹갈색"); Assert.Greater(mixed.r, mixed.b);
            Assert.AreEqual(SurfaceTextures.Kinds["soil"].asset, SurfaceTextures.Kinds["grass_mixed"].asset, "같은 Ground037 텍스처");
            // 입면은 넘겨받은 팔레트 색 그대로
            var fa = GreyboxMaterials.Get("Test_Facade_Stone", new Color(0.5f, 0.4f, 0.3f), 0.1f, "stone");
            var fw = SurfaceTextures.Tint(SurfaceTextures.Kinds["stone"], new Color(0.5f, 0.4f, 0.3f)); var fg = fa.GetColor("_BaseColor");
            for (int ch = 0; ch < 3; ch++) Assert.AreEqual(fw[ch], fg[ch], 1e-4f, "입면은 팔레트 색");
            UnityEditor.AssetDatabase.DeleteAsset(UnityEditor.AssetDatabase.GetAssetPath(fa));
            _ = GreyboxMaterials.Road; _ = GreyboxMaterials.Pitch; _ = GreyboxMaterials.Ground; // 재질 파일을 생성기와 같은 인자로 되돌림
        }
    }
}
