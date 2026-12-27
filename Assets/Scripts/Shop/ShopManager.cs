using System;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public enum NightBoost
    {
        ExtraHealth,
        FastShoes
    }

    public enum ShopResult : byte
    {
        Bought,
        Closed,
        TooFar,
        NotEnoughMoney,
        AlreadyBought,
        UnknownItem
    }

    /// <summary>
    /// Sells ingredient packs and boosts for one night. An item is a number: first every ingredient
    /// of the RecipeDatabase, then every NightBoost.
    /// </summary>
    public class ShopManager : NetworkBehaviour
    {
        public static ShopManager Instance { get; private set; }

        private static readonly int BoostCount = Enum.GetValues(typeof(NightBoost)).Length;

        [SerializeField] private ShopSettingsSO settings;

        // One bit for each team and boost
        private readonly NetworkVariable<int> boughtBoosts = new(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public event Action OnBoostsChanged;

        public int ItemCount => RecipeDatabase.Instance.IngredientCount + BoostCount;

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            boughtBoosts.OnValueChanged += OnBoughtBoostsChanged;
            if (IsServer)
                GameEvents.OnGameStateChanged += OnGameStateChanged;
        }

        public override void OnNetworkDespawn()
        {
            boughtBoosts.OnValueChanged -= OnBoughtBoostsChanged;
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
        }

        private void OnBoughtBoostsChanged(int prev, int current) => OnBoostsChanged?.Invoke();

        // Not in the day phase cleanup: that also runs right before the night the boosts are for
        private void OnGameStateChanged(GameState prev, GameState cur)
        {
            if (cur == GameState.DayPhase && prev != cur)
                boughtBoosts.Value = 0;
        }

        /// <summary>True while the boost works: from the end of the day it was bought on until the next morning.</summary>
        public bool HasBoost(int teamId, NightBoost boost)
        {
            return IsBought(teamId, boost) && GameManager.Instance != null &&
                   GameManager.Instance.CurrentState.Value is GameState.Transition or GameState.NightPhase;
        }

        /// <summary>True from the purchase on, also by day.</summary>
        public bool IsBought(int teamId, NightBoost boost)
        {
            return teamId >= 0 && (boughtBoosts.Value & Bit(teamId, boost)) != 0;
        }

        /// <summary>Health a player of this team has on top of the normal maximum right now.</summary>
        public int GetExtraHealth(int teamId)
        {
            return HasBoost(teamId, NightBoost.ExtraHealth) ? settings.extraHealth : 0;
        }

        public float GetSpeedMultiplier(int teamId)
        {
            return HasBoost(teamId, NightBoost.FastShoes) ? settings.fastShoesSpeed : 1f;
        }

        private static int Bit(int teamId, NightBoost boost) => 1 << (teamId * BoostCount + (int)boost);

        public static bool IsBoost(int item, out NightBoost boost)
        {
            boost = (NightBoost)(item - RecipeDatabase.Instance.IngredientCount);
            return boost >= 0;
        }

        public int GetPrice(int item)
        {
            if (!IsBoost(item, out var boost))
                return RecipeDatabase.Instance.GetIngredient(item).purchasePrice * settings.packSize;

            return boost == NightBoost.ExtraHealth ? settings.extraHealthPrice : settings.fastShoesPrice;
        }

        public string GetName(int item)
        {
            if (!IsBoost(item, out var boost))
                return $"{settings.packSize} {RecipeDatabase.Instance.GetIngredient(item).ingredientName}";

            return boost == NightBoost.ExtraHealth ? "Extra Health" : "Fast Shoes";
        }

        /// <summary>Server only. Takes the money and hands the item over, or changes nothing at all.</summary>
        public ShopResult TryBuy(int teamId, int item)
        {
            if (!IsServer || GameManager.Instance.CurrentState.Value != GameState.DayPhase) return ShopResult.Closed;
            if (item < 0 || item >= ItemCount) return ShopResult.UnknownItem;

            bool isBoost = IsBoost(item, out var boost);
            if (isBoost && IsBought(teamId, boost)) return ShopResult.AlreadyBought;
            if (!EconomyManager.Instance.SpendMoney(teamId, GetPrice(item))) return ShopResult.NotEnoughMoney;

            if (isBoost)
                boughtBoosts.Value |= Bit(teamId, boost);
            else
                StockManager.Instance.Add(teamId, item, settings.packSize);

            Debug.Log($"[ShopManager] Team {teamId} bought {GetName(item)}");
            return ShopResult.Bought;
        }
    }
}
