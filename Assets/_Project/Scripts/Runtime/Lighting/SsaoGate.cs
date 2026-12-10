using System.Collections.Generic;
using MakeSchool.Interiors;
using UnityEngine;

namespace MakeSchool.Lighting
{
    /// <summary>
    /// 25단계: URP SSAO(렌더러 기능)를 실내에서만 켠다. 밖에서 켜 두면 1회 측정에서 약 10 fps(2 fps 기준 초과)가 떨어져서다.
    /// 카메라 위치가 어느 InteriorPortal(로드된 실내 씬)의 출입구 상자나 안쪽 외곽선 안이면 켜고, 아니면 끈다(0.25초마다).
    /// 렌더러 자산의 원래 상태는 끝날 때 되돌린다(편집기 플레이에서 자산이 바뀐 채 남지 않게).
    /// </summary>
    public class SsaoGate : MonoBehaviour
    {
        /// <summary>true면 위치와 상관없이 끈 채로 둔다(PerfProbe -nossao).</summary>
        public static bool forceOff;

        static List<(ScriptableObject feature, bool original)> _features;
        static bool? _state;
        float _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<SsaoGate>() != null) return;
            var go = new GameObject("__SsaoGate"); DontDestroyOnLoad(go);
            go.AddComponent<SsaoGate>();
            Set(false);
        }

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            var cam = Camera.main;
            Set(!forceOff && cam != null && Indoors(cam.transform.position));
        }

        void OnDestroy() => Restore();
        void OnApplicationQuit() => Restore();

        /// <summary>p가 로드된 실내(출입구 상자 또는 안쪽 외곽선) 안인가.</summary>
        public static bool Indoors(Vector3 p)
        {
            foreach (var portal in FindObjectsByType<InteriorPortal>(FindObjectsSortMode.None))
                if (portal.Covers(p)) return true;
            return false;
        }

        /// <summary>SSAO 기능을 켜거나 끈다. 바꾼 기능 수를 돌려준다.</summary>
        public static int Set(bool on)
        {
            Collect();
            if (_state == on) return _features.Count;
            foreach (var f in _features) Activate(f.feature, on);
            _state = on;
            return _features.Count;
        }

        /// <summary>렌더러 자산의 SSAO 기능을 원래 상태로 되돌린다.</summary>
        public static void Restore()
        {
            if (_features == null) return;
            foreach (var f in _features) Activate(f.feature, f.original);
            _features = null; _state = null;
        }

        static void Collect()
        {
            if (_features != null) return;
            _features = new();
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; if (rp == null) return;
            var list = rp.GetType().GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(rp) as System.Array;
            if (list == null) return;
            foreach (var d in list)
            {
                if (d == null || d.GetType().GetProperty("rendererFeatures")?.GetValue(d) is not System.Collections.IList feats) continue;
                foreach (var f in feats)
                    if (f is ScriptableObject so && f.GetType().Name.Contains("AmbientOcclusion"))
                        _features.Add((so, (bool)(f.GetType().GetProperty("isActive")?.GetValue(f) ?? true)));
            }
        }

        static void Activate(ScriptableObject f, bool on) => f.GetType().GetMethod("SetActive")?.Invoke(f, new object[] { on });
    }
}
