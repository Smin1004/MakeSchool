using System;
using System.Collections.Generic;
using MakeSchool.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MakeSchool.Interiors
{
    /// <summary>플레이어가 건물 가까이 오면 내부 씬을 additive로 로드하고, 멀어지면 내린다 (PLAN 2.4).</summary>
    public class InteriorStreamer : MonoBehaviour
    {
        [Serializable]
        public class Entry { public string code, scenePath; public Vector3 center; public float loadRadius = 60, unloadMargin = 15; }

        public List<Entry> entries = new();
        FirstPersonController _player;
        readonly HashSet<string> _busy = new();

        void Update()
        {
            if (_player == null) _player = FindFirstObjectByType<FirstPersonController>();
            if (_player == null) return;
            foreach (var e in entries)
            {
                float d = Vector3.Distance(_player.transform.position, e.center);
                var s = SceneManager.GetSceneByPath(e.scenePath);
                if (_busy.Contains(e.scenePath)) continue;
                if (d < e.loadRadius && !s.isLoaded) { _busy.Add(e.scenePath); SceneManager.LoadSceneAsync(e.scenePath, LoadSceneMode.Additive).completed += _ => { _busy.Remove(e.scenePath); MakeSchool.Buildings.WindowInteriorSwap.Set(e.code, true); }; }
                else if (d > e.loadRadius + e.unloadMargin && s.isLoaded) { _busy.Add(e.scenePath); MakeSchool.Buildings.WindowInteriorSwap.Set(e.code, false); SceneManager.UnloadSceneAsync(s).completed += _ => _busy.Remove(e.scenePath); }
            }
        }

        /// <summary>성능 측정용: 모든 내부 씬을 바로 로드한다.</summary>
        public void LoadAllNow()
        {
            foreach (var e in entries) { if (!SceneManager.GetSceneByPath(e.scenePath).isLoaded) SceneManager.LoadScene(e.scenePath, LoadSceneMode.Additive); MakeSchool.Buildings.WindowInteriorSwap.Set(e.code, true); }
            enabled = false;
        }
    }
}
