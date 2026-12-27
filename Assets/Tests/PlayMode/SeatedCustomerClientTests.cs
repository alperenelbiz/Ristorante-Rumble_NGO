#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>
    /// A real client whose movement data for a customer is wrong, as after a lost last update: the server's customer
    /// stands beside its seat here, and only its state says that it sits.
    /// </summary>
    public class SeatedCustomerClientTests
    {
        private static readonly Vector3 SEAT = new(4f, 0f, 2f);
        private static readonly Vector3 BESIDE = SEAT + new Vector3(1.9f, 0f, 0f);

        private NetworkManager host;
        private NetworkManager client;
        private CustomerAgent customer;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return RemoveNetworkObjects();
            host = CreateManager("Host");
            Assert.That(host.StartHost());
            host.SetSingleton();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var manager in new[] { client, host }.Where(m => m != null))
            {
                manager.Shutdown();
                yield return WaitUntil(() => !manager.ShutdownInProgress, "shutdown");
                Object.Destroy(manager.gameObject);
            }
            yield return RemoveNetworkObjects();
        }

        private static T Spawn<T>(string prefab, Vector3 position) where T : Component
        {
            var spawned = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefab), position, Quaternion.identity);
            spawned.GetComponent<NetworkObject>().Spawn();
            return spawned.GetComponent<T>();
        }

        private void Set<T>(string variable, T value) => ((NetworkVariable<T>)typeof(CustomerAgent)
            .GetField(variable, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(customer)).Value = value;

        private CustomerAgent Seen => Object.FindObjectsByType<CustomerAgent>(FindObjectsSortMode.None)
            .SingleOrDefault(c => c.NetworkManager == client && c.IsSpawned);

        private IEnumerator Join()
        {
            client = CreateManager("Client");
            Assert.That(client.StartClient());
            yield return WaitUntil(() => client.IsConnectedClient && Seen != null, "the customer on the client");
        }

        [UnityTest]
        public IEnumerator SeatedCustomer_IsAtItsSeatUntilItWalksAway([Values] bool clientJoinsLate)
        {
            var seat = Spawn<SeatAnchor>("Assets/Prefabs/Restaurants/Seat.prefab", SEAT);
            customer = Spawn<CustomerAgent>("Assets/Prefabs/Customer/Customer.prefab", BESIDE);
            customer.StopAllCoroutines();
            customer.GetComponent<NavMeshAgent>().enabled = false;
            Vector3 sitPoint = seat.SitPoint.position;

            if (!clientJoinsLate) yield return Join();
            Set<NetworkBehaviourReference>("_seat", seat);
            Set("_state", CustomerState.Seated);
            if (clientJoinsLate) yield return Join();

            yield return WaitUntil(() => Seen.State == CustomerState.Seated, "the state");
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector3.Distance(Seen.transform.position, sitPoint), Is.LessThan(0.01f), "seated");

            Set("_state", CustomerState.Leaving);
            yield return WaitUntil(() => Seen.State == CustomerState.Leaving, "the state");
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector3.Distance(Seen.transform.position, sitPoint), Is.LessThan(0.01f), "getting up");

            Vector3 away = BESIDE + new Vector3(0f, 0f, 3f);
            customer.transform.position = away;
            yield return WaitUntil(() => Vector3.Distance(Seen.transform.position, away) < 0.05f, "the customer to walk away");
        }
    }
}
#endif
