#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class CustomerTests
    {
        private const float FAST = 4f;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            Time.timeScale = FAST;
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static CustomerAgent[] Customers =>
            Object.FindObjectsByType<CustomerAgent>(FindObjectsSortMode.None);

        private static SeatAnchor[] Seats =>
            Object.FindObjectsByType<SeatAnchor>(FindObjectsSortMode.None);

        private static bool SomeoneSitsAt(int team) =>
            RestaurantRegistry.GetByTeamId(team).Seats.Any(seat => !seat.IsFreeServer() &&
                Customers.Any(c => Vector3.Distance(c.transform.position, seat.SitPoint.position) < 0.1f));

        [UnityTest]
        public IEnumerator NobodyComesOutsideTheDay()
        {
            foreach (var state in new[] { GameState.WaitingForPlayers, GameState.NightPhase })
            {
                GameManager.Instance.DebugForceState(state);
                yield return new WaitForSeconds(8f);
                Assert.That(Customers, Is.Empty, state.ToString());
            }
        }

        [UnityTest]
        public IEnumerator DuringTheDay_CustomersSitInBothRestaurants()
        {
            GameManager.Instance.DebugForceState(GameState.DayPhase);

            yield return WaitUntil(() => SomeoneSitsAt(TeamManager.TEAM_A), "a customer at team A");
            yield return WaitUntil(() => SomeoneSitsAt(TeamManager.TEAM_B), "a customer at team B");
        }

        [UnityTest]
        public IEnumerator EndOfDay_FreesEverySeatAndSendsCustomersHome()
        {
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            yield return WaitUntil(() => SomeoneSitsAt(TeamManager.TEAM_A) || SomeoneSitsAt(TeamManager.TEAM_B), "a seated customer");

            GameEvents.DayPhaseCleanup();
            GameManager.Instance.CurrentState.Value = GameState.Transition;

            Assert.That(Seats, Is.Not.Empty.And.All.Matches<SeatAnchor>(seat => seat.IsFreeServer()));
            yield return WaitUntil(() => Customers.Length == 0, "customers to leave");
        }
    }
}
#endif
