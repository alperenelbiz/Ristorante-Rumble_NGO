#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>A real host and a real client in one process, without a scene: both see their own copy of the bag.</summary>
    public class DroppedMoneyClientTests
    {
        private NetworkManager host;
        private NetworkManager client;
        private GameObject floor;
        private GameObject game;

        private static NetworkManager CreateManager(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            var transport = go.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", PORT);
            var manager = go.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false };
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(
                AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NETWORK_PREFABS));
            go.SetActive(true);
            return manager;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // Earlier tests leave their scene loaded, and a host spawns every network object it finds
            foreach (var leftover in Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.Destroy(leftover.gameObject);
            yield return null;

            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.localScale = new Vector3(20f, 1f, 20f);
            Physics.SyncTransforms();

            host = CreateManager("Host");
            Assert.That(host.StartHost());
            host.SetSingleton();
            yield return null;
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
            Object.Destroy(floor);
            Object.Destroy(game);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Bag_IsThereForAPlayerWhoJoinsLateAndGoesAwayForThem()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Night/DroppedMoney.prefab").GetComponent<DroppedMoney>();
            Assert.That(prefab.TryDrop(new Vector3(3f, 2f, 4f), 75, TeamManager.TEAM_B));
            yield return new WaitForSeconds(0.2f);

            client = CreateManager("Client");
            Assert.That(client.StartClient());
            DroppedMoney Seen() => DroppedMoney.All.SingleOrDefault(b => b.NetworkManager == client);
            yield return WaitUntil(() => Seen() != null, "the bag on the client");

            var bag = Seen();
            Assert.That(bag.IsServer, Is.False);
            Assert.That(bag.Amount.Value, Is.EqualTo(75));
            Assert.That(Vector3.Distance(bag.transform.position, new Vector3(3f, 0.5f, 4f)), Is.LessThan(0.01f), $"at {bag.transform.position}");
            Assert.That(bag.GetComponentsInChildren<MeshRenderer>(), Is.Not.Empty.And.All.Property("enabled").True);

            DroppedMoney.All.Single(b => b.NetworkManager == host).NetworkObject.Despawn();
            yield return WaitUntil(() => Seen() == null, "the bag to go away on the client");
        }

        [UnityTest]
        public IEnumerator Thief_WhoseConnectionEndsLeavesABag()
        {
            game = new GameObject("GameManager", typeof(NetworkObject), typeof(GameManager));
            GameManager.Instance.CurrentState.Value = GameState.NightPhase;

            client = CreateManager("Client");
            Assert.That(client.StartClient());
            yield return WaitUntil(() => host.ConnectedClientsIds.Count == 2 && client.IsConnectedClient, "the client");

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player Animated.prefab");
            var thief = Object.Instantiate(prefab, new Vector3(2f, 0.5f, 0f), Quaternion.identity).GetComponent<PlayerHeist>();
            thief.NetworkObject.SpawnAsPlayerObject(client.LocalClientId);
            thief.CarriedMoney.Value = 75;
            yield return WaitUntil(() => PlayerHeist.All.Any(p => p.NetworkManager == client && p.CarriedMoney.Value == 75), "the thief on the client");

            client.Shutdown();
            yield return WaitUntil(() => thief == null, "the thief to leave");
            yield return new WaitForSeconds(0.2f);

            Assert.That(DroppedMoney.All.Single().Amount.Value, Is.EqualTo(75));
        }
    }
}
#endif
