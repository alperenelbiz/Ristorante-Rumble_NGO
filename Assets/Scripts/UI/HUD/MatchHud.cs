using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>What both phases show: which phase it is, what to do in it, and the reputation.</summary>
    public class MatchHud : MonoBehaviour
    {
        [SerializeField] private HudStyleSO style;
        [SerializeField] private TMP_Text phaseText;
        [SerializeField] private BannerView banner;
        [SerializeField] private ReputationView reputation;
        [Tooltip("Reputation that starts the last chance of the other team.")]
        [SerializeField, Range(51, 100)] private int winAt = 70;

        private GameState state;
        private bool bannerPending;
        private int shownRound = -1;
        private int teamA = -1; // unknown until the first event
        private int teamB;
        private int lastChanceTeam = -1;
        private int shownTeam = -1;

        private void Awake()
        {
            reputation.Hide();
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += OnGameStateChanged;
            GameEvents.OnReputationChanged += OnReputationChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            GameEvents.OnReputationChanged -= OnReputationChanged;
        }

        private void OnGameStateChanged(GameState prev, GameState current)
        {
            state = current;
            shownRound = -1;
            bannerPending = true;
        }

        private void OnReputationChanged(int newTeamA, int newTeamB)
        {
            teamA = newTeamA;
            teamB = newTeamB;
            ShowReputation();
        }

        /// <param name="team">The team that must recover, or -1 for none.</param>
        public void SetLastChance(int team)
        {
            lastChanceTeam = team;
            reputation.ShowLastChance(team, winAt, shownTeam);
        }

        // Not in the event: on a client the state arrives before the round that belongs to it
        private void Update()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsSpawned) return;

            int round = GameManager.Instance.CurrentRound.Value;
            if (round != shownRound)
            {
                shownRound = round;
                phaseText.text = HudText.Phase(state, round);
            }

            if (bannerPending)
            {
                bannerPending = false;
                string task = HudText.Task(state);
                if (task != null)
                    banner.Show(HudText.Phase(state, round), task, style.bannerDuration);
                else
                    banner.Hide();
            }

            int team = LocalPlayer.Team;
            if (team != shownTeam)
            {
                shownTeam = team;
                ShowReputation();
                SetLastChance(lastChanceTeam);
            }
        }

        private void ShowReputation()
        {
            if (teamA >= 0)
                reputation.Show(teamA, teamB, winAt, shownTeam);
        }
    }
}
