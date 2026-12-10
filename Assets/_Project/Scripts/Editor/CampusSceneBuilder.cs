using System.Collections.Generic;
using System.Linq;
using MakeSchool.Geo;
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
    /// Campus_Main 씬 조립. 생성기가 관리하는 루트([Environment], [Buildings], [Validation], Player)만 맞춘다.
    /// 이미 있는 오브젝트는 지우지 않고 다시 설정해 fileID를 유지한다(바뀐 것이 없으면 씬 파일도 그대로).
    /// 프리팹은 같은 경로에 재생성되므로 건물 수치만 바뀌면 씬을 다시 조립하지 않아도 반영된다.
    /// </summary>
    public static class CampusSceneBuilder
    {
        /// <summary>부착 부품 루트([Attachments])는 만들기만 하고 내용은 지우지 않는다. 부품 위치를 맞춘 로그를 돌려준다.</summary>
        public static List<string> Build(CampusModel model, TerrainModel terrain)
        {
            var scene = EditorSceneManager.OpenScene(ProjectPaths.CampusScene, OpenSceneMode.Single);
            GameObject Root(string n)
            {
                GameObject keep = null;
                foreach (var go in scene.GetRootGameObjects())
                    if (go.name == n) { if (keep == null) keep = go; else Object.DestroyImmediate(go); }
                return keep != null ? keep : new GameObject(n);
            }
            foreach (var go in scene.GetRootGameObjects()) if (go.name == "Main Camera" || go.name == "Directional Light") Object.DestroyImmediate(go);

            // 조명: 태양 + Procedural Skybox + 하늘 주변광 + Neutral 톤매핑·고정 노출 (베이크 GI 없음, 환경광·반사만 굽기 — 맨 끝)
            var sunGo = Root("Sun");
            var sun = Get<Light>(sunGo);
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.color = Color.white;
            var sc = Get<MakeSchool.Lighting.SunController>(sunGo);
            sc.SetPreset(MakeSchool.Lighting.SunController.Preset.SpringEquinox1200);
            RenderSettings.sun = sun;
            RenderSettings.skybox = CampusLighting.Sky();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            DynamicGI.UpdateEnvironment();
            CampusLighting.SetupClouds(Root("CloudLayer"));
            var vol = Get<UnityEngine.Rendering.Volume>(Root("Global Volume"));
            vol.isGlobal = true; vol.sharedProfile = CampusLighting.Profile();

            SyncPrefabs(Root("[Environment]").transform, new List<string> { TerrainGenerator.TerrainPrefab, TerrainGenerator.SurrPrefab, PathGenerator.Prefab, OutdoorGenerator.Prefab });
            SyncPrefabs(Root("[Buildings]").transform, model.buildings.ConvertAll(b => ProjectPaths.BuildingPrefab(b.code)));

            // 1인칭 플레이어: 정문(B10 공식 마커)에서 캠퍼스(남쪽)를 바라봄
            var gate = model.Find("B10_MainGate");
            Vector2 g = gate != null && !float.IsNaN(gate.marker.x) ? gate.marker : new Vector2(1.6f, 80.5f);
            var player = Root("Player");
            player.transform.position = new Vector3(g.x, terrain.SurfaceHeight(g.x, g.y) + 0.1f, g.y);
            player.transform.rotation = Quaternion.Euler(0, 180, 0);
            Get<CharacterController>(player);
            var fpc = Get<FirstPersonController>(player);
            Get<Interactor>(player);
            Get<MakeSchool.UI.ExplorationHUD>(player).minimap = MinimapGenerator.Generate(model, terrain);
            var camGo = Child(player, "Eye Camera"); camGo.tag = "MainCamera";
            camGo.transform.localPosition = new Vector3(0, fpc.eyeHeight, 0);
            var cam = Get<Camera>(camGo);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = (float)CampusLighting.Cfg()["camera_far_clip_m"]; // 원경 고리(지평선)까지 cam.fieldOfView = 60f;
            CampusLighting.EnablePost(cam);
            Get<AudioListener>(camGo);
            fpc.viewCamera = cam;

            // 검증 도구
            var val = Root("[Validation]");
            val.tag = "EditorOnly";
            var ov = Get<FootprintOverlay>(val);
            ov.campusJson = AssetDatabase.LoadAssetAtPath<TextAsset>(ProjectPaths.CampusJson);
            ov.vworldJson = AssetDatabase.LoadAssetAtPath<TextAsset>(ProjectPaths.VWorldJson);
            var top = Child(val, "TopView Camera (ortho)");
            top.transform.position = new Vector3(0, 300, -15);
            top.transform.rotation = Quaternion.Euler(90, 0, 0);
            var tc = Get<Camera>(top);
            tc.orthographic = true; tc.orthographicSize = 150; tc.farClipPlane = 600; tc.enabled = false;

            // 내부 씬 스트리밍 (PLAN 2.4): 건물 가까이 오면 Interior_<코드>.unity를 additive로 로드
            var st = Get<MakeSchool.Interiors.InteriorStreamer>(Root("[Interiors]"));
            var icfg = InteriorGenerator.Cfg.Load();
            st.entries.Clear();
            foreach (var code in InteriorGenerator.Codes)
            {
                var b = model.Find(code); if (b == null) continue;
                var pts = b.blocks.SelectMany(k => k.Outline()).ToList(); var cxz = Polygon2D.Bounds(pts).center;
                var lay = InteriorGenerator.TryPlan(model, code);
                if (lay != null && lay.lobbyFloor >= 0)
                {
                    var pv = Child(st.gameObject, $"PerfView_{code} 로비 복도");
                    var e = lay.W(InteriorGenerator.LobbyU(lay, icfg), lay.vc);
                    pv.transform.SetPositionAndRotation(new Vector3(e.x, lay.levels[lay.lobbyFloor] + 1.6f, e.y), Quaternion.LookRotation(new Vector3(lay.u.x, 0, lay.u.y)));
                }
                st.entries.Add(new MakeSchool.Interiors.InteriorStreamer.Entry { code = code, scenePath = InteriorGenerator.ScenePath(code), center = new Vector3(cxz.x, b.groundFloorY, cxz.y), loadRadius = icfg.loadRadius, unloadMargin = icfg.unloadMargin });
            }
            Root(AttachmentSync.RootName);
            var log = AttachmentSync.Sync(AttachmentSync.InOpenScene(), model);

            CampusLighting.Probes(Root(CampusLighting.ProbeRoot), terrain.SurfaceHeight);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (!CampusLighting.BakeEnvironment()) Debug.LogWarning("[MakeSchool] 환경광·반사 굽기 실패");
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[MakeSchool] Campus_Main 배치 완료");
            return log;
        }

        static T Get<T>(GameObject go) where T : Component => go.TryGetComponent<T>(out var c) ? c : go.AddComponent<T>();

        static GameObject Child(GameObject parent, string name)
        {
            var t = parent.transform.Find(name);
            if (t != null) return t.gameObject;
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        /// <summary>parent 아래를 주어진 프리팹 인스턴스 하나씩으로 맞춘다. 있는 인스턴스는 유지(씬에서 바꾼 값은 되돌림), 목록에 없는 것은 지운다.</summary>
        static void SyncPrefabs(Transform parent, List<string> paths)
        {
            var have = new Dictionary<string, GameObject>();
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var go = parent.GetChild(i).gameObject;
                string p = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (!paths.Contains(p) || !have.TryAdd(p, go)) Object.DestroyImmediate(go);
            }
            for (int i = 0; i < paths.Count; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (prefab == null) { Debug.LogWarning($"[MakeSchool] 프리팹 없음: {paths[i]}"); continue; }
                if (have.TryGetValue(paths[i], out var go))
                {
                    PrefabUtility.RevertPrefabInstance(go, InteractionMode.AutomatedAction);
                    go.transform.SetLocalPositionAndRotation(prefab.transform.localPosition, prefab.transform.localRotation); // 루트 위치는 되돌리기 대상이 아님
                }
                else go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.SetSiblingIndex(i);
            }
        }
    }
}
