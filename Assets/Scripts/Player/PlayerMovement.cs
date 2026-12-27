using System.Collections.Generic;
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
        private PlayerHealth health;

        private Vector2 moveInput;
        private Vector3 facing;
        private bool jumpRequested;
        private bool isSprinting;
        private bool isGrounded;
        private bool isNight;
        private float yaw;
        private float pitch;
        private readonly Dictionary<object, float> speedMultipliers = new();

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
            health = GetComponent<PlayerHealth>();
            facing = transform.forward;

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

        /// <summary>One value per source, so a boost and a heavy bag multiply. 1 means no effect. Counts on the owner's computer.</summary>
        public void SetSpeedMultiplier(object source, float multiplier)
        {
            speedMultipliers[source] = multiplier;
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
            delta *= settings.lookSensitivity * GameSettings.LookSensitivity;
            if (GameSettings.InvertLook) delta.y = -delta.y;
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, -settings.maxLookUp, settings.maxLookDown);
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

            if (health.IsDead)
            {
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                jumpRequested = false;
                return;
            }

            // Movement — preserve Y (gravity/jump)
            float speed = isSprinting ? settings.sprintSpeed : settings.moveSpeed;
            foreach (float multiplier in speedMultipliers.Values)
                speed *= multiplier;
            // By day the camera looks north, at night it looks where the player looks
            Quaternion heading = isNight ? Quaternion.Euler(0f, yaw, 0f) : Quaternion.identity;
            Vector3 moveDir = heading * new Vector3(moveInput.x, 0f, moveInput.y);
            Vector3 move = moveDir.normalized * speed;
            rb.linearVelocity = new Vector3(move.x, rb.linearVelocity.y, move.z);

            // Rotation — at night the body faces the aim, by day it turns smoothly to where it walks
            if (isNight)
            {
                facing = heading * Vector3.forward;
                rb.MoveRotation(heading);
            }
            else
            {
                if (moveDir.sqrMagnitude > MIN_MOVE_SQR_MAGNITUDE)
                    facing = moveDir;
                rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.LookRotation(facing), settings.rotationSpeed * Time.fixedDeltaTime));
            }

            // Jump
            if (jumpRequested && isGrounded)
                rb.linearVelocity = new Vector3(rb.linearVelocity.x, settings.jumpForce, rb.linearVelocity.z);
            jumpRequested = false;
        }

        /// <summary>Turns to a point, unless the player walks another way.</summary>
        public void Face(Vector3 point)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > MIN_MOVE_SQR_MAGNITUDE)
                facing = direction;
        }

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
