#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>
    /// Plays the kitchen loop in the real Game scene, through the same steps as a player.
    /// </summary>
    public class GameSceneTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            GameManager.Instance.DebugForceState(GameState.DayPhase);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        [UnityTest]
        public IEnumerator Host_GetsATeamAndAPlayer()
        {
            Assert.That(TeamManager.Instance.GetPlayerTeam(NetworkManager.ServerClientId), Is.EqualTo(TeamManager.TEAM_A));
            Assert.That(Player.IsSpawned);
            yield break;
        }

        [UnityTest]
        public IEnumerator KitchenLoop_CookedDishReachesTheCounter(
            [Values(TeamManager.TEAM_A, TeamManager.TEAM_B)] int team, [Values] bool carry)
        {
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, team);
            var restaurant = RestaurantRegistry.GetByTeamId(team);
            SetCarrying(carry);
            Time.timeScale = 4f;

            foreach (var station in restaurant.CookingStations)
            {
                int dishes = restaurant.ServingCounter.GetDishCount();

                yield return Interact(station);
                var button = RecipeSelectUI.Instance.GetComponentInChildren<UnityEngine.UI.Button>();
                Assert.That(button, Is.Not.Null, $"{station.name}: recipe panel did not open");
                button.onClick.Invoke();
                if (carry)
                {
                    var recipe = RecipeDatabase.Instance.GetRecipe(station.StationState.Value.RecipeIndex);
                    foreach (var ingredient in recipe.EachIngredient())
                    {
                        int index = RecipeDatabase.Instance.GetIngredientIndex(ingredient);
                        yield return Interact(System.Array.Find(restaurant.IngredientSources, box => box.IngredientIndex == index));
                        yield return Interact(station);
                    }
                }
                Assert.That(station.IsCooking, $"{station.name} is not cooking");

                yield return WaitUntil(() => !station.IsCooking, "the dish");
                yield return null;
                Assert.That(station.IsDone, $"{station.name} is {station.StationState.Value.Status}");

                yield return Interact(station);
                Assert.That(Player.CarriedItem.Value.ItemType, Is.EqualTo(CarriedItemType.Dish));

                yield return Interact(restaurant.ServingCounter);
                Assert.That(restaurant.ServingCounter.GetDishCount(), Is.EqualTo(dishes + 1));
                Assert.That(!Player.IsCarrying);
            }
        }

        private static IEnumerator Interact(Component target)
        {
            MoveTo(target.transform.position + Vector3.back);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Send("TryInteract");
            yield return null;
        }
    }
}
#endif
