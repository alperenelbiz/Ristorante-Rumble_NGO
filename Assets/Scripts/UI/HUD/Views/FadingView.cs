using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Appears at once and fades away. Nothing it shows can be clicked.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class FadingView : MonoBehaviour
    {
        [Tooltip("The last part of the time, in which it fades.")]
        [SerializeField, Range(0.01f, 1f)] private float fadeShare = 1f;

        private CanvasGroup group;
        private float duration;
        private float left;

        public bool IsVisible => Group.alpha > 0f;

        private CanvasGroup Group => group != null ? group : group = GetComponent<CanvasGroup>();

        private void Awake()
        {
            if (left <= 0f) Hide();
        }

        public void Show(float seconds)
        {
            duration = left = seconds;
            Group.alpha = seconds > 0f ? 1f : 0f;
        }

        public void Hide()
        {
            left = 0f;
            Group.alpha = 0f;
        }

        private void Update()
        {
            if (left <= 0f) return;

            left -= Time.deltaTime;
            Group.alpha = Mathf.Clamp01(left / (duration * fadeShare));
        }
    }
}
