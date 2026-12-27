#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>The restaurant must show what the game knows: dishes on the counter, and day or night.</summary>
    public class RestaurantLookTests
    {
        private static ServingCounter Counter => RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A).ServingCounter;

        private static string[] DishesOn(ServingCounter counter) =>
            counter.GetComponentsInChildren<Transform>().Where(t => t.name.EndsWith("(Clone)")).Select(t => t.name).ToArray();

        private static string ModelName(int recipe) => $"{RecipeDatabase.Instance.GetRecipe(recipe).model.name}(Clone)";

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            GameManager.Instance.DebugForceState(GameState.DayPhase);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        [UnityTest]
        public IEnumerator Counter_ShowsEveryDishInItsOwnPlace()
        {
            var settings = AssetDatabase.LoadAssetAtPath<DayPhaseSettingsSO>("Assets/Data/Settings/DayPhaseSettings.asset");
            for (int i = 0; i < settings.maxDishesOnCounter; i++)
                Assert.That(Counter.AddDish(i % 2));
            yield return WaitUntil(() => DishesOn(Counter).Length == settings.maxDishesOnCounter, "all dishes");

            var places = Counter.GetComponentsInChildren<Transform>().Where(t => t.name.EndsWith("(Clone)")).Select(t => t.position).ToArray();
            for (int i = 0; i < places.Length; i++)
            {
                Assert.That(places[i].y, Is.EqualTo(0.87f).Within(0.001f), "not on the counter top");
                for (int j = 0; j < i; j++)
                    Assert.That(Vector3.Distance(places[i], places[j]), Is.GreaterThan(0.5f), "plates inside each other");
            }
        }

        [UnityTest]
        public IEnumerator Labels_AreThereByDayAndNotBelowABusyStation()
        {
            var labels = Object.FindObjectsByType<FloorLabel>(FindObjectsSortMode.None);
            var places = RestaurantRegistry.All.SelectMany(r => r.CookingStations.Cast<Component>()
                .Concat(r.IngredientSources).Append(r.ServingCounter).Append(r.Vault));
            foreach (var place in places)
                Assert.That(place.GetComponentInChildren<FloorLabel>(), Is.Not.Null, place.name);

            var oven = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A).CookingStations[0];
            string[] Hidden() => labels.Where(l => !l.GetComponent<Canvas>().enabled).Select(l => l.transform.parent.name).ToArray();
            yield return null;
            Assert.That(Hidden(), Is.Empty);

            oven.StartCooking(RecipeDatabase.Instance.GetRecipe(0).requiredStation == oven.StationType ? 0 : 1);
            yield return null;
            Assert.That(Hidden(), Is.EqualTo(new[] { oven.name }));

            GameManager.Instance.DebugForceState(GameState.NightPhase);
            yield return null;
            Assert.That(Hidden().Length, Is.EqualTo(labels.Length), "at night");
        }

        [UnityTest]
        public IEnumerator Counter_WithoutATakenDish_KeepsTheOther()
        {
            Counter.AddDish(0);
            Counter.AddDish(1);
            yield return WaitUntil(() => DishesOn(Counter).Length == 2, "two dishes");
            var burger = Counter.GetComponentsInChildren<Transform>().First(t => t.name == ModelName(1));
            Vector3 place = burger.position;

            Assert.That(Counter.RemoveDish(0));
            yield return null;
            Assert.That(DishesOn(Counter), Is.EqualTo(new[] { ModelName(1) }));
            Assert.That(burger.position, Is.EqualTo(place), "the dish that stays moved");

            Counter.ClearAll();
            yield return null;
            Assert.That(DishesOn(Counter), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Scene_HasAMaterialAndAMeshForEverythingItShows()
        {
            var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(renderers, Is.Not.Empty);
            var broken = renderers
                .Where(r => r.sharedMaterials.Any(m => m == null) || (r.TryGetComponent(out MeshFilter filter) && filter.sharedMesh == null))
                .Select(r => $"{r.transform.root.name}/{r.name}");
            Assert.That(broken, Is.Empty);
            yield break;
        }

        [UnityTest]
        public IEnumerator Night_TurnsTheLampsOn_AndDayTurnsThemOff()
        {
            var lamps = Object.FindObjectsByType<NightLamp>(FindObjectsSortMode.None).Select(l => l.GetComponent<Light>()).ToArray();
            Assert.That(lamps, Is.Not.Empty);
            yield return null;
            Assert.That(lamps.Any(l => l.enabled), Is.False, "lamps burn by day");

            Time.timeScale = 4f;
            GameManager.Instance.DebugForceState(GameState.NightPhase);
            yield return WaitUntil(() => LightingManager.NightAmount >= 1f, "the night");
            yield return null;
            Assert.That(lamps.All(l => l.enabled && l.intensity > 0f), "a lamp is off at night");

            GameManager.Instance.DebugForceState(GameState.DayPhase);
            yield return WaitUntil(() => LightingManager.NightAmount <= 0f, "the day");
            yield return null;
            Assert.That(lamps.Any(l => l.enabled), Is.False, "lamps still burn");
        }
    }
}
#endif
