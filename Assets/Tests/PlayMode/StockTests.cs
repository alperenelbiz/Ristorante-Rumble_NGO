#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>The stock itself, and cooking straight from it with carryIngredients off. CarryTests has the rest.</summary>
    public class StockTests
    {
        private const int OWN = TeamManager.TEAM_A;
        private const int RIVAL = TeamManager.TEAM_B;

        private Restaurant own;
        private CookingStation oven;
        private CookingStation grill;
        private int pizza;
        private int burger;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, OWN);
            SetCarrying(false);
            own = RestaurantRegistry.GetByTeamId(OWN);
            oven = own.CookingStations.First(s => s.StationType == CookingStationType.Oven);
            grill = own.CookingStations.First(s => s.StationType == CookingStationType.Grill);
            pizza = RecipeFor(oven);
            burger = RecipeFor(grill);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static int IngredientCount => RecipeDatabase.Instance.IngredientCount;

        private static int RecipeFor(CookingStation station) =>
            Enumerable.Range(0, RecipeDatabase.Instance.RecipeCount).First(i =>
                RecipeDatabase.Instance.GetRecipe(i).requiredStation == station.StationType);

        private static int[] StockOf(int team) =>
            Enumerable.Range(0, IngredientCount).Select(i => StockManager.Instance.GetStock(team, i)).ToArray();

        private static int[] Needs(int recipe) =>
            Enumerable.Range(0, IngredientCount).Select(i => RecipeDatabase.Instance.GetRecipe(recipe).requiredIngredients
                .Where(part => part.ingredient == RecipeDatabase.Instance.GetIngredient(i)).Sum(part => part.amount)).ToArray();

        private static void SetStock(int team, params int[] amounts)
        {
            var stock = (NetworkList<int>)typeof(StockManager)
                .GetField("stock", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(StockManager.Instance);
            for (int i = 0; i < amounts.Length; i++)
                stock[team * IngredientCount + i] = amounts[i];
        }

        private static void Cook(CookingStation station, int recipe)
        {
            MoveTo(station.transform.position + Vector3.back);
            Send("StartCookingRpc", station.NetworkObjectId, recipe);
        }

        [UnityTest]
        public IEnumerator Cooking_TakesExactlyTheRecipeFromTheOwnStock()
        {
            int[] before = StockOf(OWN), rivalBefore = StockOf(RIVAL);

            Cook(oven, pizza);
            Assert.That(oven.IsCooking);
            Assert.That(StockOf(OWN), Is.EqualTo(before.Zip(Needs(pizza), (have, need) => have - need)), "after the pizza");

            Cook(grill, burger);
            Assert.That(StockOf(OWN), Is.EqualTo(before
                .Zip(Needs(pizza), (have, need) => have - need)
                .Zip(Needs(burger), (have, need) => have - need)), "after the burger");
            Assert.That(StockOf(RIVAL), Is.EqualTo(rivalBefore), "rival");
            yield break;
        }

        [UnityTest]
        public IEnumerator Cooking_WithOneIngredientMissing_TakesNothingAndTellsThePlayer()
        {
            for (int missing = 0; missing < IngredientCount; missing++)
            {
                if (Needs(pizza)[missing] == 0) continue;

                SetStock(OWN, Enumerable.Range(0, IngredientCount).Select(i => i == missing ? 0 : 5).ToArray());
                int[] before = StockOf(OWN);

                Cook(oven, pizza);

                Assert.That(oven.IsIdle, $"cooked without ingredient {missing}");
                Assert.That(StockOf(OWN), Is.EqualTo(before));
                Assert.That(NoticeUI.Instance.GetComponentsInChildren<TMP_Text>().Select(t => t.text),
                    Has.Some.EqualTo("Not enough ingredients for Pizza"));
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator Cooking_TheLastDoughOnlyStartsOneStation()
        {
            SetStock(OWN, Enumerable.Repeat(1, IngredientCount).ToArray());

            Cook(oven, pizza);
            Cook(grill, burger);

            Assert.That(oven.IsCooking && grill.IsIdle);
            Assert.That(StockOf(OWN), Is.EqualTo(Needs(pizza).Select(need => 1 - need)));
            yield break;
        }

        [UnityTest]
        public IEnumerator RecipePanel_ShowsWhatIsMissingAndFollowsTheStock()
        {
            SetStock(OWN, new int[IngredientCount]);
            MoveTo(oven.transform.position + Vector3.back);
            RecipeSelectUI.Instance.Open(oven, Player);

            var button = RecipeSelectUI.Instance.GetComponentInChildren<Button>();
            var label = button.GetComponentInChildren<TMP_Text>();
            Assert.That(!button.interactable);
            Assert.That(label.text, Does.Contain("Missing").And.Contain("Dough").And.Contain("Tomato").And.Contain("Cheese").And.Not.Contain("Meat"));

            SetStock(OWN, Enumerable.Repeat(1, IngredientCount).ToArray());
            Assert.That(button.interactable);
            Assert.That(label.text, Does.Not.Contain("Missing"));
            yield break;
        }

        [UnityTest]
        public IEnumerator IngredientBoxes_ShowTheStockOfTheirTeam()
        {
            SetStock(OWN, 11, 12, 13, 14);
            SetStock(RIVAL, 21, 22, 23, 24);

            foreach (var restaurant in RestaurantRegistry.All)
                foreach (var source in restaurant.IngredientSources)
                    Assert.That(source.GetComponentInChildren<TMP_Text>().text,
                        Does.EndWith($" x{StockManager.Instance.GetStock(restaurant.TeamId, source.IngredientIndex)}"), source.name);
            yield break;
        }

        [UnityTest]
        public IEnumerator Morning_FillsUpToTheMinimumButTakesNothingAway()
        {
            SetStock(OWN, 0, 1, 50, 50);
            GameManager.Instance.DebugForceState(GameState.NightPhase);
            Assert.That(StockOf(OWN).Take(2), Is.EqualTo(new[] { 0, 1 }), "at night");

            GameManager.Instance.DebugForceState(GameState.RoundEnd); // starts the next day

            int[] morning = StockOf(OWN);
            Assert.That(morning[0], Is.Positive.And.EqualTo(morning[1]));
            Assert.That(morning.Skip(2), Is.All.EqualTo(50));
            yield break;
        }

        [UnityTest]
        public IEnumerator ATeamWithNothingCanEarnAgainTheNextDay()
        {
            var economy = EconomyManager.Instance;
            economy.SpendMoney(OWN, economy.GetMoney(OWN));
            SetStock(OWN, new int[IngredientCount]);
            GameManager.Instance.DebugForceState(GameState.NightPhase);
            GameManager.Instance.DebugForceState(GameState.RoundEnd);
            int[] morning = StockOf(OWN);

            for (int recipe = 0; recipe < RecipeDatabase.Instance.RecipeCount; recipe++)
            {
                SetStock(OWN, morning);
                Assert.That(StockManager.Instance.TryUse(OWN, RecipeDatabase.Instance.GetRecipe(recipe)), $"recipe {recipe}");
            }

            // One sold dish pays for everything another dish of some kind needs
            Assert.That(Enumerable.Range(0, RecipeDatabase.Instance.RecipeCount).Any(recipe =>
                Enumerable.Range(0, IngredientCount).Where(i => Needs(recipe)[i] > 0).Sum(ShopManager.Instance.GetPrice)
                <= RecipeDatabase.Instance.GetRecipe(recipe).sellPrice));
            yield break;
        }
    }
}
#endif
