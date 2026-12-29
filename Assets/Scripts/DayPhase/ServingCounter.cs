using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public class ServingCounter : NetworkBehaviour
    {
        private const int EMPTY = -1;

        [SerializeField] private DayPhaseSettingsSO settings;

        public int TeamId => restaurant != null ? restaurant.TeamId : -1;

        private Restaurant restaurant;

        // One entry per place, the oldest dish first. The length never changes: a client that joins mid-change gets
        // the full list and the change again, which does no harm to a place but would add a dish twice.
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
            if (IsServer)
                for (int i = platedDishes.Count; i < settings.maxDishesOnCounter; i++)
                    platedDishes.Add(EMPTY);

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

        /// <summary>Recipe of a dish on the counter, the oldest one first. Ask GetDishCount how many there are.</summary>
        public int GetDish(int index) => platedDishes[index];

        public int GetDishCount()
        {
            int count = 0;
            while (count < platedDishes.Count && count < settings.maxDishesOnCounter && platedDishes[count] != EMPTY)
                count++;
            return count;
        }

        public bool HasDish(int recipeIndex) => IndexOf(recipeIndex) >= 0;

        private int IndexOf(int recipeIndex)
        {
            int count = GetDishCount();
            for (int i = 0; i < count; i++)
                if (platedDishes[i] == recipeIndex) return i;
            return -1;
        }

        public bool AddDish(int recipeIndex)
        {
            if (!IsServer) return false;

            int count = GetDishCount();
            if (count >= platedDishes.Count || count >= settings.maxDishesOnCounter) return false;

            platedDishes[count] = recipeIndex;
            Debug.Log($"[ServingCounter] Dish added: recipe {recipeIndex} (total: {count + 1})");
            return true;
        }

        public bool RemoveDish(int recipeIndex)
        {
            int removed = IndexOf(recipeIndex);
            if (!IsServer || removed < 0) return false;

            // The others move up: the oldest dish stays first
            int last = GetDishCount() - 1;
            for (int i = removed; i < last; i++)
                platedDishes[i] = platedDishes[i + 1];
            platedDishes[last] = EMPTY;
            Debug.Log($"[ServingCounter] Dish removed: recipe {recipeIndex} (total: {last})");
            return true;
        }

        /// <summary>Takes the dish that the most impatient customer of this restaurant wants, or else the oldest one.</summary>
        public bool TryTakeDish(out int recipeIndex)
        {
            recipeIndex = -1;
            if (!IsServer || GetDishCount() == 0) return false;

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
            for (int i = 0; i < platedDishes.Count; i++)
                platedDishes[i] = EMPTY;
        }
    }
}
