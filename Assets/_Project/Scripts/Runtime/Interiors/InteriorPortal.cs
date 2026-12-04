using System.Collections.Generic;
using MakeSchool.Geo;
using MakeSchool.Player;
using UnityEngine;

namespace MakeSchool.Interiors
{
    /// <summary>
    /// 간단한 실내 진입 장치. 외관 매스에는 문 구멍이 없으므로, 플레이어가 출입구 상자 안이나 건물 안쪽 외곽선 안에 있으면
    /// 그 건물 외관의 충돌체를 끄고(실내 벽이 대신 막음), 밖으로 나가면 다시 켠다.
    /// </summary>
    public class InteriorPortal : MonoBehaviour
    {
        public string exteriorName;            // 예: B03_Sejong_Exterior
        public string displayName;             // 공식 명칭 (데이터)
        public List<float> levels = new();     // 층 바닥 Y (아래층부터)
        public List<string> floorNames = new(); // "B1", "1", …
        public List<Vector2> inner = new();    // 실내 벽 안쪽 외곽선 (x, z)
        [System.Serializable] public class Ring { public List<Vector2> pts = new(); }
        public List<Ring> extra = new();        // 부속 블록·원통 계단실 안쪽 외곽선
        public float bottomY, topY;
        public Vector3 entranceCenter, entranceSize;
        public bool inside;

        readonly List<Collider> _cols = new();
        FirstPersonController _player;

        void Update()
        {
            if (_player == null) _player = FindFirstObjectByType<FirstPersonController>();
            if (_player != null) Tick(_player.transform.position);
        }

        void OnDisable() { foreach (var c in _cols) if (c != null) c.enabled = true; } // 장면을 내릴 때 Find를 부르지 않음

        public void Tick(Vector3 p)
        {
            bool inBox = new Bounds(entranceCenter, entranceSize).Contains(p);
            var q = new Vector2(p.x, p.z);
            bool inBuilding = p.y > bottomY - 1f && p.y < topY + 1f && (Polygon2D.Contains(inner, q) || extra.Exists(r => Polygon2D.Contains(r.pts, q)));
            bool now = inBox || inBuilding;
            if (now != inside) { inside = now; SetExterior(!now); }
        }

        void SetExterior(bool on)
        {
            if (_cols.Count == 0)
            {
                var ext = GameObject.Find(exteriorName);
                if (ext != null) _cols.AddRange(ext.GetComponentsInChildren<Collider>(true));
            }
            foreach (var c in _cols) if (c != null) c.enabled = on;
        }
    }
}
