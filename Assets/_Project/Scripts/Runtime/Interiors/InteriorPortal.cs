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
        public List<Bounds> extraBoxes = new(); // 28단계: 다른 층 출입구(브리지 문 등) 상자
        public bool inside;

        readonly List<Collider> _cols = new();
        FirstPersonController _player;

        void Update()
        {
            if (_player == null) _player = FindFirstObjectByType<FirstPersonController>();
            if (_player != null) Tick(_player.transform.position);
        }

        void OnDisable() { foreach (var c in _cols) if (c != null) c.enabled = true; if (inside && _player != null && _player.viewCamera != null) _player.viewCamera.useOcclusionCulling = true; } // 장면을 내릴 때 Find를 부르지 않음

        const float EdgeBand = 0.75f;

        /// <summary>p가 출입구 상자나 건물 안쪽 외곽선(층 범위 안) 안인가.</summary>
        public bool Covers(Vector3 p)
        {
            if (new Bounds(entranceCenter, entranceSize).Contains(p)) return true;
            foreach (var b in extraBoxes) if (b.Contains(p)) return true;
            var q = new Vector2(p.x, p.z);
            return p.y > bottomY - 1f && p.y < topY + 1f && (Polygon2D.Contains(inner, q) || extra.Exists(r => Polygon2D.Contains(r.pts, q)));
        }

        public void Tick(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            // 이미 안이면 외곽선에서 0.75 m 안쪽 띠도 안으로 본다(블록 사이 외곽선 틈에서 밖으로 바뀌어 외관 충돌체가 켜지고 밀려나는 것 방지, 22단계)
            bool nearEdge = inside && p.y > bottomY - 1f && p.y < topY + 1f && (Polygon2D.DistanceToEdges(inner, q) < EdgeBand || extra.Exists(r => Polygon2D.DistanceToEdges(r.pts, q) < EdgeBand));
            bool now = Covers(p) || nearEdge;
            if (now != inside)
            {
                inside = now; SetExterior(!now);
                // 구운 Occlusion 자료는 외관 매스(막힌 덩어리)를 가리개로 쓰므로, 그 안에 선 카메라에는 위층 바닥(천장)까지 잘못 가려진다.
                // 실내에 있는 동안은 플레이어 카메라의 Occlusion Culling을 끈다(실내는 작아 프러스텀 컬링만으로 충분)
                if (_player == null) _player = FindFirstObjectByType<FirstPersonController>();
                if (_player != null && _player.viewCamera != null) _player.viewCamera.useOcclusionCulling = !now;
            }
        }

        void SetExterior(bool on)
        {
            if (_cols.Count == 0)
            {
                var ext = GameObject.Find(exteriorName);
                // 문 앞 외부 계단(Approach_*)은 건물 밖이라 끄지 않는다. 끄면 참 위에서 떨어졌다가 상자를 벗어나 다시 켜지기를 되풀이한다
                if (ext != null) foreach (var c in ext.GetComponentsInChildren<Collider>(true)) if (!c.name.StartsWith("Approach_")) _cols.Add(c);
            }
            foreach (var c in _cols) if (c != null) c.enabled = on;
        }
    }
}
