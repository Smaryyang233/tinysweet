using UnityEngine;
using UnityEngine.InputSystem;

namespace TinySweet.UnityGame
{
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 1.50f, 0f);
        [SerializeField] private float distance = 5.2f;
        [SerializeField] private float minDistance = 1.8f;
        [SerializeField] private float maxDistance = 18.0f;
        [SerializeField] private float yaw = 0.0f;
        [SerializeField] private float pitch = 16.0f;
        [SerializeField] private float minPitch = -15.0f;
        [SerializeField] private float maxPitch = 68.0f;
        [SerializeField] private float mouseSensitivity = 0.18f;
        [SerializeField] private float keyYawSpeed = 90.0f;
        [SerializeField] private float zoomStep = 1.15f;
        [SerializeField] private float zoomSmooth = 12.0f;
        [SerializeField] private float followSmooth = 16.0f;
        [SerializeField] private bool freeMouseLook = true;
        [SerializeField] private float nearFov = 52.0f;
        [SerializeField] private float farFov = 66.0f;

        private float _targetDistance;
        private Camera _cam;

        public Transform Target => target;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public float Distance => distance;

        public void Configure(Transform followTarget)
        {
            target = followTarget;
            _targetDistance = distance;
            SnapToTarget();
        }

        private void Awake()
        {
            _targetDistance = distance;
            _cam = GetComponent<Camera>();
        }

        private void Start()
        {
            if (target == null)
            {
                var controller = FindFirstObjectByType<ThirdPersonController>();
                if (controller != null)
                {
                    target = controller.transform;
                }
            }

            if (freeMouseLook && !Application.isBatchMode)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            SnapToTarget();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            // Allow Alt to release cursor temporarily, left-click on game view to re-lock
            if (freeMouseLook && !Application.isBatchMode && mouse != null)
            {
                bool altHeld = keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
                if (altHeld && Cursor.lockState == CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                else if (!altHeld && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }

            if (mouse != null)
            {
                bool canLook = (freeMouseLook && Cursor.lockState == CursorLockMode.Locked) || mouse.rightButton.isPressed;
                if (canLook)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    yaw += delta.x * mouseSensitivity;
                    pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, minPitch, maxPitch);
                }

                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    _targetDistance = Mathf.Clamp(_targetDistance - Mathf.Sign(scrollY) * zoomStep, minDistance, maxDistance);
                }
            }

            if (keyboard != null)
            {
                if (keyboard.qKey.isPressed) yaw -= keyYawSpeed * dt;
                if (keyboard.rKey.isPressed) yaw += keyYawSpeed * dt;
                if (keyboard.vKey.wasPressedThisFrame)
                {
                    _targetDistance = 5.2f;
                    pitch = 16.0f;
                    yaw = target.eulerAngles.y;
                }
            }

            float zoomT = 1f - Mathf.Exp(-zoomSmooth * Mathf.Max(0.0001f, dt));
            distance = Mathf.Lerp(distance, _targetDistance, zoomT);

            if (_cam != null)
            {
                float ratio = Mathf.InverseLerp(minDistance, maxDistance, distance);
                _cam.fieldOfView = Mathf.Lerp(nearFov, farFov, ratio);
            }

            UpdateCameraTransform(dt, false);
        }

        public void SnapToTarget()
        {
            if (target == null)
            {
                return;
            }

            UpdateCameraTransform(1f, true);
        }

        private void UpdateCameraTransform(float deltaTime, bool instant)
        {
            Vector3 pivot = target.position + pivotOffset;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 desiredPos = pivot + rot * (Vector3.back * distance);

            if (instant)
            {
                transform.position = desiredPos;
            }
            else
            {
                float t = 1f - Mathf.Exp(-followSmooth * Mathf.Max(0.0001f, deltaTime));
                transform.position = Vector3.Lerp(transform.position, desiredPos, t);
            }

            transform.LookAt(pivot, Vector3.up);
        }
    }
}
