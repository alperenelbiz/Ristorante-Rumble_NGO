#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class OrderTests
    {
        private const ulong CUSTOMER = 1001;
        private const ulong OTHER_CUSTOMER = 1002;
        private const int BURGER = 1;
        private const int PIZZA = 0;
        private const float PATIENCE = 30f;

        private readonly List<string> events = new();
        private Restaurant own;
        private Restaurant rival;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            own = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A);
            rival = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B);

            events.Clear();
            GameEvents.OnOrderCreated += RecordCreated;
            GameEvents.OnOrderCompleted += RecordCompleted;
            GameEvents.OnOrderCancelled += RecordCancelled;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameEvents.OnOrderCreated -= RecordCreated;
            GameEvents.OnOrderCompleted -= RecordCompleted;
            GameEvents.OnOrderCancelled -= RecordCancelled;
            yield return Stop();
        }

        private void RecordCreated(int team, OrderData order) => Record("created", team, order);
        private void RecordCompleted(int team, OrderData order) => Record("completed", team, order);
        private void RecordCancelled(int team, OrderData order) => Record("cancelled", team, order);

        private void Record(string what, int team, OrderData order) =>
            events.Add($"{what} team {team} customer {order.CustomerId} recipe {order.RecipeIndex}");

        [UnityTest]
        public IEnumerator Create_AddsTheOrderToThatRestaurantOnly()
        {
            Assert.That(own.TryCreateOrder(CUSTOMER, PIZZA, PATIENCE), Is.True);

            Assert.That(own.TryGetOrder(CUSTOMER, out var order), Is.True);
            Assert.That(order.CustomerId, Is.EqualTo(CUSTOMER));
            Assert.That(order.RecipeIndex, Is.EqualTo(PIZZA));
            Assert.That(own.OrderCount, Is.EqualTo(1));
            Assert.That(own.GetOrder(0), Is.EqualTo(order));
            Assert.That(rival.OrderCount, Is.Zero);
            Assert.That(events, Is.EqualTo(new[] { $"created team {TeamManager.TEAM_A} customer {CUSTOMER} recipe {PIZZA}" }));
            yield break;
        }

        [UnityTest]
        public IEnumerator Create_RefusesASecondOrderAndAnUnknownRecipe()
        {
            Assert.That(own.TryCreateOrder(CUSTOMER, PIZZA, PATIENCE), Is.True);

            Assert.That(own.TryCreateOrder(CUSTOMER, BURGER, PATIENCE), Is.False, "second order");
            Assert.That(own.TryCreateOrder(OTHER_CUSTOMER, -1, PATIENCE), Is.False, "negative recipe");
            Assert.That(own.TryCreateOrder(OTHER_CUSTOMER, RecipeDatabase.Instance.RecipeCount, PATIENCE), Is.False, "missing recipe");
            Assert.That(own.OrderCount, Is.EqualTo(1));
            Assert.That(events, Has.Count.EqualTo(1));
            yield break;
        }

        [UnityTest]
        public IEnumerator Complete_AcceptsOnlyTheOrderedDishAndOnlyOnce()
        {
            own.TryCreateOrder(CUSTOMER, PIZZA, PATIENCE);
            own.TryCreateOrder(OTHER_CUSTOMER, BURGER, PATIENCE);
            events.Clear();

            Assert.That(own.TryCompleteOrder(CUSTOMER, BURGER), Is.False, "wrong dish");
            Assert.That(rival.TryCompleteOrder(CUSTOMER, PIZZA), Is.False, "rival restaurant");
            Assert.That(own.OrderCount, Is.EqualTo(2));

            Assert.That(own.TryCompleteOrder(CUSTOMER, PIZZA), Is.True, "right dish");
            Assert.That(own.TryCompleteOrder(CUSTOMER, PIZZA), Is.False, "second delivery");
            Assert.That(own.TryGetOrder(CUSTOMER, out _), Is.False);
            Assert.That(own.TryGetOrder(OTHER_CUSTOMER, out _), Is.True);
            Assert.That(events, Is.EqualTo(new[] { $"completed team {TeamManager.TEAM_A} customer {CUSTOMER} recipe {PIZZA}" }));
            yield break;
        }

        [UnityTest]
        public IEnumerator Complete_AfterPatienceRanOut_IsRefused()
        {
            own.TryCreateOrder(CUSTOMER, PIZZA, 0f);

            Assert.That(own.TryCompleteOrder(CUSTOMER, PIZZA), Is.False);
            Assert.That(own.TryCancelOrder(CUSTOMER), Is.True);
            yield break;
        }

        [UnityTest]
        public IEnumerator Cancel_RemovesTheOrderWithoutCompletingIt()
        {
            own.TryCreateOrder(CUSTOMER, PIZZA, PATIENCE);
            events.Clear();

            Assert.That(own.TryCancelOrder(CUSTOMER), Is.True);
            Assert.That(own.TryCancelOrder(CUSTOMER), Is.False, "second cancel");
            Assert.That(own.TryCompleteOrder(CUSTOMER, PIZZA), Is.False, "delivery after cancel");
            Assert.That(own.OrderCount, Is.Zero);
            Assert.That(events, Is.EqualTo(new[] { $"cancelled team {TeamManager.TEAM_A} customer {CUSTOMER} recipe {PIZZA}" }));
            yield break;
        }

        [UnityTest]
        public IEnumerator Patience_RunsDownWithoutChangingTheSyncedOrder()
        {
            own.TryCreateOrder(CUSTOMER, PIZZA, PATIENCE);
            own.TryGetOrder(CUSTOMER, out var before);
            double now = NetworkManager.Singleton.ServerTime.Time;
            Assert.That(before.SecondsLeft(now), Is.EqualTo(PATIENCE).Within(0.1f));

            int changes = 0;
            void Count() => changes++;
            own.OnOrdersChanged += Count;
            yield return WaitUntil(() => NetworkManager.Singleton.ServerTime.Time > now + 0.5, "server time");
            own.OnOrdersChanged -= Count;

            own.TryGetOrder(CUSTOMER, out var after);
            Assert.That(changes, Is.Zero);
            Assert.That(after, Is.EqualTo(before));
            Assert.That(after.SecondsLeft(NetworkManager.Singleton.ServerTime.Time), Is.LessThan(PATIENCE - 0.4f));
            Assert.That(after.SecondsLeft(now + PATIENCE + 10), Is.Zero);
        }

        [UnityTest]
        public IEnumerator EveryListChange_IsAnnounced()
        {
            int changes = 0;
            void Count() => changes++;
            own.OnOrdersChanged += Count;

            own.TryCreateOrder(CUSTOMER, PIZZA, PATIENCE);
            own.TryCancelOrder(CUSTOMER);
            yield return null;
            own.OnOrdersChanged -= Count;

            Assert.That(changes, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator DuplicateListEntry_ShowsOnceAndLeavesNoGhost()
        {
            own.TryCreateOrder(CUSTOMER, PIZZA, PATIENCE);
            own.TryCreateOrder(OTHER_CUSTOMER, BURGER, PATIENCE);
            own.TryGetOrder(CUSTOMER, out var order);
            var syncedList = (NetworkList<OrderData>)typeof(Restaurant)
                .GetField("_openOrders", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(own);

            syncedList.Add(order);
            Assert.That(own.OrderCount, Is.EqualTo(2), "shown twice");

            Assert.That(own.TryCompleteOrder(CUSTOMER, PIZZA), Is.True);
            Assert.That(own.TryGetOrder(CUSTOMER, out _), Is.False, "ghost order");
            Assert.That(own.OrderCount, Is.EqualTo(1));
            Assert.That(own.GetOrder(0).CustomerId, Is.EqualTo(OTHER_CUSTOMER));
            yield break;
        }
    }
}
#endif
