#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RistoranteRumble.Tests
{
    /// <summary>
    /// Runs a scene as a local host, without Lobby or Relay.
    /// </summary>
    public static class NetworkTestSession
    {
        public const string NETWORK_PREFABS = "Assets/DefaultNetworkPrefabs.asset";
        public const ushort PORT = 17777;
        private const float TIMEOUT = 20f;
        private const string SETTINGS_PREFIX = "Tests.";

        public static PlayerInteraction Player =>
            NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<PlayerInteraction>();

        public static IEnumerator StartHost(string scenePath)
        {
            var go = new GameObject("NetworkManager");
            go.SetActive(false);
            var transport = go.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", PORT);
            var manager = go.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport };
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NETWORK_PREFABS));
            go.SetActive(true);

            Assert.That(manager.StartHost(), "Host did not start");
            UseTestSettings();
            string sceneName = System.IO.Path.GetFileNameWithoutExtension(scenePath);
            manager.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == sceneName &&
                                         manager.LocalClient?.PlayerObject != null, "player spawn");
        }

        /// <summary>For a real host and a real client in one process, which only works without NGO's scene management.</summary>
        public static NetworkManager CreateManager(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            var transport = go.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", PORT);
            var manager = go.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false };
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NETWORK_PREFABS));
            go.SetActive(true);
            return manager;
        }

        /// <summary>Earlier tests leave their scene loaded, and a host spawns every network object it finds.</summary>
        public static IEnumerator RemoveNetworkObjects()
        {
            foreach (var leftover in UnityEngine.Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.Destroy(leftover.gameObject);
            yield return null;
        }

        /// <summary>Default settings, and nothing a test does is saved as what the player of this computer chose or learned.</summary>
        public static void UseTestSettings()
        {
            foreach (string key in new[] { "MasterVolume", "MusicVolume", "EffectsVolume", "LookSensitivity", "InvertLook", "VSync", "Quality", "HintsDone" })
                PlayerPrefs.DeleteKey(SETTINGS_PREFIX + key);
            ReloadSettings();
        }

        /// <summary>Every notice is shown at once, for tests that act faster than a player can read.</summary>
        public static void DoNotQueueNotices() => typeof(NoticeUI)
            .GetField("minDuration", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(NoticeUI.Instance, 0f);

        /// <summary>Where a part of an overlay canvas is on the screen, in pixels.</summary>
        public static Rect ScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>What a restart of the game does.</summary>
        public static void ReloadSettings() =>
            GameSettings.Load(AssetDatabase.LoadAssetAtPath<GameOptionsSO>("Assets/Data/Settings/GameOptions.asset"), SETTINGS_PREFIX);

        public static IEnumerator Stop()
        {
            Time.timeScale = 1f;
            var manager = NetworkManager.Singleton;
            if (manager != null)
            {
                manager.Shutdown();
                yield return WaitUntil(() => !manager.ShutdownInProgress, "shutdown");
                UnityEngine.Object.Destroy(manager.gameObject);
            }
            SceneManager.SetActiveScene(SceneManager.CreateScene($"Empty {Guid.NewGuid()}"));
            yield return null;
        }

        public static IEnumerator WaitUntil(Func<bool> condition, string what)
        {
            float end = Time.realtimeSinceStartup + TIMEOUT;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"Timed out waiting for {what}");
                yield return null;
            }
        }

        /// <summary>Calls a private RPC like the owner's client would. On a host it runs right away.</summary>
        public static void Send(string rpc, params object[] args)
        {
            var method = typeof(PlayerInteraction).GetMethod(rpc, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, rpc);
            method.Invoke(Player, args);
        }

        /// <summary>Presses and holds E next to a vault. The money comes after the time in NightPhaseSettings.</summary>
        public static void StartStealing(PlayerHeist thief) => typeof(PlayerHeist)
            .GetMethod("UseVaultRpc", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(thief, null);

        /// <summary>The switch in ShopSettings, for the running match only.</summary>
        public static void SetCarrying(bool carry) => ((NetworkVariable<bool>)typeof(StockManager)
            .GetField("carryIngredients", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(StockManager.Instance)).Value = carry;

        public static void MoveTo(Vector3 position)
        {
            // Interpolation would show the old position for another frame, depending on the frame rate
            var body = Player.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            body.position = position;
            Player.transform.position = position;
            Physics.SyncTransforms();
        }
    }
}
#endif
