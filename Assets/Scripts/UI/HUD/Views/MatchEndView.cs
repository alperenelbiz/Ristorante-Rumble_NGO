using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RistoranteRumble
{
    public struct TeamResult : IEquatable<TeamResult>
    {
        public int Reputation; // -1 when the match had none
        public int Money;
        public int EarnedByDay;

        public bool Equals(TeamResult other) =>
            Reputation == other.Reputation && Money == other.Money && EarnedByDay == other.EarnedByDay;
        public override int GetHashCode() => HashCode.Combine(Reputation, Money, EarnedByDay);
    }

    public class MatchEndView : MonoBehaviour
    {
        [SerializeField] private HudStyleSO style;
        [SerializeField] private GameObject panel;
        [SerializeField] private Image ribbon;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text subtitle;
        [Tooltip("In the order of the team numbers.")]
        [SerializeField] private TMP_Text[] reputation;
        [SerializeField] private TMP_Text[] money;
        [SerializeField] private TMP_Text[] earnedByDay;
        [SerializeField] private Button menuButton;
        [SerializeField] private TMP_Text countdown;

        private readonly Shown<TeamResult>[] shownResults = new Shown<TeamResult>[2];
        private Shown<int> shownSeconds;

        public Button MenuButton => menuButton;
        public bool IsVisible => panel.activeSelf;

        /// <param name="winner">The winning team, or -1 for a draw.</param>
        public void Show(int winner, int ownTeam, int rounds)
        {
            panel.SetActive(true);

            bool draw = winner < 0;
            title.text = draw ? "DRAW" : ownTeam < 0 ? "MATCH OVER" : winner == ownTeam ? "YOU WIN!" : "YOU LOSE";
            string played = rounds == 1 ? "1 round" : $"{rounds} rounds";
            subtitle.text = draw
                ? $"Nobody rules the town after {played}."
                : $"The {HudText.Team(winner)} rules the town after {played}.";
            ribbon.color = draw ? style.GetColor(HudColor.WoodLine) : style.GetTeamColor(winner);
        }

        /// <param name="endsForAll">The player is the host, without whom nobody can stay.</param>
        public void ShowCountdown(float secondsLeft, bool endsForAll)
        {
            int seconds = Mathf.CeilToInt(Mathf.Max(0f, secondsLeft));
            if (!shownSeconds.Changes(seconds)) return;

            countdown.text = endsForAll
                ? $"Back to the room in {seconds} s. You host the match, so leaving ends it for all."
                : $"Back to the room in {seconds} s";
        }

        public void Hide() => panel.SetActive(false);

        public void ShowTeam(int team, TeamResult result)
        {
            if (!shownResults[team].Changes(result)) return;

            reputation[team].text = result.Reputation >= 0 ? $"{result.Reputation}%" : "-";
            money[team].text = HudText.Money(result.Money);
            earnedByDay[team].text = HudText.Money(result.EarnedByDay);
        }
    }
}
