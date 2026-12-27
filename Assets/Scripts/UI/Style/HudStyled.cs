using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RistoranteRumble
{
    /// <summary>
    /// Takes the color of a text or image, and the size of a text, from HudStyle.
    /// Not for graphics whose color a script changes.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public class HudStyled : MonoBehaviour
    {
        [SerializeField] private HudStyleSO style;
        [SerializeField] private HudColor color;
        [Tooltip("Only for texts.")]
        [SerializeField] private HudTextSize textSize = HudTextSize.Body;

        private void Awake() => Apply();

        [ContextMenu("Apply")]
        public void Apply()
        {
            var graphic = GetComponent<Graphic>();
            graphic.color = style.GetColor(color);
            if (graphic is not TMP_Text text) return;

            text.fontSize = style.GetTextSize(textSize);
            text.fontSizeMax = text.fontSize;
        }
    }
}
