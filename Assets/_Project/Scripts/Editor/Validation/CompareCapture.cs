using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MakeSchool.Data;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Validation
{
    /// <summary>
    /// 로드뷰와 같은 시점의 모델 캡처 (Data/compare_views.json, P0). 로드뷰 이미지는 받거나 저장하지 않는다.
    /// 출력: Docs/P1/compare/&lt;시점&gt;.png와 목록 README.md.
    /// </summary>
    public static class CompareCapture
    {
        const int W = 1280, H = 800, SvW = 1902, SvH = 812; const float SvHfov = 100f;
        static string OutDir => Path.Combine(ProjectPaths.DocsP1, "compare");
        static string Full(string assetPath) => Path.Combine(ProjectPaths.RepoRoot, assetPath);

        [MenuItem("MakeSchool/검증/로드뷰 시점 캡처 (Docs/P1/compare)", priority = 61)]
        public static void CaptureMenu() => CaptureAll(CampusMenu.LoadModel());

        /// <summary>배치용: -p0commit &lt;해시&gt;의 Reference/compare_views.json을 Data/로 꺼낸다. 건물 데이터와 커밋이 다를 수 있어 출처를 따로 적는다.</summary>
        public static void ImportViewsArg() => ImportFile("compare_views.json");

        /// <summary>배치용: -p0commit &lt;해시&gt;의 Reference/facade_rules.json을 Data/로 꺼낸다.</summary>
        public static void ImportFacadeRulesArg() => ImportFile("facade_rules.json");

        /// <summary>배치용: -p0commit &lt;해시&gt;의 Reference/interiors.json을 Data/로 꺼낸다.</summary>
        public static void ImportInteriorsArg() => ImportFile("interiors.json");

        /// <summary>Reference/&lt;file&gt;을 Data/로 꺼내고 출처를 Data/&lt;이름&gt;_source.json에 적는다 (건물 데이터와 커밋이 다를 수 있음).</summary>
        static void ImportFile(string file)
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "-p0commit");
            if (i < 0 || i + 1 >= a.Length) throw new System.ArgumentException("-p0commit <해시> 필요");
            string commit = CampusMenu.Git($"rev-parse --verify {a[i + 1]}^{{commit}}").Trim();
            string text = CampusMenu.Git($"show {commit}:Reference/{file}");
            var utf8 = new UTF8Encoding(false);
            File.WriteAllText(Full(ProjectPaths.Data + "/" + file), text, utf8);
            File.WriteAllText(Full(ProjectPaths.Data + "/" + Path.GetFileNameWithoutExtension(file) + "_source.json"), "{\n  \"commit\": \"" + commit + "\",\n  \"files\": [\"" + file + "\"]\n}\n", utf8);
            AssetDatabase.Refresh();
        }

        public static void CaptureAll(CampusModel m)
        {
            if (!File.Exists(Full(ProjectPaths.CompareViewsJson))) return;
            var root = JObject.Parse(File.ReadAllText(Full(ProjectPaths.CompareViewsJson)));
            float fov = root["meta"]["vertical_fov_deg"].Value<float>();
            string commit = (string)JObject.Parse(File.ReadAllText(Full(ProjectPaths.CompareViewsSource)))["commit"];
            Directory.CreateDirectory(OutDir);
            bool asyncPrev = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var terrain = CampusMenu.LoadTerrain(m);
            var ci = CultureInfo.InvariantCulture;
            string F(float v) => v.ToString("0.0", ci);
            var sb = new StringBuilder("# 로드뷰 시점 모델 캡처 (자동 생성)\n\n");
            sb.Append($"시점 출처: P0 `{commit}`의 `compare_views.json`. 세로 화각 {F(fov)}°, {W}×{H}(16:10). **화각은 추정**({(string)root["meta"]["fov_conf"]}).\n\n");
            sb.Append("로드뷰 이미지는 저장하지 않습니다. 대조는 브라우저에서 같은 촬영점(`pano_id`)을 열어 눈으로 합니다. 카메라 높이는 추정값(지면 + 2.4 m)입니다.\n\n");
            sb.Append("| 파일 | 건물 | (x, z) | 눈 Y | 데이터 지면 Y / 생성 지형 Y | 방위 | 위쪽 각도 | pano_id | 높이 비교 | 메모 |\n|---|---|---|---|---|---|---|---|---|---|\n");
            for (int pass = 0; pass < 2; pass++) // 첫 번째는 예열
                foreach (JObject v in (JArray)root["views"])
                {
                    float f(string k) => v[k].Value<float>();
                    string id = (string)v["view_id"], note = (string)v["note"] ?? "";
                    bool noHeight = note.Contains("높이 비교에 쓰지 말 것");
                    string file = id + (noHeight ? "_no_height_compare.png" : ".png");
                    // 28단계: 사용자 제공 거리뷰(SV*)는 캡처 화면과 같은 비율(1902×812)·가로 화각 100°(브레인 지시, 추정)로 찍는다
                    bool sv = id.StartsWith("SV");
                    int w = sv ? SvW : W, h = sv ? SvH : H;
                    float vf = sv ? 2f * Mathf.Atan(Mathf.Tan(SvHfov / 2f * Mathf.Deg2Rad) / ((float)w / h)) * Mathf.Rad2Deg : fov;
                    CampusCapture.FirstPerson(new Vector3(f("x"), f("eye_y"), f("z")), new Vector3(-f("pitch_up_deg"), f("heading_deg"), 0), Path.Combine(OutDir, file), vf, w, h);
                    if (pass == 0) continue;
                    sb.Append($"| [{file}]({file}) | {string.Join(", ", v["codes"].Select(c => (string)c))} | ({F(f("x"))}, {F(f("z"))}) | {F(f("eye_y"))} | {F(f("ground_y"))} / {F(terrain.SurfaceHeight(f("x"), f("z")))} | {F(f("heading_deg"))}° | {F(f("pitch_up_deg"))}° | {(string)v["pano_id"]} | {(noHeight ? "**금지** (경사 도로라 상하 각도가 맞지 않음)" : "가능")} | {note} |\n");
                }
            File.WriteAllText(Path.Combine(OutDir, "README.md"), sb.ToString(), new UTF8Encoding(false));
            ShaderUtil.allowAsyncCompilation = asyncPrev;
            Debug.Log("[MakeSchool] 로드뷰 시점 캡처: " + OutDir);
        }
    }
}
