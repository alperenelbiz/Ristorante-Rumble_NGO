using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RistoranteRumble
{
    /// <summary>Night prototype: E at the rival's vault takes money, E at the own vault puts it in.</summary>
    [RequireComponent(typeof(PlayerInteraction))]
    public class PlayerHeist : NetworkBehaviour
    {
        [SerializeField] private NightPhaseSettingsSO settings;
        [Tooltip("Shown to everyone while the player carries money.")]
        [SerializeField] private GameObject moneyBag;

        public NetworkVariable<int> CarriedMoney = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private PlayerInteraction interaction;
        private InputAction interactAction;
        private int stolenFrom; // server only

        private void Awake()
        {
            interaction = GetComponent<PlayerInteraction>();
        }

        public override void OnNetworkSpawn()
        {
            CarriedMoney.OnValueChanged += OnCarriedMoneyChanged;
            OnCarriedMoneyChanged(0, CarriedMoney.Value);

            if (IsServer)
                GameEvents.OnNightPhaseCleanup += ReturnMoney;
            if (IsOwner)
                interactAction = InputSystem.actions.FindAction("Interact");
        }

        public override void OnNetworkDespawn()
        {
            // A player who leaves must not take the money out of the game
            if (IsServer)
                ReturnMoney();

            GameEvents.OnNightPhaseCleanup -= ReturnMoney;
            CarriedMoney.OnValueChanged -= OnCarriedMoneyChanged;
            interactAction = null;
        }

        private void OnCarriedMoneyChanged(int prev, int current)
        {
            moneyBag.SetActive(current > 0);
        }

        private void Update()
        {
            if (interactAction != null && interactAction.WasPressedThisFrame() && IsNight())
                UseVaultRpc();
        }

        private static bool IsNight()
        {
            return GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.NightPhase;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void UseVaultRpc()
        {
            if (!IsNight() || TeamManager.Instance == null || EconomyManager.Instance == null) return;

            int team = TeamManager.Instance.GetPlayerTeam(OwnerClientId);
            if (team < 0) return;

            foreach (var restaurant in RestaurantRegistry.All)
            {
                if (restaurant.Vault == null || !interaction.IsInReach(restaurant.Vault.position)) continue;

                if (restaurant.TeamId == team)
                    PutIn(team);
                else
                    TakeFrom(restaurant.TeamId);
                return;
            }
        }

        private void TakeFrom(int rival)
        {
            if (CarriedMoney.Value > 0) return;

            int amount = Mathf.FloorToInt(EconomyManager.Instance.GetMoney(rival) * settings.stolenShare);
            if (amount <= 0 || !EconomyManager.Instance.SpendMoney(rival, amount)) return;

            stolenFrom = rival;
            CarriedMoney.Value = amount;
            Debug.Log($"[PlayerHeist] Player {OwnerClientId} took {amount} from team {rival}");
        }

        private void PutIn(int team)
        {
            if (CarriedMoney.Value <= 0) return;

            EconomyManager.Instance.AddMoney(team, CarriedMoney.Value);
            CarriedMoney.Value = 0;
        }

        // Money that did not reach the thief's vault goes back to where it came from
        private void ReturnMoney()
        {
            if (CarriedMoney.Value <= 0) return;

            if (EconomyManager.Instance != null && EconomyManager.Instance.IsSpawned)
                EconomyManager.Instance.AddMoney(stolenFrom, CarriedMoney.Value);
            CarriedMoney.Value = 0;
        }
    }
}
