using UnityEngine;

namespace MakeSchool.Interiors
{
    /// <summary>실내 문 (B 등급: 열면 실 안은 벽만 보여도 됨). 경첩 = 이 오브젝트의 위치. Toggle로 열고 닫는다.</summary>
    public class InteriorDoor : MonoBehaviour
    {
        [Tooltip("여는 각도 (도). 부호는 실 쪽으로 열리게 생성기가 정함")] public float openAngle = 90f;
        public float speed = 180f;
        public bool open;
        Quaternion _closed; bool _init;

        void Init() { if (_init) return; _closed = transform.localRotation; _init = true; }
        void Awake() => Init();

        public void Toggle() { Init(); open = !open; enabled = true; }

        public float CurrentAngle { get { Init(); return Quaternion.Angle(_closed, transform.localRotation); } }

        void Update()
        {
            var target = open ? _closed * Quaternion.Euler(0, openAngle, 0) : _closed;
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, target, speed * Time.deltaTime);
        }
    }
}
