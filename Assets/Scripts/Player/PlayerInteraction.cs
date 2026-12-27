using System.Linq;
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

        // Server only: the team that gets the carried item back. -1 for an ingredient that no stock paid for.
        private int itemTeam = -1;

        private InputAction interactAction;
        private InputAction dropAction;
        private Camera mainCam;
        private PlayerHealth health;

        // C5 — interaction cooldown
        private float interactionCooldown;
        private const float INTERACTION_COOLDOWN = 0.25f;
        private const float PROXIMITY_TOLERANCE = 1.5f;
        private const float HAND_DISTANCE = 0.5f;

        public bool IsCarrying => !CarriedItem.Value.IsEmpty;
        private bool IsCarryingIngredient => CarriedItem.Value.ItemType == CarriedItemType.Ingredient;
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

            // A player who leaves must not take food out of the game
            if (IsServer && !NetworkManager.ShutdownInProgress)
            {
                LeaveDish();
                ReturnToStock();
            }

            interactAction = null;
            dropAction = null;
            mainCam = null;
        }

        private void OnDayPhaseCleanup() => EmptyHands();

        private void EmptyHands()
        {
            ReturnToStock();
            CarriedItem.Value = CarriedItemData.Empty;
        }

        // Onto the counter, or as ingredients into the stock when the counter is full
        private void LeaveDish()
        {
            var restaurant = RestaurantRegistry.GetByTeamId(itemTeam);
            if (!IsCarryingDish || restaurant == null || restaurant.ServingCounter == null) return;

            int recipe = CarriedItem.Value.ItemIndex;
            if (restaurant.ServingCounter.AddDish(recipe) || StockManager.Instance == null) return;

            foreach (var ingredient in RecipeDatabase.Instance.GetRecipe(recipe).EachIngredient())
                StockManager.Instance.Add(itemTeam, RecipeDatabase.Instance.GetIngredientIndex(ingredient), 1);
        }

        private void Hold(CarriedItemType type, int index, int team)
        {
            itemTeam = team;
            CarriedItem.Value = new CarriedItemData { ItemType = type, ItemIndex = index };
        }

        private void ReturnToStock()
        {
            if (IsCarryingIngredient && StockManager.Instance != null)
                StockManager.Instance.Add(itemTeam, CarriedItem.Value.ItemIndex, 1);
            itemTeam = -1;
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

            // Closest to a point in front of the player: between two boxes the one they look at counts
            Vector3 hand = transform.position + transform.forward * HAND_DISTANCE;
            Collider closest = null;
            float closestDist = float.MaxValue;
            bool isWrongDish = false;
            foreach (var hit in hits)
            {
                // Whoever can not be served and what belongs to the rival must not block what is behind
                if (hit.TryGetComponent(out CustomerAgent someone))
                {
                    if (!TryGetOwnOrder(someone, out var order)) continue;
                    if (order.RecipeIndex != CarriedItem.Value.ItemIndex)
                    {
                        isWrongDish = true;
                        continue;
                    }
                }
                else if (!IsOwnEquipment(hit)) continue;

                float dist = Vector3.Distance(hand, hit.transform.position);
                if (dist < closestDist)
                {
                    closestDist = dist;
                    closest = hit;
                }
            }

            if (closest == null)
            {
                if (isWrongDish) ShowNotice("Wrong dish, this customer ordered something else");
                return;
            }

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
                if (ShopUI.Instance != null)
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
            if (StockManager.CarryIngredients && IsCarryingIngredient && !station.IsBurned)
            {
                // With more than one possible recipe the player has to say which one
                station.FindRecipeWith(CarriedItem.Value.ItemIndex, out int recipes);
                if (!station.IsIdle || recipes <= 1)
                {
                    DeliverIngredientRpc(station.NetworkObjectId);
                    return;
                }
            }

            if (station.IsIdle || station.IsWaiting)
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

        // Only with a dish in the hands: without one there is nothing to do at a customer
        private bool TryGetOwnOrder(CustomerAgent customer, out OrderData order)
        {
            order = default;
            var restaurant = OwnRestaurant();
            return IsCarryingDish && restaurant != null && restaurant.TryGetOrder(customer.NetworkObjectId, out order);
        }

        private bool IsOwnEquipment(Component hit)
        {
            int team = hit.TryGetComponent(out CookingStation station) ? station.TeamId
                : hit.TryGetComponent(out ServingCounter counter) ? counter.TeamId
                : hit.TryGetComponent(out ShopPoint shop) ? shop.TeamId
                : hit.TryGetComponent(out IngredientSource source) ? source.TeamId
                : -1;
            var restaurant = OwnRestaurant();
            return restaurant != null && team == restaurant.TeamId;
        }

        private static void ShowNotice(string text)
        {
            if (NoticeUI.Instance != null) NoticeUI.Instance.Show(text);
        }

        private void HandleIngredientSource(IngredientSource source)
        {
            if (!IsCarrying)
                PickUpIngredientRpc(source.IngredientIndex);
            else if (IsCarryingIngredient)
                ReturnIngredientRpc(source.IngredientIndex);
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

            if (StockManager.CarryIngredients)
            {
                if (station.ChooseRecipe(recipeIndex)) RecipeAcceptedRpc();
                return;
            }

            if (!station.StartCooking(recipeIndex))
            {
                // The panel already shows what is missing, but a teammate can take the last ingredient first
                if (station.Fits(recipeIndex))
                    NoticeRpc($"Not enough ingredients for {RecipeDatabase.Instance.GetRecipe(recipeIndex).recipeName}");
                return;
            }
            RecipeAcceptedRpc();
            Debug.Log($"[PlayerInteraction] Player {OwnerClientId} started cooking recipe {recipeIndex} on station {station.StationId}");
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void RecipeAcceptedRpc() => GameEvents.RecipeAccepted();

        // Tells the player why the server refused
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void NoticeRpc(string text) => ShowNotice(text);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DeliverIngredientRpc(ulong stationNetId)
        {
            if (!IsDayPhase() || !StockManager.CarryIngredients || !IsCarryingIngredient) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(stationNetId, out var netObj)) return;
            var station = netObj.GetComponent<CookingStation>();
            if (station == null) return;

            // W5 — team check
            if (!ValidateTeam(OwnerClientId, station.TeamId)) return;

            // W6 — proximity check
            if (!ValidateProximity(netObj.transform.position)) return;

            int ingredient = CarriedItem.Value.ItemIndex;
            string itemName = RecipeDatabase.Instance.GetIngredient(ingredient).ingredientName;

            if (station.IsIdle)
            {
                int recipe = station.FindRecipeWith(ingredient, out int recipes);
                if (recipes != 1)
                {
                    NoticeRpc(recipes == 0 ? $"Nothing cooked here needs {itemName}" : "Choose a recipe first");
                    return;
                }
                station.ChooseRecipe(recipe);
            }

            if (!station.IsWaiting)
            {
                NoticeRpc(station.IsDone ? "Take the dish with empty hands first" : "This station is in use");
                return;
            }

            if (!station.TryDeliver(ingredient))
            {
                var recipe = RecipeDatabase.Instance.GetRecipe(station.StationState.Value.RecipeIndex);
                bool isPart = recipe.EachIngredient().Contains(RecipeDatabase.Instance.GetIngredient(ingredient));
                NoticeRpc(isPart ? $"{recipe.recipeName} already has its {itemName}" : $"{recipe.recipeName} does not need {itemName}");
                return;
            }

            itemTeam = -1;
            CarriedItem.Value = CarriedItemData.Empty;
        }

        // With the recipe the player saw: meanwhile a team mate can have chosen another one
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CancelRecipeRpc(ulong stationNetId, int recipeIndex)
        {
            if (!IsDayPhase()) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(stationNetId, out var netObj)) return;
            var station = netObj.GetComponent<CookingStation>();
            if (station == null || !station.IsWaiting || station.StationState.Value.RecipeIndex != recipeIndex) return;

            // W5 — team check
            if (!ValidateTeam(OwnerClientId, station.TeamId)) return;

            // W6 — proximity check
            if (!ValidateProximity(netObj.transform.position)) return;

            station.ClearStation();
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

            Hold(CarriedItemType.Dish, recipeIndex, station.TeamId);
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
                Hold(CarriedItemType.Dish, recipeIndex, counter.TeamId);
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

            int team = -1;
            if (StockManager.CarryIngredients)
            {
                team = OwnRestaurant().TeamId;
                if (!StockManager.Instance.TryTake(team, ingredientIndex))
                {
                    NoticeRpc($"No {RecipeDatabase.Instance.GetIngredient(ingredientIndex).ingredientName} left, the shop sells more");
                    return;
                }
            }

            Hold(CarriedItemType.Ingredient, ingredientIndex, team);
            Debug.Log($"[PlayerInteraction] Player {OwnerClientId} picked up ingredient {ingredientIndex}");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ReturnIngredientRpc(int ingredientIndex)
        {
            if (!IsDayPhase() || !IsCarryingIngredient || !HasIngredientInReach(ingredientIndex)) return;

            if (CarriedItem.Value.ItemIndex != ingredientIndex)
            {
                NoticeRpc($"This box is not for {RecipeDatabase.Instance.GetIngredient(CarriedItem.Value.ItemIndex).ingredientName}");
                return;
            }
            EmptyHands();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DropItemRpc() => EmptyHands();

        /// <summary>Called by RecipeSelectUI when player picks a recipe.</summary>
        public void RequestStartCooking(CookingStation station, int recipeIndex)
        {
            StartCookingRpc(station.NetworkObjectId, recipeIndex);
        }

        /// <summary>Called by RecipeSelectUI for a recipe that still waits for ingredients.</summary>
        public void RequestCancelRecipe(CookingStation station, int recipeIndex)
        {
            CancelRecipeRpc(station.NetworkObjectId, recipeIndex);
        }
    }
}
