#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class ServingTests
    {
        private const string CUSTOMER_PREFAB = "Assets/Prefabs/Customer/Customer.prefab";
        private const ulong HOST = NetworkManager.ServerClientId;
        private const int PIZZA = 0;
        private const int BURGER = 1;

        private Restaurant own;
        private Restaurant rival;
        private NetworkObject customer;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");

            // Only the customers of these tests may be in the scene
            Object.FindFirstObjectByType<CustomerSpawner>().StopAllCoroutines();

            GameManager.Instance.DebugForceState(GameState.DayPhase);
            TeamManager.Instance.AssignPlayerToTeam(HOST, TeamManager.TEAM_A);
            own = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A);
            rival = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B);
            customer = SpawnCustomer(own.transform.position + new Vector3(8f, 0f, 10f));
            StandAt(customer);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        // Stands still, so the test decides when it orders
        private static NetworkObject SpawnCustomer(Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CUSTOMER_PREFAB);
            var spawned = Object.Instantiate(prefab, position, Quaternion.identity).GetComponent<NetworkObject>();
            spawned.Spawn();
            spawned.GetComponent<CustomerAgent>().StopAllCoroutines();
            return spawned;
        }

        private static void StandAt(Component target) => MoveTo(target.transform.position + Vector3.back);

        private static void Hold(CarriedItemType type, int index) =>
            Player.CarriedItem.Value = new CarriedItemData { ItemType = type, ItemIndex = index };

        private static CarriedItemData Held => Player.CarriedItem.Value;

        [UnityTest]
        public IEnumerator Serve_TheOrderedDish_CompletesTheOrderAndEmptiesTheHand()
        {
            own.TryCreateOrder(customer.NetworkObjectId, PIZZA, 30f);
            Hold(CarriedItemType.Dish, PIZZA);

            Send("TryInteract");

            Assert.That(own.OrderCount, Is.Zero);
            Assert.That(!Player.IsCarrying);
            yield break;
        }

        [UnityTest]
        public IEnumerator Serve_TheWrongDishOrAnIngredient_KeepsItInTheHand()
        {
            own.TryCreateOrder(customer.NetworkObjectId, PIZZA, 30f);

            Hold(CarriedItemType.Dish, BURGER);
            Send("ServeCustomerRpc", customer.NetworkObjectId);
            Assert.That(Held.ItemIndex, Is.EqualTo(BURGER), "wrong dish");

            Hold(CarriedItemType.Ingredient, PIZZA);
            Send("ServeCustomerRpc", customer.NetworkObjectId);
            Assert.That(Held.ItemType, Is.EqualTo(CarriedItemType.Ingredient), "ingredient");

            Assert.That(own.OrderCount, Is.EqualTo(1));
            yield break;
        }

        [UnityTest]
        public IEnumerator Serve_IsRefusedForARivalOutOfRangeAndAtNight()
        {
            Hold(CarriedItemType.Dish, PIZZA);

            rival.TryCreateOrder(customer.NetworkObjectId, PIZZA, 30f);
            Send("ServeCustomerRpc", customer.NetworkObjectId);
            Assert.That(rival.OrderCount, Is.EqualTo(1), "rival customer");
            rival.TryCancelOrder(customer.NetworkObjectId);

            own.TryCreateOrder(customer.NetworkObjectId, PIZZA, 30f);
            MoveTo(customer.transform.position + Vector3.back * 20f);
            Send("ServeCustomerRpc", customer.NetworkObjectId);
            Assert.That(own.OrderCount, Is.EqualTo(1), "out of range");

            StandAt(customer);
            GameManager.Instance.CurrentState.Value = GameState.NightPhase;
            Send("ServeCustomerRpc", customer.NetworkObjectId);
            Assert.That(own.OrderCount, Is.EqualTo(1), "night");
            Assert.That(Held.ItemIndex, Is.EqualTo(PIZZA));
            yield break;
        }

        [UnityTest]
        public IEnumerator Serve_PicksTheCustomerWhoOrderedThisDishNotTheNearest()
        {
            var neighbour = SpawnCustomer(customer.transform.position + Vector3.right * 1.5f);
            own.TryCreateOrder(customer.NetworkObjectId, BURGER, 30f);
            own.TryCreateOrder(neighbour.NetworkObjectId, PIZZA, 30f);
            Physics.SyncTransforms();
            Hold(CarriedItemType.Dish, PIZZA);

            Send("TryInteract");

            Assert.That(!Player.IsCarrying);
            Assert.That(own.TryGetOrder(customer.NetworkObjectId, out _), "the nearest one still waits");
            Assert.That(own.TryGetOrder(neighbour.NetworkObjectId, out _), Is.False);
            yield break;
        }

        [UnityTest]
        public IEnumerator Serve_OnlyWrongCustomersInReach_SaysSo()
        {
            own.TryCreateOrder(customer.NetworkObjectId, BURGER, 30f);
            Hold(CarriedItemType.Dish, PIZZA);

            Send("TryInteract");

            Assert.That(Player.IsCarrying && own.OrderCount == 1);
            Assert.That(NoticeUI.Instance.GetComponentsInChildren<TMPro.TMP_Text>()[0].text, Does.StartWith("Wrong dish"));
            yield break;
        }

        [UnityTest]
        public IEnumerator Take_OnlyAPlatedDishFromTheOwnCounterWithEmptyHands()
        {
            StandAt(own.ServingCounter);
            Send("TakeDishRpc", own.ServingCounter.NetworkObjectId);
            Assert.That(!Player.IsCarrying, "empty counter");

            own.ServingCounter.AddDish(BURGER);
            Hold(CarriedItemType.Ingredient, 0);
            Send("TakeDishRpc", own.ServingCounter.NetworkObjectId);
            Assert.That(own.ServingCounter.GetDishCount(), Is.EqualTo(1), "full hands");

            Player.CarriedItem.Value = CarriedItemData.Empty;
            rival.ServingCounter.AddDish(BURGER);
            StandAt(rival.ServingCounter);
            Send("TakeDishRpc", rival.ServingCounter.NetworkObjectId);
            Assert.That(rival.ServingCounter.GetDishCount(), Is.EqualTo(1), "rival counter");

            StandAt(own.ServingCounter);
            Send("TryInteract");
            Assert.That(own.ServingCounter.GetDishCount(), Is.Zero);
            Assert.That(Held.ItemType, Is.EqualTo(CarriedItemType.Dish));
            Assert.That(Held.ItemIndex, Is.EqualTo(BURGER));

            // A second request finds nothing: one dish, one player
            Player.CarriedItem.Value = CarriedItemData.Empty;
            Send("TakeDishRpc", own.ServingCounter.NetworkObjectId);
            Assert.That(!Player.IsCarrying, "same dish twice");
            yield break;
        }

        [UnityTest]
        public IEnumerator Take_PrefersTheDishOfTheMostImpatientCustomer()
        {
            var counter = own.ServingCounter;
            counter.AddDish(PIZZA);
            counter.AddDish(BURGER);
            own.TryCreateOrder(customer.NetworkObjectId, BURGER, 10f);
            own.TryCreateOrder(customer.NetworkObjectId + 1000, PIZZA, 30f);
            StandAt(counter);

            Send("TakeDishRpc", counter.NetworkObjectId);

            Assert.That(Held.ItemIndex, Is.EqualTo(BURGER));
            Assert.That(counter.HasDish(PIZZA));
            yield break;
        }

        [UnityTest]
        public IEnumerator ACustomerWithoutAnOrder_DoesNotBlockTheEquipmentBehind()
        {
            var counter = own.ServingCounter;
            StandAt(counter);
            SpawnCustomer(Player.transform.position + Vector3.right * 0.5f);
            Physics.SyncTransforms();
            Hold(CarriedItemType.Dish, PIZZA);

            Send("TryInteract");

            Assert.That(counter.HasDish(PIZZA));
            yield break;
        }
    }
}
#endif
