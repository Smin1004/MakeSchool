using MakeSchool.Interiors;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MakeSchool.Player
{
    /// <summary>상호작용 키 E(게임패드 X/□): 눈앞 2.5 m 안의 문을 열고 닫는다.</summary>
    public class Interactor : MonoBehaviour
    {
        public float reach = 2.5f;
        FirstPersonController _fp;

        void Awake() => _fp = GetComponent<FirstPersonController>();

        void Update()
        {
            if (_fp != null && _fp.IsFlying) return; // 비행 중 E는 위로 이동
            bool press = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);
            if (press) TryInteract();
        }

        /// <summary>시선 방향의 문을 찾아 열거나 닫는다. 성공하면 그 문.</summary>
        public InteriorDoor TryInteract()
        {
            var cam = _fp != null && _fp.viewCamera != null ? _fp.viewCamera.transform : transform;
            foreach (var h in Physics.RaycastAll(cam.position, cam.forward, reach))
            {
                var d = h.collider.GetComponentInParent<InteriorDoor>();
                if (d != null) { d.Toggle(); return d; }
            }
            return null;
        }
    }
}
