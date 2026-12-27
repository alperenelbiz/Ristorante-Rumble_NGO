using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RistoranteRumble
{
    /// <summary>One ingredient in the list above a waiting station.</summary>
    public class IngredientRow : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text label;
        [SerializeField] private GameObject check;
        [Tooltip("Fades what is already there, so the eye goes to what is missing.")]
        [SerializeField] private CanvasGroup content;
        [SerializeField, Range(0f, 1f)] private float deliveredAlpha = 0.45f;

        public void Show(IngredientSO ingredient, bool delivered)
        {
            icon.sprite = ingredient.icon;
            icon.enabled = ingredient.icon != null;
            label.text = ingredient.ingredientName;
            check.SetActive(delivered);
            content.alpha = delivered ? deliveredAlpha : 1f;
        }
    }
}
