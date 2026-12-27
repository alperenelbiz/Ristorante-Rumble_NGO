using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public enum MoneyNotice : byte { Stolen, BackInVault, BroughtHome }

    public class EconomyManager : NetworkBehaviour
    {
        public static EconomyManager Instance { get; private set; }

        [SerializeField] private DayPhaseSettingsSO settings;
        [SerializeField] private NightPhaseSettingsSO nightSettings;

        public NetworkVariable<int> TeamAMoney = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> TeamBMoney = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> teamAEarnedByDay = new();
        private readonly NetworkVariable<int> teamBEarnedByDay = new();
        private readonly NetworkVariable<int> teamAStealable = new();
        private readonly NetworkVariable<int> teamBStealable = new();
        private readonly int[] nightLimit = new int[2]; // server only
        private readonly int[] returnedNow = new int[2]; // server only, not yet announced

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
                GameEvents.OnGameStateChanged += OnGameStateChanged;
                Debug.Log($"[EconomyManager] Starting money: {settings.startingMoney}");
            }
        }

        public override void OnNetworkDespawn()
        {
            TeamAMoney.OnValueChanged -= onTeamAMoneyChanged;
            TeamBMoney.OnValueChanged -= onTeamBMoneyChanged;
            GameEvents.OnOrderCompleted -= OnOrderCompleted;
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
        }

        // Raised once per order, by the restaurant that served it
        private void OnOrderCompleted(int teamId, OrderData order)
        {
            int price = RecipeDatabase.Instance.GetRecipe(order.RecipeIndex).sellPrice;
            AddMoney(teamId, price);
            EarnedByDay(teamId).Value += price;
        }

        private NetworkVariable<int> EarnedByDay(int teamId) => teamId == TeamManager.TEAM_A ? teamAEarnedByDay : teamBEarnedByDay;

        /// <summary>What customers have paid this team in the whole match, stolen or spent money included.</summary>
        public int GetEarnedByDay(int teamId) => EarnedByDay(teamId).Value;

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

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            if (prev == current) return;

            float share = current == GameState.NightPhase && nightSettings != null ? nightSettings.nightlyStealShare : 0f;
            for (int team = TeamManager.TEAM_A; team <= TeamManager.TEAM_B; team++)
            {
                nightLimit[team] = Mathf.FloorToInt(GetMoney(team) * share);
                Stealable(team).Value = nightLimit[team];
            }
        }

        private NetworkVariable<int> Stealable(int teamId) => teamId == TeamManager.TEAM_A ? teamAStealable : teamBStealable;

        /// <summary>How much of this team's money rivals can still take tonight. 0 outside the night.</summary>
        public int GetStealable(int teamId)
        {
            return Mathf.Min(Stealable(teamId).Value, GetMoney(teamId));
        }

        /// <summary>Takes one trip's worth out of the vault. Returns the amount, 0 when nothing is left to steal.</summary>
        public int TakeStealable(int teamId)
        {
            if (!IsServer || nightSettings == null) return 0;

            int trip = Mathf.CeilToInt(nightLimit[teamId] * nightSettings.tripStealShare);
            int amount = Mathf.Min(trip, GetStealable(teamId));
            if (amount <= 0 || !SpendMoney(teamId, amount)) return 0;

            Stealable(teamId).Value -= amount;
            if (nightSettings.stealAlarm)
                Notify(teamId, MoneyNotice.Stolen, amount);
            return amount;
        }

        /// <summary>Stolen money that comes back can be stolen again: the limit is on what a team loses.</summary>
        public void ReturnStolen(int teamId, int amount)
        {
            if (!IsServer || amount <= 0) return;

            AddMoney(teamId, amount);
            Stealable(teamId).Value = Mathf.Min(Stealable(teamId).Value + amount, nightLimit[teamId]);
            returnedNow[teamId] += amount;
        }

        /// <summary>Stolen money that reached the thief's vault.</summary>
        public void BringHome(int teamId, int amount)
        {
            if (!IsServer || amount <= 0) return;

            AddMoney(teamId, amount);
            Notify(teamId, MoneyNotice.BroughtHome, amount);
        }

        // Several bags can come back at once when the night ends: one notice with the sum
        private void Update()
        {
            if (!IsSpawned || !IsServer) return;

            for (int team = TeamManager.TEAM_A; team <= TeamManager.TEAM_B; team++)
            {
                if (returnedNow[team] <= 0) continue;

                Notify(team, MoneyNotice.BackInVault, returnedNow[team]);
                returnedNow[team] = 0;
            }
        }

        private void Notify(int teamId, MoneyNotice notice, int amount)
        {
            if (TeamManager.Instance == null) return;

            foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
                if (TeamManager.Instance.GetPlayerTeam(clientId) == teamId)
                    NoticeRpc(notice, amount, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void NoticeRpc(MoneyNotice notice, int amount, RpcParams rpcParams = default)
        {
            if (NoticeUI.Instance != null)
                NoticeUI.Instance.Show(Describe(notice, amount));
        }

        private static string Describe(MoneyNotice notice, int amount) => notice switch
        {
            MoneyNotice.Stolen => $"${amount} was stolen",
            MoneyNotice.BackInVault => $"${amount} is back in the vault",
            _ => $"${amount} brought home"
        };

        private static bool IsValidAmount(int amount)
        {
            if (amount >= 0) return true;

            Debug.LogError($"[EconomyManager] Negative amount {amount}");
            return false;
        }
    }
}
