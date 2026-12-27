using UnityEngine;
using UnityEngine.InputSystem;

namespace TinySweet.UnityGame
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ThirdPersonController : MonoBehaviour
    {
        [SerializeField] private float walkSpeed = 6.5f;
        [SerializeField] private float sprintSpeed = 11.0f;
        [SerializeField] private float turnSpeed = 12.0f;
        [SerializeField] private float gravity = -20.0f;
        [SerializeField] private float arenaHalfExtent = 42.0f;
        [SerializeField] private Transform cameraTransform;

        private CharacterController _controller;
        private float _verticalVelocity;

        public Vector3 HorizontalVelocity { get; private set; }
        public bool IsSprinting { get; private set; }

        public void Configure(Transform cam)
        {
            cameraTransform = cam;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
        }

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        private void Update()
        {
            Vector2 moveInput = Vector2.zero;
            bool sprint = false;

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) moveInput.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) moveInput.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveInput.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveInput.x -= 1f;
                sprint = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            }

            ApplyMovement(moveInput, sprint, Time.deltaTime);
        }

        public void ApplyMovement(Vector2 moveInput, bool sprint, float deltaTime)
        {
            if (_controller == null)
            {
                _controller = GetComponent<CharacterController>();
            }

            if (_controller == null || deltaTime <= 0f)
            {
                return;
            }

            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;
            if (cameraTransform != null)
            {
                forward = cameraTransform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.0001f)
                {
                    forward = Vector3.forward;
                }
                else
                {
                    forward.Normalize();
                }

                right = cameraTransform.right;
                right.y = 0f;
                if (right.sqrMagnitude < 0.0001f)
                {
                    right = Vector3.right;
                }
                else
                {
                    right.Normalize();
                }
            }

            Vector3 moveDir = forward * moveInput.y + right * moveInput.x;
            if (moveDir.sqrMagnitude > 1f)
            {
                moveDir.Normalize();
            }

            IsSprinting = sprint && moveDir.sqrMagnitude > 0.01f;
            float speed = IsSprinting ? sprintSpeed : walkSpeed;
            HorizontalVelocity = moveDir * speed;

            if (moveDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(turnSpeed * deltaTime));
            }

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            else
            {
                _verticalVelocity += gravity * deltaTime;
            }

            Vector3 motion = (HorizontalVelocity + Vector3.up * _verticalVelocity) * deltaTime;
            _controller.Move(motion);

            Vector3 pos = transform.position;
            float clampedX = Mathf.Clamp(pos.x, -arenaHalfExtent, arenaHalfExtent);
            float clampedZ = Mathf.Clamp(pos.z, -arenaHalfExtent, arenaHalfExtent);
            if (!Mathf.Approximately(clampedX, pos.x) || !Mathf.Approximately(clampedZ, pos.z))
            {
                bool prevEnabled = _controller.enabled;
                _controller.enabled = false;
                transform.position = new Vector3(clampedX, pos.y, clampedZ);
                _controller.enabled = prevEnabled;
            }
        }
    }
}
