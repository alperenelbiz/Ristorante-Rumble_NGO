#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class PhaseChangeTests : MatchTestBase
    {
        private int dayCleanups;
        private int nightCleanups;

        private void CountDay() => dayCleanups++;
        private void CountNight() => nightCleanups++;

        [SetUp]
        public void Count()
        {
            dayCleanups = nightCleanups = 0;
            GameEvents.OnDayPhaseCleanup += CountDay;
            GameEvents.OnNightPhaseCleanup += CountNight;
        }

        [TearDown]
        public void StopCounting()
        {
            GameEvents.OnDayPhaseCleanup -= CountDay;
            GameEvents.OnNightPhaseCleanup -= CountNight;
        }

        private static CustomerAgent[] Customers => Object.FindObjectsByType<CustomerAgent>(FindObjectsSortMode.None);

        private static GameObject RecipePanel => (GameObject)typeof(RecipeSelectUI)
            .GetField("panel", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(RecipeSelectUI.Instance);

        [UnityTest]
        public IEnumerator ThreeRounds_NothingStaysStuck()
        {
            day.maxCustomers = 6;
            day.customerSpawnInterval = 0.5f;
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, A);
            var own = RestaurantRegistry.GetByTeamId(A);
            var heist = Player.GetComponent<PlayerHeist>();

            for (int round = 1; round <= 3; round++)
            {
                string when = $"in round {round}";
                Assert.That(State, Is.EqualTo(GameState.DayPhase), when);
                Assert.That(Game.CurrentRound.Value, Is.EqualTo(round));

                own.CookingStations[0].StartCooking(Enumerable.Range(0, RecipeDatabase.Instance.RecipeCount).First(i =>
                    RecipeDatabase.Instance.GetRecipe(i).requiredStation is var need &&
                    (need == CookingStationType.Any || need == own.CookingStations[0].StationType)));
                Assert.That(own.CookingStations[0].IsCooking, $"nothing cooks {when}");
                Assert.That(own.ServingCounter.AddDish(0), $"counter is full {when}");
                Player.CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Dish, ItemIndex = 0 };

                Time.timeScale = 4f;
                yield return WaitUntil(() => Customers.Any(c => c.State == CustomerState.Seated), $"a seated customer {when}");
                Time.timeScale = 1f;

                var station = own.CookingStations[1];
                MoveTo(station.transform.position + Vector3.back);
                RecipeSelectUI.Instance.Open(station, Player);
                yield return null;
                Assert.That(RecipePanel.activeSelf, $"recipe panel is closed {when}");
                var today = Customers;
                int[] reputation = { Reputation(A), Reputation(B) };

                yield return EndPhase();
                Assert.That(State, Is.EqualTo(GameState.Transition));
                Assert.That(!RecipePanel.activeSelf, $"recipe panel {when}");
                Assert.That(!Player.IsCarrying, $"hands {when}");
                Assert.That(new[] { Reputation(A), Reputation(B) }, Is.EqualTo(reputation), $"closing time cost reputation {when}");
                foreach (var restaurant in RestaurantRegistry.All)
                {
                    Assert.That(restaurant.CookingStations.All(s => s.IsIdle), $"stations {when}");
                    Assert.That(restaurant.ServingCounter.GetDishCount(), Is.Zero, $"counter {when}");
                    Assert.That(restaurant.OrderCount, Is.Zero, $"orders {when}");
                    Assert.That(restaurant.Seats.All(s => s.IsFreeServer()), $"seats {when}");
                }

                yield return EndPhase();
                Assert.That(State, Is.EqualTo(GameState.NightPhase));
                Time.timeScale = 4f;
                yield return WaitUntil(() => today.All(c => c == null), $"the customers to go home {when}");
                Time.timeScale = 1f;

                MoveTo(RestaurantRegistry.GetByTeamId(B).Vault.position + Vector3.back);
                StartStealing(heist);
                yield return WaitUntil(() => heist.CarriedMoney.Value > 0, $"the stolen money {when}");
                yield return EndPhase();
                Assert.That(heist.CarriedMoney.Value, Is.Zero, $"money in the hands {when}");
                Assert.That((dayCleanups, nightCleanups), Is.EqualTo((round, round)), $"cleanups {when}");
            }
        }

        [UnityTest]
        public IEnumerator MatchThatEndsDuringTheDay_CleansUpOnce()
        {
            Player.CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Dish, ItemIndex = 0 };
            Game.DebugForceState(GameState.GameOver);

            Assert.That(!Player.IsCarrying);
            Assert.That((dayCleanups, nightCleanups), Is.EqualTo((1, 0)));
            yield break;
        }
    }
}
#endif
