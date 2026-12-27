#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class CustomerTests
    {
        private const float FAST = 4f;

        private DayPhaseSettingsSO settings;
        private float patience;
        private float eating;
        private int completed;
        private int cancelled;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            Time.timeScale = FAST;

            settings = AssetDatabase.LoadAssetAtPath<DayPhaseSettingsSO>("Assets/Data/Settings/DayPhaseSettings.asset");
            patience = settings.customerPatience;
            eating = settings.eatingDuration;
            completed = cancelled = 0;
            GameEvents.OnOrderCompleted += CountCompleted;
            GameEvents.OnOrderCancelled += CountCancelled;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameEvents.OnOrderCompleted -= CountCompleted;
            GameEvents.OnOrderCancelled -= CountCancelled;
            settings.customerPatience = patience;
            settings.eatingDuration = eating;
            yield return Stop();
        }

        private void CountCompleted(int team, OrderData order) => completed++;
        private void CountCancelled(int team, OrderData order) => cancelled++;

        private static Restaurant RestaurantWithOrder => RestaurantRegistry.All.FirstOrDefault(r => r.OrderCount > 0);

        private static CustomerAgent CustomerOf(OrderData order) =>
            Customers.FirstOrDefault(c => c.NetworkObjectId == order.CustomerId);

        private static SeatAnchor SeatOf(CustomerAgent customer) =>
            Seats.FirstOrDefault(s => Vector3.Distance(s.SitPoint.position, customer.transform.position) < 0.1f);

        private static IEnumerator WaitForFirstOrder()
        {
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            yield return WaitUntil(() => RestaurantWithOrder != null, "an order");
        }

        private static CustomerAgent[] Customers =>
            Object.FindObjectsByType<CustomerAgent>(FindObjectsSortMode.None);

        private static SeatAnchor[] Seats =>
            Object.FindObjectsByType<SeatAnchor>(FindObjectsSortMode.None);

        private static bool SomeoneSitsAt(int team) =>
            RestaurantRegistry.GetByTeamId(team).Seats.Any(seat => !seat.IsFreeServer() &&
                Customers.Any(c => Vector3.Distance(c.transform.position, seat.SitPoint.position) < 0.1f));

        [UnityTest]
        public IEnumerator NobodyComesOutsideTheDay()
        {
            foreach (var state in new[] { GameState.WaitingForPlayers, GameState.NightPhase })
            {
                GameManager.Instance.DebugForceState(state);
                yield return new WaitForSeconds(8f);
                Assert.That(Customers, Is.Empty, state.ToString());
            }
        }

        [UnityTest]
        public IEnumerator DuringTheDay_CustomersSitInBothRestaurants()
        {
            GameManager.Instance.DebugForceState(GameState.DayPhase);

            yield return WaitUntil(() => SomeoneSitsAt(TeamManager.TEAM_A), "a customer at team A");
            yield return WaitUntil(() => SomeoneSitsAt(TeamManager.TEAM_B), "a customer at team B");
        }

        [UnityTest]
        public IEnumerator EndOfDay_FreesEverySeatAndSendsCustomersHome()
        {
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            yield return WaitUntil(() => SomeoneSitsAt(TeamManager.TEAM_A) || SomeoneSitsAt(TeamManager.TEAM_B), "a seated customer");

            GameEvents.DayPhaseCleanup();
            GameManager.Instance.CurrentState.Value = GameState.Transition;

            Assert.That(Seats, Is.Not.Empty.And.All.Matches<SeatAnchor>(seat => seat.IsFreeServer()));
            yield return WaitUntil(() => Customers.Length == 0, "customers to leave");
        }

        [UnityTest]
        public IEnumerator SeatedCustomer_OrdersAKnownRecipeWithFullPatience()
        {
            yield return WaitForFirstOrder();

            var order = RestaurantWithOrder.GetOrder(0);
            Assert.That(SeatOf(CustomerOf(order)), Is.Not.Null, "ordered before sitting down");
            Assert.That(RecipeDatabase.Instance.GetRecipe(order.RecipeIndex), Is.Not.Null);
            Assert.That(order.SecondsLeft(NetworkManager.Singleton.ServerTime.Time), Is.EqualTo(settings.customerPatience).Within(1f));
        }

        [UnityTest]
        public IEnumerator SeatedCustomer_IsLessPatientWithABiggerTeam()
        {
            for (ulong mate = 100; mate < 103; mate++)
            {
                TeamManager.Instance.AssignPlayerToTeam(mate, TeamManager.TEAM_A);
                TeamManager.Instance.AssignPlayerToTeam(mate + 10, TeamManager.TEAM_B);
            }
            yield return WaitForFirstOrder();

            var restaurant = RestaurantWithOrder;
            var order = restaurant.GetOrder(0);
            int teamSize = TeamManager.Instance.GetTeamCount(restaurant.TeamId);
            Assert.That(teamSize, Is.GreaterThanOrEqualTo(3));
            Assert.That(order.Patience, Is.EqualTo(patience - settings.lessPatiencePerTeamMate * (teamSize - 1)));

            float left = order.SecondsLeft(NetworkManager.Singleton.ServerTime.Time);
            Assert.That(left, Is.EqualTo(order.Patience).Within(1f));
            yield return null;
            var fill = CustomerOf(order).GetComponentsInChildren<Image>(true).Single(i => i.type == Image.Type.Filled);
            Assert.That(fill.fillAmount, Is.EqualTo(left / order.Patience).Within(0.05f), "the bar does not start full");
        }

        [UnityTest]
        public IEnumerator UnservedCustomer_LeavesWithoutPayingAndFreesTheSeat()
        {
            settings.customerPatience = 0.5f;
            yield return WaitForFirstOrder();
            var restaurant = RestaurantWithOrder;
            var order = restaurant.GetOrder(0);
            var customer = CustomerOf(order);
            var seat = SeatOf(customer);
            int money = EconomyManager.Instance.GetMoney(restaurant.TeamId);

            yield return WaitUntil(() => !restaurant.TryGetOrder(order.CustomerId, out _), "patience to run out");
            Assert.That(cancelled, Is.EqualTo(1));
            Assert.That(completed, Is.Zero);
            Assert.That(seat.IsFreeServer(), "seat still taken");
            Assert.That(EconomyManager.Instance.GetMoney(restaurant.TeamId), Is.EqualTo(money));
            yield return WaitUntil(() => customer == null, "the customer to leave");
        }

        [UnityTest]
        public IEnumerator ServedCustomer_EatsBeforeLeaving()
        {
            settings.eatingDuration = 4f;
            yield return WaitForFirstOrder();
            var restaurant = RestaurantWithOrder;
            var order = restaurant.GetOrder(0);
            var customer = CustomerOf(order);
            var seat = SeatOf(customer);

            Assert.That(restaurant.TryCompleteOrder(order.CustomerId, order.RecipeIndex));
            yield return new WaitForSeconds(3f);
            Assert.That(SeatOf(customer), Is.EqualTo(seat), "left while eating");
            Assert.That(seat.IsFreeServer(), Is.False);

            yield return new WaitForSeconds(1.5f);
            Assert.That(SeatOf(customer), Is.Null, "still at the table after eating");
            yield return WaitUntil(() => customer == null, "the customer to leave");
            Assert.That(cancelled, Is.Zero);
        }

        [UnityTest]
        public IEnumerator EndOfDay_CancelsOpenOrders()
        {
            yield return WaitForFirstOrder();
            int open = RestaurantRegistry.All.Sum(r => r.OrderCount);

            GameEvents.DayPhaseCleanup();
            GameManager.Instance.CurrentState.Value = GameState.Transition;

            Assert.That(RestaurantRegistry.All.Sum(r => r.OrderCount), Is.Zero);
            Assert.That(cancelled, Is.EqualTo(open));
            yield break;
        }

        [UnityTest]
        public IEnumerator DespawnedCustomer_LeavesNoOrderBehind()
        {
            yield return WaitForFirstOrder();
            var restaurant = RestaurantWithOrder;
            var order = restaurant.GetOrder(0);

            CustomerOf(order).NetworkObject.Despawn();

            Assert.That(restaurant.TryGetOrder(order.CustomerId, out _), Is.False);
            yield break;
        }
    }
}
#endif
