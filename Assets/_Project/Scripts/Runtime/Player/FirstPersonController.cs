using UnityEngine;
using UnityEngine.InputSystem;

namespace MakeSchool.Player
{
    /// <summary>
    /// 스케일 확인용 1인칭 컨트롤러 (Input System).
    /// 눈높이 1.6 m · 걷기 1.4 m/s(성인 평균 보행) · 달리기(Shift) 4.0 m/s · 계단 0.35 m · 경사 45°.
    /// F: 자유 비행(점검용) 토글, Esc: 커서 해제, 좌클릭: 커서 잠금.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Body (m)")]
        public float eyeHeight = 1.6f;
        public float bodyHeight = 1.75f;
        public float radius = 0.25f;
        public float stepOffset = 0.35f;
        public float slopeLimit = 45f;

        [Header("Speed (m/s)")]
        public float walkSpeed = 1.4f;
        public float runSpeed = 4.0f;
        public float flySpeed = 12f;
        public float gravity = 9.81f;
        public float jumpHeight = 0.5f;

        [Header("Look")]
        public float mouseSensitivity = 0.08f;
        public Camera viewCamera;

        CharacterController _cc;
        float _pitch, _vy;
        bool _fly;

        public bool IsFlying => _fly;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _cc.height = bodyHeight;
            _cc.radius = radius;
            _cc.center = new Vector3(0, bodyHeight * 0.5f, 0);
            _cc.stepOffset = stepOffset;
            _cc.slopeLimit = slopeLimit;
            _cc.skinWidth = 0.03f;
            if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>();
            if (viewCamera != null)
            {
                viewCamera.transform.localPosition = new Vector3(0, eyeHeight, 0);
                viewCamera.nearClipPlane = 0.05f;
            }
        }

        void OnEnable() => LockCursor(true);

        static void LockCursor(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void Update()
        {
            var kb = Keyboard.current; var mouse = Mouse.current; var pad = Gamepad.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) LockCursor(false);
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) LockCursor(true);
            if (kb != null && kb.fKey.wasPressedThisFrame) { _fly = !_fly; _vy = 0; _cc.detectCollisions = !_fly; }

            // look
            Vector2 look = Vector2.zero;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked) look += mouse.delta.ReadValue() * mouseSensitivity;
            if (pad != null) look += pad.rightStick.ReadValue() * 120f * Time.deltaTime;
            transform.Rotate(0, look.x, 0, Space.World);
            _pitch = Mathf.Clamp(_pitch - look.y, -89f, 89f);
            if (viewCamera != null) viewCamera.transform.localRotation = Quaternion.Euler(_pitch, 0, 0);

            // move
            Vector2 mv = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed) mv.y += 1; if (kb.sKey.isPressed) mv.y -= 1;
                if (kb.dKey.isPressed) mv.x += 1; if (kb.aKey.isPressed) mv.x -= 1;
            }
            if (pad != null) mv += pad.leftStick.ReadValue();
            mv = Vector2.ClampMagnitude(mv, 1f);
            bool run = (kb != null && kb.leftShiftKey.isPressed) || (pad != null && pad.leftStickButton.isPressed);

            if (_fly)
            {
                Vector3 fwd = viewCamera != null ? viewCamera.transform.forward : transform.forward;
                Vector3 d = fwd * mv.y + transform.right * mv.x;
                if (kb != null) { if (kb.eKey.isPressed) d += Vector3.up; if (kb.qKey.isPressed) d -= Vector3.up; }
                transform.position += d * flySpeed * (run ? 4f : 1f) * Time.deltaTime;
                return;
            }

            bool jump = (kb != null && kb.spaceKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            Step(mv, run, jump, Time.deltaTime);

            // 안전장치: 지형 아래로 떨어지면 시작점으로
            if (transform.position.y < -60f) Respawn();
        }

        public bool IsGrounded => _cc.isGrounded;

        /// <summary>보행 한 스텝. 입력 장치와 분리해 테스트에서 같은 코드를 쓴다. mv: x 오른쪽, y 앞.</summary>
        public void Step(Vector2 mv, bool run, bool jump, float dt)
        {
            Vector3 h = (transform.forward * mv.y + transform.right * mv.x) * (run ? runSpeed : walkSpeed);
            if (_cc.isGrounded)
            {
                // 내리막에서 뜨지 않도록 최대 경사만큼 아래로 누른다
                _vy = -Mathf.Max(2f, h.magnitude * Mathf.Tan(slopeLimit * Mathf.Deg2Rad) + 0.5f);
                if (jump) _vy = Mathf.Sqrt(2f * gravity * jumpHeight);
            }
            else
            {
                if (_vy < -2f && _wasGrounded) _vy = -2f; // 낭떠러지를 걸어 나간 순간 누르는 속도가 남지 않게
                _vy -= gravity * dt;
            }
            _wasGrounded = _cc.isGrounded;
            _cc.Move((h + Vector3.up * _vy) * dt);
        }
        bool _wasGrounded;

        Vector3 _spawn; bool _hasSpawn;
        void Start() { _spawn = transform.position; _hasSpawn = true; }
        public void Respawn() { if (!_hasSpawn) return; _cc.enabled = false; transform.position = _spawn; _cc.enabled = true; _vy = 0; }
    }
}
