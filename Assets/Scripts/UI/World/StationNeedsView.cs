using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>The dish a station waits for, with one row for every ingredient.</summary>
    public class StationNeedsView : MonoBehaviour
    {
        [SerializeField] private TMP_Text dish;
        [Tooltip("The first row. Copied for the others.")]
        [SerializeField] private IngredientRow firstRow;

        private readonly List<IngredientRow> rows = new();
        private Shown<(int, int)> shown;

        public void Show(CookingStationData state)
        {
            if (!shown.Changes((state.RecipeIndex, state.Delivered))) return;

            var recipe = RecipeDatabase.Instance.GetRecipe(state.RecipeIndex);
            dish.text = recipe.recipeName;
            if (rows.Count == 0) rows.Add(firstRow);

            int count = 0;
            foreach (var ingredient in recipe.EachIngredient())
            {
                if (count == rows.Count) rows.Add(Instantiate(firstRow, firstRow.transform.parent));
                rows[count].gameObject.SetActive(true);
                rows[count].Show(ingredient, (state.Delivered & 1 << count) != 0);
                count++;
            }
            for (int i = count; i < rows.Count; i++) rows[i].gameObject.SetActive(false);
        }
    }
}
