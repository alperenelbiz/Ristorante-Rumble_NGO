#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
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
            while (Reputation(A) >= match.lastChanceEndsBelow) Serve(B);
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
        public IEnumerator LastChance_ReputationHovers_StartsOnceAndKeepsItsEnd([Values(A, B)] int leader)
        {
            var changes = new List<int>();
            Game.LastChanceTeam.OnValueChanged += (_, team) => changes.Add(team);

            SetReputation(leader, 70);
            foreach (int reputation in new[] { 66, 71, 69, 70, 66 }) SetReputation(leader, reputation);
            yield return EndRound();
            foreach (int reputation in new[] { 71, 66, 70, 65 }) SetReputation(leader, reputation);

            Assert.That(changes, Is.EqualTo(new[] { TeamManager.OtherTeam(leader) }));
            Assert.That(Game.LastChanceRound.Value, Is.EqualTo(2));
            yield return EndRound();
            AssertEnded(leader, 2);
        }

        [UnityTest]
        public IEnumerator LastChance_EndsBelowTheSettingAndNeverAboveTheWinLevel()
        {
            SetReputation(A, 69);
            Assert.That(Game.LastChanceTeam.Value, Is.EqualTo(GameManager.NO_TEAM), "started too early");
            SetReputation(A, 70);
            SetReputation(A, 65);
            Assert.That(Game.LastChanceTeam.Value, Is.EqualTo(B), "ended too early");
            SetReputation(A, 64);
            Assert.That(Game.LastChanceTeam.Value, Is.EqualTo(GameManager.NO_TEAM));

            match.lastChanceEndsBelow = 90;
            Assert.That(match.ReputationToStayAhead, Is.EqualTo(70), "what the HUD names");
            SetReputation(A, 70);
            SetReputation(A, 71);
            Assert.That(Game.LastChanceTeam.Value, Is.EqualTo(B), "a level above the win level");
            SetReputation(A, 69);
            Assert.That(Game.LastChanceTeam.Value, Is.EqualTo(GameManager.NO_TEAM));

            SetReputation(A, 70);
            SetReputation(A, 30);
            Assert.That(Game.LastChanceTeam.Value, Is.EqualTo(A), "the other team took the lead");
            yield break;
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
            var heist = Player.GetComponent<PlayerHeist>();
            StartStealing(heist);
            yield return WaitUntil(() => heist.CarriedMoney.Value > 0, "the stolen money");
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
        public IEnumerator NextMatch_StartsLikeTheFirst()
        {
            var restaurant = RestaurantRegistry.GetByTeamId(A);
            string first = Snapshot();
            ServeUntil(A, match.reputationToWin);
            EconomyManager.Instance.AddMoney(B, 500);
            StockManager.Instance.Add(A, 0, 7);
            ShopManager.Instance.TryBuy(B, RecipeDatabase.Instance.IngredientCount);
            Order(B);
            yield return EndRound();
            Assert.That(Snapshot(), Is.Not.EqualTo(first), "nothing happened in the first match");
            Game.DebugForceState(GameState.GameOver);

            yield return Stop();
            yield return StartHost("Assets/Scenes/Game.unity");
            Assert.That(State, Is.EqualTo(GameState.WaitingForPlayers));
            Game.DebugForceState(GameState.DayPhase);

            Assert.That(restaurant == null, "the old restaurant is still there");
            Assert.That(Snapshot(), Is.EqualTo(first));
        }

        private static string Snapshot()
        {
            var text = new System.Text.StringBuilder(
                $"round {Game.CurrentRound.Value}, last chance {Game.LastChanceTeam.Value}, winner {Game.Winner.Value}, restaurants {RestaurantRegistry.All.Count}");
            foreach (int team in new[] { A, B })
            {
                text.Append($" | reputation {Reputation(team)}, money {EconomyManager.Instance.GetMoney(team)}, earned {EconomyManager.Instance.GetEarnedByDay(team)}, stock");
                for (int i = 0; i < RecipeDatabase.Instance.IngredientCount; i++)
                    text.Append($" {StockManager.Instance.GetStock(team, i)}");
                text.Append($", boosts {ShopManager.Instance.IsBought(team, NightBoost.ExtraHealth)} {ShopManager.Instance.IsBought(team, NightBoost.FastShoes)}");
            }
            return text.ToString();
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
