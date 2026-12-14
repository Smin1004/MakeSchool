using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
        static readonly string[] DataFiles = { "campus_local.json", "vworld_measurements.json", "terrain_dem30m.json", "environment.json" };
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
            FacadeModules.Begin(); EntranceApproach.Last.Clear(); EntranceApproach.All.Clear(); BuildingGenerator.RuleB.Clear(); SurfaceTextures.Reset(); SurfaceTextures.PrepareAll(); SurroundingFacade.Reset(); TerraceBridge.Reset(); StreetPaving.Reset();
            log.AddRange(model.warnings.ConvertAll(w => "데이터: " + w));
            log.AddRange(TerrainGenerator.GenerateTerrain(model, terrain));
            log.AddRange(TerrainGenerator.GenerateSurroundings(model, terrain));
            log.AddRange(PathGenerator.Generate(model, terrain));
            log.AddRange(OutdoorGenerator.Generate(model, terrain));
            var doorless = new List<string>();
            foreach (var r in BuildingGenerator.GenerateAll(model, terrain))
            {
                log.Add($"{r.code}: 삼각형 LOD0 {r.lod0} / LOD1 {r.lod1} / LOD2 {r.lod2}, 관측 입면을 적용한 벽 {r.facadeWalls}개(색만 포함), 창 {r.windows}개(벽에 들인 창 {r.recessed}개) → {r.prefabPath}");
                foreach (var n in r.notes) log.Add($"  {r.code} {n}");
                foreach (var n in r.notes) if (n.StartsWith("문: ") && n.Contains("→ 문 없음") && !n.Contains("차량") /* 29단계: "유리/철문 없음"(문 종류 자료 없음)은 빼기 */) doorless.Add($"{r.code} {n.Substring(3)}");
            }
            log.Add(FacadeModules.End()); EntranceApproach.Save();
            {
                var rb = BuildingGenerator.RuleB;
                log.Add($"28단계 규칙 b(출입구 문턱 {FacadeConfig.D("approach_min_rise_m"):0.0} m 넘으면 문 앞 계단, 추정): 문 {rb.Count}곳, 계단 {rb.Count(q => q.steps > 0)}곳, 자료 계단 우선 {rb.Count(q => q.dataStair != null)}곳, 지면이 문보다 높음 {rb.Count(q => q.groundY - q.doorY > 0.1f)}곳 | "
                    + string.Join("; ", rb.Select(q => $"{q.code}#{q.entrance} 문 Y {q.doorY:0.00}·앞 지면 {q.groundY:0.00}(차 {q.doorY - q.groundY:+0.00;-0.00}) → " + (q.dataStair != null ? "자료 " + q.dataStair : q.steps > 0 ? q.steps + "단" : q.groundY - q.doorY > 0.1f ? "확인 필요(지면이 높음)" : "계단 없음(0.1 m 이하)")))
                    + (doorless.Count > 0 ? $" | 문을 못 놓아 규칙 b를 적용 못 한 출입구 {doorless.Count}곳(확인 필요): " + string.Join("; ", doorless) : ""));
            }
            foreach (var e in SupportCheck.Run(model)) if (!e.Ok) { log.Add("경고 " + e); Debug.LogWarning("[MakeSchool] " + e); }
            log.AddRange(CampusSceneBuilder.Build(model, terrain));
            log.AddRange(InteriorGenerator.GenerateAll(model));
            log.Add(OcclusionBake.Bake());
            ValidationReport.Write(model, terrain, log);
            if (captures) { CampusCapture.CaptureAll(model); CompareCapture.CaptureAll(model); CampusCapture.CaptureInteriors(); }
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
            WriteSource(Git("log -1 --format=%H -- Reference").Trim(), "Reference/ 폴더 복사 (그 폴더를 마지막으로 바꾼 커밋)");
            AssetDatabase.Refresh();
            Debug.Log("[MakeSchool] Reference/ → Data/ 복사 완료");
        }

        [MenuItem("MakeSchool/1b 데이터 가져오기 (P0 브랜치, 병합 전 테스트용)", priority = 21)]
        public static void ImportFromBranchMenu() => ImportFromBranch(EditorPrefs.GetString(BranchPref, "claude/phase0-reference-data-7c1de9"));

        /// <summary>배치용: -p0commit &lt;해시&gt;의 Reference 데이터를 Data/로 꺼낸다.</summary>
        public static void ImportFromCommitArg()
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "-p0commit");
            if (i < 0 || i + 1 >= a.Length) throw new System.ArgumentException("-p0commit <해시> 필요");
            ImportFromRevision(a[i + 1]);
        }

        public static string Git(string args)
        {
            var psi = new ProcessStartInfo("git", args)
            {
                WorkingDirectory = ProjectPaths.RepoRoot, RedirectStandardOutput = true,
                UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = new UTF8Encoding(false),
            };
            using var p = Process.Start(psi);
            string text = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) throw new System.InvalidOperationException($"git {args} 실패 (종료 코드 {p.ExitCode})");
            return text;
        }

        static void WriteSource(string commit, string how)
        {
            File.WriteAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.DataSource),
                "{\n  \"commit\": \"" + commit + "\",\n  \"how\": \"" + how + "\",\n  \"files\": [\"" + string.Join("\", \"", DataFiles) + "\"]\n}\n", new UTF8Encoding(false));
        }

        public static void ImportFromBranch(string branch) => ImportFromRevision("refs/heads/" + branch);

        /// <summary>세 파일을 모두 같은 커밋에서 꺼내고 출처를 data_source.json에 기록한다. 하나라도 실패하면 아무것도 쓰지 않는다.</summary>
        public static void ImportFromRevision(string rev)
        {
            ProjectPaths.EnsureFolder(ProjectPaths.Data);
            string commit = Git($"rev-parse --verify {rev}^{{commit}}").Trim();
            var texts = new List<string>();
            foreach (var f in DataFiles) texts.Add(Git($"show {commit}:Reference/{f}"));
            for (int i = 0; i < DataFiles.Length; i++)
                File.WriteAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Data, DataFiles[i]), texts[i], new UTF8Encoding(false));
            WriteSource(commit, "git show <commit>:Reference/<file>");
            AssetDatabase.Refresh();
            Debug.Log($"[MakeSchool] {commit}의 Reference → Data/ 복사 완료");
        }

        [MenuItem("MakeSchool/2 건물 생성", priority = 40)]
        public static void GenerateBuildings()
        {
            var m = LoadModel(); EntranceApproach.Last.Clear();
            foreach (var r in BuildingGenerator.GenerateAll(m, LoadTerrain(m)))
                Debug.Log($"[MakeSchool] {r.code}: tris {r.triangles}\n{string.Join("\n", r.notes)}");
            EntranceApproach.Save();
        }

        [MenuItem("MakeSchool/3 지형·주변 블록·길 생성", priority = 41)]
        public static void GenerateTerrain()
        {
            var m = LoadModel(); var t = LoadTerrain(m);
            var log = TerrainGenerator.GenerateTerrain(m, t);
            log.AddRange(TerrainGenerator.GenerateSurroundings(m, t));
            log.AddRange(PathGenerator.Generate(m, t));
            log.AddRange(OutdoorGenerator.Generate(m, t));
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
            var m = CampusDataLoader.Load(c, Read(ProjectPaths.VWorldJson), Read(ProjectPaths.DemJson), Read(ProjectPaths.EnvironmentJson));
            string nbh = Read(ProjectPaths.NeighborhoodJson);
            if (nbh != null)
            {
                var (rep, add) = CampusDataLoader.ParseNeighborhood(nbh, m);
                m.warnings.Add($"neighborhood.json(30단계): 주변 건물 {rep}동 바꿈·{add}동 더함(OSM 반경 800 m, 높이 규칙 포함)");
            }
            string views = Read(ProjectPaths.CompareViewsJson);
            if (views != null)
                foreach (Newtonsoft.Json.Linq.JObject v in Newtonsoft.Json.Linq.JObject.Parse(views)["views"])
                    if (((string)v["ground_conf"] ?? "").StartsWith("관측"))
                        m.viewGround.Add(new SpotElevation { name = "로드뷰 " + (string)v["view_id"], pos = new Vector2((float)v["x"], (float)v["z"]), y = (float)v["ground_y"] });
            return m;
        }

        public static TerrainModel LoadTerrain(CampusModel m) => TerrainModel.Build(m, Read(ProjectPaths.PlatformsJson), Read(ProjectPaths.PathWidthsJson));
    }
}
