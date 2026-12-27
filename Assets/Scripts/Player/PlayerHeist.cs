using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RistoranteRumble
{
    /// <summary>
    /// Holding E at the rival's vault takes money, E at the own vault puts it in.
    /// A thief who dies or leaves drops the money as a <see cref="DroppedMoney"/> bag.
    /// </summary>
    [RequireComponent(typeof(PlayerInteraction), typeof(PlayerMovement), typeof(PlayerHealth))]
    public class PlayerHeist : NetworkBehaviour
    {
        private const float ASK_INTERVAL = 0.25f;

        [SerializeField] private NightPhaseSettingsSO settings;
        [Tooltip("Shown to everyone while the player carries money.")]
        [SerializeField] private GameObject moneyBag;
        [Tooltip("What falls when the player dies or leaves with money.")]
        [SerializeField] private DroppedMoney droppedMoneyPrefab;

        /// <summary>Every spawned player.</summary>
        public static readonly List<PlayerHeist> All = new();

        public NetworkVariable<int> CarriedMoney = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        // Server time when the money is out of the vault, 0 while not stealing
        private readonly NetworkVariable<double> stealEndsAt = new();

        private PlayerInteraction interaction;
        private PlayerMovement movement;
        private PlayerHealth health;
        private InputAction interactAction;
        private bool holding;
        private float nextAskAt;

        // Server only
        private int stolenFrom;
        private Restaurant target;
        private Vector3 stealPosition;

        public bool IsStealing => stealEndsAt.Value > 0d;

        /// <summary>0 to 1 while the player takes money out of a vault, on every computer.</summary>
        public float StealProgress => IsStealing && settings.stealSeconds > 0f
            ? Mathf.Clamp01(1f - (float)(stealEndsAt.Value - NetworkManager.ServerTime.Time) / settings.stealSeconds)
            : 0f;

        private int Team => TeamManager.Instance != null ? TeamManager.Instance.GetPlayerTeam(OwnerClientId) : -1;

        private void Awake()
        {
            interaction = GetComponent<PlayerInteraction>();
            movement = GetComponent<PlayerMovement>();
            health = GetComponent<PlayerHealth>();
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            CarriedMoney.OnValueChanged += OnCarriedMoneyChanged;
            OnCarriedMoneyChanged(0, CarriedMoney.Value);

            if (IsServer)
            {
                GameEvents.OnNightPhaseCleanup += OnNightPhaseCleanup;
                GameEvents.OnPlayerKilled += OnPlayerKilled;
            }
            if (IsOwner)
                interactAction = InputSystem.actions.FindAction("Interact");
        }

        public override void OnNetworkDespawn()
        {
            // A player who leaves must not take the money out of the game
            if (IsServer && !NetworkManager.ShutdownInProgress)
                DropMoney();

            All.Remove(this);
            GameEvents.OnNightPhaseCleanup -= OnNightPhaseCleanup;
            GameEvents.OnPlayerKilled -= OnPlayerKilled;
            CarriedMoney.OnValueChanged -= OnCarriedMoneyChanged;
            interactAction = null;
        }

        private void OnCarriedMoneyChanged(int prev, int current)
        {
            moneyBag.SetActive(current > 0);
            movement.SetSpeedMultiplier(this, current > 0 ? settings.carrySpeedMultiplier : 1f);
        }

        private void Update()
        {
            if (interactAction != null)
                ReadInput();
            if (IsSpawned && IsServer)
                ServerTick();
        }

        private void ReadInput()
        {
            HoldInteract(interactAction.IsPressed());
        }

        // Asks again while the key is down: the player may still be on the way, or the server cancelled
        private void HoldInteract(bool isHeld)
        {
            if (isHeld && Time.time >= nextAskAt && CanUse(FindVault()))
            {
                holding = true;
                nextAskAt = Time.time + ASK_INTERVAL;
                UseVaultRpc();
            }
            if (holding && !isHeld)
            {
                holding = false;
                nextAskAt = 0f;
                StopStealingRpc();
            }
        }

        private Restaurant FindVault()
        {
            var all = RestaurantRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i].Vault != null && interaction.IsInReach(all[i].Vault.position)) return all[i];
            return null;
        }

        private bool CanUse(Restaurant restaurant)
        {
            if (restaurant == null || !IsNight() || IsStealing || Team < 0 || EconomyManager.Instance == null) return false;

            return restaurant.TeamId == Team
                ? CarriedMoney.Value > 0
                : CarriedMoney.Value == 0 && EconomyManager.Instance.GetStealable(restaurant.TeamId) > 0;
        }

        private static bool IsNight()
        {
            return GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.NightPhase;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void UseVaultRpc() => UseVault();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void StopStealingRpc() => CancelStealing();

        // --- Server ---

        private void UseVault()
        {
            if (!IsNight() || health.IsDead || EconomyManager.Instance == null) return;

            int team = Team;
            if (team < 0) return;

            var restaurant = FindVault();
            if (restaurant == null) return;

            if (restaurant.TeamId == team)
                PutIn(team);
            else
                StartStealing(restaurant);
        }

        private void PutIn(int team)
        {
            if (CarriedMoney.Value <= 0) return;

            EconomyManager.Instance.BringHome(team, CarriedMoney.Value);
            CarriedMoney.Value = 0;
        }

        private void StartStealing(Restaurant restaurant)
        {
            if (IsStealing || CarriedMoney.Value > 0 || EconomyManager.Instance.GetStealable(restaurant.TeamId) <= 0) return;

            target = restaurant;
            stealPosition = transform.position;
            stealEndsAt.Value = NetworkManager.ServerTime.Time + settings.stealSeconds;
        }

        /// <summary>Server only. Call it when the player is hit.</summary>
        public void CancelStealing()
        {
            if (!IsServer) return;

            target = null;
            stealEndsAt.Value = 0d;
        }

        private void ServerTick()
        {
            if (!IsStealing) return;

            if (target == null
                || !interaction.IsInReach(target.Vault.position)
                || Vector3.Distance(transform.position, stealPosition) > settings.stealMoveLimit)
                CancelStealing();
            else if (NetworkManager.ServerTime.Time >= stealEndsAt.Value)
                FinishStealing();
        }

        private void FinishStealing()
        {
            int rival = target.TeamId;
            CancelStealing();

            // The hands can be full by now: a bag may have been picked up meanwhile
            if (CarriedMoney.Value > 0) return;

            int amount = EconomyManager.Instance.TakeStealable(rival);
            if (amount <= 0) return;

            stolenFrom = rival;
            CarriedMoney.Value = amount;
            Debug.Log($"[PlayerHeist] Player {OwnerClientId} took {amount} from team {rival}");
        }

        /// <summary>Server only. The owning team's money goes home at once, a rival carries it on. False when this player can not take it.</summary>
        public bool TryPickUp(int amount, int from)
        {
            int team = Team;
            if (!IsServer || !IsNight() || health.IsDead || team < 0 || EconomyManager.Instance == null) return false;

            if (team == from)
            {
                EconomyManager.Instance.ReturnStolen(from, amount);
                return true;
            }

            if (CarriedMoney.Value > 0 && stolenFrom != from) return false;

            stolenFrom = from;
            CarriedMoney.Value += amount;
            return true;
        }

        private void OnPlayerKilled(ulong victimId, ulong killerId)
        {
            if (victimId != OwnerClientId) return;

            CancelStealing();
            DropMoney();
        }

        private void OnNightPhaseCleanup()
        {
            CancelStealing();
            ReturnMoney();
        }

        private void DropMoney()
        {
            if (CarriedMoney.Value <= 0) return;

            if (IsNight() && droppedMoneyPrefab.TryDrop(transform.position, CarriedMoney.Value, stolenFrom))
                CarriedMoney.Value = 0;
            else
                ReturnMoney();
        }

        // Money that did not reach the thief's vault goes back to where it came from
        private void ReturnMoney()
        {
            if (CarriedMoney.Value <= 0) return;

            if (EconomyManager.Instance != null && EconomyManager.Instance.IsSpawned)
                EconomyManager.Instance.ReturnStolen(stolenFrom, CarriedMoney.Value);
            CarriedMoney.Value = 0;
        }
    }
}
