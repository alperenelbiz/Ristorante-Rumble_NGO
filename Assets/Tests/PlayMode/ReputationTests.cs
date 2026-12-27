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
    public class ReputationTests : MatchTestBase
    {
        private const ulong MATE = 98;
        private const ulong RIVAL = 99;
        private const ulong NOBODY = ulong.MaxValue;

        private static int Dish => Mathf.RoundToInt(RecipeDatabase.Instance.GetRecipe(0).reputationGain * 100f);

        private static void AssertTeamA(int expected, string when)
        {
            Assert.That(Reputation(A), Is.EqualTo(expected), $"team A {when}");
            Assert.That(Reputation(B), Is.EqualTo(100 - expected), $"team B {when}");
        }

        [UnityTest]
        public IEnumerator Orders_MoveReputationBetweenTheTeams()
        {
            int shownA = -1, shownB = -1;
            void Show(int a, int b) => (shownA, shownB) = (a, b);
            GameEvents.OnReputationChanged += Show;
            try
            {
                AssertTeamA(50, "at the start");
                Assert.That(Dish, Is.GreaterThan(0), "the recipe gives nothing");

                Serve(A);
                AssertTeamA(50 + Dish, "after serving");
                Assert.That((shownA, shownB), Is.EqualTo((50 + Dish, 50 - Dish)), "event");
                Serve(B);
                AssertTeamA(50, "after the rival served too");

                var lost = Order(A, 0f);
                RestaurantRegistry.GetByTeamId(A).TryCancelOrder(lost.CustomerId);
                AssertTeamA(50 - match.lostCustomerPenalty, "after a customer ran out of patience");

                var closed = Order(A);
                RestaurantRegistry.GetByTeamId(A).TryCancelOrder(closed.CustomerId);
                AssertTeamA(50 - match.lostCustomerPenalty, "after closing time sent a customer home");
            }
            finally
            {
                GameEvents.OnReputationChanged -= Show;
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator Kills_HelpTheKillerAndHurtTheVictim()
        {
            match.killGain = 3;
            match.deathPenalty = 2;
            ulong me = NetworkManager.ServerClientId;
            TeamManager.Instance.AssignPlayerToTeam(me, A);
            TeamManager.Instance.AssignPlayerToTeam(MATE, A);
            TeamManager.Instance.AssignPlayerToTeam(RIVAL, B);

            GameEvents.PlayerKilled(RIVAL, me);
            AssertTeamA(55, "after killing a rival");
            GameEvents.PlayerKilled(me, RIVAL);
            AssertTeamA(50, "after being killed by a rival");
            GameEvents.PlayerKilled(me, NOBODY);
            AssertTeamA(48, "after an accident");
            GameEvents.PlayerKilled(me, MATE);
            AssertTeamA(46, "after being killed by a team mate");
            GameEvents.PlayerKilled(12345, me);
            AssertTeamA(46, "after killing someone who has left");
            yield break;
        }

        [UnityTest]
        public IEnumerator Reputation_StaysBetweenZeroAndAHundred_AndStopsWithTheMatch()
        {
            ServeUntil(A, 100);
            Serve(A);
            AssertTeamA(100, "at the limit");

            Game.DebugForceState(GameState.GameOver);
            Serve(B);
            AssertTeamA(100, "after the match");
            yield break;
        }

        [UnityTest]
        public IEnumerator Customers_PreferTheRestaurantWithMoreReputation_AsMuchAsTheSettingSays()
        {
            ServeUntil(A, 90);

            day.maxCustomers = 1;
            CustomerAgent customer = null;
            yield return WaitUntil(() => (customer = Object.FindFirstObjectByType<CustomerAgent>()) != null, "a customer");

            var pick = typeof(CustomerAgent).GetMethod("TryPickRestaurantWithFreeSeat", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (float pull in new[] { 1f, 0.5f, 0f })
            {
                day.reputationPull = pull;
                float expected = Mathf.Lerp(0.5f, Reputation(A) / 100f, pull);
                Random.InitState(1);
                const int TRIES = 1000;
                int choseA = 0;
                for (int i = 0; i < TRIES; i++)
                {
                    var args = new object[] { null, null };
                    Assert.That(pick.Invoke(customer, args), Is.True, "no free seat");
                    if (((Restaurant)args[0]).TeamId == A) choseA++;
                    ((SeatAnchor)args[1]).ReleaseServer(customer.NetworkObjectId);
                }
                Assert.That(choseA / (float)TRIES, Is.EqualTo(expected).Within(0.05f), $"pull {pull}");
            }
        }
    }
}
#endif
