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
    }
}
