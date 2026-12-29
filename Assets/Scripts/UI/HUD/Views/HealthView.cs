using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    public class HealthView : MonoBehaviour
    {
        [SerializeField] private HudStyleSO style;
        [SerializeField] private HudBar bar;
        [SerializeField] private TMP_Text number;

        public void Show(int health, int maxHealth)
        {
            float share = maxHealth > 0 ? (float)health / maxHealth : 0f;
            bool low = share <= style.lowHealth;
            bar.Show(share);
            bar.Color = style.GetColor(low ? HudColor.Danger : HudColor.Good);
            // The sign says it to players who do not see the color change
            number.text = low ? $"! {health}" : $"{health}";
        }
    }
}
