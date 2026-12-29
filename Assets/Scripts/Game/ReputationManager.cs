using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Two teams share 100 points of reputation: what one gains, the other loses.</summary>
    public class ReputationManager : NetworkBehaviour
    {
        public static ReputationManager Instance { get; private set; }

        public const int TOTAL = 100;

        [SerializeField] private MatchSettingsSO settings;

        private readonly NetworkVariable<int> teamAReputation = new(
            TOTAL / 2,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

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
            teamAReputation.OnValueChanged += OnValueChanged;
            // The initial sync does not raise OnValueChanged, so announce the points we start with
            OnValueChanged(0, teamAReputation.Value);

            if (IsServer)
            {
                GameEvents.OnOrderCompleted += OnOrderCompleted;
                GameEvents.OnOrderCancelled += OnOrderCancelled;
                GameEvents.OnPlayerKilled += OnPlayerKilled;
            }
        }

        public override void OnNetworkDespawn()
        {
            teamAReputation.OnValueChanged -= OnValueChanged;
            GameEvents.OnOrderCompleted -= OnOrderCompleted;
            GameEvents.OnOrderCancelled -= OnOrderCancelled;
            GameEvents.OnPlayerKilled -= OnPlayerKilled;
        }

        private static void OnValueChanged(int prev, int teamA)
        {
            GameEvents.ReputationChanged(teamA, TOTAL - teamA);
        }

        public int GetReputation(int team) => team switch
        {
            TeamManager.TEAM_A => teamAReputation.Value,
            TeamManager.TEAM_B => TOTAL - teamAReputation.Value,
            _ => 0
        };

        private void OnOrderCompleted(int team, OrderData order)
        {
            Change(team, Mathf.RoundToInt(RecipeDatabase.Instance.GetRecipe(order.RecipeIndex).reputationGain * TOTAL));
        }

        // The end of the day cancels orders too, but nobody lost those customers
        private void OnOrderCancelled(int team, OrderData order)
        {
            if (order.SecondsLeft(NetworkManager.ServerTime.Time) <= 0f)
                Change(team, -settings.lostCustomerPenalty);
        }

        private void OnPlayerKilled(ulong victimId, ulong killerId)
        {
            int victimTeam = TeamManager.Instance.GetPlayerTeam(victimId);
            int killerTeam = TeamManager.Instance.GetPlayerTeam(killerId);

            int points = settings.deathPenalty;
            if (killerTeam >= 0 && killerTeam != victimTeam)
                points += settings.killGain;
            Change(victimTeam, -points);
        }

        private void Change(int team, int points)
        {
            if (team < 0) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.GameOver) return;

            int teamA = teamAReputation.Value + (team == TeamManager.TEAM_A ? points : -points);
            teamAReputation.Value = Mathf.Clamp(teamA, 0, TOTAL);
        }
    }
}
