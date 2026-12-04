using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MakeSchool.EditorTools.Validation
{
    /// <summary>성능 측정용 Windows 빌드 (Builds/PerfProbe, git 제외). 실행: MakeSchool.exe -perfprobe 결과.md</summary>
    public static class PerfBuild
    {
        [MenuItem("MakeSchool/검증/성능 측정용 빌드 (Builds/PerfProbe)", priority = 63)]
        public static void Build()
        {
            string exe = Path.Combine(ProjectPaths.RepoRoot, "Builds", "PerfProbe", "MakeSchool.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(exe));
            var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectPaths.CampusScene }.Concat(MakeSchool.EditorTools.Generation.InteriorGenerator.Codes.Select(MakeSchool.EditorTools.Generation.InteriorGenerator.ScenePath)).ToArray(), locationPathName = exe,
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.None,
            });
            Debug.Log($"[MakeSchool] 빌드 {rep.summary.result}, 오류 {rep.summary.totalErrors}, {rep.summary.totalSize / 1048576} MB");
            if (rep.summary.result != BuildResult.Succeeded) throw new System.Exception("빌드 실패: " + rep.summary.result);
        }
    }
}
