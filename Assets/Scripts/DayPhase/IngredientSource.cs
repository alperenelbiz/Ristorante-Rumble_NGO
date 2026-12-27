using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    public class IngredientSource : MonoBehaviour
    {
        [SerializeField] private IngredientSO ingredient;

        /// <summary>Index into RecipeDatabase. -1 if no ingredient is assigned or it is not in the database.</summary>
        public int IngredientIndex => ingredient != null && RecipeDatabase.Instance != null
            ? RecipeDatabase.Instance.GetIngredientIndex(ingredient)
            : -1;

        public int TeamId => restaurant != null ? restaurant.TeamId : -1;

        private Restaurant restaurant;
        private TMP_Text label;

        private void Awake()
        {
            restaurant = GetComponentInParent<Restaurant>();
            label = GetComponentInChildren<TMP_Text>();
        }

        private void OnEnable() => GameEvents.OnStockChanged += OnStockChanged;
        private void OnDisable() => GameEvents.OnStockChanged -= OnStockChanged;

        private void OnStockChanged(int team, int ingredientIndex, int amount)
        {
            if (label != null && restaurant != null && team == restaurant.TeamId && ingredientIndex == IngredientIndex)
                label.text = $"{ingredient.ingredientName} x{amount}";
        }
    }
}
