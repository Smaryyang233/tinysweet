using UnityEngine;
using UnityEngine.InputSystem;

namespace TinySweet.UnityGame
{
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 1.50f, 0f);
        [SerializeField] private float distance = 5.2f;
        [SerializeField] private float minDistance = 2.4f;
        [SerializeField] private float maxDistance = 16.0f;
        [SerializeField] private float yaw = 0.0f;
        [SerializeField] private float pitch = 16.0f;
        [SerializeField] private float minPitch = -10.0f;
        [SerializeField] private float maxPitch = 65.0f;
        [SerializeField] private float mouseSensitivity = 0.22f;
        [SerializeField] private float keyYawSpeed = 90.0f;
        [SerializeField] private float zoomSpeed = 0.75f;
        [SerializeField] private float followSmooth = 14.0f;

        public Transform Target => target;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public float Distance => distance;

        public void Configure(Transform followTarget)
        {
            target = followTarget;
            SnapToTarget();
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

            SnapToTarget();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    yaw += delta.x * mouseSensitivity;
                    pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, minPitch, maxPitch);
                }

                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    distance = Mathf.Clamp(distance - Mathf.Sign(scrollY) * zoomSpeed, minDistance, maxDistance);
                }
            }

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.qKey.isPressed) yaw -= keyYawSpeed * dt;
                if (keyboard.eKey.isPressed) yaw += keyYawSpeed * dt;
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
