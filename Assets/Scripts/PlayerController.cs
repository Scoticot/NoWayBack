using UnityEngine;
using UnityEngine.InputSystem;

namespace NoWayBack
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement (No Jump)")]
        [SerializeField] private float walkSpeed = 3.2f;
        [SerializeField] private float sprintSpeed = 5.4f;
        [SerializeField] private float crouchSpeed = 1.7f;
        [SerializeField] private float gravity = -18f;

        [Header("Crouch")]
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchHeight = 1.05f;
        [SerializeField] private float crouchLerpSpeed = 8f;
        [SerializeField] private float standingEyeY = 1.62f;
        [SerializeField] private float crouchEyeY = 0.92f;

        [Header("Look")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float mouseSensitivity = 0.16f;
        [SerializeField] private float maxLookAngle = 82f;

        [Header("Head Bob & Footsteps")]
        [SerializeField] private float bobFrequency = 7.5f;
        [SerializeField] private float bobAmplitude = 0.014f;

        public bool ControlsLocked { get; set; }
        public Transform CameraPivot => cameraPivot;

        public void SetMouseSensitivity(float sens)
        {
            mouseSensitivity = Mathf.Clamp(sens, 0.02f, 1.0f);
        }

        private CharacterController _cc;
        private float _pitch;
        private float _verticalVelocity;
        private bool _isCrouching;
        private float _currentEyeY;
        private float _bobTimer;
        private float _bobBlend;
        private float _stepAccumulator;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (cameraPivot == null && Camera.main != null)
                cameraPivot = Camera.main.transform;
            _currentEyeY = standingEyeY;

            mouseSensitivity = PlayerPrefs.GetFloat(MainMenuController.MouseSensPrefKey, mouseSensitivity);
            AudioListener.volume = PlayerPrefs.GetFloat(MainMenuController.MasterVolumePrefKey, 0.85f);

            LockCursor(true);
        }

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Update()
        {
            if (ControlsLocked)
            {
                ProceduralAudioManager.Instance?.SetFootstepMoving(false, false, false);
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null)
                return;

            // Mouse Look
            if (mouse != null && cameraPivot != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
                transform.Rotate(Vector3.up * delta.x);
                _pitch = Mathf.Clamp(_pitch - delta.y, -maxLookAngle, maxLookAngle);
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }

            // Crouch toggle / hold (LeftCtrl or C)
            _isCrouching = kb.leftCtrlKey.isPressed || kb.cKey.isPressed;
            float targetHeight = _isCrouching ? crouchHeight : standingHeight;
            _cc.height = Mathf.Lerp(_cc.height, targetHeight, Time.deltaTime * crouchLerpSpeed);
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);

            // Movement (WASD, no jump)
            Vector2 move = Vector2.zero;
            if (kb.wKey.isPressed) move.y += 1f;
            if (kb.sKey.isPressed) move.y -= 1f;
            if (kb.dKey.isPressed) move.x += 1f;
            if (kb.aKey.isPressed) move.x -= 1f;
            move = Vector2.ClampMagnitude(move, 1f);

            bool sprinting = !_isCrouching && kb.leftShiftKey.isPressed && move.y > 0.1f;
            float speed = _isCrouching ? crouchSpeed : (sprinting ? sprintSpeed : walkSpeed);

            Vector3 horizontal = (transform.right * move.x + transform.forward * move.y) * speed;

            if (_cc.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;
            else
                _verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = horizontal + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);

            // Smooth, subtle head bob & footstep audio (no accumulation jitter)
            if (cameraPivot != null)
            {
                float targetEyeY = _isCrouching ? crouchEyeY : standingEyeY;
                _currentEyeY = Mathf.Lerp(_currentEyeY, targetEyeY, Time.deltaTime * crouchLerpSpeed);

                bool isMoving = move.sqrMagnitude > 0.05f && _cc.isGrounded;
                _bobBlend = Mathf.MoveTowards(_bobBlend, isMoving ? 1f : 0f, Time.deltaTime * 6f);
                ProceduralAudioManager.Instance?.SetFootstepMoving(isMoving, sprinting, _isCrouching);

                if (isMoving)
                {
                    float freq = sprinting ? bobFrequency * 1.25f : (_isCrouching ? bobFrequency * 0.7f : bobFrequency);
                    _bobTimer += Time.deltaTime * freq;

                    _stepAccumulator += Time.deltaTime * (sprinting ? 2.2f : (_isCrouching ? 1.0f : 1.55f));
                    if (_stepAccumulator >= 1f)
                    {
                        _stepAccumulator = 0f;
                        ProceduralAudioManager.Instance?.PlayFootstep();
                    }
                }

                float bobOffset = Mathf.Sin(_bobTimer) * bobAmplitude * _bobBlend;
                cameraPivot.localPosition = new Vector3(0f, _currentEyeY + bobOffset, 0f);
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var barrier = hit.collider.GetComponentInChildren<TrailBoundaryBarrier>();
            if (barrier != null)
                barrier.NotifyBlocked();
        }
    }
}
