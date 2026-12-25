using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "New Ingredient", menuName = "RistoranteRumble/IngredientSO")]
    public class IngredientSO : ScriptableObject
    {
        public string ingredientName;
        public Sprite icon;
        [Tooltip("What a player carries. Its origin is the bottom of the plate.")]
        public GameObject model;

        [Header("Economy")]
        public int purchasePrice = 10;
    }
}
