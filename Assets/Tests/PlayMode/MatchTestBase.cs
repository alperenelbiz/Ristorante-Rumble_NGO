#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>Plays rounds in the real Game scene without waiting for them: tests end each phase themselves.</summary>
    public abstract class MatchTestBase
    {
        protected const int A = TeamManager.TEAM_A;
        protected const int B = TeamManager.TEAM_B;

        protected MatchSettingsSO match;
        protected DayPhaseSettingsSO day;
        protected readonly List<int> endings = new();

        private readonly Dictionary<ScriptableObject, string> original = new();
        private ulong nextCustomer;

        protected static GameManager Game => GameManager.Instance;
        protected static GameState State => Game.CurrentState.Value;
        protected static int Reputation(int team) => ReputationManager.Instance.GetReputation(team);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            match = Load<MatchSettingsSO>("MatchSettings");
            day = Load<DayPhaseSettingsSO>("DayPhaseSettings");
            day.maxCustomers = 0;
            nextCustomer = 1_000_000;
            endings.Clear();
            GameEvents.OnMatchEnded += endings.Add;

            yield return StartHost("Assets/Scenes/Game.unity");
            Game.DebugForceState(GameState.DayPhase);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameEvents.OnMatchEnded -= endings.Add;
            foreach (var (asset, json) in original)
                JsonUtility.FromJsonOverwrite(json, asset);
            original.Clear();
            yield return Stop();
        }

        private T Load<T>(string name) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>($"Assets/Data/Settings/{name}.asset");
            original[asset] = JsonUtility.ToJson(asset);
            return asset;
        }

        protected static IEnumerator EndPhase()
        {
            var phase = State;
            int round = Game.CurrentRound.Value;
            typeof(GameManager).GetField("localTimer", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(Game, 0f);
            yield return WaitUntil(() => State != phase || Game.CurrentRound.Value != round, $"the end of {phase}");
        }

        /// <summary>From anywhere in a round to the next day, or to the end of the match.</summary>
        protected static IEnumerator EndRound()
        {
            int round = Game.CurrentRound.Value;
            while (State != GameState.GameOver && Game.CurrentRound.Value == round)
                yield return EndPhase();
        }

        protected OrderData Order(int team, float patience = 100f)
        {
            var restaurant = RestaurantRegistry.GetByTeamId(team);
            ulong customer = nextCustomer++;
            Assert.That(restaurant.TryCreateOrder(customer, 0, patience));
            Assert.That(restaurant.TryGetOrder(customer, out var order));
            return order;
        }

        protected void Serve(int team)
        {
            var order = Order(team);
            Assert.That(RestaurantRegistry.GetByTeamId(team).TryCompleteOrder(order.CustomerId, order.RecipeIndex));
        }

        protected static void SetReputation(int team, int reputation)
        {
            var teamA = (NetworkVariable<int>)typeof(ReputationManager)
                .GetField("teamAReputation", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ReputationManager.Instance);
            teamA.Value = team == A ? reputation : 100 - reputation;
        }

        protected void ServeUntil(int team, int reputation)
        {
            while (Reputation(team) < reputation) Serve(team);
        }
    }
}
#endif
