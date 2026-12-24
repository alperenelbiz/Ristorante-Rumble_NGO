using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RistoranteRumble
{
    public class PlayerMovement : NetworkBehaviour
    {
        [SerializeField] private PlayerSettingsSO settings;
        [Tooltip("The night camera looks where this points.")]
        [SerializeField] private Transform cameraRoot;

        [Header("Ground Check")]
        [SerializeField] private float groundCheckDistance = 0.2f;
        [SerializeField] private LayerMask groundLayer;

        private const float MIN_MOVE_SQR_MAGNITUDE = 0.01f;
        private const float GROUND_CHECK_OFFSET = 0.1f;

        private Rigidbody rb;
        private Animator animator;

        private Vector2 moveInput;
        private bool jumpRequested;
        private bool isSprinting;
        private bool isGrounded;
        private bool isNight;
        private float yaw;
        private float pitch;

        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction sprintAction;
        private InputAction lookAction;

        public override void OnNetworkSpawn()
        {
            if (!IsOwner)
            {
                enabled = false;
                return;
            }

            rb = GetComponent<Rigidbody>();
            animator = GetComponentInChildren<Animator>();
            // Playback speed of the locomotion state; its default of 0 freezes the clips
            if (animator != null)
                animator.SetFloat("MotionSpeed", 1f);

            moveAction = InputSystem.actions.FindAction("Move");
            jumpAction = InputSystem.actions.FindAction("Jump");
            sprintAction = InputSystem.actions.FindAction("Sprint");
            lookAction = InputSystem.actions.FindAction("Look");

            GameEvents.OnGameStateChanged += OnGameStateChanged;
            if (GameManager.Instance != null)
                OnGameStateChanged(default, GameManager.Instance.CurrentState.Value);

            if (CameraManager.Instance != null)
                CameraManager.Instance.SetFollowTarget(cameraRoot);
        }

        public override void OnNetworkDespawn()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;

            moveAction = null;
            jumpAction = null;
            sprintAction = null;
            lookAction = null;
        }

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            bool night = current is GameState.Transition or GameState.NightPhase;
            if (night && !isNight)
            {
                yaw = transform.eulerAngles.y;
                pitch = 0f;
            }
            isNight = night;
        }

        private void Update()
        {
            if (moveAction == null) return;

            moveInput = moveAction.ReadValue<Vector2>();
            isSprinting = sprintAction.IsPressed();

            if (jumpAction.WasPressedThisFrame())
                jumpRequested = true;

            if (isNight)
                Look(lookAction.ReadValue<Vector2>());
        }

        private void Look(Vector2 delta)
        {
            yaw += delta.x * settings.lookSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * settings.lookSensitivity, -settings.maxLookUp, settings.maxLookDown);
        }

        // After the body has moved: it turns in physics steps, the view must turn every frame
        private void LateUpdate()
        {
            if (isNight)
                cameraRoot.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        private void FixedUpdate()
        {
            GroundCheck();

            // Movement — preserve Y (gravity/jump)
            float speed = isSprinting ? settings.sprintSpeed : settings.moveSpeed;
            // By day the camera looks north, at night it looks where the player looks
            Quaternion heading = isNight ? Quaternion.Euler(0f, yaw, 0f) : Quaternion.identity;
            Vector3 moveDir = heading * new Vector3(moveInput.x, 0f, moveInput.y);
            Vector3 move = moveDir.normalized * speed;
            rb.linearVelocity = new Vector3(move.x, rb.linearVelocity.y, move.z);

            // Rotation — at night the body faces the aim, by day it turns smoothly to where it walks
            if (isNight)
            {
                rb.MoveRotation(heading);
            }
            else if (moveDir.sqrMagnitude > MIN_MOVE_SQR_MAGNITUDE)
            {
                Quaternion target = Quaternion.LookRotation(moveDir);
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, target, settings.rotationSpeed * Time.fixedDeltaTime));
            }

            // Jump
            if (jumpRequested && isGrounded)
                rb.linearVelocity = new Vector3(rb.linearVelocity.x, settings.jumpForce, rb.linearVelocity.z);
            jumpRequested = false;

            // Animator
            if (animator != null)
            {
                float hSpeed = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z).magnitude;
                animator.SetFloat("Speed", hSpeed);
            }
        }

        // Receivers for events in the walk, run and land clips. Footstep sounds go here later.
        private void OnFootstep(AnimationEvent animationEvent) { }
        private void OnLand(AnimationEvent animationEvent) { }

        private void GroundCheck()
        {
            isGrounded = Physics.Raycast(
                rb.position + Vector3.up * GROUND_CHECK_OFFSET,
                Vector3.down,
                groundCheckDistance + GROUND_CHECK_OFFSET,
                groundLayer
            );
        }
    }
}
