using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RistoranteRumble
{
    /// <summary>
    /// The pistol everyone has at night. The owner aims and asks, the server decides if a shot counts and what it hits.
    /// </summary>
    [RequireComponent(typeof(PlayerHealth))]
    public class PlayerCombat : NetworkBehaviour
    {
        [SerializeField] private CombatSettingsSO settings;

        private readonly NetworkVariable<int> ammo = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<bool> reloading = new(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        // Only for how the arms look: the rules use the aim point of each shot
        private readonly NetworkVariable<float> aimPitch = new(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        /// <summary>On every computer: where the bullet started, where it stopped, and if it hit a rival.</summary>
        public event Action<Vector3, Vector3, bool> OnShot;
        /// <summary>Only on the shooter's computer: the server took health from a rival.</summary>
        public event Action OnHitConfirmed;

        private const float MIN_PITCH_CHANGE = 1f;
        private const float MIN_AIM_SQR_DISTANCE = 0.0001f;

        // How long the owner waits for the server to say something about a shot or a reload. Longer than a lost packet
        // on a slow connection takes, or the shooter sees shots during a reload the server has already started.
        private const float REPLY_TIMEOUT = 1f;
        private const float TOUCH_RADIUS = 0.01f;
        private const float TOUCH_LENGTH = 0.05f;

        private static readonly RaycastHit[] hits = new RaycastHit[32];
        private static readonly List<PlayerCombat> everyone = new();

        private PlayerHealth health;
        private CapsuleCollider body;
        private InputAction attackAction;
        private InputAction reloadAction;
        private Camera view;

        // Owner only
        private double nextShotAt;
        private double waitForReloadUntil;
        private double forgetShotsAt;
        private int unansweredShots;

        // Server only
        private double nextAcceptedAt;
        private double reloadedAt;
        private readonly PositionHistory history = new();

        public int Ammo => ammo.Value;
        public int MagazineSize => settings.magazineSize;
        public bool IsReloading => reloading.Value;
        public float ReloadTime => settings.reloadTime;
        /// <summary>Degrees up from level.</summary>
        public float AimPitch => float.IsFinite(aimPitch.Value) ? Mathf.Clamp(aimPitch.Value, -90f, 90f) : 0f; // the owner may send anything

        // In the middle of the body: a hand can reach through a wall, this can not
        private Vector3 Muzzle => transform.position + Vector3.up * settings.muzzleHeight;

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
            body = GetComponent<CapsuleCollider>();
        }

        public override void OnNetworkSpawn()
        {
            everyone.Add(this);
            if (IsServer)
            {
                Refill();
                GameEvents.OnGameStateChanged += OnGameStateChanged;
                health.Health.OnValueChanged += OnHealthChanged;
            }
            if (IsOwner)
            {
                attackAction = InputSystem.actions.FindAction("Attack");
                reloadAction = InputSystem.actions.FindAction("Reload");
                ammo.OnValueChanged += OnAmmoAnswered;
                reloading.OnValueChanged += OnReloadAnswered;
            }
        }

        public override void OnNetworkDespawn()
        {
            everyone.Remove(this);
            history.Clear();
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            health.Health.OnValueChanged -= OnHealthChanged;
            ammo.OnValueChanged -= OnAmmoAnswered;
            reloading.OnValueChanged -= OnReloadAnswered;
            attackAction = null;
            reloadAction = null;
        }

        private void OnGameStateChanged(GameState prev, GameState current) => Refill();

        private void OnHealthChanged(int prev, int current)
        {
            if (current <= 0)
                reloading.Value = false;
            else if (prev <= 0)
            {
                history.Clear(); // nobody hits the one who died before
                Refill();
            }
        }

        private void OnAmmoAnswered(int prev, int current) =>
            unansweredShots = current < prev ? Mathf.Max(0, unansweredShots - (prev - current)) : 0;

        private void OnReloadAnswered(bool prev, bool current) => waitForReloadUntil = 0d;

        private void Refill()
        {
            reloading.Value = false;
            ammo.Value = settings.magazineSize;
        }

        private void Update()
        {
            if (!IsSpawned) return;

            if (IsServer && reloading.Value && Time.timeAsDouble >= reloadedAt)
                Refill();
            if (IsOwner && CanFight())
                ReadInput();
        }

        // After the network has moved everyone for this frame
        private void LateUpdate()
        {
            if (IsSpawned && IsServer)
                history.Add(Time.timeAsDouble, transform.position, settings.maxRewind);
        }

        private bool CanFight()
        {
            return !health.IsDead && GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.NightPhase;
        }

        private void ReadInput()
        {
            if (view == null) view = Camera.main;
            if (view == null) return;

            float pitch = -Mathf.DeltaAngle(0f, view.transform.eulerAngles.x);
            if (Mathf.Abs(pitch - aimPitch.Value) >= MIN_PITCH_CHANGE)
                aimPitch.Value = pitch;

            // A free cursor belongs to a menu
            if (Cursor.lockState == CursorLockMode.Locked && attackAction.IsPressed())
                Fire();
            if (reloadAction.WasPressedThisFrame())
                Reload();
        }

        private void Fire()
        {
            if (reloading.Value || Time.timeAsDouble < nextShotAt || Time.timeAsDouble < waitForReloadUntil) return;
            if (AmmoLeft() <= 0)
            {
                Reload();
                return;
            }

            nextShotAt = Time.timeAsDouble + settings.fireInterval;
            forgetShotsAt = Time.timeAsDouble + REPLY_TIMEOUT;
            unansweredShots++;
            Physics.SyncTransforms(); // the network moves the others between two physics steps
            Vector3 from = Muzzle;
            Vector3 aimPoint = FindAimPoint();

            // Shown at once. The server tells the others, and the shooter if it was a hit.
            bool hitPlayer = Trace(from, aimPoint - from, settings.range, PositionHistory.PRESENT, out Vector3 to, out PlayerCombat target)
                && !target.health.IsProtected;
            OnShot?.Invoke(from, to, hitPlayer);

            if (target == null) target = FindClosestRival(from, aimPoint - from);
            ShootRpc(from, aimPoint, target, target != null ? target.transform.position : default);
        }

        private void Reload()
        {
            if (reloading.Value || Time.timeAsDouble < waitForReloadUntil || AmmoLeft() >= settings.magazineSize) return;

            waitForReloadUntil = Time.timeAsDouble + REPLY_TIMEOUT;
            ReloadRpc();
        }

        // What the magazine holds once the server has seen every shot of the owner
        private int AmmoLeft()
        {
            if (Time.timeAsDouble >= forgetShotsAt) unansweredShots = 0;
            return ammo.Value - unansweredShots;
        }

        // What is under the crosshair. The ray starts next to the player: the camera can stand behind a wall.
        private Vector3 FindAimPoint()
        {
            Ray ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            Vector3 start = ray.GetPoint(Mathf.Max(0f, Vector3.Dot(Muzzle - ray.origin, ray.direction)));
            Trace(start, ray.direction, settings.range, PositionHistory.PRESENT, out Vector3 point, out _);
            return point;
        }

        // Flies through the shooter, teammates and the dead. True when it stops at a rival, who stands where they were at that time.
        private bool Trace(Vector3 from, Vector3 direction, float distance, double time, out Vector3 end, out PlayerCombat rival)
        {
            direction = direction.normalized;
            rival = null;

            float nearest = distance;
            int count = Physics.RaycastNonAlloc(from, direction, hits, distance, settings.hitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (hits[i].distance < nearest && !hits[i].collider.TryGetComponent(out PlayerCombat _))
                    nearest = hits[i].distance;

            foreach (var other in everyone)
            {
                if (!IsRival(other) || !other.IsInTheWay(from, direction, nearest, time, out float length)) continue;

                nearest = length;
                rival = other;
            }
            // A bullet that hits at once still needs a direction
            end = from + direction * (rival != null ? Mathf.Max(nearest, TOUCH_LENGTH) : nearest);
            return rival != null;
        }

        private bool IsInTheWay(Vector3 from, Vector3 direction, float distance, double time, out float length)
        {
            length = 0f;
            Vector3 present = body.attachedRigidbody.position;
            if (!history.TryGet(time, present, out Vector3 past)) return false;

            // Moves the ray and not the body, which would disturb physics and the network
            from += present - past;

            // Players walk through each other, and a ray does not see a body it starts in
            if ((body.ClosestPoint(from) - from).sqrMagnitude <= TOUCH_RADIUS * TOUCH_RADIUS) return true;
            if (!body.Raycast(new Ray(from, direction), out RaycastHit hit, distance)) return false;

            length = hit.distance;
            return true;
        }

        private bool IsRival(PlayerCombat player) =>
            player != this && player.NetworkManager == NetworkManager && !player.health.IsDead && !player.health.IsTeammate(OwnerClientId);

        // A shot that misses on the screen of the shooter should miss the same rival on the server
        private PlayerCombat FindClosestRival(Vector3 from, Vector3 direction)
        {
            PlayerCombat closest = null;
            float smallest = float.MaxValue;
            foreach (var other in everyone)
            {
                if (!IsRival(other)) continue;

                float angle = Vector3.Angle(direction, other.Muzzle - from);
                if (angle >= smallest) continue;
                smallest = angle;
                closest = other;
            }
            return closest;
        }

        // The shooter only says where they saw a rival. The server looks up when that was, and not further back than allowed.
        private double FindTimeOfShot(NetworkBehaviourReference seenRival, Vector3 seenAt)
        {
            if (!seenRival.TryGet(out PlayerCombat rival, NetworkManager) || !IsRival(rival)) return PositionHistory.PRESENT;

            return rival.history.FindTime(seenAt, rival.body.attachedRigidbody.position, Time.timeAsDouble - settings.maxRewind);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ShootRpc(Vector3 from, Vector3 aimPoint, NetworkBehaviourReference seenRival, Vector3 seenAt)
        {
            if (!CanFight() || reloading.Value || ammo.Value <= 0) return;
            if (TeamManager.Instance == null || TeamManager.Instance.GetPlayerTeam(OwnerClientId) < 0) return;

            double now = Time.timeAsDouble;
            if (now < nextAcceptedAt - settings.fireIntervalGrace) return;

            // Written so that a position that is no number fails too
            if (!(Vector3.Distance(from, Muzzle) <= settings.originTolerance)) return;
            if (Mathf.Abs(from.y - Muzzle.y) > settings.originHeightTolerance) return;
            if (!float.IsFinite((aimPoint - from).sqrMagnitude)) return;

            Physics.SyncTransforms();

            // The place the player claims may be a step ahead of what the server sees, but not behind a wall
            if (Physics.Linecast(Muzzle, from, settings.hitMask & ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore))
                from = Muzzle;
            Vector3 direction = aimPoint - from;
            if (direction.sqrMagnitude < MIN_AIM_SQR_DISTANCE) return;

            nextAcceptedAt = Math.Max(now, nextAcceptedAt) + settings.fireInterval;
            ammo.Value--;
            health.EndProtection();

            double time = FindTimeOfShot(seenRival, seenAt);
            bool hitPlayer = Trace(from, direction, settings.range, time, out Vector3 to, out PlayerCombat rival)
                && rival.health.TakeDamage(settings.damage, OwnerClientId);
            ShotRpc(from, to, hitPlayer);
            if (hitPlayer)
                HitConfirmedRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ReloadRpc()
        {
            if (!CanFight() || reloading.Value || ammo.Value >= settings.magazineSize) return;

            reloadedAt = Time.timeAsDouble + settings.reloadTime;
            reloading.Value = true;
        }

        [Rpc(SendTo.NotOwner, InvokePermission = RpcInvokePermission.Server)]
        private void ShotRpc(Vector3 from, Vector3 to, bool hitPlayer) => OnShot?.Invoke(from, to, hitPlayer);

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void HitConfirmedRpc() => OnHitConfirmed?.Invoke();
    }
}
