#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>What a real client does when its host is gone. The Game scene stands in for the menu, which signs in online.</summary>
    public class SessionEndTests
    {
        private const string MENU = "Game";

        private NetworkManager host;
        private NetworkManager client;
        private SceneController controller;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return RemoveNetworkObjects();
            SceneManager.SetActiveScene(SceneManager.CreateScene($"Match {System.Guid.NewGuid()}"));

            host = CreateManager("Host");
            Assert.That(host.StartHost());
            client = CreateManager("Client");
            client.GetComponent<UnityTransport>().DisconnectTimeoutMS = 1000;
            Assert.That(client.StartClient());
            yield return WaitUntil(() => client.IsConnectedClient, "the client");

            controller = new GameObject("SceneController").AddComponent<SceneController>();
            Set("gameSceneName", SceneManager.GetActiveScene().name);
            Set("menuSceneName", MENU);
            client.SetSingleton();
            controller.SubscribeToSessionEvents();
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
            Object.Destroy(controller.gameObject);
            SceneManager.SetActiveScene(SceneManager.CreateScene($"Empty {System.Guid.NewGuid()}"));
            yield return null;
        }

        private void Set(string field, string value) => typeof(SceneController)
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(controller, value);

        private IEnumerator AssertMenuSays(string message)
        {
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == MENU, "the menu");
            Assert.That(client == null, "the old NetworkManager is still there");
            Assert.That(controller.TakeMenuMessage(), Is.EqualTo(message));
        }

        [UnityTest]
        public IEnumerator HostCrash_BringsTheClientToTheMenu()
        {
            // From now on the host sends nothing, not even a goodbye
            host.UnregisterAllNetworkUpdates();
            try
            {
                yield return AssertMenuSays("Connection to the host was lost.");
            }
            finally
            {
                host.RegisterAllNetworkUpdates();
            }
        }

        [UnityTest]
        public IEnumerator HostClosesTheSessionWithAMessage_TheClientReadsItToo()
        {
            host.SetSingleton();
            controller.ReturnToMenu("The match did not start.");
            controller.TakeMenuMessage(); // the host's own copy
            client.SetSingleton();

            yield return AssertMenuSays("The match did not start.");
        }

        [UnityTest]
        public IEnumerator HostLeavesInTheMatch_TheClientReadsWhy()
        {
            host.SetSingleton();
            controller.ReturnToMenu();
            controller.TakeMenuMessage(); // the host's own copy
            client.SetSingleton();

            yield return AssertMenuSays("The host left the match.");
        }

        [UnityTest]
        public IEnumerator OnlyAnEndedMatch_ReturnsToTheRoom_UnlessThePlayerLeaves()
        {
            Assert.That(controller.WillReturnToRoom, Is.False, "in the match");
            GameEvents.MatchEnded(TeamManager.TEAM_A);
            Assert.That(controller.WillReturnToRoom, "after the match");

            bool? toRoom = null;
            client.OnClientStopped += _ => toRoom = controller.WillReturnToRoom;
            host.Shutdown();
            yield return AssertMenuSays("The match is over. The red team won.");
            Assert.That(toRoom, Is.True, "when the host closed the session");
            Assert.That(controller.WillReturnToRoom, Is.False, "kept for the next match");
        }

        // Cancel, while the relay code is still being looked up
        [UnityTest]
        public IEnumerator LeavingBeforeTheSessionStarted_GoesToTheMainMenuToo()
        {
            var idle = CreateManager("Idle");
            idle.SetSingleton();
            controller.ReturnToMenu();
            controller.ReturnToMenu();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == MENU, "the menu");

            Assert.That(idle == null, "the old NetworkManager is still there");
            Assert.That(controller.TakeMenuMessage(), Is.Empty);
            GameEvents.MatchEnded(TeamManager.TEAM_A);
            Assert.That(controller.WillReturnToRoom, "the next match counts as left too");
        }

        [UnityTest]
        public IEnumerator LeavingAfterTheEnd_GoesToTheMainMenu()
        {
            GameEvents.MatchEnded(TeamManager.TEAM_A);
            controller.ReturnToMenu();
            Assert.That(controller.WillReturnToRoom, Is.False);
            yield return AssertMenuSays("The match is over. The red team won.");
        }
    }
}
#endif
