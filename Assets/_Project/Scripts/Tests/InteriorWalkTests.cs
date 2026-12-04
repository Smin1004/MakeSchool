#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using MakeSchool.Interiors;
using MakeSchool.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MakeSchool.Tests
{
    /// <summary>
    /// 세종관 외관 출입구 밖에서 실제 CharacterController로 걸어 들어가 계단으로 맨 위층까지 오른다.
    /// 경로는 내부 생성기가 만든 interior_route_B03_Sejong.json(계단실·복도 배치는 가정)이다.
    /// </summary>
    public class InteriorWalkTests
    {
        [Serializable] class Pt { public float x, y, z; }
        [Serializable] class Route { public string code; public float top_floor_y; public List<Pt> points = new(); }

        [UnityTest, Timeout(300000)]
        public IEnumerator WalksInFromTheEntranceAndClimbsToTheTopFloor()
        {
            const string route = "Assets/_Project/Data/interior_route_B03_Sejong.json";
            if (!File.Exists(route)) Assert.Ignore("내부 경로 없음: 전체 재생성 먼저");
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/Campus_Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/Interiors/Interior_B03_Sejong.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            for (int k = 0; k < 120 && UnityEngine.Object.FindFirstObjectByType<InteriorPortal>() == null; k++) yield return null;
            Assert.IsTrue(SceneManager.GetSceneByPath("Assets/_Project/Scenes/Interiors/Interior_B03_Sejong.unity").isLoaded, "내부 씬이 로드되지 않음");
            var r = JsonUtility.FromJson<Route>(File.ReadAllText(route));
            var fp = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>(); fp.enabled = false;
            var portal = UnityEngine.Object.FindFirstObjectByType<InteriorPortal>(); portal.enabled = false;
            var streamer = UnityEngine.Object.FindFirstObjectByType<InteriorStreamer>(); if (streamer != null) streamer.enabled = false;
            var cc = fp.GetComponent<CharacterController>();
            var p0 = r.points[0];
            Assert.IsTrue(Physics.Raycast(new Vector3(p0.x, p0.y + 5, p0.z), Vector3.down, out var hit, 20f), "출입구 밖 지면 없음");
            cc.enabled = false; fp.transform.position = hit.point + Vector3.up * 0.05f; cc.enabled = true;
            Physics.SyncTransforms();
            portal.Tick(fp.transform.position);
            for (int i = 1; i < r.points.Count; i++)
            {
                var w = r.points[i]; float t = 0;
                while (new Vector2(w.x - fp.transform.position.x, w.z - fp.transform.position.z).magnitude > 0.15f)
                {
                    var d = new Vector3(w.x - fp.transform.position.x, 0, w.z - fp.transform.position.z);
                    fp.transform.rotation = Quaternion.LookRotation(d);
                    fp.Step(new Vector2(0, 1), false, false, 1f / 60f); t += 1f / 60f;
                    portal.Tick(fp.transform.position);
                    Assert.Less(t, 20f, $"{i}번째 지점 ({w.x:0.0}, {w.y:0.0}, {w.z:0.0})에서 막힘: {fp.transform.position}");
                }
                Assert.AreEqual(w.y, fp.transform.position.y, 0.35f, $"{i}번째 지점 높이");
                if (i == 1) Assert.IsTrue(portal.inside, "출입구를 지나면 실내로 판정");
                if (i % 8 == 0) yield return null;
            }
            Assert.AreEqual(r.top_floor_y, fp.transform.position.y, 0.3f, "맨 위층 바닥");
        }
    }
}
#endif
