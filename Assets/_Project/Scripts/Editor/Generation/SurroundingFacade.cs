using System.Collections.Generic;
using System.IO;
using MakeSchool.Data;
using MakeSchool.Geo;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 27단계 캠퍼스 밖 OSM 건물 외벽: 창 격자 아틀라스 1장 + 재질 1개(배칭 그대로). 모두 추정(임시).
    ///  - 아틀라스 = 벽색 4종(열) × 칸 4종(행: 창 한 칸, 1층 상가 창, 창 없는 벽, 지붕). 칸 하나 = 폭 3 m × 층 높이 한 칸.
    ///  - 벽은 변마다 약 3 m 폭 칸 × 층으로 나눠 칸마다 아틀라스 칸 UV를 준다. 층 높이 = OSM 높이 / levels(둘 다 있을 때), 없으면 3 m.
    ///  - 벽색은 건물 id 해시(고정 시드)로 고른다. 1층 상가 창은 OSM kind가 commercial·retail일 때만. 지붕은 지붕 칸 한 점 색.
    /// </summary>
    public static class SurroundingFacade
    {
        public const string AtlasPng = TerrainGenerator.SurrDir + "/Surroundings_WindowAtlas.png";
        const int Cell = 64, Cols = 4, Rows = 4;
        const int RowWindow = 0, RowShop = 1, RowPlain = 2, RowRoof = 3;
        public const float BayM = 3f, FloorM = 3f;
        const int Seed = 27;

        // 벽색(추정): 밝은 회베이지, 따뜻한 베이지, 차가운 회색, 적갈색 벽돌 톤
        static readonly Color32[] WallColors = { new(199, 194, 184, 255), new(204, 184, 158, 255), new(168, 173, 178, 255), new(150, 104, 86, 255) };
        static readonly Color32 Glass = new(62, 74, 86, 255), GlassHi = new(96, 110, 124, 255), Frame = new(222, 222, 218, 255), Roof = new(108, 108, 110, 255);

        static Material _mat;

        public static Material Material()
        {
            if (_mat != null) return _mat;
            var tex = BuildAtlas();
            var m = GreyboxMaterials.Get("ContextAtlas", Color.white, 0.15f, kind: "none");
            m.SetTexture("_BaseMap", tex); m.mainTexture = tex; m.SetTextureScale("_BaseMap", Vector2.one); m.mainTextureScale = Vector2.one; m.SetTextureOffset("_BaseMap", Vector2.zero); m.SetColor("_BaseColor", Color.white); m.color = Color.white;
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            return _mat = m;
        }

        public static void Reset() => _mat = null;

        static Texture2D BuildAtlas()
        {
            int W = Cell * Cols, H = Cell * Rows;
            var px = new Color32[W * H];
            for (int c = 0; c < Cols; c++)
                for (int r = 0; r < Rows; r++)
                    for (int y = 0; y < Cell; y++)
                        for (int x = 0; x < Cell; x++)
                            px[(r * Cell + y) * W + c * Cell + x] = Pixel(c, r, (x + 0.5f) / Cell, (y + 0.5f) / Cell);
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false); t.SetPixels32(px); t.Apply();
            ProjectPaths.EnsureFolder(TerrainGenerator.SurrDir);
            string full = Path.Combine(ProjectPaths.RepoRoot, AtlasPng);
            var bytes = t.EncodeToPNG(); Object.DestroyImmediate(t);
            if (!File.Exists(full) || !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(full), bytes)) File.WriteAllBytes(full, bytes);
            AssetDatabase.ImportAsset(AtlasPng, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(AtlasPng);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.None;
            ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear; ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Compressed; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPng);
        }

        /// <summary>칸 안 (u, v) ∈ [0,1]²의 색. 칸 = 폭 3 m × 층 높이.</summary>
        static Color32 Pixel(int col, int row, float u, float v)
        {
            var wall = WallColors[col];
            switch (row)
            {
                case RowRoof: return Roof;
                case RowPlain: return wall;
                case RowShop: // 1층 상가: 폭 0.15~0.85, 높이 0.05~0.8 큰 유리
                    return Window(wall, u, v, 0.15f, 0.85f, 0.05f, 0.80f);
                default: // 창: 폭 0.2~0.8(1.8 m), 높이 0.3~0.8(창대 0.9 m, 높이 1.5 m)
                    return Window(wall, u, v, 0.20f, 0.80f, 0.30f, 0.80f);
            }
        }

        static Color32 Window(Color32 wall, float u, float v, float u0, float u1, float v0, float v1)
        {
            const float f = 0.03f; // 창틀
            if (u < u0 || u > u1 || v < v0 || v > v1) return wall;
            if (u < u0 + f || u > u1 - f || v < v0 + f || v > v1 - f || Mathf.Abs(u - (u0 + u1) / 2) < f / 2) return Frame;
            float k = Mathf.Clamp01((v - v0) / (v1 - v0)); // 위쪽이 하늘을 비춰 조금 밝게
            return Color32.Lerp(Glass, GlassHi, k * 0.8f);
        }

        static Vector2 UV(int col, int row, float u, float v)
        {
            // 칸 가장자리 1.5 px 안쪽만 써서 밉맵에서 옆 칸 색이 덜 섞이게
            float pad = 1.5f / Cell;
            u = Mathf.Lerp(pad, 1 - pad, u); v = Mathf.Lerp(pad, 1 - pad, v);
            return new Vector2((col + u) / Cols, (row + v) / Rows);
        }

        static uint Hash(string s) { uint h = 2166136261u ^ Seed; foreach (char ch in s) { h ^= ch; h *= 16777619u; } return h; }

        /// <summary>바닥(baseY) 아래로 더 내린 창 없는 벽 띠(땅속 기초, m).</summary>
        public const float FootingM = 1f;

        public class Info { public int col; public float floorM; public int floors; public bool shop; }

        /// <summary>건물 하나의 벽(칸 나눔) + 지붕. mb 원점 기준 좌표를 쓴다(mb.origin).</summary>
        public static Info Build(MeshBuilder mb, int sub, SurroundingSpec s, List<Vector2> poly, float baseY, float topY)
        {
            var info = new Info { col = (int)(Hash(s.id ?? s.name ?? "") % Cols), shop = s.kind == "commercial" || s.kind == "retail" };
            float h = topY - baseY;
            info.floorM = !float.IsNaN(s.levels) && s.levels >= 1 && !float.IsNaN(s.heightM) ? s.heightM / s.levels : FloorM;
            info.floors = Mathf.Max(1, Mathf.RoundToInt(h / info.floorM));
            float fh = h / info.floors;
            bool ccw = Polygon2D.SignedArea(poly) > 0;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                float len = (b - a).magnitude; if (len < 1e-3f) continue;
                Vector2 on = Polygon2D.OutwardNormal(a, b); if (!ccw) on = -on;
                var n = new Vector3(on.x, 0, on.y);
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / BayM));
                // 땅속 띠(baseY − 1 ~ baseY): 창 없는 벽
                Quad(mb, sub, a, b, baseY - FootingM, baseY, n, info.col, RowPlain, 1);
                for (int k = 0; k < bays; k++)
                {
                    Vector2 p = Vector2.Lerp(a, b, (float)k / bays), q = Vector2.Lerp(a, b, (k + 1f) / bays);
                    // 아주 좁은 변(1.5 m 미만)은 창 없이
                    int narrowRow = len / bays < 1.5f ? RowPlain : -1;
                    for (int f = 0; f < info.floors; f++)
                    {
                        int row = narrowRow >= 0 ? narrowRow : f == 0 && info.shop ? RowShop : RowWindow;
                        Quad(mb, sub, p, q, baseY + f * fh, baseY + (f + 1) * fh, n, info.col, row, 1);
                    }
                }
            }
            // 지붕: 지붕 칸 가운데 한 점
            var tri = Polygon2D.Triangulate(poly); var ru = UV(info.col, RowRoof, 0.5f, 0.5f);
            for (int i = 0; i + 2 < tri.Count; i += 3)
            {
                Vector3 A = V(mb, poly[tri[i]], topY), B = V(mb, poly[tri[i + 1]], topY), C = V(mb, poly[tri[i + 2]], topY);
                mb.Tri(sub, A, B, C, Vector3.up, ru, ru, ru);
            }
            return info;
        }

        /// <summary>30단계 먼 LOD: 창 무늬 없는 단색 상자(변마다 사각형 1장 + 지붕). 색은 Build와 같은 벽색 칸.</summary>
        public static void BuildPlain(MeshBuilder mb, int sub, SurroundingSpec s, List<Vector2> poly, float baseY, float topY)
        {
            int col = (int)(Hash(s.id ?? s.name ?? "") % Cols);
            bool ccw = Polygon2D.SignedArea(poly) > 0;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                if ((b - a).sqrMagnitude < 1e-6f) continue;
                Vector2 on = Polygon2D.OutwardNormal(a, b); if (!ccw) on = -on;
                Quad(mb, sub, a, b, baseY - FootingM, topY, new Vector3(on.x, 0, on.y), col, RowPlain, 1);
            }
            var tri = Polygon2D.Triangulate(poly); var ru = UV(col, RowRoof, 0.5f, 0.5f);
            for (int i = 0; i + 2 < tri.Count; i += 3)
                mb.Tri(sub, V(mb, poly[tri[i]], topY), V(mb, poly[tri[i + 1]], topY), V(mb, poly[tri[i + 2]], topY), Vector3.up, ru, ru, ru);
        }

        static Vector3 V(MeshBuilder mb, Vector2 p, float y) => new Vector3(p.x, y, p.y);

        static void Quad(MeshBuilder mb, int sub, Vector2 a, Vector2 b, float y0, float y1, Vector3 n, int col, int row, int _)
        {
            mb.Quad(sub, new Vector3(a.x, y0, a.y), new Vector3(b.x, y0, b.y), new Vector3(b.x, y1, b.y), new Vector3(a.x, y1, a.y), n,
                UV(col, row, 0, 0), UV(col, row, 1, 0), UV(col, row, 1, 1), UV(col, row, 0, 1));
        }
    }
}
