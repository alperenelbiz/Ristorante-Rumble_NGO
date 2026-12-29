using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Shows the winner and the numbers of the match.</summary>
    public class MatchEndScreen : MonoBehaviour
    {
        [SerializeField] private MatchEndView view;

        private GameState state;

        private void Awake()
        {
            view.Hide();
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += OnGameStateChanged;
            GameEvents.OnMatchEnded += OnMatchEnded;
            GameEvents.OnPhaseTimerUpdated += OnPhaseTimerUpdated;
            view.MenuButton.onClick.AddListener(LeaveMatch);
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            GameEvents.OnMatchEnded -= OnMatchEnded;
            GameEvents.OnPhaseTimerUpdated -= OnPhaseTimerUpdated;
            view.MenuButton.onClick.RemoveListener(LeaveMatch);
        }

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            state = current;
            if (current != GameState.GameOver) view.Hide();
        }

        private void OnMatchEnded(int winner)
        {
            view.Show(winner, LocalPlayer.Team, GameManager.Instance.CurrentRound.Value);
            ShowResults();
        }

        // The last numbers of the match can reach a client after its end: each manager sends its own
        private void Update()
        {
            if (view.IsVisible) ShowResults();
        }

        private void ShowResults()
        {
            view.ShowTeam(TeamManager.TEAM_A, ResultOf(TeamManager.TEAM_A));
            view.ShowTeam(TeamManager.TEAM_B, ResultOf(TeamManager.TEAM_B));
        }

        private void OnPhaseTimerUpdated(float secondsLeft)
        {
            if (state != GameState.GameOver) return;

            var nm = NetworkManager.Singleton;
            view.ShowCountdown(secondsLeft, nm != null && nm.IsHost && nm.ConnectedClientsIds.Count > 1);
        }

        private static TeamResult ResultOf(int team)
        {
            var economy = EconomyManager.Instance;
            var reputation = ReputationManager.Instance;
            return new TeamResult
            {
                Reputation = reputation != null ? reputation.GetReputation(team) : -1,
                Money = economy != null ? economy.GetMoney(team) : 0,
                EarnedByDay = economy != null ? economy.GetEarnedByDay(team) : 0
            };
        }

        private void LeaveMatch()
        {
            if (SceneController.Instance != null)
                SceneController.Instance.ReturnToMenu();
        }
    }
}
