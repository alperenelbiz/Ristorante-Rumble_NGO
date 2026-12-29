using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RistoranteRumble
{
    /// <summary>One bar that both teams pull at. The left end belongs to team A, the right end to team B.</summary>
    public class ReputationView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform teamAFill;
        [SerializeField] private TMP_Text teamAText;
        [SerializeField] private TMP_Text teamBText;
        [Tooltip("Where team A has enough to win.")]
        [SerializeField] private RectTransform teamAMark;
        [SerializeField] private RectTransform teamBMark;
        [SerializeField] private TMP_Text teamAMarkText;
        [SerializeField] private TMP_Text teamBMarkText;

        [Header("Last chance")]
        [SerializeField] private HudStyleSO style;
        [SerializeField] private Image lastChancePanel;
        [SerializeField] private TMP_Text lastChanceText;
        [Tooltip("Distance from the upper right corner by day: below the money, where no customer sits.")]
        [SerializeField] private Vector2 lastChanceByDay = new(32f, 112f);
        [Tooltip("Distance from the upper left corner at night: the orders are gone there.")]
        [SerializeField] private Vector2 lastChanceAtNight = new(32f, 20f);

        /// <param name="winAt">The reputation that starts the last chance of the other team.</param>
        public void Show(int teamA, int teamB, int winAt, int ownTeam)
        {
            panel.SetActive(true);

            float total = Mathf.Max(1, teamA + teamB);
            teamAFill.anchorMax = new Vector2(teamA / total, 1f);
            teamAText.text = Label("RED", teamA, ownTeam == TeamManager.TEAM_A);
            teamBText.text = Label("BLUE", teamB, ownTeam == TeamManager.TEAM_B);

            PlaceMark(teamAMark, winAt / 100f);
            PlaceMark(teamBMark, 1f - winAt / 100f);
            teamAMarkText.text = $"Red {winAt}%";
            teamBMarkText.text = $"Blue {winAt}%";
        }

        /// <param name="team">The team that must recover, or -1 for none.</param>
        /// <param name="endsBelow">The last chance is over when the other team has less than this.</param>
        /// <param name="lastRound">The round in which it must have happened.</param>
        public void ShowLastChance(int team, int endsBelow, int lastRound, int ownTeam)
        {
            lastChancePanel.gameObject.SetActive(team >= 0);
            if (team < 0) return;

            lastChancePanel.color = style.GetColor(team == ownTeam ? HudColor.Danger : HudColor.Accent);
            lastChanceText.text = team == ownTeam
                ? $"LAST CHANCE! Ends with night {lastRound}\nPush the {HudText.Team(TeamManager.OtherTeam(team))} below {endsBelow}%"
                : $"Last chance for the {HudText.Team(team)}\nKeep {endsBelow}% until night {lastRound} ends";
        }

        public void PlaceLastChance(bool atNight)
        {
            var rect = lastChancePanel.rectTransform;
            float side = atNight ? 0f : 1f;
            Vector2 distance = atNight ? lastChanceAtNight : lastChanceByDay;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(side, 1f);
            rect.anchoredPosition = new Vector2(atNight ? distance.x : -distance.x, -distance.y);
        }

        public void Hide()
        {
            panel.SetActive(false);
            lastChancePanel.gameObject.SetActive(false);
        }

        private static string Label(string team, int value, bool own) => own ? $"{team} (YOU) {value}%" : $"{team} {value}%";

        private static void PlaceMark(RectTransform mark, float at)
        {
            mark.anchorMin = new Vector2(at, mark.anchorMin.y);
            mark.anchorMax = new Vector2(at, mark.anchorMax.y);
        }
    }
}
