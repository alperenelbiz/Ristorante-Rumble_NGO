using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RistoranteRumble
{
    public class PlayerInteraction : NetworkBehaviour
    {
        [SerializeField] private PlayerSettingsSO settings;
        [SerializeField] private LayerMask interactLayer;

        public NetworkVariable<CarriedItemData> CarriedItem = new(
            CarriedItemData.Empty,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private InputAction interactAction;
        private InputAction dropAction;
        private Camera mainCam;
        private PlayerHealth health;

        // C5 — interaction cooldown
        private float interactionCooldown;
        private const float INTERACTION_COOLDOWN = 0.25f;
        private const float PROXIMITY_TOLERANCE = 1.5f;

        public bool IsCarrying => !CarriedItem.Value.IsEmpty;
        private bool IsCarryingDish => CarriedItem.Value.ItemType == CarriedItemType.Dish;

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
        }

        public override void OnNetworkSpawn()
        {
            // Before the owner check: the server clears every player's hands, not only the host's
            if (IsServer)
                GameEvents.OnDayPhaseCleanup += OnDayPhaseCleanup;

            if (!IsOwner)
            {
                enabled = false;
                return;
            }

            interactAction = InputSystem.actions.FindAction("Interact");
            dropAction = InputSystem.actions.FindAction("Drop");
            mainCam = Camera.main;
        }

        public override void OnNetworkDespawn()
        {
            GameEvents.OnDayPhaseCleanup -= OnDayPhaseCleanup;

            interactAction = null;
            dropAction = null;
            mainCam = null;
        }

        private void OnDayPhaseCleanup()
        {
            CarriedItem.Value = CarriedItemData.Empty;
        }

        private void Update()
        {
            // C5 — tick cooldown
            if (interactionCooldown > 0f)
            {
                interactionCooldown -= Time.deltaTime;
                return;
            }

            if (interactAction != null && interactAction.WasPressedThisFrame())
                TryInteract();

            if (dropAction != null && dropAction.WasPressedThisFrame() && IsCarrying)
            {
                DropItemRpc();
                interactionCooldown = INTERACTION_COOLDOWN;
            }
        }

        private void TryInteract()
        {
            if (!IsDayPhase()) return;

            Collider[] hits = Physics.OverlapSphere(transform.position, settings.interactRange, interactLayer);
            if (hits.Length == 0) return;

            // Find closest
            Collider closest = null;
            float closestDist = float.MaxValue;
            foreach (var hit in hits)
            {
                // A customer who can not be served must not block the equipment behind them
                if (hit.TryGetComponent(out CustomerAgent someone) && !CanServe(someone)) continue;

                float dist = Vector3.Distance(transform.position, hit.transform.position);
                if (dist < closestDist)
                {
                    closestDist = dist;
                    closest = hit;
                }
            }

            if (closest == null) return;

            if (TryGetComponent(out PlayerMovement movement)) movement.Face(closest.transform.position);

            // CookingStation interaction
            if (closest.TryGetComponent(out CookingStation station))
            {
                HandleCookingStation(station);
                interactionCooldown = INTERACTION_COOLDOWN;
                return;
            }

            // ServingCounter interaction
            if (closest.TryGetComponent(out ServingCounter counter))
            {
                HandleServingCounter(counter);
                interactionCooldown = INTERACTION_COOLDOWN;
                return;
            }

            // Customer interaction
            if (closest.TryGetComponent(out CustomerAgent customer))
            {
                ServeCustomerRpc(customer.NetworkObjectId);
                interactionCooldown = INTERACTION_COOLDOWN;
                return;
            }

            // Shop interaction
            if (closest.TryGetComponent(out ShopPoint shop))
            {
                if (ShopUI.Instance != null && OwnRestaurant() != null && shop.TeamId == OwnRestaurant().TeamId)
                    ShopUI.Instance.Toggle(shop, this);
                interactionCooldown = INTERACTION_COOLDOWN;
                return;
            }

            // IngredientSource interaction
            if (closest.TryGetComponent(out IngredientSource source))
            {
                HandleIngredientSource(source);
                interactionCooldown = INTERACTION_COOLDOWN;
                return;
            }
        }

        private void HandleCookingStation(CookingStation station)
        {
            if (station.IsIdle)
            {
                if (RecipeSelectUI.Instance != null)
                    RecipeSelectUI.Instance.Open(station, this);
                else
                    Debug.LogWarning("[PlayerInteraction] No active RecipeSelectUI in the scene");
            }
            else if (station.IsDone)
            {
                if (!IsCarrying)
                    CollectDishRpc(station.NetworkObjectId);
            }
            else if (station.IsBurned)
            {
                ClearStationRpc(station.NetworkObjectId);
            }
        }

        private void HandleServingCounter(ServingCounter counter)
        {
            if (IsCarryingDish)
                PlaceDishRpc(counter.NetworkObjectId);
            else if (!IsCarrying)
                TakeDishRpc(counter.NetworkObjectId);
        }

        private bool CanServe(CustomerAgent customer)
        {
            if (!IsCarryingDish) return false;

            var restaurant = OwnRestaurant();
            return restaurant != null && restaurant.TryGetOrder(customer.NetworkObjectId, out _);
        }

        private void HandleIngredientSource(IngredientSource source)
        {
            if (!IsCarrying)
                PickUpIngredientRpc(source.IngredientIndex);
        }

        /// <summary>Same limit the server checks, so UI can close once a request would be refused. The dead reach nothing.</summary>
        public bool IsInReach(Vector3 targetPos)
        {
            return !health.IsDead && Vector3.Distance(transform.position, targetPos) <= settings.interactRange * PROXIMITY_TOLERANCE;
        }

        private static bool IsDayPhase()
        {
            return GameManager.Instance != null && GameManager.Instance.CurrentState.Value == GameState.DayPhase;
        }

        // --- Server validation helpers ---

        // W5 — team validation
        private bool ValidateTeam(ulong senderClientId, int stationTeamId)
        {
            if (TeamManager.Instance == null)
            {
                Debug.LogWarning("[PlayerInteraction] TeamManager not initialized");
                return false;
            }
            int playerTeam = TeamManager.Instance.GetPlayerTeam(senderClientId);
            // -1 = no team; it must not match equipment that has no restaurant
            if (playerTeam < 0 || playerTeam != stationTeamId)
            {
                Debug.Log($"[PlayerInteraction] Team mismatch: player {senderClientId} team {playerTeam} vs station team {stationTeamId}");
                return false;
            }
            return true;
        }

        // W6 — proximity validation
        private bool ValidateProximity(Vector3 targetPos)
        {
            var playerObj = NetworkManager.SpawnManager.GetPlayerNetworkObject(OwnerClientId);
            if (playerObj == null) return false;
            float dist = Vector3.Distance(playerObj.transform.position, targetPos);
            return !health.IsDead && dist <= settings.interactRange * PROXIMITY_TOLERANCE;
        }

        private Restaurant OwnRestaurant() => TeamManager.Instance != null
            ? RestaurantRegistry.GetByTeamId(TeamManager.Instance.GetPlayerTeam(OwnerClientId))
            : null;

        // Sources are not networked, so look for a matching one in the player's own restaurant
        private bool HasIngredientInReach(int ingredientIndex)
        {
            var restaurant = OwnRestaurant();
            if (restaurant == null || restaurant.IngredientSources == null) return false;

            foreach (var source in restaurant.IngredientSources)
            {
                if (source != null && source.IngredientIndex == ingredientIndex && ValidateProximity(source.transform.position))
                    return true;
            }
            return false;
        }

        // --- RPCs ---

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void StartCookingRpc(ulong stationNetId, int recipeIndex)
        {
            if (!IsDayPhase()) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(stationNetId, out var netObj)) return;
            var station = netObj.GetComponent<CookingStation>();
            if (station == null || !station.IsIdle) return;

            // W5 — team check
            if (!ValidateTeam(OwnerClientId, station.TeamId)) return;

            // W6 — proximity check
            if (!ValidateProximity(netObj.transform.position)) return;

            if (!station.StartCooking(recipeIndex))
            {
                CookingRefusedRpc(recipeIndex);
                return;
            }
            RecipeAcceptedRpc();
            Debug.Log($"[PlayerInteraction] Player {OwnerClientId} started cooking recipe {recipeIndex} on station {station.StationId}");
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void RecipeAcceptedRpc() => GameEvents.RecipeAccepted();

        // The panel already shows what is missing, but a teammate can take the last ingredient first
        [Rpc(SendTo.Owner)]
        private void CookingRefusedRpc(int recipeIndex)
        {
            var recipe = RecipeDatabase.Instance.GetRecipe(recipeIndex);
            if (NoticeUI.Instance != null && recipe != null)
                NoticeUI.Instance.Show($"Not enough ingredients for {recipe.recipeName}");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CollectDishRpc(ulong stationNetId)
        {
            if (!IsDayPhase()) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(stationNetId, out var netObj)) return;
            var station = netObj.GetComponent<CookingStation>();
            if (station == null || !station.IsDone) return;

            // Before CollectDish: it empties the station
            if (IsCarrying) return;

            // W5 — team check
            if (!ValidateTeam(OwnerClientId, station.TeamId)) return;

            // W6 — proximity check
            if (!ValidateProximity(netObj.transform.position)) return;

            int recipeIndex = station.CollectDish();
            if (recipeIndex < 0) return;

            CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Dish, ItemIndex = recipeIndex };
            Debug.Log($"[PlayerInteraction] Player {OwnerClientId} collected dish: recipe {recipeIndex}");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ClearStationRpc(ulong stationNetId)
        {
            if (!IsDayPhase()) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(stationNetId, out var netObj)) return;
            var station = netObj.GetComponent<CookingStation>();
            if (station == null || !station.IsBurned) return;

            // W5 — team check
            if (!ValidateTeam(OwnerClientId, station.TeamId)) return;

            // W6 — proximity check
            if (!ValidateProximity(netObj.transform.position)) return;

            station.ClearStation();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PlaceDishRpc(ulong counterNetId)
        {
            if (!IsDayPhase()) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(counterNetId, out var netObj)) return;
            var counter = netObj.GetComponent<ServingCounter>();
            if (counter == null) return;

            var carried = CarriedItem.Value;
            if (carried.ItemType != CarriedItemType.Dish) return;

            // W5 — team check
            if (!ValidateTeam(OwnerClientId, counter.TeamId)) return;

            // W6 — proximity check
            if (!ValidateProximity(netObj.transform.position)) return;

            if (counter.AddDish(carried.ItemIndex))
                CarriedItem.Value = CarriedItemData.Empty;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void TakeDishRpc(ulong counterNetId)
        {
            if (!IsDayPhase() || IsCarrying) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(counterNetId, out var netObj)) return;
            var counter = netObj.GetComponent<ServingCounter>();
            if (counter == null) return;

            // W5 — team check
            if (!ValidateTeam(OwnerClientId, counter.TeamId)) return;

            // W6 — proximity check
            if (!ValidateProximity(netObj.transform.position)) return;

            if (counter.TryTakeDish(out int recipeIndex))
                CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Dish, ItemIndex = recipeIndex };
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ServeCustomerRpc(ulong customerNetId)
        {
            if (!IsDayPhase() || !IsCarryingDish) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(customerNetId, out var netObj)) return;

            // W6 — proximity check
            if (!ValidateProximity(netObj.transform.position)) return;

            // The player's own restaurant refuses a rival's customer, the wrong dish and a late one.
            // A refused dish stays in the player's hands.
            var restaurant = OwnRestaurant();
            if (restaurant == null || !restaurant.TryCompleteOrder(customerNetId, CarriedItem.Value.ItemIndex)) return;

            CarriedItem.Value = CarriedItemData.Empty;
            Debug.Log($"[PlayerInteraction] Player {OwnerClientId} served customer {customerNetId}");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PickUpIngredientRpc(int ingredientIndex)
        {
            if (!IsDayPhase() || IsCarrying) return;

            // W6 — bounds check
            if (RecipeDatabase.Instance == null || ingredientIndex < 0 || ingredientIndex >= RecipeDatabase.Instance.IngredientCount) return;

            if (!HasIngredientInReach(ingredientIndex)) return;

            CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Ingredient, ItemIndex = ingredientIndex };
            Debug.Log($"[PlayerInteraction] Player {OwnerClientId} picked up ingredient {ingredientIndex}");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DropItemRpc()
        {
            CarriedItem.Value = CarriedItemData.Empty;
        }

        /// <summary>Called by RecipeSelectUI when player picks a recipe.</summary>
        public void RequestStartCooking(CookingStation station, int recipeIndex)
        {
            StartCookingRpc(station.NetworkObjectId, recipeIndex);
        }
    }
}
