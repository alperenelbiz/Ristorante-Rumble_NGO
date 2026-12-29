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
    /// <summary>
    /// A client that joins while a list changes gets the full list and then the same change again, so its copy has
    /// extra entries at the end. These tests put them there by hand. Orders: see OrderTests.
    /// </summary>
    public class JoinMidChangeTests
    {
        private const ulong RIVAL = 99;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static NetworkList<T> Synced<T>(Object owner, string field) where T : unmanaged, System.IEquatable<T> =>
            (NetworkList<T>)owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);

        [UnityTest]
        public IEnumerator Player_CountsOnceAndLeavesNoGhost()
        {
            var teams = TeamManager.Instance;
            teams.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            Synced<ulong>(teams, "teamBPlayers").Add(RIVAL);
            Assert.That(teams.GetTeamCount(TeamManager.TEAM_B), Is.EqualTo(1), "counted twice");

            teams.RemovePlayer(RIVAL);
            Assert.That(teams.GetPlayerTeam(RIVAL), Is.EqualTo(-1), "ghost");
            Assert.That(teams.GetTeamCount(TeamManager.TEAM_B), Is.Zero);
            yield break;
        }

        [UnityTest]
        public IEnumerator Dish_ShowsOnceAndLeavesNoGhost()
        {
            var counter = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A).ServingCounter;
            counter.AddDish(0);
            Synced<int>(counter, "platedDishes").Add(0);
            Assert.That(counter.GetDishCount(), Is.EqualTo(1), "shown twice");

            Assert.That(counter.RemoveDish(0));
            Assert.That(counter.HasDish(0), Is.False, "ghost");
            Assert.That(counter.GetDishCount(), Is.Zero);
            yield break;
        }

        [UnityTest]
        public IEnumerator Counter_KeepsTheOldestDishFirstAndItsLimit()
        {
            var counter = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A).ServingCounter;
            Assert.That(counter.AddDish(0) && counter.AddDish(1) && counter.AddDish(1));
            Assert.That(counter.AddDish(0), Is.False, "a fourth dish");

            foreach (int expected in new[] { 0, 1, 1 })
            {
                Assert.That(counter.TryTakeDish(out int dish));
                Assert.That(dish, Is.EqualTo(expected));
            }
            Assert.That(counter.TryTakeDish(out _), Is.False);
            yield break;
        }

        [UnityTest]
        public IEnumerator Stock_IgnoresExtraEntries()
        {
            var manager = StockManager.Instance;
            int team = -1;
            void OnStock(int changedTeam, int ingredient, int amount) => team = Mathf.Max(team, changedTeam);
            int before = manager.GetStock(TeamManager.TEAM_B, 0);

            GameEvents.OnStockChanged += OnStock;
            var stock = Synced<int>(manager, "stock");
            for (int i = 0, count = stock.Count; i < count; i++) stock.Add(77);
            manager.Add(TeamManager.TEAM_B, 0, 2);
            GameEvents.OnStockChanged -= OnStock;

            Assert.That(manager.GetStock(TeamManager.TEAM_B, 0), Is.EqualTo(before + 2));
            Assert.That(team, Is.EqualTo(TeamManager.TEAM_B), "announced a team that does not exist");
            yield break;
        }
    }
}
#endif
