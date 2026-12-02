using System.Collections;
using MakeSchool.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MakeSchool.Tests
{
    /// <summary>1인칭 컨트롤러의 속도·계단·경사 테스트 (PlayMode, 실제 CharacterController). 앞 = +Z.</summary>
    public class FirstPersonControllerTests
    {
        const float Dt = 1f / 60f;
        GameObject _world;
        FirstPersonController _fp;

        UnityEngine.SceneManagement.Scene _scene;

        /// <summary>다른 테스트가 연 씬(Campus_Main)의 지형과 겹치지 않게, 빈 씬만 남기고 실행한다.</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _scene = UnityEngine.SceneManagement.SceneManager.CreateScene("fp-test-" + System.Guid.NewGuid().ToString("N"));
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(_scene);
            for (int i = UnityEngine.SceneManagement.SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (s != _scene && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(s);
            }
            Assert.IsEmpty(Object.FindObjectsByType<Collider>(FindObjectsSortMode.None), "테스트 시작 전에 다른 충돌체가 남아 있음");
            _world = new GameObject("world");
            Box(new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60)); // 윗면 y = 0
            var go = new GameObject("player"); go.transform.SetParent(_world.transform);
            go.transform.position = new Vector3(0, 0.05f, 0);
            go.AddComponent<CharacterController>();
            _fp = go.AddComponent<FirstPersonController>();
            _fp.enabled = false; // Update 대신 Step을 직접 호출
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_world);

        GameObject Box(Vector3 c, Vector3 size, float pitch = 0)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.transform.SetParent(_world.transform); g.transform.position = c; g.transform.localScale = size;
            g.transform.rotation = Quaternion.Euler(pitch, 0, 0);
            return g;
        }

        /// <summary>z0에서 시작해 위로 올라가는 경사판 (윗면이 (0, z0)을 지남).</summary>
        void Ramp(float z0, float deg, float length)
        {
            const float th = 0.5f;
            float a = deg * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a)), up = new Vector3(0, Mathf.Cos(a), -Mathf.Sin(a));
            Box(new Vector3(0, 0, z0) + dir * (length * 0.5f) - up * (th * 0.5f), new Vector3(6, th, length), -deg);
        }

        void Walk(float seconds, bool run = false, float dir = 1f, System.Action each = null)
        {
            Physics.SyncTransforms();
            for (float t = 0; t < seconds; t += Dt) { _fp.Step(new Vector2(0, dir), run, false, Dt); each?.Invoke(); }
        }

        Vector3 Pos => _fp.transform.position;

        [UnityTest]
        public IEnumerator WalkAndRunSpeed()
        {
            yield return null;
            Walk(0.5f); float z = Pos.z; Walk(5f);
            Assert.AreEqual(1.4f, (Pos.z - z) / 5f, 0.05f, "걷기 m/s");
            z = Pos.z; Walk(3f, run: true);
            Assert.AreEqual(4.0f, (Pos.z - z) / 3f, 0.1f, "달리기 m/s");
        }

        [UnityTest]
        public IEnumerator EyeHeightIs1_6()
        {
            var cam = new GameObject("cam"); cam.transform.SetParent(_world.transform);
            var go = new GameObject("p2"); go.transform.SetParent(_world.transform); go.transform.position = new Vector3(5, 0.05f, 0);
            cam.transform.SetParent(go.transform, false); cam.AddComponent<Camera>();
            go.AddComponent<CharacterController>();
            var fp = go.AddComponent<FirstPersonController>(); fp.enabled = false;
            yield return null;
            Physics.SyncTransforms();
            for (int i = 0; i < 60; i++) fp.Step(Vector2.zero, false, false, Dt);
            Assert.AreEqual(1.6f, cam.transform.position.y, 0.05f, "바닥에서 눈높이");
        }

        // 일반 계단(단 높이 0.15~0.18 m, 디딤판 0.28~0.30 m)과 법적 상한에 가까운 0.20 m
        [UnityTest]
        public IEnumerator ClimbsStairs([Values(0.15f, 0.18f, 0.20f)] float riser, [Values(false, true)] bool run)
        {
            const int n = 20; const float tread = 0.28f;
            for (int i = 0; i < n; i++)
            {
                float h = riser * (i + 1);
                Box(new Vector3(0, h * 0.5f, 2 + tread * i + 5), new Vector3(4, h, 10));
            }
            yield return null;
            Walk(run ? 2.6f : 6.5f, run);
            Assert.AreEqual(riser * n, Pos.y, 0.1f, $"단 {riser} m × {n}단을 올라간 높이, z = {Pos.z:0.00}");
        }

        [UnityTest]
        public IEnumerator StepLimit()
        {
            Box(new Vector3(0, 0.15f, 7), new Vector3(4, 0.30f, 10));
            yield return null;
            Walk(3f);
            Assert.AreEqual(0.30f, Pos.y, 0.08f, "0.30 m 턱은 오른다");
        }

        [UnityTest]
        public IEnumerator HighStepBlocks()
        {
            Box(new Vector3(0, 0.25f, 7), new Vector3(4, 0.50f, 10));
            yield return null;
            Walk(4f);
            Assert.Less(Pos.y, 0.1f, "0.50 m 턱은 막힌다");
            Assert.Less(Pos.z, 2.0f);
        }

        [UnityTest]
        public IEnumerator ClimbsWalkableSlope([Values(10f, 25f, 40f)] float deg)
        {
            Ramp(2, deg, 12);
            yield return null;
            Walk(6f);
            float expected = Mathf.Max(0, Pos.z - 2) * Mathf.Tan(deg * Mathf.Deg2Rad);
            Assert.Greater(Pos.z, 5f, "경사에서 앞으로 나아간다");
            Assert.AreEqual(expected, Pos.y, 0.25f);
        }

        [UnityTest]
        public IEnumerator SteepSlopeBlocks([Values(55f, 70f)] float deg)
        {
            Ramp(2, deg, 8);
            yield return null;
            Walk(6f);
            Assert.Less(Pos.y, 0.6f, $"{deg}도 경사는 오르지 못한다 (y = {Pos.y:0.00})");
        }

        [UnityTest]
        public IEnumerator StaysGroundedDownhill([Values(20f, 40f)] float deg)
        {
            Ramp(2, deg, 14);
            var cc = _fp.GetComponent<CharacterController>();
            cc.enabled = false;
            float z = 2 + 12 * Mathf.Cos(deg * Mathf.Deg2Rad);
            _fp.transform.position = new Vector3(0, (z - 2) * Mathf.Tan(deg * Mathf.Deg2Rad) + 0.1f, z);
            cc.enabled = true;
            yield return null;
            Walk(0.3f, dir: 0);
            int air = 0, n = 0;
            Walk(1.5f, run: true, dir: -1, each: () => { n++; if (!_fp.IsGrounded) air++; });
            Assert.LessOrEqual(air, n / 10, $"달려 내려갈 때 공중 프레임 {air}/{n}");
        }
    }
}
