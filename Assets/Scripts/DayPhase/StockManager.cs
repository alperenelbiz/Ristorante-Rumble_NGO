using System.Text;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>How many ingredients each team has. Cooking takes them, the shop and every new morning add them.</summary>
    public class StockManager : NetworkBehaviour
    {
        public static StockManager Instance { get; private set; }

        private const int TEAM_COUNT = 2;

        [SerializeField] private ShopSettingsSO settings;

        // All ingredients of team A, then all of team B
        private NetworkList<int> stock;

        private readonly NetworkVariable<bool> carryIngredients = new(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        /// <summary>Whether players carry ingredients to the stations. The test scenes have no stock and cook for free.</summary>
        public static bool CarryIngredients => Instance != null && Instance.carryIngredients.Value;

        private static int IngredientCount => RecipeDatabase.Instance != null ? RecipeDatabase.Instance.IngredientCount : 0;

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            stock = new NetworkList<int>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                carryIngredients.Value = settings.carryIngredients;
                for (int i = 0; i < TEAM_COUNT * IngredientCount; i++)
                    stock.Add(settings.startingStock);
                GameEvents.OnGameStateChanged += OnGameStateChanged;
            }

            stock.OnListChanged += OnStockListChanged;
            AnnounceAll();
        }

        public override void OnNetworkDespawn()
        {
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
            stock.OnListChanged -= OnStockListChanged;
        }

        private void OnGameStateChanged(GameState prev, GameState cur)
        {
            if (cur == GameState.DayPhase && prev != cur)
                FillUpForTheMorning();
        }

        private void FillUpForTheMorning()
        {
            for (int team = 0; team < TEAM_COUNT; team++)
                for (int i = 0; i < IngredientCount; i++)
                    Add(team, i, Mathf.Max(0, settings.morningStock - GetStock(team, i)));
        }

        private void OnStockListChanged(NetworkListEvent<int> change)
        {
            if (change.Type == NetworkListEvent<int>.EventType.Value)
                Announce(change.Index);
            else
                AnnounceAll();
        }

        private void AnnounceAll()
        {
            for (int i = 0; i < stock.Count; i++)
                Announce(i);
        }

        private void Announce(int index)
        {
            // A client that joins mid-change can get the first entries twice; the extra ones are at the end
            if (index < TEAM_COUNT * IngredientCount)
                GameEvents.StockChanged(index / IngredientCount, index % IngredientCount, stock[index]);
        }

        // -1 for a player without a team and for an unknown ingredient
        private int IndexOf(int teamId, int ingredientIndex)
        {
            if (!IsSpawned || teamId < 0 || teamId >= TEAM_COUNT || ingredientIndex < 0 || ingredientIndex >= IngredientCount) return -1;

            int index = teamId * IngredientCount + ingredientIndex;
            return index < stock.Count ? index : -1;
        }

        public int GetStock(int teamId, int ingredientIndex)
        {
            int index = IndexOf(teamId, ingredientIndex);
            return index >= 0 ? stock[index] : 0;
        }

        public void Add(int teamId, int ingredientIndex, int amount)
        {
            int index = IndexOf(teamId, ingredientIndex);
            if (!IsServer || index < 0 || amount <= 0) return;

            stock[index] += amount;
        }

        /// <summary>Takes one from the stock. False if there is none.</summary>
        public bool TryTake(int teamId, int ingredientIndex)
        {
            if (!IsServer || GetStock(teamId, ingredientIndex) <= 0) return false;

            stock[IndexOf(teamId, ingredientIndex)]--;
            return true;
        }

        /// <summary>Takes everything a recipe needs, or nothing if anything is missing.</summary>
        public bool TryUse(int teamId, RecipeSO recipe)
        {
            if (!IsServer || !HasAll(teamId, recipe)) return false;

            for (int i = 0; i < IngredientCount; i++)
            {
                int needed = Needed(recipe, i);
                if (needed > 0) stock[IndexOf(teamId, i)] -= needed;
            }
            return true;
        }

        public bool HasAll(int teamId, RecipeSO recipe)
        {
            for (int i = 0; i < IngredientCount; i++)
                if (GetStock(teamId, i) < Needed(recipe, i)) return false;
            return true;
        }

        /// <summary>The names of the ingredients a team has too few of, like "Dough, Cheese". Empty if it can cook.</summary>
        public string MissingFor(int teamId, RecipeSO recipe)
        {
            var names = new StringBuilder();
            for (int i = 0; i < IngredientCount; i++)
            {
                if (GetStock(teamId, i) >= Needed(recipe, i)) continue;

                if (names.Length > 0) names.Append(", ");
                names.Append(RecipeDatabase.Instance.GetIngredient(i).ingredientName);
            }
            return names.ToString();
        }

        private static int Needed(RecipeSO recipe, int ingredientIndex)
        {
            var ingredient = RecipeDatabase.Instance.GetIngredient(ingredientIndex);
            int needed = 0;
            foreach (var part in recipe.requiredIngredients)
                if (part.ingredient == ingredient) needed += part.amount;
            return needed;
        }
    }
}
