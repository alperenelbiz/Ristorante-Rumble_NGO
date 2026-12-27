using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>A big line and what to do now, for a few seconds.</summary>
    public class BannerView : MonoBehaviour
    {
        [SerializeField] private FadingView fading;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text task;

        private static BannerView current;

        /// <summary>True while a banner covers the middle of the screen.</summary>
        public static bool IsShowing => current != null && current.IsVisible;

        public bool IsVisible => fading.IsVisible;

        private void OnEnable() => current = this;

        public void Show(string titleText, string taskText, float seconds)
        {
            title.text = titleText;
            task.text = taskText;
            fading.Show(seconds);
        }

        public void Hide() => fading.Hide();
    }
}
