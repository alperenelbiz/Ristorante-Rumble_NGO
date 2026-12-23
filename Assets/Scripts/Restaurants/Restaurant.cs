using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace RistoranteRumble
{
    public class Restaurant : NetworkBehaviour
    {
        [Tooltip("Optional: used to bias customers toward visible/accessible entry points.")]
        [SerializeField] private Transform[] entryPoints;

        [Header("Team")]
        [SerializeField] private int teamId;

        [Header("Day Phase Equipment")]
        [SerializeField] private CookingStation[] cookingStations;
        [SerializeField] private IngredientSource[] ingredientSources;
        [SerializeField] private ServingCounter servingCounter;

        private readonly List<SeatAnchor> _seats = new List<SeatAnchor>();

        public int TeamId => teamId;
        public CookingStation[] CookingStations => cookingStations;
        public IngredientSource[] IngredientSources => ingredientSources;
        public ServingCounter ServingCounter => servingCounter;

        private NetworkList<OrderData> _openOrders;

        public event System.Action OnOrdersChanged;
        public int OrderCount => _openOrders.Count;
        public OrderData GetOrder(int index) => _openOrders[index];

        private void Awake()
        {
            _openOrders = new NetworkList<OrderData>();
        }

        public override void OnNetworkSpawn()
        {
            _openOrders.OnListChanged += OnOpenOrdersChanged;

            RestaurantRegistry.Register(this);
        }

        public override void OnNetworkDespawn()
        {
            _openOrders.OnListChanged -= OnOpenOrdersChanged;

            RestaurantRegistry.Unregister(this);
        }

        private void OnOpenOrdersChanged(NetworkListEvent<OrderData> change) => OnOrdersChanged?.Invoke();

        public bool TryGetOrder(ulong customerId, out OrderData order)
        {
            int index = FindOrder(customerId);
            order = index >= 0 ? _openOrders[index] : default;
            return index >= 0;
        }

        public bool TryCreateOrder(ulong customerId, int recipeIndex, float patienceSeconds)
        {
            if (!IsServer || FindOrder(customerId) >= 0) return false;
            if (RecipeDatabase.Instance == null || RecipeDatabase.Instance.GetRecipe(recipeIndex) == null) return false;

            var order = new OrderData
            {
                CustomerId = customerId,
                RecipeIndex = recipeIndex,
                ExpiresAtServerTime = NetworkManager.ServerTime.Time + patienceSeconds
            };
            _openOrders.Add(order);
            GameEvents.OrderCreated(teamId, order);
            return true;
        }

        public bool TryCompleteOrder(ulong customerId, int recipeIndex)
        {
            if (!IsServer || !TryGetOrder(customerId, out var order) || order.RecipeIndex != recipeIndex) return false;

            _openOrders.RemoveAt(FindOrder(customerId));
            GameEvents.OrderCompleted(teamId, order);
            return true;
        }

        public bool TryCancelOrder(ulong customerId)
        {
            if (!IsServer || !TryGetOrder(customerId, out var order)) return false;

            _openOrders.RemoveAt(FindOrder(customerId));
            GameEvents.OrderCancelled(teamId, order);
            return true;
        }

        private int FindOrder(ulong customerId)
        {
            for (int i = 0; i < _openOrders.Count; i++)
                if (_openOrders[i].CustomerId == customerId) return i;
            return -1;
        }

        internal void RegisterSeat(SeatAnchor seat)
        {
            if (!_seats.Contains(seat))
                _seats.Add(seat);
        }

        internal void UnregisterSeat(SeatAnchor seat)
        {
            _seats.Remove(seat);
        }

        public IReadOnlyList<SeatAnchor> Seats => _seats;

        /// <summary>
        /// Atomically finds a random free seat and claims it in a single pass.
        /// Uses reservoir sampling — zero allocation, no race window.
        /// </summary>
        public bool TryClaimRandomFreeSeat(ulong netObjectId, out SeatAnchor seat)
        {
            seat = null;
            int seen = 0;

            for (int i = 0; i < _seats.Count; i++)
            {
                var s = _seats[i];
                if (s == null || !s.IsFreeServer()) continue;

                seen++;
                // Reservoir sampling: pick this seat with probability 1/seen
                if (Random.Range(0, seen) == 0)
                    seat = s;
            }

            if (seat == null) return false;

            // Attempt atomic claim
            if (!seat.TryClaimServer(netObjectId))
            {
                seat = null;
                return false;
            }

            return true;
        }

        public Transform GetRandomEntry()
        {
            if (entryPoints != null && entryPoints.Length > 0)
                return entryPoints[Random.Range(0, entryPoints.Length)];
            return transform; // fallback
        }
    }
}
