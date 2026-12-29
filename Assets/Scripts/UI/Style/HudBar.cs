using UnityEngine;
using UnityEngine.UI;

namespace RistoranteRumble
{
    /// <summary>A bar with round ends. Image.fillAmount would cut the end off straight.</summary>
    public class HudBar : MonoBehaviour
    {
        [SerializeField] private RectTransform track;
        [SerializeField] private Image fill;

        public Color Color { set => fill.color = value; }

        public void Show(float share)
        {
            share = Mathf.Clamp01(share);
            fill.enabled = share > 0f;
            // Never shorter than high, so a last bit of health is still seen
            float length = Mathf.Max(track.rect.height, track.rect.width * share);
            fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, length);
        }
    }
}
