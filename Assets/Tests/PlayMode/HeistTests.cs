#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class HeistTests
    {
        private const int START = 200;
        private const int LOOT = 40; // a fifth of the start money

        private Restaurant own;
        private Restaurant rival;
        private PlayerHeist thief;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, TeamManager.TEAM_A);
            own = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A);
            rival = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B);
            thief = Player.GetComponent<PlayerHeist>();
            GameManager.Instance.DebugForceState(GameState.NightPhase);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private void UseVaultOf(Restaurant restaurant)
        {
            MoveTo(restaurant.Vault.position + Vector3.back);
            PressE();
        }

        private void PressE() => typeof(PlayerHeist)
            .GetMethod("UseVaultRpc", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(thief, null);

        private static void AssertMoney(int teamA, int teamB, int carried, string when)
        {
            Assert.That(EconomyManager.Instance.GetMoney(TeamManager.TEAM_A), Is.EqualTo(teamA), $"team A {when}");
            Assert.That(EconomyManager.Instance.GetMoney(TeamManager.TEAM_B), Is.EqualTo(teamB), $"team B {when}");
            Assert.That(Player.GetComponent<PlayerHeist>().CarriedMoney.Value, Is.EqualTo(carried), $"carried {when}");
        }

        [UnityTest]
        public IEnumerator Heist_MovesMoneyFromTheRivalToTheOwnVault()
        {
            var bag = thief.transform.Find("MoneyBag").gameObject;
            Assert.That(!bag.activeSelf, "bag before");

            UseVaultOf(rival);
            AssertMoney(START, START - LOOT, LOOT, "after taking");
            Assert.That(bag.activeSelf, "bag while carrying");

            PressE();
            AssertMoney(START, START - LOOT, LOOT, "after pressing again with full hands");

            UseVaultOf(own);
            AssertMoney(START + LOOT, START - LOOT, 0, "after putting in");
            Assert.That(!bag.activeSelf, "bag after");
            yield break;
        }

        [UnityTest]
        public IEnumerator Heist_OnlyWorksAtNightNextToAVault()
        {
            MoveTo(Vector3.zero);
            PressE();
            AssertMoney(START, START, 0, "far away");

            UseVaultOf(own);
            AssertMoney(START, START, 0, "own vault with empty hands");

            GameManager.Instance.DebugForceState(GameState.DayPhase);
            UseVaultOf(rival);
            AssertMoney(START, START, 0, "by day");
            yield break;
        }

        [UnityTest]
        public IEnumerator Heist_MoneyStillOnTheWayGoesBackWhenTheNightEnds()
        {
            UseVaultOf(rival);
            GameManager.Instance.DebugForceState(GameState.RoundEnd);
            AssertMoney(START, START, 0, "after the night");
            yield break;
        }

        [UnityTest]
        public IEnumerator Heist_MoneyOfAPlayerWhoLeavesGoesBack()
        {
            UseVaultOf(rival);
            thief.NetworkObject.Despawn(false);
            Assert.That(EconomyManager.Instance.GetMoney(TeamManager.TEAM_B), Is.EqualTo(START));
            yield break;
        }
    }
}
#endif
