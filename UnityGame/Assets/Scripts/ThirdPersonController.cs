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
        [SerializeField] private float walkSpeed = 2.6f;
        [SerializeField] private float runSpeed = 5.6f;
        [SerializeField] private float crouchSpeed = 1.5f;
        [SerializeField] private float jumpSpeed = 7.2f;
        [SerializeField] private float acceleration = 28.0f;
        [SerializeField] private float deceleration = 32.0f;
        [SerializeField] private float turnSpeed = 15.0f;
        [SerializeField] private float animSpeedDampTime = 0.05f;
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
        private bool _wasGrounded = true;
        private float _gaitPhase;
        private float _landingSquash;
        private float _interactPulse;
        private float _smoothedTurnBank;
        private float _smoothedAnimSpeed;
        private float _yawVelocity;
        private Vector2 _smoothedInput;
        private Vector3 _mountBasePos;
        private Vector3 _mountBaseScale = Vector3.one;
        private bool _mountCaptured;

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
            bool jumpPressed = false;

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) moveInput.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) moveInput.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveInput.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveInput.x -= 1f;
                sprint = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                jumpPressed = keyboard.spaceKey.wasPressedThisFrame;

                if (keyboard.cKey.wasPressedThisFrame)
                {
                    _crouchToggled = !_crouchToggled;
                }

                if (keyboard.eKey.wasPressedThisFrame)
                {
                    _interactPulse = 1f;
                }

                holdCrouch = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            }

            if (jumpPressed && _controller != null && _controller.isGrounded && !(_crouchToggled || holdCrouch))
            {
                _verticalVelocity = jumpSpeed;
                _landingSquash = -0.14f; // subtle takeoff stretch
            }

            bool wantCrouch = _crouchToggled || holdCrouch;
            ApplyMovement(moveInput, sprint, wantCrouch, Time.deltaTime);
            UpdateProceduralMotion(Time.deltaTime);
        }

        public void StopMotion()
        {
            HorizontalVelocity = Vector3.zero;
            CurrentPlanarSpeed = 0;
            _smoothedAnimSpeed = 0;
            _smoothedInput = Vector2.zero;
            _yawVelocity = 0f;
            IsSprinting = false;
            UpdateAnimatorParameters(0f);
        }

        public void SetCrouching(bool crouch)
        {
            _crouchToggled = crouch;
            IsCrouching = crouch;
            ApplyCapsuleHeight(IsCrouching);
            UpdateAnimatorParameters(0f);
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

            Vector2 rawInput = moveInput;
            if (rawInput.sqrMagnitude > 1f)
            {
                rawInput.Normalize();
            }

            // Smooth digital WASD cardinal <-> diagonal transitions without adding sluggish start/stop lag
            if (rawInput.sqrMagnitude > 0.01f)
            {
                float dirBlend = 1f - Mathf.Exp(-14f * deltaTime);
                _smoothedInput = Vector2.Lerp(_smoothedInput, rawInput, dirBlend);
                if (_smoothedInput.sqrMagnitude > 1f) _smoothedInput.Normalize();
            }
            else
            {
                float stopBlend = 1f - Mathf.Exp(-24f * deltaTime);
                _smoothedInput = Vector2.Lerp(_smoothedInput, Vector2.zero, stopBlend);
                if (_smoothedInput.sqrMagnitude < 0.002f) _smoothedInput = Vector2.zero;
            }

            Vector3 moveDir = forward * _smoothedInput.y + right * _smoothedInput.x;
            if (moveDir.sqrMagnitude > 1f)
            {
                moveDir.Normalize();
            }

            bool hasMove = rawInput.sqrMagnitude > 0.01f;
            IsSprinting = !IsCrouching && sprint && hasMove;
            float targetSpeed = hasMove
                ? (IsCrouching ? crouchSpeed : (IsSprinting ? runSpeed : walkSpeed))
                : 0f;

            Vector3 targetVelocity = hasMove ? moveDir.normalized * targetSpeed : Vector3.zero;
            float rate = hasMove ? acceleration : deceleration;
            float velBlend = 1f - Mathf.Exp(-rate * deltaTime);
            HorizontalVelocity = Vector3.Lerp(HorizontalVelocity, targetVelocity, velBlend);
            if (!hasMove && HorizontalVelocity.sqrMagnitude < 0.0025f)
            {
                HorizontalVelocity = Vector3.zero;
            }
            CurrentPlanarSpeed = HorizontalVelocity.magnitude;
            _smoothedAnimSpeed = CurrentPlanarSpeed;

            if (moveDir.sqrMagnitude > 0.001f)
            {
                float targetYaw = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
                float smoothTime = IsSprinting ? 0.08f : 0.10f;
                float newYaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetYaw, ref _yawVelocity, smoothTime, Mathf.Infinity, deltaTime);
                transform.rotation = Quaternion.Euler(0f, newYaw, 0f);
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
            if (IsGrounded && !_wasGrounded)
            {
                _landingSquash = 0.16f;
            }
            _wasGrounded = IsGrounded;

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

            UpdateAnimatorParameters(deltaTime);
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
            UpdateAnimatorParameters(0f);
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

        private void UpdateAnimatorParameters(float deltaTime = 0f)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            {
                return;
            }

            if (deltaTime > 0f && animSpeedDampTime > 0f)
            {
                animator.SetFloat(SpeedParam, _smoothedAnimSpeed, animSpeedDampTime, deltaTime);
            }
            else
            {
                animator.SetFloat(SpeedParam, _smoothedAnimSpeed);
            }

            animator.SetBool(IsCrouchingParam, IsCrouching);
            animator.SetBool(IsGroundedParam, IsGrounded);
            animator.SetBool(IsSprintingParam, IsSprinting);
        }

        private void UpdateProceduralMotion(float dt)
        {
            if (characterModelMount == null || characterModelMount.childCount == 0 || dt <= 0f)
            {
                return;
            }

            // If a full Humanoid skeletal rig is bound, let Animator drive skeletal motion cleanly.
            if (animator != null && animator.isHuman)
            {
                return;
            }

            if (!_mountCaptured)
            {
                _mountBasePos = characterModelMount.localPosition;
                _mountBaseScale = characterModelMount.localScale;
                _mountCaptured = true;
            }

            float speedNorm = Mathf.Clamp01(CurrentPlanarSpeed / Mathf.Max(0.1f, runSpeed));
            float strideFreq = IsSprinting ? 11.5f : (IsCrouching ? 6.2f : 8.0f);
            if (CurrentPlanarSpeed > 0.12f && IsGrounded)
            {
                _gaitPhase += dt * strideFreq;
            }
            else
            {
                _gaitPhase += dt * 2.1f; // gentle idle breathing
            }

            _landingSquash = Mathf.MoveTowards(_landingSquash, 0f, dt * 1.4f);
            _interactPulse = Mathf.MoveTowards(_interactPulse, 0f, dt * 3.2f);

            float bobY = (CurrentPlanarSpeed > 0.12f && IsGrounded)
                ? Mathf.Abs(Mathf.Sin(_gaitPhase)) * (IsSprinting ? 0.085f : 0.045f)
                : Mathf.Sin(_gaitPhase) * 0.012f;

            float swayRoll = (CurrentPlanarSpeed > 0.12f && IsGrounded)
                ? Mathf.Sin(_gaitPhase) * (IsSprinting ? 4.8f : 2.6f)
                : Mathf.Sin(_gaitPhase * 0.6f) * 0.6f;

            float forwardLean = IsSprinting ? 11.0f : (CurrentPlanarSpeed > 0.12f ? 4.5f : 0f);
            if (IsCrouching) forwardLean += 12.0f;
            forwardLean += Mathf.Sin(_interactPulse * Mathf.PI) * 14.0f;

            float targetBank = 0f;
            if (HorizontalVelocity.sqrMagnitude > 0.05f)
            {
                Vector3 localVel = transform.InverseTransformDirection(HorizontalVelocity);
                targetBank = Mathf.Clamp(-localVel.x * 2.5f, -8f, 8f);
            }
            _smoothedTurnBank = Mathf.Lerp(_smoothedTurnBank, targetBank, Mathf.Clamp01(dt * 8f));

            float crouchDrop = IsCrouching ? -0.26f : 0f;
            float targetY = _mountBasePos.y + bobY + crouchDrop;
            characterModelMount.localPosition = Vector3.Lerp(
                characterModelMount.localPosition,
                new Vector3(_mountBasePos.x, targetY, _mountBasePos.z),
                Mathf.Clamp01(dt * 16f));

            Quaternion targetRot = Quaternion.Euler(forwardLean, 0f, swayRoll + _smoothedTurnBank);
            characterModelMount.localRotation = Quaternion.Slerp(
                characterModelMount.localRotation,
                targetRot,
                Mathf.Clamp01(dt * 14f));

            float crouchScaleY = IsCrouching ? 0.78f : 1.0f;
            float sy = crouchScaleY * (1f - _landingSquash);
            float sxz = 1f + _landingSquash * 0.45f;
            Vector3 targetScale = new Vector3(_mountBaseScale.x * sxz, _mountBaseScale.y * sy, _mountBaseScale.z * sxz);
            characterModelMount.localScale = Vector3.Lerp(characterModelMount.localScale, targetScale, Mathf.Clamp01(dt * 16f));
        }
    }
}
