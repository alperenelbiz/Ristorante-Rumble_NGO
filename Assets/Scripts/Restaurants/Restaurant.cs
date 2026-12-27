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
        [Tooltip("Where this team's fixed day camera stands. Move it when the restaurant gets bigger.")]
        [SerializeField] private Transform dayViewpoint;
        [Tooltip("Where rivals steal this team's money at night.")]
        [SerializeField] private Transform vault;

        [Header("Day Phase Equipment")]
        [SerializeField] private CookingStation[] cookingStations;
        [SerializeField] private IngredientSource[] ingredientSources;
        [SerializeField] private ServingCounter servingCounter;

        private readonly List<SeatAnchor> _seats = new List<SeatAnchor>();

        public int TeamId => teamId;
        public Transform DayViewpoint => dayViewpoint;
        public Transform Vault => vault;
        public CookingStation[] CookingStations => cookingStations;
        public IngredientSource[] IngredientSources => ingredientSources;
        public ServingCounter ServingCounter => servingCounter;

        private NetworkList<OrderData> _openOrders;
        private readonly List<OrderData> _ordersByCustomer = new List<OrderData>();

        public event System.Action OnOrdersChanged;
        public int OrderCount => _ordersByCustomer.Count;
        public OrderData GetOrder(int index) => _ordersByCustomer[index];

        private void Awake()
        {
            _openOrders = new NetworkList<OrderData>();
        }

        public override void OnNetworkSpawn()
        {
            foreach (var order in _openOrders)
                AddOncePerCustomer(order);
            _openOrders.OnListChanged += OnOpenOrdersChanged;

            RestaurantRegistry.Register(this);
        }

        public override void OnNetworkDespawn()
        {
            _openOrders.OnListChanged -= OnOpenOrdersChanged;
            _ordersByCustomer.Clear();

            RestaurantRegistry.Unregister(this);
        }

        private void OnOpenOrdersChanged(NetworkListEvent<OrderData> change)
        {
            bool changed = change.Type switch
            {
                NetworkListEvent<OrderData>.EventType.Add => AddOncePerCustomer(change.Value),
                NetworkListEvent<OrderData>.EventType.Remove => _ordersByCustomer.Remove(change.Value),
                _ => false
            };
            if (changed) OnOrdersChanged?.Invoke();
        }

        private bool AddOncePerCustomer(OrderData order)
        {
            if (FindOrder(order.CustomerId) >= 0) return false;

            _ordersByCustomer.Add(order);
            return true;
        }

        public bool TryGetOrder(ulong customerId, out OrderData order)
        {
            int index = FindOrder(customerId);
            order = index >= 0 ? _ordersByCustomer[index] : default;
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
                ExpiresAtServerTime = NetworkManager.ServerTime.Time + patienceSeconds,
                Patience = patienceSeconds
            };
            _openOrders.Add(order);
            GameEvents.OrderCreated(teamId, order);
            return true;
        }

        public bool TryCompleteOrder(ulong customerId, int recipeIndex)
        {
            if (!IsServer || !TryGetOrder(customerId, out var order) || order.RecipeIndex != recipeIndex) return false;
            if (order.SecondsLeft(NetworkManager.ServerTime.Time) <= 0f) return false;

            _openOrders.Remove(order);
            GameEvents.OrderCompleted(teamId, order);
            return true;
        }

        public bool TryCancelOrder(ulong customerId)
        {
            if (!IsServer || !TryGetOrder(customerId, out var order)) return false;

            _openOrders.Remove(order);
            GameEvents.OrderCancelled(teamId, order);
            return true;
        }

        private int FindOrder(ulong customerId)
        {
            for (int i = 0; i < _ordersByCustomer.Count; i++)
                if (_ordersByCustomer[i].CustomerId == customerId) return i;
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
