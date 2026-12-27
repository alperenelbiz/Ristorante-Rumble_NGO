#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>A host whose players are gone before the first day must not wait forever.</summary>
    public class WaitingForPlayersTests
    {
        private const ulong RIVAL = 99;
        private const ulong MATE = 98;

        private PhaseSettingsSO settings;
        private string original;
        private SceneController controller;

        private static GameState State => GameManager.Instance.CurrentState.Value;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<PhaseSettingsSO>("Assets/Data/Settings/PhaseSettings.asset");
            original = JsonUtility.ToJson(settings);
            settings.giveUpWaitingAfter = 1000f;
            yield return StartHost("Assets/Scenes/Game.unity");
            controller = new GameObject("SceneController").AddComponent<SceneController>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            JsonUtility.FromJsonOverwrite(original, settings);
            Object.Destroy(controller.gameObject);
            yield return Stop();
        }

        private IEnumerator AssertGivesUp()
        {
            settings.giveUpWaitingAfter = 0.1f;
            yield return WaitUntil(() => !NetworkManager.Singleton.IsListening, "the end of the session");
            Assert.That(controller.TakeMenuMessage(), Is.EqualTo("The match did not start: not enough players."));
        }

        [UnityTest]
        public IEnumerator Host_LeftAlone_ClosesTheSession()
        {
            Assert.That(State, Is.EqualTo(GameState.WaitingForPlayers));
            yield return AssertGivesUp();
        }

        [UnityTest]
        public IEnumerator LastRivalLeavesInTheCountdown_CancelsItAndClosesTheSession([Values] bool hostHasAMate)
        {
            TeamManager.Instance.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            if (hostHasAMate) TeamManager.Instance.AssignPlayerToTeam(MATE, TeamManager.TEAM_A);
            yield return WaitUntil(() => State == GameState.Starting, "the countdown");

            TeamManager.Instance.RemovePlayer(RIVAL);
            yield return WaitUntil(() => State == GameState.WaitingForPlayers, "the countdown to stop");
            yield return AssertGivesUp();
        }

        [UnityTest]
        public IEnumerator Arrival_StartsTheWaitAgain()
        {
            settings.minPlayersToStart = 3;
            var waited = typeof(GameManager).GetField("timeSinceLastArrival", BindingFlags.Instance | BindingFlags.NonPublic);
            waited.SetValue(GameManager.Instance, 999f);

            TeamManager.Instance.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            yield return null;
            yield return null;

            Assert.That((float)waited.GetValue(GameManager.Instance), Is.LessThan(900f));
            Assert.That(State, Is.EqualTo(GameState.WaitingForPlayers));
        }
    }
}
#endif
