using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public class ServingCounter : NetworkBehaviour
    {
        [SerializeField] private DayPhaseSettingsSO settings;

        public int TeamId => restaurant != null ? restaurant.TeamId : -1;

        private Restaurant restaurant;
        private NetworkList<int> platedDishes;

        /// <summary>Raised on every computer, also once when the counter appears there.</summary>
        public event System.Action OnDishesChanged;

        private void Awake()
        {
            platedDishes = new NetworkList<int>();
            restaurant = GetComponentInParent<Restaurant>();
        }

        public override void OnNetworkSpawn()
        {
            GameEvents.OnDayPhaseCleanup += OnDayPhaseCleanup;
            platedDishes.OnListChanged += OnPlatedDishesChanged;
            OnDishesChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            GameEvents.OnDayPhaseCleanup -= OnDayPhaseCleanup;
            platedDishes.OnListChanged -= OnPlatedDishesChanged;
        }

        private void OnPlatedDishesChanged(NetworkListEvent<int> change) => OnDishesChanged?.Invoke();

        private void OnDayPhaseCleanup()
        {
            if (IsServer) ClearAll();
        }

        public int GetDishCount() => platedDishes.Count;

        /// <summary>Recipe of a dish on the counter, the oldest one first.</summary>
        public int GetDish(int index) => platedDishes[index];

        public bool HasDish(int recipeIndex)
        {
            for (int i = 0; i < platedDishes.Count; i++)
                if (platedDishes[i] == recipeIndex) return true;
            return false;
        }

        public bool AddDish(int recipeIndex)
        {
            if (!IsServer) return false;
            if (platedDishes.Count >= settings.maxDishesOnCounter) return false;

            platedDishes.Add(recipeIndex);
            Debug.Log($"[ServingCounter] Dish added: recipe {recipeIndex} (total: {platedDishes.Count})");
            return true;
        }

        public bool RemoveDish(int recipeIndex)
        {
            if (!IsServer) return false;

            for (int i = 0; i < platedDishes.Count; i++)
            {
                if (platedDishes[i] == recipeIndex)
                {
                    platedDishes.RemoveAt(i);
                    Debug.Log($"[ServingCounter] Dish removed: recipe {recipeIndex} (total: {platedDishes.Count})");
                    return true;
                }
            }
            return false;
        }

        /// <summary>Takes the dish that the most impatient customer of this restaurant wants, or else the oldest one.</summary>
        public bool TryTakeDish(out int recipeIndex)
        {
            recipeIndex = -1;
            if (!IsServer || platedDishes.Count == 0) return false;

            recipeIndex = platedDishes[0];
            double soonest = double.MaxValue;
            for (int i = 0; restaurant != null && i < restaurant.OrderCount; i++)
            {
                var order = restaurant.GetOrder(i);
                if (order.ExpiresAtServerTime >= soonest || !HasDish(order.RecipeIndex)) continue;

                soonest = order.ExpiresAtServerTime;
                recipeIndex = order.RecipeIndex;
            }
            return RemoveDish(recipeIndex);
        }

        public void ClearAll()
        {
            if (!IsServer) return;
            platedDishes.Clear();
        }
    }
}
