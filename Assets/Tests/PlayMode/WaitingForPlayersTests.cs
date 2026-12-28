#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>Players who leave before the first day: the others still get a match, and a host alone does not wait forever.</summary>
    public class WaitingForPlayersTests
    {
        private const ulong RIVAL = 99;
        private const ulong MATE = 98;
        private const ulong THIRD = 97;

        private PhaseSettingsSO settings;
        private string original;
        private SceneController controller;

        private static GameState State => GameManager.Instance.CurrentState.Value;
        private static TeamManager Teams => TeamManager.Instance;
        private static ulong Host => NetworkManager.Singleton.LocalClientId;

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
        public IEnumerator OnlyRivalLeavesInTheCountdown_CancelsItAndClosesTheSession()
        {
            TeamManager.Instance.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            yield return WaitUntil(() => State == GameState.Starting, "the countdown");

            TeamManager.Instance.RemovePlayer(RIVAL);
            yield return WaitUntil(() => State == GameState.WaitingForPlayers, "the countdown to stop");
            yield return AssertGivesUp();
        }

        [UnityTest]
        public IEnumerator TeamLeavesInTheCountdown_LastOfTheOthersMovesOverAndItStartsAgain([Values(2, 3)] int othersLeft)
        {
            Teams.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            Teams.AssignPlayerToTeam(MATE, TeamManager.TEAM_A);
            ulong last = MATE;
            if (othersLeft == 3) Teams.AssignPlayerToTeam(last = THIRD, TeamManager.TEAM_A);
            yield return WaitUntil(() => State == GameState.Starting, "the countdown");
            var remaining = typeof(GameManager).GetField("localTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            remaining.SetValue(GameManager.Instance, 100f);
            settings.startCountdown = 500f;

            Teams.RemovePlayer(RIVAL);
            yield return WaitUntil(() => State == GameState.WaitingForPlayers, "the countdown to stop");
            yield return WaitUntil(() => State == GameState.Starting, "the new countdown");

            Assert.That(Teams.GetPlayerTeam(last), Is.EqualTo(TeamManager.TEAM_B));
            Assert.That(Teams.GetPlayerTeam(Host), Is.EqualTo(TeamManager.TEAM_A));
            Assert.That(Teams.GetTeamCount(TeamManager.TEAM_A), Is.EqualTo(othersLeft - 1));
            Assert.That((float)remaining.GetValue(GameManager.Instance), Is.GreaterThan(100f), "the old countdown went on");
        }

        [UnityTest]
        public IEnumerator TeamLeavesWhileWaiting_LastOfTheOthersMovesOver()
        {
            settings.minPlayersToStart = 4;
            Teams.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            Teams.AssignPlayerToTeam(MATE, TeamManager.TEAM_A);
            yield return null;
            yield return null;
            Assert.That(State, Is.EqualTo(GameState.WaitingForPlayers));

            Teams.RemovePlayer(RIVAL);
            yield return WaitUntil(() => Teams.GetPlayerTeam(MATE) == TeamManager.TEAM_B, "the move");
            Assert.That(State, Is.EqualTo(GameState.WaitingForPlayers));

            settings.minPlayersToStart = 2;
            yield return WaitUntil(() => State == GameState.Starting, "the countdown");
        }

        [UnityTest]
        public IEnumerator TeamLeaves_FiveOthersAreSplitThreeToTwo()
        {
            settings.minPlayersToStart = 9;
            Teams.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            foreach (ulong player in new[] { 91ul, 92ul, THIRD, MATE }) Teams.AssignPlayerToTeam(player, TeamManager.TEAM_A);
            yield return null;
            Assert.That(Teams.GetTeamCount(TeamManager.TEAM_A), Is.EqualTo(5), "moved without an empty team");

            Teams.RemovePlayer(RIVAL);
            yield return WaitUntil(() => Teams.GetTeamCount(TeamManager.TEAM_B) > 0, "the move");
            Assert.That(Teams.GetTeamCount(TeamManager.TEAM_A), Is.EqualTo(3));
            Assert.That(Teams.GetPlayerTeam(MATE), Is.EqualTo(TeamManager.TEAM_B));
            Assert.That(Teams.GetPlayerTeam(THIRD), Is.EqualTo(TeamManager.TEAM_B));
            Assert.That(ShownNotice(), Is.EqualTo("The blue team was empty, so 2 players moved there"));
        }

        [UnityTest]
        public IEnumerator MovedPlayer_GetsColourPlaceCameraAndNotice()
        {
            settings.minPlayersToStart = 4;
            var player = NetworkManager.Singleton.LocalClient.PlayerObject;
            var camera = GameObject.Find("DayCamera").transform;
            var blue = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B);

            // The host joins the red team again, after the mate
            Teams.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            Teams.AssignPlayerToTeam(MATE, TeamManager.TEAM_A);
            Teams.AssignPlayerToTeam(Host, TeamManager.TEAM_A);
            yield return null;
            var red = OutfitOf(player);

            Teams.RemovePlayer(RIVAL);
            yield return WaitUntil(() => LocalPlayer.Team == TeamManager.TEAM_B, "the move");
            yield return WaitUntil(() => OutfitOf(player) != red, "the blue outfit");

            var spawnPoints = (Transform[])typeof(PlayerSpawnManager)
                .GetField("teamBSpawnPoints", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(PlayerSpawnManager.Instance);
            yield return WaitUntil(() => spawnPoints.Any(p => Flat(p.position - player.transform.position) < 1f), "the blue side");
            Assert.That(Vector3.Distance(camera.position, blue.DayViewpoint.position), Is.LessThan(0.01f));
            Assert.That(ShownNotice(), Is.EqualTo("The blue team was empty, so you play for it now"));
        }

        [UnityTest]
        public IEnumerator TeamLeavesInTheFirstSecondsOfTheMatch_TheOthersAreSplitAndItStartsAgain()
        {
            StartDayWithARival();
            Player.GetComponent<PlayerInteraction>().CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Dish, ItemIndex = 0 };
            int money = EconomyManager.Instance.GetMoney(TeamManager.TEAM_A);
            var station = Object.FindObjectsByType<CookingStation>(FindObjectsSortMode.None).First(s => s.TeamId == TeamManager.TEAM_A);
            Assert.That(Enumerable.Range(0, RecipeDatabase.Instance.RecipeCount).Any(station.StartCooking));

            Teams.RemovePlayer(RIVAL);
            yield return WaitUntil(() => State == GameState.Starting, "the new countdown");
            Assert.That(Teams.GetPlayerTeam(MATE), Is.EqualTo(TeamManager.TEAM_B));
            Assert.That(station.IsIdle, "the station still cooks");
            Assert.That(Player.GetComponent<PlayerInteraction>().CarriedItem.Value.IsEmpty, "the hands");

            settings.dayPhaseDuration = 500f;
            Timer.SetValue(GameManager.Instance, 0f);
            yield return WaitUntil(() => State == GameState.DayPhase, "the day");
            Assert.That(GameManager.Instance.CurrentRound.Value, Is.EqualTo(1));
            Assert.That((float)Timer.GetValue(GameManager.Instance), Is.GreaterThan(400f), "the day is not a full one");
            Assert.That(EconomyManager.Instance.GetMoney(TeamManager.TEAM_A), Is.EqualTo(money));
        }

        [UnityTest]
        public IEnumerator OnlyRivalLeavesInTheFirstSecondsOfTheMatch_TheOtherPlayerWins()
        {
            Teams.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            GameManager.Instance.DebugForceState(GameState.DayPhase);

            Teams.RemovePlayer(RIVAL);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That(State, Is.EqualTo(GameState.DayPhase));

            typeof(GameManager).GetField("emptyTeamTime", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(GameManager.Instance, Match.emptyTeamTimeout);
            yield return WaitUntil(() => State == GameState.GameOver, "the end of the match");
            Assert.That(GameManager.Instance.Winner.Value, Is.EqualTo(TeamManager.TEAM_A));
        }

        [UnityTest]
        public IEnumerator TeamLeavesAfterTheMatchReallyBegan_NobodyMoves(
            [Values("later that day", "after an order", "in the second round", "at night")] string moment)
        {
            StartDayWithARival();
            if (moment == "later that day")
                Timer.SetValue(GameManager.Instance, settings.dayPhaseDuration - Match.restartWithin - 0.1f);
            if (moment == "in the second round")
                GameManager.Instance.DebugForceState(GameState.RoundEnd);
            settings.nightPhaseDuration = settings.dayPhaseDuration;
            if (moment == "at night")
                GameManager.Instance.DebugForceState(GameState.NightPhase);
            if (moment == "after an order")
            {
                var blue = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B);
                Assert.That(blue.TryCreateOrder(1_000_000, 0, 100f));
                Assert.That(blue.TryCompleteOrder(1_000_000, 0));
            }
            var phase = State;

            Teams.RemovePlayer(RIVAL);
            for (int i = 0; i < 5; i++) yield return null;

            Assert.That(Teams.GetPlayerTeam(MATE), Is.EqualTo(TeamManager.TEAM_A));
            Assert.That(State, Is.EqualTo(phase));
        }

        private static readonly FieldInfo Timer = typeof(GameManager).GetField("localTimer", BindingFlags.Instance | BindingFlags.NonPublic);

        private static MatchSettingsSO Match => AssetDatabase.LoadAssetAtPath<MatchSettingsSO>("Assets/Data/Settings/MatchSettings.asset");

        private static void StartDayWithARival()
        {
            Teams.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            Teams.AssignPlayerToTeam(MATE, TeamManager.TEAM_A);
            GameManager.Instance.DebugForceState(GameState.DayPhase);
        }

        private static Material OutfitOf(NetworkObject player) =>
            player.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;

        private static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;

        private static string ShownNotice() => ((TMP_Text)typeof(NoticeUI)
            .GetField("text", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(NoticeUI.Instance)).text;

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
