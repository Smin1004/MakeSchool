using MakeSchool.EditorTools;
using MakeSchool.EditorTools.Generation;
using MakeSchool.Geo;
using MakeSchool.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>미니맵: 데이터 외곽선으로 그렸고, 월드 좌표가 텍스처 좌표로 맞게 옮겨진다(위 = 북).</summary>
    public class MinimapTests
    {
        [Test]
        public void BuildingsAreDrawnWhereTheDataSaysAndNorthIsUp()
        {
            var data = AssetDatabase.LoadAssetAtPath<MinimapData>(MinimapGenerator.AssetPath);
            if (data == null) Assert.Ignore("미니맵 없음: 전체 재생성 먼저");
            var png = new Texture2D(2, 2); png.LoadImage(System.IO.File.ReadAllBytes(System.IO.Path.Combine(ProjectPaths.RepoRoot, MinimapGenerator.PngPath)));
            Assert.AreEqual(Mathf.RoundToInt(data.world.width * 2), png.width);
            Assert.AreEqual(Vector2.zero, data.ToUV(data.world.min)); Assert.AreEqual(Vector2.one, data.ToUV(data.world.max));
            var m = CampusMenu.LoadModel();
            var sejong = m.Find("B03_Sejong").blocks.Find(k => k.kind == "main").Outline();
            var c = Polygon2D.Centroid(sejong); var uv = data.ToUV(c);
            var col = png.GetPixel((int)(uv.x * png.width), (int)(uv.y * png.height));
            Assert.AreEqual(0.50f, col.r, 0.03f, "세종관 자리는 건물 색"); Assert.AreEqual(0.56f, col.b, 0.03f);
            // 북쪽(위)에 있는 호천관이 남쪽(아래)의 도서관보다 텍스처 위쪽
            float vHocheon = data.ToUV(Polygon2D.Centroid(m.Find("B02_Hocheon").blocks[0].Outline())).y, vLib = data.ToUV(Polygon2D.Centroid(m.Find("B07_Library").blocks[0].Outline())).y;
            Assert.Greater(vHocheon, vLib);
        }
    }
}
