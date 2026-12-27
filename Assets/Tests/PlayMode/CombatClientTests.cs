#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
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
        public IEnumerator Runner_IsHitWhereTheShooterSawThem()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CombatSettingsSO>("Assets/Data/Settings/CombatSettings.asset");
            string saved = JsonUtility.ToJson(settings);
            // Not spawned: both sides read the teams from the one instance
            var teams = new GameObject("TeamManager", typeof(NetworkObject), typeof(TeamManager));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player Animated.prefab");
            var runner = Object.Instantiate(prefab, new Vector3(0f, 100f, 8f), Quaternion.identity).GetComponent<PlayerCombat>();
            try
            {
                settings.damage = 1;
                settings.fireInterval = 0.1f;
                settings.fireIntervalGrace = 0.3f;
                settings.maxRewind = 0.5f;
                settings.magazineSize = 100;

                var members = (List<ulong>[])typeof(TeamManager).GetField("members", PRIVATE).GetValue(TeamManager.Instance);
                members[TeamManager.TEAM_A].Add(client.LocalClientId);
                members[TeamManager.TEAM_B].Add(NetworkManager.ServerClientId);
                runner.NetworkObject.SpawnWithOwnership(NetworkManager.ServerClientId);
                AmmoOnHost.Value = settings.magazineSize;

                PlayerCombat seen = null;
                yield return WaitUntil(() => onClient.Ammo == settings.magazineSize && (seen = Object.FindObjectsByType<PlayerCombat>(FindObjectsSortMode.None)
                    .SingleOrDefault(p => p.NetworkManager == client && p != onClient)) != null, "the runner on the client");
                foreach (var player in new[] { onHost, onClient, runner, seen })
                {
                    player.GetComponent<PlayerMovement>().enabled = false;
                    player.GetComponent<Rigidbody>().isKinematic = true;
                }

                int shown = 0;
                int confirmed = 0;
                onClient.OnShot += (_, _, hit) => shown += hit ? 1 : 0;
                onClient.OnHitConfirmed += () => confirmed++;

                // Runs to and fro, always faster than anyone walks
                float start = Time.time;
                while (shown < 20)
                {
                    Assert.That(Time.time, Is.LessThan(start + 20f), "no shots");
                    runner.transform.position = new Vector3(Mathf.PingPong((Time.time - start) * 8f, 8f) - 4f, 100f, 8f);
                    eyes.transform.LookAt(seen.transform.position + Vector3.up);
                    if (Time.time > start + 0.5f)
                        typeof(PlayerCombat).GetMethod("Fire", PRIVATE).Invoke(onClient, null);
                    yield return null;
                }
                yield return new WaitForSeconds(0.5f);
                Assert.That(confirmed, Is.GreaterThanOrEqualTo(18), $"of {shown} hits on the screen");
            }
            finally
            {
                JsonUtility.FromJsonOverwrite(saved, settings);
                Object.Destroy(teams);
            }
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
