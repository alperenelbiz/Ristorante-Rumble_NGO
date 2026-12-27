using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Collects a few numbers during the match and shows them with the winner.</summary>
    public class MatchEndScreen : MonoBehaviour
    {
        [SerializeField] private MatchEndView view;

        // Counted from the balance: orders are only known to the server, the balance to every computer
        private readonly int[] earnedByDay = new int[2];
        private readonly int[] lastMoney = new int[2];
        private readonly int[] reputation = { -1, -1 };
        private GameState state;

        private void Awake()
        {
            view.Hide();
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += OnGameStateChanged;
            GameEvents.OnMoneyChanged += OnMoneyChanged;
            GameEvents.OnReputationChanged += OnReputationChanged;
            GameEvents.OnMatchEnded += OnMatchEnded;
            GameEvents.OnPhaseTimerUpdated += OnPhaseTimerUpdated;
            view.MenuButton.onClick.AddListener(LeaveMatch);
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            GameEvents.OnMoneyChanged -= OnMoneyChanged;
            GameEvents.OnReputationChanged -= OnReputationChanged;
            GameEvents.OnMatchEnded -= OnMatchEnded;
            GameEvents.OnPhaseTimerUpdated -= OnPhaseTimerUpdated;
            view.MenuButton.onClick.RemoveListener(LeaveMatch);
        }

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            state = current;

            // Someone who joins late gets the first balance without an event
            if (EconomyManager.Instance != null && EconomyManager.Instance.IsSpawned)
            {
                for (int team = 0; team < lastMoney.Length; team++)
                    lastMoney[team] = EconomyManager.Instance.GetMoney(team);
            }

            if (current == GameState.GameOver) return;

            view.Hide();
            if (prev == GameState.GameOver)
                System.Array.Clear(earnedByDay, 0, earnedByDay.Length);
        }

        private void OnMoneyChanged(int team, int money)
        {
            if (state == GameState.DayPhase && money > lastMoney[team])
                earnedByDay[team] += money - lastMoney[team];
            lastMoney[team] = money;
        }

        private void OnReputationChanged(int teamA, int teamB)
        {
            reputation[TeamManager.TEAM_A] = teamA;
            reputation[TeamManager.TEAM_B] = teamB;
        }

        private void OnMatchEnded(int winner)
        {
            int rounds = GameManager.Instance != null ? GameManager.Instance.CurrentRound.Value : 1;
            view.Show(winner, LocalPlayer.Team, rounds, ResultOf(TeamManager.TEAM_A), ResultOf(TeamManager.TEAM_B));
        }

        private void OnPhaseTimerUpdated(float secondsLeft)
        {
            if (state == GameState.GameOver)
                view.ShowCountdown(secondsLeft);
        }

        private TeamResult ResultOf(int team) => new()
        {
            Reputation = reputation[team],
            Money = EconomyManager.Instance != null ? EconomyManager.Instance.GetMoney(team) : 0,
            EarnedByDay = earnedByDay[team]
        };

        private void LeaveMatch()
        {
            if (SceneController.Instance != null)
                SceneController.Instance.ReturnToMenu();
        }
    }
}
