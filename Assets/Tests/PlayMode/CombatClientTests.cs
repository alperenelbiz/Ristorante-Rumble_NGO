#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>A real host and a real client in one process: what the owner sees before the server has answered.</summary>
    public class CombatClientTests
    {
        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;

        private NetworkManager host;
        private NetworkManager client;
        private GameObject game;
        private GameObject eyes;
        private PlayerCombat onHost;
        private PlayerCombat onClient;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return RemoveNetworkObjects();
            host = CreateManager("Host");
            Assert.That(host.StartHost());
            host.SetSingleton();
            yield return null;

            // Without a TeamManager: the server refuses every shot
            game = new GameObject("GameManager", typeof(NetworkObject), typeof(GameManager));
            GameManager.Instance.CurrentState.Value = GameState.NightPhase;

            client = CreateManager("Client");
            Assert.That(client.StartClient());
            yield return WaitUntil(() => host.ConnectedClientsIds.Count == 2 && client.IsConnectedClient, "the client");

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player Animated.prefab");
            onHost = Object.Instantiate(prefab, Vector3.up * 100f, Quaternion.identity).GetComponent<PlayerCombat>();
            onHost.NetworkObject.SpawnAsPlayerObject(client.LocalClientId);
            yield return WaitUntil(() => (onClient = Object.FindObjectsByType<PlayerCombat>(FindObjectsSortMode.None)
                .SingleOrDefault(p => p.NetworkManager == client)) != null, "the player on the client");

            eyes = new GameObject("Eyes", typeof(Camera));
            eyes.transform.position = Vector3.up * 102f;
            Set("view", eyes.GetComponent<Camera>());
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
            Object.Destroy(game);
            Object.Destroy(eyes);
            yield return null;
        }

        private void Set(string field, object value) =>
            typeof(PlayerCombat).GetField(field, PRIVATE).SetValue(onClient, value);

        private void Press(string method)
        {
            Set("nextShotAt", 0d);
            typeof(PlayerCombat).GetMethod(method, PRIVATE).Invoke(onClient, null);
        }

        private NetworkVariable<int> AmmoOnHost =>
            (NetworkVariable<int>)typeof(PlayerCombat).GetField("ammo", PRIVATE).GetValue(onHost);

        [UnityTest]
        public IEnumerator Owner_ShowsNoShotTheServerWillRefuse()
        {
            int shown = 0;
            onClient.OnShot += (_, _, _) => shown++;

            AmmoOnHost.Value = 2;
            yield return WaitUntil(() => onClient.Ammo == 2, "two bullets");
            Press("Fire");
            Press("Fire");
            Press("Fire");
            Assert.That(shown, Is.EqualTo(2), "more shots than bullets");

            // That third one asked for a reload
            yield return WaitUntil(() => onClient.IsReloading, "the reload");
            yield return WaitUntil(() => !onClient.IsReloading, "the full magazine");
            Press("Fire");
            Press("Reload");
            Press("Fire");
            Assert.That(shown, Is.EqualTo(3), "a shot after R");

            // The server has refused both, and says nothing about it
            yield return new WaitForSeconds(1.1f);
            Press("Fire");
            Assert.That(shown, Is.EqualTo(4), "blocked for ever");
        }

        [UnityTest]
        public IEnumerator Hurt_IsToldApartFromTheEndOfABoost()
        {
            var health = onHost.GetComponent<PlayerHealth>();
            var seen = onClient.GetComponent<PlayerHealth>();
            int hurt = 0;
            seen.OnHurt += () => hurt++;

            health.Health.Value -= 10;
            yield return WaitUntil(() => seen.Health.Value == health.Health.Value, "less health");
            yield return new WaitForSeconds(0.1f);
            Assert.That(hurt, Is.Zero, "the end of a boost");

            health.TakeDamage(10, 999);
            yield return WaitUntil(() => hurt == 1, "the hit");
        }
    }
}
#endif
