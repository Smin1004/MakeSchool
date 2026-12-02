using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using MakeSchool.Data;
using MakeSchool.EditorTools.Generation;
using MakeSchool.EditorTools.Validation;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MakeSchool.EditorTools
{
    /// <summary>
    /// MakeSchool 메뉴. 데이터 수정 → "전체 재생성" 한 번으로 데이터 복사·건물·지형·주변·씬·검증 보고서까지 다시 만든다.
    /// </summary>
    public static class CampusMenu
    {
        static readonly string[] DataFiles = { "campus_local.json", "vworld_measurements.json", "terrain_dem30m.json" };
        const string BranchPref = "MakeSchool.P0Branch";
        public static string LastLog = "";

        [MenuItem("MakeSchool/전체 재생성 (데이터 가져오기 → 건물 → 지형 → 씬 → 보고서)", priority = 0)]
        public static void RegenerateAll()
        {
            if (Directory.Exists(ProjectPaths.ReferenceDir)) ImportReference();
            else Debug.LogWarning("[MakeSchool] Reference/ 폴더가 없어 Data/의 기존 사본으로 재생성합니다.");
            GenerateEverything(captures: false);
        }

        [MenuItem("MakeSchool/현재 Data로 재생성 + 캡처 (데이터 복사 없음)", priority = 1)]
        public static void GenerateFromCurrentData() => GenerateEverything(captures: true);

        public static void GenerateEverything(bool captures)
        {
            var model = LoadModel();
            var terrain = LoadTerrain(model);
            var log = new List<string>();
            log.AddRange(model.warnings.ConvertAll(w => "데이터: " + w));
            log.AddRange(TerrainGenerator.GenerateTerrain(model, terrain));
            log.AddRange(TerrainGenerator.GenerateSurroundings(model, terrain));
            foreach (var r in BuildingGenerator.GenerateAll(model, terrain))
            {
                log.Add($"{r.code}: 삼각형 {r.triangles} → {r.prefabPath}");
                foreach (var n in r.notes) log.Add($"  {r.code} {n}");
            }
            foreach (var e in SupportCheck.Run(model)) if (!e.Ok) { log.Add("경고 " + e); Debug.LogWarning("[MakeSchool] " + e); }
            CampusSceneBuilder.Build(model, terrain);
            ValidationReport.Write(model, terrain, log);
            if (captures) CampusCapture.CaptureAll(model);
            LastLog = string.Join("\n", log);
            Debug.Log("[MakeSchool] 재생성 완료\n" + LastLog);
        }

        [MenuItem("MakeSchool/1 데이터 가져오기 (Reference → Assets/_Project/Data)", priority = 20)]
        public static void ImportReference()
        {
            ProjectPaths.EnsureFolder(ProjectPaths.Data);
            foreach (var f in DataFiles)
            {
                string src = Path.Combine(ProjectPaths.ReferenceDir, f);
                if (!File.Exists(src)) { Debug.LogError($"[MakeSchool] 없음: {src}"); continue; }
                File.Copy(src, Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data, f), true);
            }
            AssetDatabase.Refresh();
            Debug.Log("[MakeSchool] Reference/ → Data/ 복사 완료");
        }

        [MenuItem("MakeSchool/1b 데이터 가져오기 (P0 브랜치, 병합 전 테스트용)", priority = 21)]
        public static void ImportFromBranchMenu() => ImportFromBranch(EditorPrefs.GetString(BranchPref, "claude/phase0-reference-data-7c1de9"));

        public static void ImportFromBranch(string branch)
        {
            ProjectPaths.EnsureFolder(ProjectPaths.Data);
            foreach (var f in DataFiles)
            {
                var psi = new ProcessStartInfo("git", $"show refs/heads/{branch}:Reference/{f}")
                {
                    WorkingDirectory = ProjectPaths.RepoRoot, RedirectStandardOutput = true, RedirectStandardError = true,
                    UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8,
                };
                using var p = Process.Start(psi);
                string text = p.StandardOutput.ReadToEnd(); string err = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) { Debug.LogError($"[MakeSchool] git show 실패 ({f}): {err}"); continue; }
                File.WriteAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data, f), text, new UTF8Encoding(false));
            }
            AssetDatabase.Refresh();
            Debug.Log($"[MakeSchool] 브랜치 {branch}의 Reference → Data/ 복사 완료 (병합 전 임시 사본, 커밋하지 말 것)");
        }

        [MenuItem("MakeSchool/2 건물 생성", priority = 40)]
        public static void GenerateBuildings()
        {
            var m = LoadModel();
            foreach (var r in BuildingGenerator.GenerateAll(m, LoadTerrain(m)))
                Debug.Log($"[MakeSchool] {r.code}: tris {r.triangles}\n{string.Join("\n", r.notes)}");
        }

        [MenuItem("MakeSchool/3 지형·주변 블록 생성", priority = 41)]
        public static void GenerateTerrain()
        {
            var m = LoadModel(); var t = LoadTerrain(m);
            var log = TerrainGenerator.GenerateTerrain(m, t);
            log.AddRange(TerrainGenerator.GenerateSurroundings(m, t));
            Debug.Log("[MakeSchool]\n" + string.Join("\n", log));
        }

        [MenuItem("MakeSchool/4 Campus_Main 배치", priority = 42)]
        public static void BuildScene() { var m = LoadModel(); CampusSceneBuilder.Build(m, LoadTerrain(m)); }

        [MenuItem("MakeSchool/검증/탑뷰·1인칭 캡처 (Docs/P1/screenshots)", priority = 60)]
        public static void Capture() => CampusCapture.CaptureAll(LoadModel());

        [MenuItem("MakeSchool/검증/보고서 작성 (Docs/P1/validation_report.md)", priority = 61)]
        public static void Report() { UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ProjectPaths.CampusScene); var m = LoadModel(); ValidationReport.Write(m, LoadTerrain(m), new List<string>(m.warnings)); }

        [MenuItem("MakeSchool/검증/건물 라벨 표시 토글", priority = 62)]
        public static void ToggleLabels() { MakeSchool.Validation.BuildingInfo.showLabels = !MakeSchool.Validation.BuildingInfo.showLabels; SceneView.RepaintAll(); }

        // ------------------------------------------------------------------

        static string Read(string assetPath)
        {
            string p = Path.Combine(ProjectPaths.RepoRoot, assetPath);
            return File.Exists(p) ? File.ReadAllText(p, Encoding.UTF8) : null;
        }

        public static CampusModel LoadModel()
        {
            string c = Read(ProjectPaths.CampusJson);
            if (c == null) throw new FileNotFoundException("campus_local.json 없음. 메뉴 '1 데이터 가져오기'를 먼저 실행하세요.", ProjectPaths.CampusJson);
            return CampusDataLoader.Load(c, Read(ProjectPaths.VWorldJson), Read(ProjectPaths.DemJson));
        }

        public static TerrainModel LoadTerrain(CampusModel m) => TerrainModel.Build(m, Read(ProjectPaths.PlatformsJson));
    }
}
