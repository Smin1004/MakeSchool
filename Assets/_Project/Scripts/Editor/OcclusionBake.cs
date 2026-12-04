using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MakeSchool.EditorTools
{
    /// <summary>Campus_Main의 Occlusion Culling 데이터를 굽는다(외관·지형·주변). 실내 씬은 따로 굽지 않는다.</summary>
    public static class OcclusionBake
    {
        public static string Bake()
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.CampusScene, OpenSceneMode.Single);
            StaticOcclusionCulling.smallestOccluder = 5f; StaticOcclusionCulling.smallestHole = 0.25f; StaticOcclusionCulling.backfaceThreshold = 100f;
            var t = System.Diagnostics.Stopwatch.StartNew();
            bool ok = StaticOcclusionCulling.Compute();
            EditorSceneManager.SaveScene(scene);
            string data = Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.Scenes, "Campus_Main", "OcclusionCullingData.asset");
            long size = File.Exists(data) ? new FileInfo(data).Length : -1;
            return $"Occlusion Culling 굽기: {(ok ? "성공" : "실패")}, {t.Elapsed.TotalSeconds:0} 초, 데이터 {size / 1024} KB (smallestOccluder 5 m, smallestHole 0.25 m)";
        }
    }
}
