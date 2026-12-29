using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    public class DeathView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text killerText;
        [SerializeField] private TMP_Text countdown;

        private Shown<string> shownKiller;
        private Shown<int> shownSeconds;

        /// <param name="killer">For example "Player 2 (blue team)". Null when nobody shot.</param>
        public void Show(string killer, float secondsLeft)
        {
            panel.SetActive(true);
            if (shownKiller.Changes(killer))
                killerText.text = string.IsNullOrEmpty(killer) ? "You are out for a moment." : $"Shot by {killer}";

            int seconds = Mathf.CeilToInt(Mathf.Max(0f, secondsLeft));
            if (shownSeconds.Changes(seconds))
                countdown.text = seconds > 0 ? $"Back in {seconds}" : "Back now";
        }

        public void Hide() => panel.SetActive(false);
    }
}
