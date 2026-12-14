using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MakeSchool.EditorTools
{
    public static class ProjectPaths
    {
        public const string Root = "Assets/_Project";
        public const string Data = Root + "/Data";
        public const string CampusJson = Data + "/campus_local.json";
        public const string NeighborhoodJson = Data + "/neighborhood.json";
        public const string VWorldJson = Data + "/vworld_measurements.json";
        public const string DemJson = Data + "/terrain_dem30m.json";
        public const string EnvironmentJson = Data + "/environment.json";
        public const string DataSource = Data + "/data_source.json";
        public const string WalkRoutes = Data + "/walk_routes.json";
        public const string PlatformsJson = Data + "/terrain_platforms.json";
        public const string PathWidthsJson = Data + "/path_widths.json";
        public const string FacadeRulesJson = Data + "/facade_rules.json";
        public const string FacadeDefaultsJson = Data + "/facade_defaults.json";
        public const string MaterialPaletteJson = Data + "/material_palette.json";
        public const string ShapeDefaultsJson = Data + "/shape_defaults.json";
        public const string CompareViewsJson = Data + "/compare_views.json";
        public const string CompareViewsSource = Data + "/compare_views_source.json";
        public const string Buildings = Root + "/Buildings";
        public const string Environment = Root + "/Environment";
        public const string Greybox = Root + "/Shared/Greybox";
        public const string Scenes = Root + "/Scenes";
        public const string CampusScene = Scenes + "/Campus_Main.unity";

        public static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        public static string ReferenceDir => Path.Combine(RepoRoot, "Reference");
        public static string DocsP1 => Path.Combine(RepoRoot, "Docs", "P1");

        public static string BuildingPrefab(string code) => $"{Buildings}/{code}/Prefabs/{code}_Exterior.prefab";
        public static string BuildingMeshes(string code) => $"{Buildings}/{code}/Models/{code}_Exterior_Generated.asset";

        public static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetPath));
        }
    }

    /// <summary>그레이박스 재질 (URP Lit). 실제 색은 P3에서 정한다. 여기서는 구분용 중성 회색 계열만.</summary>
    public static class GreyboxMaterials
    {
        /// <summary>kind: 표면 텍스처 종류(SurfaceTextures). null이면 texture_defaults.json의 greybox 표를 보고, 거기도 없으면 단색.</summary>
        public static Material Get(string name, Color color, float smoothness = 0.1f, string kind = null)
        {
            ProjectPaths.EnsureFolder(ProjectPaths.Greybox);
            string path = $"{ProjectPaths.Greybox}/Greybox_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(sh) { name = "Greybox_" + name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            // 바닥(종류를 따로 주지 않은 그레이박스 재질)은 그레이박스 대표색 대신 실제 색(추정(임시))으로 틴트. 입면은 넘겨받은 팔레트 색
            var gk = kind ?? Generation.SurfaceTextures.ForGreybox(name);
            var tintTo = kind == null && Generation.SurfaceTextures.RealColor(gk) is Color rc ? rc : color;
            Generation.SurfaceTextures.Apply(mat, gk, tintTo);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material Wall => Get("Wall", new Color(0.78f, 0.78f, 0.76f));
        public static Material FloorBand => Get("FloorBand", new Color(0.32f, 0.32f, 0.34f));
        public static Material Roof => Get("Roof", new Color(0.55f, 0.55f, 0.56f));
        public static Material Basement => Get("Basement", new Color(0.52f, 0.47f, 0.42f));
        public static Material Ground => Get("Ground", new Color(0.46f, 0.50f, 0.42f));
        // 지면 피복(ground_cover)별 바닥. 텍스처 틴트는 texture_defaults real_color_srgb, 아래 색은 텍스처가 없을 때만
        public static Material GroundGrass => Get("GroundGrass", new Color(0.36f, 0.48f, 0.34f));
        public static Material GroundSoil => Get("GroundSoil", new Color(0.48f, 0.41f, 0.31f));
        public static Material GroundPaved => Get("GroundPaved", new Color(0.66f, 0.60f, 0.50f));
        public static Material GroundForest => Get("GroundForest", new Color(0.31f, 0.33f, 0.20f));
        public static Material GroundUrban => Get("GroundUrban", new Color(0.50f, 0.50f, 0.48f)); // 캠퍼스 밖 도시 지면
        public static Material RetainingWall => Get("RetainingWall", new Color(0.62f, 0.60f, 0.56f));
        // 28단계 항공 7: "밝은 연두색 고른 바닥(인조잔디로 보임)"(P0 feature/pitch_turf, 색만으로 판정한 추정) → 밝은 연두색 인조잔디(색 값 추정)
        public static Material Pitch => Get("PitchTurf", new Color(0.42f, 0.60f, 0.25f), 0.15f);
        public static Material PitchLine => Get("PitchLine", new Color(0.93f, 0.93f, 0.90f), 0.1f);
        public static Material Road => Get("Road", new Color(0.30f, 0.30f, 0.32f));
        public static Material Footway => Get("Footway", new Color(0.66f, 0.60f, 0.50f));
        public static Material Stairs => Get("Stairs", new Color(0.74f, 0.73f, 0.70f));
        // 외부 환경 대표색 (추정(임시), 관측 색상값 아님)
        public static Material Foliage => Get("Foliage", new Color(0.33f, 0.45f, 0.28f));
        public static Material Trunk => Get("Trunk", new Color(0.40f, 0.32f, 0.25f));
        public static Material Fence => Get("Fence", new Color(0.30f, 0.50f, 0.35f));
        public static Material Curb => Get("Curb", new Color(0.85f, 0.75f, 0.30f));
        public static Material Context => Get("Context", new Color(0.70f, 0.70f, 0.72f));
    }
}
