using MakeSchool.Data;
using MakeSchool.EditorTools.Generation;
using MakeSchool.Player;
using MakeSchool.Validation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MakeSchool.EditorTools
{
    /// <summary>
    /// Campus_Main 씬 조립. 생성기가 관리하는 루트([Environment], [Buildings], [Validation], Player)만 지우고 다시 만든다.
    /// 프리팹은 같은 경로에 재생성되므로 건물 수치만 바뀌면 씬을 다시 조립하지 않아도 반영된다.
    /// </summary>
    public static class CampusSceneBuilder
    {
        public static readonly string[] ManagedRoots = { "[Environment]", "[Buildings]", "[Validation]", "Player", "Main Camera" };

        public static void Build(CampusModel model, TerrainModel terrain)
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.CampusScene, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects())
                if (System.Array.IndexOf(ManagedRoots, go.name) >= 0) Object.DestroyImmediate(go);

            var env = new GameObject("[Environment]");
            Place(TerrainGenerator.TerrainPrefab, env.transform);
            Place(TerrainGenerator.SurrPrefab, env.transform);

            var blds = new GameObject("[Buildings]");
            foreach (var b in model.buildings) Place(ProjectPaths.BuildingPrefab(b.code), blds.transform);

            // 1인칭 플레이어: 정문(B10 공식 마커)에서 캠퍼스(남쪽)를 바라봄
            var gate = model.Find("B10_MainGate");
            Vector2 g = gate != null && !float.IsNaN(gate.marker.x) ? gate.marker : new Vector2(1.6f, 80.5f);
            var player = new GameObject("Player");
            player.transform.position = new Vector3(g.x, terrain.SurfaceHeight(g.x, g.y) + 0.1f, g.y);
            player.transform.rotation = Quaternion.Euler(0, 180, 0);
            player.AddComponent<CharacterController>();
            var fpc = player.AddComponent<FirstPersonController>();
            var camGo = new GameObject("Eye Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0, fpc.eyeHeight, 0);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 1500f; cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            fpc.viewCamera = cam;

            // 검증 도구
            var val = new GameObject("[Validation]");
            val.tag = "EditorOnly";
            var ov = val.AddComponent<FootprintOverlay>();
            ov.campusJson = AssetDatabase.LoadAssetAtPath<TextAsset>(ProjectPaths.CampusJson);
            ov.vworldJson = AssetDatabase.LoadAssetAtPath<TextAsset>(ProjectPaths.VWorldJson);
            var top = new GameObject("TopView Camera (ortho)");
            top.transform.SetParent(val.transform, false);
            top.transform.position = new Vector3(0, 300, -15);
            top.transform.rotation = Quaternion.Euler(90, 0, 0);
            var tc = top.AddComponent<Camera>();
            tc.orthographic = true; tc.orthographicSize = 150; tc.farClipPlane = 600; tc.enabled = false;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[MakeSchool] Campus_Main 배치 완료");
        }

        static GameObject Place(string prefabPath, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) { Debug.LogWarning($"[MakeSchool] 프리팹 없음: {prefabPath}"); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            return go;
        }
    }
}
