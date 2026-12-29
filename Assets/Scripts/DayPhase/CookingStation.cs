using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public class CookingStation : NetworkBehaviour
    {
        [SerializeField] private CookingStationType stationType;
        [SerializeField] private int stationId;
        [SerializeField] private DayPhaseSettingsSO settings;

        public NetworkVariable<CookingStationData> StationState = new(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public CookingStationType StationType => stationType;
        public int StationId => stationId;
        public int TeamId => restaurant != null ? restaurant.TeamId : -1;
        public bool IsIdle => StationState.Value.Status == CookingStatus.Idle;
        public bool IsCooking => StationState.Value.Status == CookingStatus.Cooking;
        public bool IsDone => StationState.Value.Status == CookingStatus.Done;
        public bool IsWaiting => StationState.Value.Status == CookingStatus.Waiting;
        public bool IsBurned => StationState.Value.Status == CookingStatus.Burned;

        private Restaurant restaurant;
        private float burnTimer;
        private float syncTimer;
        private const float SYNC_INTERVAL = 0.1f;
        private float localProgress;

        private void Awake()
        {
            restaurant = GetComponentInParent<Restaurant>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                StationState.Value = new CookingStationData
                {
                    StationId = stationId,
                    RecipeIndex = -1,
                    CookProgress = 0f,
                    Status = CookingStatus.Idle
                };
            }

            GameEvents.OnDayPhaseCleanup += OnDayPhaseCleanup;
        }

        public override void OnNetworkDespawn()
        {
            GameEvents.OnDayPhaseCleanup -= OnDayPhaseCleanup;
        }

        private void Update()
        {
            if (!IsServer) return;

            if (IsCooking)
                TickCooking();
            else if (IsDone)
                TickBurnTimer();
        }

        private void TickCooking()
        {
            var state = StationState.Value;
            var recipe = RecipeDatabase.Instance?.GetRecipe(state.RecipeIndex);
            if (recipe == null) { ClearStation(); return; }

            // W4 — use localProgress instead of stale state.CookProgress
            localProgress += Time.deltaTime / recipe.cookingTime;
            float progress = localProgress;

            if (progress >= 1f)
            {
                state.CookProgress = 1f;
                state.Status = CookingStatus.Done;
                StationState.Value = state;
                burnTimer = settings.burnTimeAfterDone;
                GameEvents.CookingCompleted(TeamId, stationId, state.RecipeIndex);
                Debug.Log($"[CookingStation] Station {stationId} done — recipe {state.RecipeIndex}");
                return;
            }

            // Throttle NetworkVariable writes to ~10Hz
            syncTimer += Time.deltaTime;
            if (syncTimer >= SYNC_INTERVAL)
            {
                syncTimer = 0f;
                state.CookProgress = progress;
                StationState.Value = state;
            }
        }

        private void TickBurnTimer()
        {
            burnTimer -= Time.deltaTime;
            if (burnTimer <= 0f)
            {
                var state = StationState.Value;
                state.Status = CookingStatus.Burned;
                StationState.Value = state;
                Debug.Log($"[CookingStation] Station {stationId} BURNED!");
            }
        }

        /// <summary>Takes the ingredients from the team's stock. False if it does not start.</summary>
        public bool StartCooking(int recipeIndex)
        {
            if (!IsServer || !IsIdle || !Fits(recipeIndex)) return false;

            // The test scenes have no stock and cook for free
            if (StockManager.Instance != null && !StockManager.Instance.TryUse(TeamId, RecipeDatabase.Instance.GetRecipe(recipeIndex))) return false;

            BeginCooking(recipeIndex, 0);
            return true;
        }

        private void BeginCooking(int recipeIndex, int delivered)
        {
            StationState.Value = new CookingStationData
            {
                StationId = stationId,
                RecipeIndex = recipeIndex,
                CookProgress = 0f,
                Status = CookingStatus.Cooking,
                Delivered = delivered
            };

            localProgress = 0f;
            syncTimer = 0f;
            GameEvents.CookingStarted(TeamId, stationId);
            Debug.Log($"[CookingStation] Station {stationId} started cooking recipe {recipeIndex}");
        }

        public bool Fits(int recipeIndex)
        {
            var recipe = RecipeDatabase.Instance != null ? RecipeDatabase.Instance.GetRecipe(recipeIndex) : null;
            return recipe != null && (recipe.requiredStation == CookingStationType.Any || recipe.requiredStation == stationType);
        }

        // --- Ingredients that players carry here ---

        /// <summary>The recipe for this station that needs an ingredient. -1 if there is none, count tells if it is the only one.</summary>
        public int FindRecipeWith(int ingredientIndex, out int count)
        {
            var ingredient = RecipeDatabase.Instance.GetIngredient(ingredientIndex);
            int found = -1;
            count = 0;
            for (int i = 0; i < RecipeDatabase.Instance.RecipeCount; i++)
            {
                if (!Fits(i) || !RecipeDatabase.Instance.GetRecipe(i).EachIngredient().Contains(ingredient)) continue;
                found = i;
                count++;
            }
            return found;
        }

        /// <summary>The station now waits for the ingredients of this recipe.</summary>
        public bool ChooseRecipe(int recipeIndex)
        {
            if (!IsServer || !IsIdle || !Fits(recipeIndex)) return false;

            StationState.Value = new CookingStationData
            {
                StationId = stationId,
                RecipeIndex = recipeIndex,
                Status = CookingStatus.Waiting
            };
            return true;
        }

        /// <summary>Whether the chosen recipe still waits for this ingredient.</summary>
        public bool Needs(int ingredientIndex) => FindMissing(ingredientIndex) >= 0;

        // The place of an ingredient in the recipe that nobody has brought yet, or -1
        private int FindMissing(int ingredientIndex)
        {
            if (!IsWaiting) return -1;

            var ingredient = RecipeDatabase.Instance.GetIngredient(ingredientIndex);
            int place = 0;
            foreach (var part in RecipeDatabase.Instance.GetRecipe(StationState.Value.RecipeIndex).EachIngredient())
            {
                if (part == ingredient && (StationState.Value.Delivered & 1 << place) == 0) return place;
                place++;
            }
            return -1;
        }

        /// <summary>The last missing ingredient starts the cooking. False if this one is not needed.</summary>
        public bool TryDeliver(int ingredientIndex)
        {
            int place = FindMissing(ingredientIndex);
            if (!IsServer || place < 0) return false;

            var state = StationState.Value;
            state.Delivered |= 1 << place;

            int needed = RecipeDatabase.Instance.GetRecipe(state.RecipeIndex).EachIngredient().Count();
            if (state.Delivered == (1 << needed) - 1)
                BeginCooking(state.RecipeIndex, state.Delivered);
            else
                StationState.Value = state;
            return true;
        }

        private void GiveIngredientsBack()
        {
            if (!IsWaiting || StockManager.Instance == null) return;

            int place = 0;
            foreach (var part in RecipeDatabase.Instance.GetRecipe(StationState.Value.RecipeIndex).EachIngredient())
                if ((StationState.Value.Delivered & 1 << place++) != 0)
                    StockManager.Instance.Add(TeamId, RecipeDatabase.Instance.GetIngredientIndex(part), 1);
        }

        /// <summary>Collect finished dish, returns recipe index. -1 if not done.</summary>
        public int CollectDish()
        {
            if (!IsServer || !IsDone) return -1;

            int recipe = StationState.Value.RecipeIndex;
            ClearStation();
            return recipe;
        }

        /// <summary>Ingredients that were brought but not cooked yet go back to the stock.</summary>
        public void ClearStation()
        {
            if (!IsServer) return;

            GiveIngredientsBack();

            localProgress = 0f;
            StationState.Value = new CookingStationData
            {
                StationId = stationId,
                RecipeIndex = -1,
                CookProgress = 0f,
                Status = CookingStatus.Idle
            };
        }

        private void OnDayPhaseCleanup()
        {
            if (IsServer)
                ClearStation();
        }
    }
}
