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
        [Tooltip("Dark for a moment while the camera jumps.")]
        [SerializeField] private FadingView cameraFade;
        [SerializeField] private ReputationView reputation;
        [SerializeField] private MatchSettingsSO settings;

        private GameState state;
        private bool bannerPending;
        private int shownRound = -1;
        private int teamA = -1; // unknown until the first event
        private int teamB;
        private int lastChanceTeam = GameManager.NO_TEAM;
        private int lastChanceRound;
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
            reputation.PlaceLastChance(CameraManager.IsNightView(current));
            if (CameraManager.IsNightView(prev) != CameraManager.IsNightView(current))
                cameraFade.Show(style.cameraFadeDuration);
        }

        private void OnReputationChanged(int newTeamA, int newTeamB)
        {
            teamA = newTeamA;
            teamB = newTeamB;
            ShowReputation();
        }

        // Not in the event: on a client the state arrives before the round that belongs to it
        private void Update()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsSpawned) return;

            int round = GameManager.Instance.CurrentRound.Value;
            if (round != shownRound)
            {
                shownRound = round;
                phaseText.text = HudText.PhaseOfMatch(state, round, settings.maxRounds);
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
            int lastChance = GameManager.Instance.LastChanceTeam.Value;
            int lastRound = GameManager.Instance.LastChanceRound.Value;
            if (team == shownTeam && lastChance == lastChanceTeam && lastRound == lastChanceRound) return;

            shownTeam = team;
            lastChanceTeam = lastChance;
            lastChanceRound = lastRound;
            ShowReputation();
            reputation.ShowLastChance(lastChance, settings.ReputationToStayAhead, lastChanceRound, team);
        }

        private void ShowReputation()
        {
            if (teamA >= 0)
                reputation.Show(teamA, teamB, settings.reputationToWin, shownTeam);
        }
    }
}
