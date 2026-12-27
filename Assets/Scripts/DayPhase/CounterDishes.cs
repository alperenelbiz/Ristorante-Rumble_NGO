using System.Collections.Generic;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Shows the dishes that stand on the serving counter, on every computer.</summary>
    public class CounterDishes : MonoBehaviour
    {
        [Tooltip("Where dishes stand. With more dishes than places, the newest ones are not shown.")]
        [SerializeField] private Transform[] places;
        [Tooltip("Until the player has put the plate down, in seconds")]
        [SerializeField, Min(0f)] private float plateDelay = 0.27f;

        private ServingCounter counter;
        private int[] shownRecipes;
        private GameObject[] shown;
        private readonly List<int> waiting = new List<int>();

        private void Awake()
        {
            counter = GetComponentInParent<ServingCounter>();
            shown = new GameObject[places.Length];
            shownRecipes = new int[places.Length];
        }

        private void OnEnable()
        {
            if (counter != null) counter.OnDishesChanged += OnDishesChanged;
        }

        private void OnDisable()
        {
            if (counter != null) counter.OnDishesChanged -= OnDishesChanged;
            CancelInvoke();
        }

        private void OnDishesChanged()
        {
            RemoveTaken();
            CancelInvoke();
            Invoke(nameof(ShowDishes), plateDelay);
        }

        // Dishes that stay keep their place. What is left in `waiting` has none yet.
        private void RemoveTaken()
        {
            waiting.Clear();
            for (int i = 0; i < counter.GetDishCount(); i++)
                waiting.Add(counter.GetDish(i));

            for (int i = 0; i < places.Length; i++)
            {
                if (shown[i] == null || waiting.Remove(shownRecipes[i])) continue;
                Destroy(shown[i]);
                shown[i] = null;
            }
        }

        private void ShowDishes()
        {
            RemoveTaken();
            for (int i = 0; i < places.Length && waiting.Count > 0; i++)
            {
                if (shown[i] != null) continue;

                var recipe = RecipeDatabase.Instance != null ? RecipeDatabase.Instance.GetRecipe(waiting[0]) : null;
                if (recipe != null && recipe.model != null)
                {
                    shown[i] = Instantiate(recipe.model, places[i]);
                    shownRecipes[i] = waiting[0];
                }
                waiting.RemoveAt(0);
            }
        }
    }
}
