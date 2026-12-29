using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace RistoranteRumble
{
    public class CookingProgressUI : MonoBehaviour
    {
        [SerializeField] private HudStyleSO style;
        [SerializeField] private CookingStation station;
        [SerializeField] private GameObject progressPanel;
        [SerializeField] private Image progressFill;
        [SerializeField] private TMP_Text statusText;

        // W10 — cached camera
        private Camera cachedCamera;
        private Shown<(CookingStatus, int)> shown;

        private void Start()
        {
            cachedCamera = Camera.main;
        }

        private void Update()
        {
            if (station == null) return;

            var state = station.StationState.Value;
            bool showUI = state.Status is not (CookingStatus.Idle or CookingStatus.Waiting);

            if (progressPanel.activeSelf != showUI)
                progressPanel.SetActive(showUI);

            if (!showUI) return;

            progressFill.fillAmount = state.CookProgress;

            if (shown.Changes((state.Status, state.RecipeIndex)))
                Describe(state);

            // Billboard — face camera
            if (cachedCamera != null)
                transform.forward = cachedCamera.transform.forward;
        }

        private void Describe(CookingStationData state)
        {
            var recipe = RecipeDatabase.Instance.GetRecipe(state.RecipeIndex);
            (HudColor color, string text) = state.Status switch
            {
                CookingStatus.Done => (HudColor.Good, "Ready!"),
                CookingStatus.Burned => (HudColor.Danger, "Burned!"),
                _ => (HudColor.Money, recipe != null ? recipe.recipeName : "Cooking...")
            };
            progressFill.color = style.GetColor(color);
            statusText.text = text;
        }
    }
}
