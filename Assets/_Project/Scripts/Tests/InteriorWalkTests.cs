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
    /// 실내가 있는 건물마다 외관 출입구 밖에서 실제 CharacterController로 걸어 들어가 계단으로 맨 위층까지 오른다.
    /// 경로는 내부 생성기가 만든 interior_route_<코드>.json(계단실·복도 배치는 가정)이다.
    /// </summary>
    public class InteriorWalkTests
    {
        [Serializable] class Pt { public float x, y, z; }
        [Serializable] class Route { public string code; public float top_floor_y; public List<Pt> points = new(); }

        static IEnumerable<string> Codes() => System.Linq.Enumerable.Select(Directory.GetFiles("Assets/_Project/Data", "interior_route_*.json"), f => Path.GetFileNameWithoutExtension(f).Substring("interior_route_".Length));

        [UnityTest, Timeout(300000)]
        public IEnumerator WalksInFromTheEntranceAndClimbsToTheTopFloor([ValueSource(nameof(Codes))] string code)
        {
            string route = $"Assets/_Project/Data/interior_route_{code}.json";
            if (!File.Exists(route)) Assert.Ignore("내부 경로 없음: 전체 재생성 먼저");
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/Campus_Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            foreach (var st0 in UnityEngine.Object.FindObjectsByType<InteriorStreamer>(FindObjectsSortMode.None)) st0.enabled = false; // 다른 건물 실내 씬이 저절로 로드되지 않게
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/_Project/Scenes/Interiors/Interior_{code}.unity", new LoadSceneParameters(LoadSceneMode.Additive));
            for (int k = 0; k < 120 && !SceneManager.GetSceneByPath($"Assets/_Project/Scenes/Interiors/Interior_{code}.unity").isLoaded; k++) yield return null;
            yield return null;
            Assert.IsTrue(SceneManager.GetSceneByPath($"Assets/_Project/Scenes/Interiors/Interior_{code}.unity").isLoaded, "내부 씬이 로드되지 않음");
            var r = JsonUtility.FromJson<Route>(File.ReadAllText(route));
            var fp = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>(); fp.enabled = false;
            var portal = System.Linq.Enumerable.First(UnityEngine.Object.FindObjectsByType<InteriorPortal>(FindObjectsSortMode.None), x => x.exteriorName == code + "_Exterior"); portal.enabled = false;
            var streamer = UnityEngine.Object.FindFirstObjectByType<InteriorStreamer>(); if (streamer != null) streamer.enabled = false;
            var cc = fp.GetComponent<CharacterController>();
            var p0 = r.points[0];
            Assert.IsTrue(Physics.Raycast(new Vector3(p0.x, p0.y + 5, p0.z), Vector3.down, out var hit, 20f), "출입구 밖 지면 없음");
            cc.enabled = false; fp.transform.position = hit.point + Vector3.up * 0.05f; cc.enabled = true;
            Physics.SyncTransforms();
            portal.Tick(fp.transform.position);
            bool checkedInside = false;
            for (int i = 1; i < r.points.Count; i++)
            {
                var w = r.points[i]; float t = 0;
                // 걷는 속도로 그 구간 길이를 가는 시간에 여유를 둔 제한(긴 곧은 복도도 있음, 흥학관 1층 33.7 m)
                float limit = Mathf.Max(20f, 10f + 1.5f * new Vector2(w.x - fp.transform.position.x, w.z - fp.transform.position.z).magnitude);
                while (new Vector2(w.x - fp.transform.position.x, w.z - fp.transform.position.z).magnitude > 0.15f)
                {
                    var d = new Vector3(w.x - fp.transform.position.x, 0, w.z - fp.transform.position.z);
                    fp.transform.rotation = Quaternion.LookRotation(d);
                    fp.Step(new Vector2(0, 1), false, false, 1f / 60f); t += 1f / 60f;
                    portal.Tick(fp.transform.position);
                    Assert.Less(t, limit, $"{i}번째 지점 ({w.x:0.0}, {w.y:0.0}, {w.z:0.0})에서 막힘: {fp.transform.position}");
                }
                Assert.AreEqual(w.y, fp.transform.position.y, 0.35f, $"{i}번째 지점 높이");
                // 출입구를 지나 건물 외곽선 안에 처음 들어선 지점(문 앞 외부 계단이 있으면 그 계단·참 뒤)
                var q = new Vector2(w.x, w.z);
                if (!checkedInside && (MakeSchool.Geo.Polygon2D.Contains(portal.inner, q) || portal.extra.Exists(ring => MakeSchool.Geo.Polygon2D.Contains(ring.pts, q))))
                { Assert.IsTrue(portal.inside, $"출입구를 지나면 실내로 판정 ({i}번째 지점)"); Assert.IsFalse(fp.viewCamera.useOcclusionCulling, "실내에서는 카메라 Occlusion Culling 끔(외관 매스 안이라 천장이 가려짐)"); checkedInside = true; }
                if (i % 8 == 0) yield return null;
            }
            Assert.IsTrue(checkedInside, "경로가 건물 외곽선 안으로 들어가지 않음");
            Assert.AreEqual(r.top_floor_y, fp.transform.position.y, 0.3f, "맨 위층 바닥");
        }
    }
}
#endif
