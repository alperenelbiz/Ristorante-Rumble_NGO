#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>
    /// The server must refuse every kitchen request that breaks the rules, whatever the client sends.
    /// </summary>
    public class KitchenRulesTests
    {
        private const ulong HOST = NetworkManager.ServerClientId;

        private Restaurant own;
        private Restaurant rival;
        private CookingStation oven;
        private int recipe;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");

            GameManager.Instance.DebugForceState(GameState.DayPhase);
            TeamManager.Instance.AssignPlayerToTeam(HOST, TeamManager.TEAM_A);
            own = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A);
            rival = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B);
            oven = own.CookingStations.First(s => s.StationType == CookingStationType.Oven);
            recipe = RecipeFor(oven);
            StandAt(oven);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static int RecipeFor(CookingStation station) =>
            Enumerable.Range(0, RecipeDatabase.Instance.RecipeCount).First(i =>
                RecipeDatabase.Instance.GetRecipe(i).requiredStation == station.StationType);

        private static void StandAt(Component target) => MoveTo(target.transform.position + Vector3.back);

        private static void Hold(CarriedItemType type, int index) =>
            Player.CarriedItem.Value = new CarriedItemData { ItemType = type, ItemIndex = index };

        private static void SetStation(CookingStation station, CookingStatus status, int recipeIndex = 0) =>
            station.StationState.Value = new CookingStationData
            {
                StationId = station.StationId, RecipeIndex = recipeIndex, Status = status
            };

        [UnityTest]
        public IEnumerator Cook_OwnStationInRange_WaitsForTheIngredients()
        {
            Send("StartCookingRpc", oven.NetworkObjectId, recipe);
            Assert.That(oven.IsWaiting);
            yield break;
        }

        [UnityTest]
        public IEnumerator Cook_RivalStation_IsRefused()
        {
            var target = rival.CookingStations.First(s => s.StationType == CookingStationType.Oven);
            StandAt(target);
            Send("StartCookingRpc", target.NetworkObjectId, recipe);
            Assert.That(target.IsIdle);
            yield break;
        }

        [UnityTest]
        public IEnumerator Cook_OutOfRange_IsRefused()
        {
            MoveTo(oven.transform.position + Vector3.back * 20f);
            Send("StartCookingRpc", oven.NetworkObjectId, recipe);
            Assert.That(oven.IsIdle);
            yield break;
        }

        [UnityTest]
        public IEnumerator NothingWorksOutsideTheDayPhase()
        {
            foreach (var state in new[] { GameState.WaitingForPlayers, GameState.Starting, GameState.Transition, GameState.NightPhase })
            {
                GameManager.Instance.CurrentState.Value = state;

                StandAt(oven);
                SetStation(oven, CookingStatus.Idle, -1);
                Send("StartCookingRpc", oven.NetworkObjectId, recipe);
                Assert.That(oven.IsIdle, $"cook in {state}");

                SetStation(oven, CookingStatus.Done);
                Send("CollectDishRpc", oven.NetworkObjectId);
                Assert.That(oven.IsDone && !Player.IsCarrying, $"collect in {state}");

                SetStation(oven, CookingStatus.Burned);
                Send("ClearStationRpc", oven.NetworkObjectId);
                Assert.That(oven.IsBurned, $"clear in {state}");

                StandAt(own.IngredientSources[0]);
                Send("PickUpIngredientRpc", own.IngredientSources[0].IngredientIndex);
                Assert.That(!Player.IsCarrying, $"pick up in {state}");

                StandAt(own.ServingCounter);
                Hold(CarriedItemType.Dish, 0);
                Send("PlaceDishRpc", own.ServingCounter.NetworkObjectId);
                Assert.That(own.ServingCounter.GetDishCount(), Is.Zero, $"place in {state}");
                Player.CarriedItem.Value = CarriedItemData.Empty;
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator Collect_WhileCarrying_KeepsBothDishes()
        {
            Hold(CarriedItemType.Dish, 1);
            SetStation(oven, CookingStatus.Done);
            Send("CollectDishRpc", oven.NetworkObjectId);
            Assert.That(oven.IsDone);
            Assert.That(Player.CarriedItem.Value.ItemIndex, Is.EqualTo(1));
            yield break;
        }

        [UnityTest]
        public IEnumerator Place_OnlyACarriedDishReachesTheCounter()
        {
            var counter = own.ServingCounter;
            StandAt(counter);

            Send("PlaceDishRpc", counter.NetworkObjectId);
            Assert.That(counter.GetDishCount(), Is.Zero, "empty hands");

            Hold(CarriedItemType.Ingredient, 0);
            Send("PlaceDishRpc", counter.NetworkObjectId);
            Assert.That(counter.GetDishCount(), Is.Zero, "ingredient");

            Hold(CarriedItemType.Dish, 1);
            Send("PlaceDishRpc", counter.NetworkObjectId);
            Assert.That(counter.HasDish(1) && !Player.IsCarrying, "dish");
            yield break;
        }

        [UnityTest]
        public IEnumerator Clear_OnlyBurnedStations()
        {
            SetStation(oven, CookingStatus.Cooking);
            Send("ClearStationRpc", oven.NetworkObjectId);
            Assert.That(oven.IsCooking);

            SetStation(oven, CookingStatus.Burned);
            Send("ClearStationRpc", oven.NetworkObjectId);
            Assert.That(oven.IsIdle);
            yield break;
        }

        [UnityTest]
        public IEnumerator PickUp_OnlyFromAnOwnSourceInRange()
        {
            var source = own.IngredientSources[0];

            MoveTo(source.transform.position + Vector3.back * 20f);
            Send("PickUpIngredientRpc", source.IngredientIndex);
            Assert.That(!Player.IsCarrying, "out of range");

            StandAt(rival.IngredientSources[0]);
            Send("PickUpIngredientRpc", rival.IngredientSources[0].IngredientIndex);
            Assert.That(!Player.IsCarrying, "rival source");

            StandAt(source);
            Send("PickUpIngredientRpc", source.IngredientIndex);
            Assert.That(Player.CarriedItem.Value.ItemType, Is.EqualTo(CarriedItemType.Ingredient), "own source");
            yield break;
        }

        [UnityTest]
        public IEnumerator EndOfDay_EmptiesHandsStationsAndCounter()
        {
            Hold(CarriedItemType.Dish, 0);
            SetStation(oven, CookingStatus.Done);
            own.ServingCounter.AddDish(0);

            GameEvents.DayPhaseCleanup();

            Assert.That(!Player.IsCarrying && oven.IsIdle && own.ServingCounter.GetDishCount() == 0);
            yield break;
        }

        [UnityTest]
        public IEnumerator Economy_RefusesOverspendingAndNegativeAmounts()
        {
            var economy = EconomyManager.Instance;
            int start = economy.GetMoney(TeamManager.TEAM_A);

            Assert.That(economy.SpendMoney(TeamManager.TEAM_A, start + 1), Is.False);
            LogAssert.Expect(LogType.Error, "[EconomyManager] Negative amount -50");
            Assert.That(economy.SpendMoney(TeamManager.TEAM_A, -50), Is.False);
            Assert.That(economy.GetMoney(TeamManager.TEAM_A), Is.EqualTo(start));

            Assert.That(economy.SpendMoney(TeamManager.TEAM_A, start), Is.True);
            Assert.That(economy.GetMoney(TeamManager.TEAM_A), Is.Zero);
            yield break;
        }
    }
}
#endif
