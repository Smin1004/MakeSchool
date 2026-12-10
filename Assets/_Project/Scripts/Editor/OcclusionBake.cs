using System.IO;
using System.Linq;
using MakeSchool.EditorTools.Generation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MakeSchool.EditorTools
{
    /// <summary>
    /// Occlusion Culling 데이터를 굽는다. 실행 중에는 데이터 하나만 쓰이므로 Campus_Main과 실내 씬(있는 것)을 함께 열고 한 번에 굽는다
    /// (실내 씬은 스트리머가 additive로 로드해도 같은 데이터를 쓴다).
    /// </summary>
    public static class OcclusionBake
    {
        public static string Bake()
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.CampusScene, OpenSceneMode.Single);
            var interiors = InteriorGenerator.Codes.Select(InteriorGenerator.ScenePath).Where(p => File.Exists(Path.Combine(ProjectPaths.RepoRoot, p)))
                .Select(p => EditorSceneManager.OpenScene(p, OpenSceneMode.Additive)).ToList();
            SceneManagerSetActive(scene);
            StaticOcclusionCulling.smallestOccluder = 5f; StaticOcclusionCulling.smallestHole = 0.25f; StaticOcclusionCulling.backfaceThreshold = 100f;
            var t = System.Diagnostics.Stopwatch.StartNew();
            bool ok = StaticOcclusionCulling.Compute();
            EditorSceneManager.SaveScene(scene);
            foreach (var s in interiors) { EditorSceneManager.SaveScene(s); EditorSceneManager.CloseScene(s, true); }
            string data = Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Scenes, "Campus_Main", "OcclusionCullingData.asset");
            long size = File.Exists(data) ? new FileInfo(data).Length : -1;
            return $"Occlusion Culling 굽기: {(ok ? "성공" : "실패")}, Campus_Main + 실내 씬 {interiors.Count}개 함께, {t.Elapsed.TotalSeconds:0} 초, 데이터 {size / 1024} KB (smallestOccluder 5 m, smallestHole 0.25 m)";
        }

        static void SceneManagerSetActive(UnityEngine.SceneManagement.Scene s) => UnityEngine.SceneManagement.SceneManager.SetActiveScene(s);
    }
}
