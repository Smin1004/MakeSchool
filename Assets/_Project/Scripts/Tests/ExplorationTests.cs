#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using MakeSchool.Interiors;
using MakeSchool.Player;
using MakeSchool.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MakeSchool.Tests
{
    /// <summary>탐방 기본기: E로 문 열기, 화면의 건물 이름·층.</summary>
    public class ExplorationTests
    {
        const string Interior = "Assets/_Project/Scenes/Interiors/Interior_B03_Sejong.unity";

        static IEnumerator Load()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/Campus_Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            foreach (var st in Object.FindObjectsByType<InteriorStreamer>(FindObjectsSortMode.None)) st.enabled = false;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Interior, new LoadSceneParameters(LoadSceneMode.Additive));
            for (int k = 0; k < 120 && !SceneManager.GetSceneByPath(Interior).isLoaded; k++) yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator InteractKeyOpensTheDoorInFront()
        {
            yield return Load();
            var fp = Object.FindFirstObjectByType<FirstPersonController>(); fp.enabled = false;
            var door = Object.FindObjectsByType<InteriorDoor>(FindObjectsSortMode.None).First(d => d.name.StartsWith("Door_F1_"));
            var panel = door.GetComponentInChildren<BoxCollider>();
            Vector3 c = panel.bounds.center, toRoom = door.openAngle > 0 ? -door.transform.forward : door.transform.forward;
            // 복도 쪽(실 반대쪽) 1.2 m 앞에서 문을 본다
            var cc = fp.GetComponent<CharacterController>(); cc.enabled = false;
            fp.transform.position = new Vector3(c.x, door.transform.position.y + 0.05f, c.z) - toRoom * 1.2f;
            fp.transform.rotation = Quaternion.LookRotation(new Vector3(toRoom.x, 0, toRoom.z));
            fp.viewCamera.transform.localRotation = Quaternion.Euler(10, 0, 0);
            cc.enabled = true; Physics.SyncTransforms();
            var hit = fp.GetComponent<Interactor>().TryInteract();
            Assert.AreSame(door, hit, "눈앞의 문을 잡아야 함");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(90f, door.CurrentAngle, 1f);
            // 열린 문짝을 보고 다시 누른다
            var cam = fp.viewCamera.transform; var oc = panel.bounds.center;
            cam.rotation = Quaternion.LookRotation(oc - cam.position);
            Assert.AreSame(door, fp.GetComponent<Interactor>().TryInteract(), "열린 문을 잡아야 함");
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(0f, door.CurrentAngle, 1f, "다시 누르면 닫힘");
        }

        [UnityTest]
        public IEnumerator HudShowsOfficialNameAndFloorInside()
        {
            yield return Load();
            var hud = Object.FindFirstObjectByType<ExplorationHUD>(); Assert.IsNotNull(hud);
            Assert.IsNotNull(hud.minimap); Assert.IsNotNull(hud.minimap.texture);
            var portal = Object.FindObjectsByType<InteriorPortal>(FindObjectsSortMode.None).First(p => p.exteriorName == "B03_Sejong_Exterior");
            Assert.AreEqual("세종관", portal.displayName);
            // 건물 밖 3 m: 이름만
            var c = MakeSchool.Geo.Polygon2D.Centroid(portal.inner);
            var edge = portal.inner.OrderBy(p => p.x).First();
            portal.Tick(new Vector3(edge.x - 3.3f, 20, edge.y));
            Assert.IsFalse(portal.inside);
            Assert.AreEqual("세종관", hud.Compute(new Vector3(edge.x - 3.3f, portal.levels[1] + 0.1f, edge.y)));
            // 실내 3층
            int f3 = portal.floorNames.IndexOf("3");
            var inside = new Vector3(c.x, portal.levels[f3] + 0.1f, c.y);
            portal.Tick(inside); Assert.IsTrue(portal.inside);
            Assert.AreEqual("세종관 · 3층", hud.Compute(inside));
            Assert.AreEqual("세종관 · 지하 1층", hud.Compute(new Vector3(c.x, portal.levels[0] + 0.1f, c.y)));
        }
    }
}
#endif
