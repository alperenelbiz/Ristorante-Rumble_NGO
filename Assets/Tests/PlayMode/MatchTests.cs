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
    /// <summary>Whole matches, one for each way to end.</summary>
    public class MatchTests : MatchTestBase
    {
        private const ulong RIVAL = 99;
        private const ulong RIVAL_MATE = 98;

        private void AssertEnded(int winner, int round)
        {
            Assert.That(State, Is.EqualTo(GameState.GameOver));
            Assert.That(Game.Winner.Value, Is.EqualTo(winner), "winner");
            Assert.That(Game.CurrentRound.Value, Is.EqualTo(round), "round");
            Assert.That(endings, Is.EqualTo(new[] { winner }), "MatchEnded");
        }

        [UnityTest]
        public IEnumerator LastChance_NotUsed_EndsTheMatchAfterOneMoreFullRound([Values(A, B)] int leader)
        {
            yield return EndRound();
            Serve(leader);
            match.reputationToWin = 2 * Reputation(leader) - 50; // the second dish reaches it exactly
            Assert.That(Game.LastChanceTeam.Value, Is.EqualTo(GameManager.NO_TEAM), "too early");
            Serve(leader);
            Assert.That(Game.LastChanceTeam.Value, Is.EqualTo(TeamManager.OtherTeam(leader)));

            yield return EndRound();
            Assert.That(State, Is.EqualTo(GameState.DayPhase), "the rival got no full round");
            yield return EndRound();
            AssertEnded(leader, 3);
        }

        [UnityTest]
        public IEnumerator LastChance_Used_LetsTheMatchGoOnAndStartsAgainLater()
        {
            ServeUntil(A, match.reputationToWin);
            yield return EndRound();
            Serve(B);
            Assert.That(Game.LastChanceTeam.Value, Is.EqualTo(GameManager.NO_TEAM), "the rival is back");

            yield return EndRound();
            Assert.That(State, Is.EqualTo(GameState.DayPhase), "ended although the rival was back");

            ServeUntil(A, match.reputationToWin);
            yield return EndRound();
            Assert.That(State, Is.EqualTo(GameState.DayPhase), "the second last chance was shorter");
            yield return EndRound();
            AssertEnded(A, 4);
        }

        [UnityTest]
        public IEnumerator MaxRounds_MoreReputationWins()
        {
            match.maxRounds = 3;
            EconomyManager.Instance.AddMoney(A, 1000);
            Serve(B);

            yield return EndRound();
            yield return EndRound();
            Assert.That(State, Is.EqualTo(GameState.DayPhase), "ended early");
            yield return EndRound();
            AssertEnded(B, 3);
        }

        [UnityTest]
        public IEnumerator MaxRounds_SameReputation_MoneyWins_AfterCarriedMoneyWentBack()
        {
            match.maxRounds = 1;
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, A);
            EconomyManager.Instance.AddMoney(B, 10);

            yield return EndPhase();
            yield return EndPhase();
            Assert.That(State, Is.EqualTo(GameState.NightPhase));
            MoveTo(RestaurantRegistry.GetByTeamId(B).Vault.position + Vector3.back);
            typeof(PlayerHeist).GetMethod("UseVaultRpc", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(Player.GetComponent<PlayerHeist>(), null);
            Assert.That(EconomyManager.Instance.GetMoney(B), Is.LessThan(EconomyManager.Instance.GetMoney(A)), "nothing stolen");

            yield return EndPhase();
            AssertEnded(B, 1);
        }

        [UnityTest]
        public IEnumerator MaxRounds_AllTheSame_IsADraw()
        {
            match.maxRounds = 2;
            yield return EndRound();
            yield return EndRound();
            AssertEnded(GameManager.NO_TEAM, 2);
        }

        [UnityTest]
        public IEnumerator Leavers_EndTheMatchOnlyWhenTheirTeamStaysEmpty()
        {
            match.emptyTeamTimeout = 0.5f;
            Serve(B);
            TeamManager.Instance.AssignPlayerToTeam(RIVAL, B);
            TeamManager.Instance.AssignPlayerToTeam(RIVAL_MATE, B);

            TeamManager.Instance.RemovePlayer(RIVAL);
            yield return new WaitForSeconds(1f);
            Assert.That(State, Is.EqualTo(GameState.DayPhase), "a team mate was still there");

            match.emptyTeamTimeout = 1000f;
            TeamManager.Instance.RemovePlayer(RIVAL_MATE);
            yield return null;
            Assert.That(State, Is.EqualTo(GameState.DayPhase), "ended at once");
            TeamManager.Instance.AssignPlayerToTeam(RIVAL, B);
            match.emptyTeamTimeout = 0.5f;
            yield return new WaitForSeconds(1f);
            Assert.That(State, Is.EqualTo(GameState.DayPhase), "someone had joined the team");

            TeamManager.Instance.RemovePlayer(RIVAL);
            yield return WaitUntil(() => State == GameState.GameOver, "the end of the match");
            AssertEnded(A, 1);
        }

        [UnityTest]
        public IEnumerator TeamThatNeverHadPlayers_DoesNotEndTheMatch()
        {
            match.emptyTeamTimeout = 0.1f;
            yield return new WaitForSeconds(0.5f);
            Assert.That(State, Is.EqualTo(GameState.DayPhase));
        }

        [UnityTest]
        public IEnumerator AfterTheMatch_TheSessionClosesAndTheMenuKnowsTheResult()
        {
            match.returnDelay = 0.5f;
            var controller = new GameObject("SceneController").AddComponent<SceneController>();
            try
            {
                Serve(B);
                Game.DebugForceState(GameState.GameOver);
                yield return null;
                Assert.That(NetworkManager.Singleton.IsListening, "no time to read the result");

                yield return WaitUntil(() => !NetworkManager.Singleton.IsListening, "the end of the session");
                Assert.That(controller.TakeMenuMessage(), Does.Contain("blue team won"));
            }
            finally
            {
                Object.Destroy(controller.gameObject);
            }
        }
    }
}
#endif
