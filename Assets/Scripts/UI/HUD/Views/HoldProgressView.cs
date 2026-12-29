using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>What E does here, and how long it still has to be held.</summary>
    public class HoldProgressView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text action;
        [SerializeField] private HudBar bar;

        public void ShowHint(string what)
        {
            panel.SetActive(true);
            bar.gameObject.SetActive(false);
            action.text = what;
        }

        /// <param name="progress">From 0 to 1.</param>
        public void ShowProgress(string what, float progress)
        {
            ShowHint(what);
            bar.gameObject.SetActive(true);
            bar.Show(progress);
        }

        public void Hide() => panel.SetActive(false);
    }
}
