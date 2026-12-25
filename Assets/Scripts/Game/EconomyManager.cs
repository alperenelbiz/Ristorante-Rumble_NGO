using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public class EconomyManager : NetworkBehaviour
    {
        public static EconomyManager Instance { get; private set; }

        [SerializeField] private DayPhaseSettingsSO settings;

        public NetworkVariable<int> TeamAMoney = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> TeamBMoney = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        // C1 — stored delegates for proper unsub
        private NetworkVariable<int>.OnValueChangedDelegate onTeamAMoneyChanged;
        private NetworkVariable<int>.OnValueChangedDelegate onTeamBMoneyChanged;

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            onTeamAMoneyChanged = (_, val) => GameEvents.MoneyChanged(TeamManager.TEAM_A, val);
            onTeamBMoneyChanged = (_, val) => GameEvents.MoneyChanged(TeamManager.TEAM_B, val);

            TeamAMoney.OnValueChanged += onTeamAMoneyChanged;
            TeamBMoney.OnValueChanged += onTeamBMoneyChanged;

            if (IsServer)
            {
                TeamAMoney.Value = settings.startingMoney;
                TeamBMoney.Value = settings.startingMoney;
                GameEvents.OnOrderCompleted += OnOrderCompleted;
                Debug.Log($"[EconomyManager] Starting money: {settings.startingMoney}");
            }
        }

        public override void OnNetworkDespawn()
        {
            TeamAMoney.OnValueChanged -= onTeamAMoneyChanged;
            TeamBMoney.OnValueChanged -= onTeamBMoneyChanged;
            GameEvents.OnOrderCompleted -= OnOrderCompleted;
        }

        // Raised once per order, by the restaurant that served it
        private void OnOrderCompleted(int teamId, OrderData order)
        {
            AddMoney(teamId, RecipeDatabase.Instance.GetRecipe(order.RecipeIndex).sellPrice);
        }

        // Returns null for anything but a real team: GetPlayerTeam gives -1 for a player without one
        private NetworkVariable<int> GetTeamMoney(int teamId)
        {
            if (teamId == TeamManager.TEAM_A) return TeamAMoney;
            if (teamId == TeamManager.TEAM_B) return TeamBMoney;

            Debug.LogError($"[EconomyManager] Unknown team {teamId}");
            return null;
        }

        public int GetMoney(int teamId)
        {
            NetworkVariable<int> money = GetTeamMoney(teamId);
            return money != null ? money.Value : 0;
        }

        public void AddMoney(int teamId, int amount)
        {
            if (!IsServer || !IsValidAmount(amount)) return;

            NetworkVariable<int> money = GetTeamMoney(teamId);
            if (money == null) return;

            money.Value += amount;
            Debug.Log($"[EconomyManager] Team {teamId} +{amount} = {money.Value}");
        }

        public bool SpendMoney(int teamId, int amount)
        {
            if (!IsServer || !IsValidAmount(amount)) return false;

            NetworkVariable<int> money = GetTeamMoney(teamId);
            if (money == null || money.Value < amount) return false;

            money.Value -= amount;
            Debug.Log($"[EconomyManager] Team {teamId} -{amount} = {money.Value}");
            return true;
        }

        private static bool IsValidAmount(int amount)
        {
            if (amount >= 0) return true;

            Debug.LogError($"[EconomyManager] Negative amount {amount}");
            return false;
        }
    }
}
