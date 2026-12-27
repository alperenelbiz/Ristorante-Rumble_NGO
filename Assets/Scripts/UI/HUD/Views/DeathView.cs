using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    public class DeathView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text killerText;
        [SerializeField] private TMP_Text countdown;

        /// <param name="killer">For example "Player 2 (blue team)". Null when nobody shot.</param>
        public void Show(string killer, float secondsLeft)
        {
            panel.SetActive(true);
            killerText.text = string.IsNullOrEmpty(killer) ? "You are out for a moment." : $"Shot by {killer}";
            countdown.text = secondsLeft > 0f ? $"Back in {Mathf.CeilToInt(secondsLeft)}" : "Back now";
        }

        public void Hide() => panel.SetActive(false);
    }
}
