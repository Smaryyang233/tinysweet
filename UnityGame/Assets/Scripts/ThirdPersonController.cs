using UnityEngine;
using UnityEngine.InputSystem;

namespace TinySweet.UnityGame
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ThirdPersonController : MonoBehaviour
    {
        private static readonly int SpeedParam = Animator.StringToHash("Speed");
        private static readonly int IsCrouchingParam = Animator.StringToHash("IsCrouching");
        private static readonly int IsGroundedParam = Animator.StringToHash("IsGrounded");
        private static readonly int IsSprintingParam = Animator.StringToHash("IsSprinting");

        [Header("Locomotion")]
        [SerializeField] private float walkSpeed = 2.4f;
        [SerializeField] private float runSpeed = 5.5f;
        [SerializeField] private float crouchSpeed = 1.4f;
        [SerializeField] private float turnSpeed = 12.0f;
        [SerializeField] private float gravity = -20.0f;
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchHeight = 1.2f;
        [SerializeField] private float worldHalfExtent = 900.0f;
        [SerializeField] private Transform cameraTransform;

        [Header("Humanoid Character Rig")]
        [SerializeField] private Transform characterModelMount;
        [SerializeField] private Transform fallbackVisualRoot;
        [SerializeField] private Animator animator;
        [SerializeField] private RuntimeAnimatorController defaultAnimatorController;

        private CharacterController _controller;
        private float _verticalVelocity;
        private bool _crouchToggled;

        public Vector3 HorizontalVelocity { get; private set; }
        public float CurrentPlanarSpeed { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsGrounded { get; private set; } = true;

        public float WalkSpeed => walkSpeed;
        public float RunSpeed => runSpeed;
        public float CrouchSpeed => crouchSpeed;
        public float StandingHeight => standingHeight;
        public float CrouchHeight => crouchHeight;
        public Transform CharacterModelMount => characterModelMount;
        public Transform FallbackVisualRoot => fallbackVisualRoot;
        public Animator BoundAnimator => animator;
        public RuntimeAnimatorController DefaultAnimatorController => defaultAnimatorController;

        public void Configure(
            Transform cam,
            Transform modelMount = null,
            Transform fallbackRoot = null,
            Animator anim = null,
            RuntimeAnimatorController controller = null)
        {
            cameraTransform = cam;
            if (modelMount != null) characterModelMount = modelMount;
            if (fallbackRoot != null) fallbackVisualRoot = fallbackRoot;
            if (anim != null) animator = anim;
            if (controller != null) defaultAnimatorController = controller;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>(true);
            }

            if (animator != null && animator.runtimeAnimatorController == null && defaultAnimatorController != null)
            {
                animator.runtimeAnimatorController = defaultAnimatorController;
            }

            ApplyCapsuleHeight(false);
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
            bool holdCrouch = false;

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) moveInput.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) moveInput.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveInput.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveInput.x -= 1f;
                sprint = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

                if (keyboard.cKey.wasPressedThisFrame)
                {
                    _crouchToggled = !_crouchToggled;
                }

                holdCrouch = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            }

            bool wantCrouch = _crouchToggled || holdCrouch;
            ApplyMovement(moveInput, sprint, wantCrouch, Time.deltaTime);
        }

        public void StopMotion()
        {
            HorizontalVelocity = Vector3.zero;
            CurrentPlanarSpeed = 0;
            IsSprinting = false;
            UpdateAnimatorParameters();
        }

        public void SetCrouching(bool crouch)
        {
            _crouchToggled = crouch;
            IsCrouching = crouch;
            ApplyCapsuleHeight(IsCrouching);
            UpdateAnimatorParameters();
        }

        public void ApplyMovement(Vector2 moveInput, bool sprint, float deltaTime)
        {
            ApplyMovement(moveInput, sprint, _crouchToggled, deltaTime);
        }

        public void ApplyMovement(Vector2 moveInput, bool sprint, bool crouch, float deltaTime)
        {
            if (_controller == null)
            {
                _controller = GetComponent<CharacterController>();
            }

            if (_controller == null || deltaTime <= 0f)
            {
                return;
            }

            IsCrouching = crouch;
            ApplyCapsuleHeight(IsCrouching);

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

            bool hasMove = moveDir.sqrMagnitude > 0.01f;
            IsSprinting = !IsCrouching && sprint && hasMove;
            float speed = IsCrouching
                ? crouchSpeed
                : (IsSprinting ? runSpeed : walkSpeed);

            HorizontalVelocity = moveDir * speed;
            CurrentPlanarSpeed = HorizontalVelocity.magnitude;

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
            IsGrounded = _controller.isGrounded;

            Vector3 pos = transform.position;
            float clampedX = Mathf.Clamp(pos.x, -worldHalfExtent, worldHalfExtent);
            float clampedZ = Mathf.Clamp(pos.z, -worldHalfExtent, worldHalfExtent);
            if (!Mathf.Approximately(clampedX, pos.x) || !Mathf.Approximately(clampedZ, pos.z))
            {
                bool prevEnabled = _controller.enabled;
                _controller.enabled = false;
                transform.position = new Vector3(clampedX, pos.y, clampedZ);
                _controller.enabled = prevEnabled;
            }

            UpdateAnimatorParameters();
        }

        /// <summary>
        /// Mounts an external Humanoid .fbx/.glb survivor instance under characterModelMount,
        /// assigns defaultAnimatorController if unset, and hides the fallback silhouette rig.
        /// </summary>
        public bool AttachCharacterModel(GameObject modelInstance)
        {
            if (modelInstance == null)
            {
                return false;
            }

            if (characterModelMount == null)
            {
                var mountGo = new GameObject("CharacterModelMount");
                mountGo.transform.SetParent(transform, false);
                characterModelMount = mountGo.transform;
            }

            for (int i = characterModelMount.childCount - 1; i >= 0; i--)
            {
                GameObject existing = characterModelMount.GetChild(i).gameObject;
                if (existing == modelInstance)
                {
                    continue;
                }

                if (Application.isPlaying) Destroy(existing); else DestroyImmediate(existing);
            }

            modelInstance.transform.SetParent(characterModelMount, false);
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            Animator modelAnimator = modelInstance.GetComponentInChildren<Animator>(true);
            if (modelAnimator == null)
            {
                modelAnimator = modelInstance.AddComponent<Animator>();
            }

            if (!modelAnimator.isHuman)
            {
                Debug.LogWarning($"ThirdPersonController: Attached model '{modelInstance.name}' does not have a Humanoid avatar; generic playback will be used.");
            }

            if (modelAnimator.runtimeAnimatorController == null && defaultAnimatorController != null)
            {
                modelAnimator.runtimeAnimatorController = defaultAnimatorController;
            }

            Animator rootAnimator = GetComponent<Animator>();
            if (rootAnimator != null && rootAnimator != modelAnimator)
            {
                rootAnimator.enabled = false;
                transform.localScale = Vector3.one;
            }

            animator = modelAnimator;

            if (fallbackVisualRoot != null)
            {
                fallbackVisualRoot.gameObject.SetActive(false);
            }

            UpdateAnimatorParameters();
            return true;
        }

        /// <summary>
        /// Detaches any mounted custom character model and restores the fallback silhouette rig
        /// and root Animator (if present).
        /// </summary>
        public void DetachCharacterModel()
        {
            if (characterModelMount != null)
            {
                for (int i = characterModelMount.childCount - 1; i >= 0; i--)
                {
                    GameObject existing = characterModelMount.GetChild(i).gameObject;
                    if (Application.isPlaying) Destroy(existing); else DestroyImmediate(existing);
                }
            }

            transform.localScale = Vector3.one;
            Animator rootAnimator = GetComponent<Animator>();
            if (rootAnimator != null)
            {
                rootAnimator.enabled = true;
                if (rootAnimator.runtimeAnimatorController == null && defaultAnimatorController != null)
                {
                    rootAnimator.runtimeAnimatorController = defaultAnimatorController;
                }
                animator = rootAnimator;
            }
            else
            {
                animator = null;
            }

            if (fallbackVisualRoot != null)
            {
                fallbackVisualRoot.gameObject.SetActive(true);
            }

            ApplyCapsuleHeight(IsCrouching);
            UpdateAnimatorParameters();
        }

        private void ApplyCapsuleHeight(bool crouching)
        {
            if (_controller == null)
            {
                return;
            }

            float targetHeight = crouching ? crouchHeight : standingHeight;
            if (!Mathf.Approximately(_controller.height, targetHeight))
            {
                _controller.height = targetHeight;
                _controller.center = new Vector3(0f, targetHeight * 0.5f, 0f);
            }

            if (fallbackVisualRoot != null && fallbackVisualRoot.gameObject.activeSelf)
            {
                float yScale = crouching ? Mathf.Clamp(crouchHeight / Mathf.Max(0.1f, standingHeight), 0.5f, 1f) : 1f;
                fallbackVisualRoot.localScale = new Vector3(1f, yScale, 1f);
            }
        }

        private void UpdateAnimatorParameters()
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            {
                return;
            }

            animator.SetFloat(SpeedParam, CurrentPlanarSpeed);
            animator.SetBool(IsCrouchingParam, IsCrouching);
            animator.SetBool(IsGroundedParam, IsGrounded);
            animator.SetBool(IsSprintingParam, IsSprinting);
        }
    }
}
