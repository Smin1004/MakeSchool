using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.EditorTools.Validation;
using MakeSchool.Geo;
using MakeSchool.UI;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>미니맵 텍스처: 캠퍼스 경계, 운동장, 도로·보도, 건물 블록을 데이터 외곽선으로 그린다(안내도·지도 이미지는 쓰지 않음). 위 = 북.</summary>
    public static class MinimapGenerator
    {
        public const string Dir = ProjectPaths.Root + "/Shared/UI";
        public const string PngPath = Dir + "/Minimap.png";
        public const string AssetPath = Dir + "/Minimap.asset";
        const float PixelsPerMeter = 2f;

        public static MinimapData Generate(CampusModel m, TerrainModel t)
        {
            ProjectPaths.EnsureFolder(Dir);
            var pts = new List<Vector2>();
            foreach (var b in m.buildings) foreach (var k in b.blocks) pts.AddRange(k.Outline());
            Rect r = Polygon2D.Bounds(pts);
            r = Rect.MinMaxRect(Mathf.Floor(r.xMin - 25), Mathf.Floor(r.yMin - 25), Mathf.Ceil(r.xMax + 25), Mathf.Ceil(r.yMax + 25));
            int w = Mathf.RoundToInt(r.width * PixelsPerMeter), h = Mathf.RoundToInt(r.height * PixelsPerMeter);
            var px = new Color32[w * h];
            Color32 C(float a, float b2, float c) => new((byte)(a * 255), (byte)(b2 * 255), (byte)(c * 255), 255);
            for (int i = 0; i < px.Length; i++) px[i] = C(0.80f, 0.82f, 0.76f);
            Vector2 P(Vector2 q) => new((q.x - r.xMin) * PixelsPerMeter, (q.y - r.yMin) * PixelsPerMeter);

            void Fill(IList<Vector2> poly, Color32 col)
            {
                var pp = poly.Select(P).ToList(); Rect b = Polygon2D.Bounds(pp);
                for (int y = Mathf.Max(0, (int)b.yMin); y <= Mathf.Min(h - 1, (int)b.yMax); y++)
                    for (int x = Mathf.Max(0, (int)b.xMin); x <= Mathf.Min(w - 1, (int)b.xMax); x++)
                        if (Polygon2D.Contains(pp, new Vector2(x + 0.5f, y + 0.5f))) px[y * w + x] = col;
            }
            void Line(Vector2 a, Vector2 b, float widthM, Color32 col)
            {
                Vector2 pa = P(a), pb = P(b); float rad = Mathf.Max(0.6f, widthM * PixelsPerMeter / 2);
                int n = Mathf.CeilToInt((pb - pa).magnitude) + 1;
                for (int i = 0; i <= n; i++)
                {
                    var c = Vector2.Lerp(pa, pb, (float)i / n);
                    for (int y = (int)(c.y - rad); y <= (int)(c.y + rad); y++)
                        for (int x = (int)(c.x - rad); x <= (int)(c.x + rad); x++)
                            if (x >= 0 && y >= 0 && x < w && y < h && (new Vector2(x + 0.5f, y + 0.5f) - c).sqrMagnitude <= rad * rad) px[y * w + x] = col;
                }
            }
            void Ring(IList<Vector2> poly, float widthM, Color32 col) { for (int i = 0; i < poly.Count; i++) Line(poly[i], poly[(i + 1) % poly.Count], widthM, col); }

            var campus = m.areas.Find(a => a.role == "campus_boundary");
            if (campus != null) { Fill(campus.footprint, C(0.88f, 0.88f, 0.84f)); }
            foreach (var a in m.areas.Where(a => a.kind == "pitch")) Fill(a.footprint, C(0.55f, 0.70f, 0.50f));
            foreach (var l in m.paths.Where(l => l.group == "roads")) for (int i = 0; i + 1 < l.points.Count; i++) Line(l.P(i), l.P(i + 1), t.paths?.Width(l) ?? 4, C(0.55f, 0.55f, 0.57f));
            foreach (var l in m.paths.Where(l => l.group != "roads")) for (int i = 0; i + 1 < l.points.Count; i++) Line(l.P(i), l.P(i + 1), t.paths?.Width(l) ?? 2, C(0.82f, 0.74f, 0.60f));
            foreach (var b in m.buildings)
                foreach (var k in b.blocks.Where(k => !SupportCheck.IsElevated(b, k)))
                    Fill(k.Outline(), C(0.50f, 0.52f, 0.56f));
            foreach (var b in m.buildings)
                foreach (var k in b.blocks.Where(k => !SupportCheck.IsElevated(b, k)))
                    Ring(k.Outline(), 0.6f, C(0.25f, 0.26f, 0.30f));
            if (campus != null) Ring(campus.footprint, 0.8f, C(0.35f, 0.40f, 0.35f));

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes(Path.Combine(ProjectPaths.RepoRoot, PngPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(PngPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(PngPath);
            if (imp.mipmapEnabled || imp.wrapMode != TextureWrapMode.Clamp || imp.npotScale != TextureImporterNPOTScale.None || imp.textureCompression != TextureImporterCompression.Uncompressed)
            {
                imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp; imp.npotScale = TextureImporterNPOTScale.None; imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            var data = AssetDatabase.LoadAssetAtPath<MinimapData>(AssetPath);
            if (data == null) { data = ScriptableObject.CreateInstance<MinimapData>(); AssetDatabase.CreateAsset(data, AssetPath); }
            data.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PngPath); data.world = r;
            EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
            return data;
        }
    }
}
