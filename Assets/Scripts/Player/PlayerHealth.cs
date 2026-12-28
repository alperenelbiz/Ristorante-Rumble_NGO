using System;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Health, death and coming back at the own side. The server decides all of it.</summary>
    [RequireComponent(typeof(CapsuleCollider))]
    public class PlayerHealth : NetworkBehaviour
    {
        [SerializeField] private CombatSettingsSO settings;

        public NetworkVariable<int> Health = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        /// <summary>On every computer: a hit took health and the player still stands. Less health alone can also be the end of a boost.</summary>
        public event Action OnHurt;

        private readonly NetworkVariable<double> respawnsAt = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<double> protectedUntil = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<ulong> killedBy = new(
            ulong.MaxValue,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        // The owner moves the player, so the server waits to see them at the spawn point, but not forever
        private const float ARRIVED_DISTANCE = 1.5f;
        private const float ARRIVAL_TIMEOUT = 2f;

        private CapsuleCollider body;
        private PlayerHeist heist;

        // Server only
        private bool isGoingHome;
        private Vector3 home;

        public bool IsDead => IsSpawned && Health.Value <= 0;

        /// <summary>Seconds until a dead player stands up again, 0 for the living.</summary>
        public float RespawnsIn => IsDead ? Mathf.Max(0f, (float)(respawnsAt.Value - NetworkManager.ServerTime.Time)) : 0f;

        /// <summary>Just came back: nobody can hurt this player for a moment.</summary>
        public bool IsProtected => IsSpawned && !IsDead && NetworkManager.ServerTime.Time < protectedUntil.Value;

        /// <summary>Client id of the last one who killed this player, on every computer.</summary>
        public ulong KilledBy => killedBy.Value;

        /// <summary>The one place that decides how much health a full player has.</summary>
        public int MaxHealth => settings.maxHealth + (ShopManager.Instance != null ? ShopManager.Instance.GetExtraHealth(Team) : 0);

        private int Team => TeamManager.Instance != null ? TeamManager.Instance.GetPlayerTeam(OwnerClientId) : -1;

        private void Awake()
        {
            body = GetComponent<CapsuleCollider>();
            heist = GetComponent<PlayerHeist>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                Health.Value = MaxHealth;
                GameEvents.OnGameStateChanged += OnGameStateChanged;
                GameEvents.OnNightPhaseCleanup += OnNightPhaseCleanup;
            }
            Health.OnValueChanged += OnHealthChanged;
            OnHealthChanged(Health.Value, Health.Value);
        }

        public override void OnNetworkDespawn()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            GameEvents.OnNightPhaseCleanup -= OnNightPhaseCleanup;
            Health.OnValueChanged -= OnHealthChanged;
        }

        // Nobody should trip over a body
        private void OnHealthChanged(int prev, int current)
        {
            body.excludeLayers = current > 0 ? 0 : 1 << gameObject.layer;
        }

        // Wounds do not reach the next phase, and a boost starts and ends with one
        private void OnGameStateChanged(GameState prev, GameState current)
        {
            Health.Value = MaxHealth;
        }

        // The living too: the day camera only shows the own restaurant
        private void OnNightPhaseCleanup() => GoHome();

        /// <summary>Server only: to a spawn point of the own team, with full health.</summary>
        public void GoHome()
        {
            SendHome();
            Revive();
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || !IsDead) return;

            double now = NetworkManager.ServerTime.Time;
            if (now < respawnsAt.Value) return;

            SendHome();
            Vector3 way = transform.position - home;
            way.y = 0f;
            if (way.magnitude <= ARRIVED_DISTANCE || now >= respawnsAt.Value + ARRIVAL_TIMEOUT)
            {
                protectedUntil.Value = now + settings.respawnProtection;
                Revive();
            }
        }

        /// <summary>Server only: whoever shoots can be shot.</summary>
        public void EndProtection()
        {
            if (IsProtected) protectedUntil.Value = 0d;
        }

        /// <summary>Server only. False when nothing happened: by day, on a dead player, on one who just came back or by a teammate.</summary>
        public bool TakeDamage(int amount, ulong attackerClientId)
        {
            if (!IsServer || amount <= 0 || IsDead || IsProtected || !IsNight()) return false;
            if (IsTeammate(attackerClientId)) return false;

            int left = Mathf.Max(0, Health.Value - amount);
            if (left == 0)
            {
                respawnsAt.Value = NetworkManager.ServerTime.Time + settings.respawnDelay;
                killedBy.Value = attackerClientId;
            }
            Health.Value = left;
            heist.CancelStealing();

            if (left == 0)
            {
                Debug.Log($"[PlayerHealth] Player {OwnerClientId} was killed by {attackerClientId}");
                GameEvents.PlayerKilled(OwnerClientId, attackerClientId);
            }
            else
            {
                HurtRpc();
            }
            return true;
        }

        public bool IsTeammate(ulong clientId)
        {
            int team = Team;
            return team >= 0 && team == TeamManager.Instance.GetPlayerTeam(clientId);
        }

        private static bool IsNight()
        {
            return GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.NightPhase;
        }

        private void SendHome()
        {
            if (isGoingHome) return;

            isGoingHome = true;
            home = PlayerSpawnManager.Instance != null && TeamManager.Instance != null
                ? PlayerSpawnManager.Instance.GetSpawnPosition(Team)
                : transform.position;
            TeleportRpc(home);
        }

        private void Revive()
        {
            isGoingHome = false;
            Health.Value = MaxHealth;
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void HurtRpc() => OnHurt?.Invoke();

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void TeleportRpc(Vector3 position)
        {
            GetComponent<Rigidbody>().linearVelocity = Vector3.zero;
            GetComponent<NetworkTransform>().Teleport(position, transform.rotation, transform.localScale);
        }
    }
}
