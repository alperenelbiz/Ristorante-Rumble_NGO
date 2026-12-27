using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace RistoranteRumble
{
    public class RecipeSelectUI : MonoBehaviour
    {
        public static RecipeSelectUI Instance { get; private set; }

        [SerializeField] private GameObject panel;
        [SerializeField] private Transform buttonContainer;
        [SerializeField] private GameObject recipeButtonPrefab;

        /// <summary>The player of this computer asked to cook here.</summary>
        public event System.Action<CookingStation> OnRecipeChosen;

        public bool IsOpen => panel.activeSelf;

        private CookingStation currentStation;
        private CookingStationData shownState;
        private PlayerInteraction playerInteraction;
        private InputAction cancelAction;
        private readonly List<(RecipeSO recipe, Button button, TMP_Text label)> rows = new();

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            panel.SetActive(false);
            cancelAction = InputSystem.actions.FindAction("Cancel");
        }

        private void OnEnable()
        {
            GameEvents.OnGameStateChanged += OnGameStateChanged;
            GameEvents.OnStockChanged += OnStockChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            GameEvents.OnStockChanged -= OnStockChanged;
        }

        private void OnGameStateChanged(GameState prev, GameState cur)
        {
            if (cur != GameState.DayPhase)
                Close();
        }

        private void OnStockChanged(int team, int ingredient, int amount)
        {
            if (panel.activeSelf) RefreshRows();
        }

        public void Open(CookingStation station, PlayerInteraction player)
        {
            if (ShopUI.Instance != null) ShopUI.Instance.Close();

            currentStation = station;
            shownState = station.StationState.Value;
            playerInteraction = player;

            // Clear old buttons
            rows.Clear();
            foreach (Transform child in buttonContainer)
                Destroy(child.gameObject);

            // A station that waits for ingredients only offers to give them back
            var db = RecipeDatabase.Instance;
            for (int i = 0; i < db.RecipeCount; i++)
            {
                var recipe = db.GetRecipe(i);
                if (station.IsWaiting ? i != shownState.RecipeIndex : !station.Fits(i)) continue;

                int recipeIndex = i;
                var btnGO = Instantiate(recipeButtonPrefab, buttonContainer);

                var label = btnGO.GetComponentInChildren<TMP_Text>();
                var btn = btnGO.GetComponent<Button>();
                if (btn != null)
                    btn.onClick.AddListener(() => OnRecipeSelected(recipeIndex));

                rows.Add((recipe, btn, label));
            }

            RefreshRows();
            panel.SetActive(true);
        }

        private void RefreshRows()
        {
            foreach (var (recipe, button, label) in rows)
            {
                if (shownState.Status == CookingStatus.Waiting)
                {
                    label.text = $"Cancel {recipe.recipeName}\n<size=75%>The ingredients go back</size>";
                    continue;
                }

                string missing = StockManager.Instance != null ? StockManager.Instance.MissingFor(currentStation.TeamId, recipe) : "";
                // A team mate can already have the missing one in their hands
                button.interactable = missing.Length == 0 || StockManager.CarryIngredients;
                label.text = missing.Length == 0
                    ? $"{recipe.recipeName} ({recipe.cookingTime}s) - ${recipe.sellPrice}"
                    : $"{recipe.recipeName}\n<size=75%>Missing: {missing}</size>";
            }
        }

        public void Close()
        {
            panel.SetActive(false);
            currentStation = null;
        }

        private void OnRecipeSelected(int recipeIndex)
        {
            if (currentStation == null || playerInteraction == null) return;

            if (shownState.Status == CookingStatus.Waiting)
            {
                playerInteraction.RequestCancelRecipe(currentStation, recipeIndex);
            }
            else
            {
                playerInteraction.RequestStartCooking(currentStation, recipeIndex);
                OnRecipeChosen?.Invoke(currentStation);
            }
            Close();
        }

        private bool HasChanged()
        {
            var now = currentStation.StationState.Value;
            return now.Status != shownState.Status || now.RecipeIndex != shownState.RecipeIndex;
        }

        private void Update()
        {
            if (!panel.activeSelf) return;

            // Close on Escape, when the station is gone or someone else used it, or when the player left it
            bool cancelled = cancelAction != null && cancelAction.WasPressedThisFrame();
            if (cancelled || currentStation == null || HasChanged() ||
                playerInteraction == null || !playerInteraction.IsInReach(currentStation.transform.position))
                Close();
        }
    }
}
