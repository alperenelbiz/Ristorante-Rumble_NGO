using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// Shows above every station that waits for ingredients what its recipe needs. What is already there is crossed out.
    /// One object for all stations, so the stations do not have to know about it.
    /// </summary>
    public class StationNeedsUI : MonoBehaviour
    {
        [Tooltip("Copied for every station. Needs a text somewhere inside.")]
        [SerializeField] private RectTransform template;
        [Tooltip("How high above the floor the list floats, in metres.")]
        [SerializeField] private float height = 1.6f;
        [SerializeField] private Color deliveredColor = Color.green;

        private readonly Dictionary<CookingStation, RectTransform> views = new();

        private void Awake() => template.gameObject.SetActive(false);

        // Late, so the camera already stands where this frame shows it
        private void LateUpdate()
        {
            foreach (var restaurant in RestaurantRegistry.All)
                foreach (var station in restaurant.CookingStations)
                    if (station != null) Refresh(station);
        }

        private void Refresh(CookingStation station)
        {
            views.TryGetValue(station, out var view);
            if (!station.IsWaiting)
            {
                if (view != null) view.gameObject.SetActive(false);
                return;
            }

            if (view == null)
                views[station] = view = Instantiate(template, transform);
            view.gameObject.SetActive(true);
            view.position = station.transform.position + Vector3.up * height;
            if (Camera.main != null) view.forward = Camera.main.transform.forward;
            view.GetComponentInChildren<TMP_Text>().text = Describe(station.StationState.Value);
        }

        private string Describe(CookingStationData state)
        {
            var recipe = RecipeDatabase.Instance.GetRecipe(state.RecipeIndex);
            var text = new StringBuilder($"<b>{recipe.recipeName}</b>");
            int place = 0;
            foreach (var ingredient in recipe.EachIngredient())
            {
                bool delivered = (state.Delivered & 1 << place++) != 0;
                text.Append(delivered
                    ? $"\n<color=#{ColorUtility.ToHtmlStringRGB(deliveredColor)}><s>{ingredient.ingredientName}</s></color>"
                    : $"\n{ingredient.ingredientName}");
            }
            return text.ToString();
        }
    }
}
