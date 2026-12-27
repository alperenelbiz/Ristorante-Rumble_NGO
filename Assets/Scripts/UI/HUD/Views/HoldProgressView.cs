using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>How long E still has to be held. Also shows only the hint, before anything is held.</summary>
    public class HoldProgressView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text action;
        [SerializeField] private HudBar bar;

        /// <param name="what">For example "Hold E to take the money".</param>
        /// <param name="progress">From 0 to 1.</param>
        public void Show(string what, float progress)
        {
            panel.SetActive(true);
            action.text = what;
            bar.Show(progress);
        }

        public void Hide() => panel.SetActive(false);
    }
}
