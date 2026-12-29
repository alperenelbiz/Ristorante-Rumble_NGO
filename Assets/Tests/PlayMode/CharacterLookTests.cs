#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>What players and customers look like must follow what the game says they do.</summary>
    public class CharacterLookTests
    {
        private DayPhaseSettingsSO settings;
        private PhaseSettingsSO phases;
        private float dayLength;
        private float patience;
        private float eating;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<DayPhaseSettingsSO>("Assets/Data/Settings/DayPhaseSettings.asset");
            phases = AssetDatabase.LoadAssetAtPath<PhaseSettingsSO>("Assets/Data/Settings/PhaseSettings.asset");
            dayLength = phases.dayPhaseDuration;
            patience = settings.customerPatience;
            eating = settings.eatingDuration;
            yield return StartHost("Assets/Scenes/Game.unity");
            GameManager.Instance.DebugForceState(GameState.DayPhase);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            phases.dayPhaseDuration = dayLength;
            settings.customerPatience = patience;
            settings.eatingDuration = eating;
            yield return Stop();
        }

        private static Transform Bone(Component character, string name) =>
            character.GetComponentsInChildren<Transform>().First(t => t.name == name);

        private static Transform[] Plates => Player.GetComponentInChildren<CharacterBody>().GetComponentsInChildren<Transform>()
            .Where(t => t.name.EndsWith("(Clone)")).ToArray();

        private static Transform Plate => Plates.FirstOrDefault();

        private static IEnumerator Carry(CarriedItemType type, int index)
        {
            Player.CarriedItem.Value = new CarriedItemData { ItemType = type, ItemIndex = index };
            yield return new WaitForSeconds(1f);
        }

        [UnityTest]
        public IEnumerator Player_WearsTheColourOfTheTeam(
            [Values(TeamManager.TEAM_A, TeamManager.TEAM_B)] int team)
        {
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, team);
            yield return null;
            yield return null;

            var outfits = Player.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => r.sharedMaterial.name).Distinct();
            Assert.That(outfits, Is.EqualTo(new[] { team == TeamManager.TEAM_A ? "TeamA" : "TeamB" }));
        }

        [UnityTest]
        public IEnumerator CarriedItem_IsHeldLevelInBothHands()
        {
            for (int i = 0; i < RecipeDatabase.Instance.IngredientCount; i++)
            {
                yield return Carry(CarriedItemType.Ingredient, i);
                Assert.That(Plate, Is.Not.Null, RecipeDatabase.Instance.GetIngredient(i).ingredientName);
            }
            for (int i = 0; i < RecipeDatabase.Instance.RecipeCount; i++)
            {
                yield return Carry(CarriedItemType.Dish, i);
                Assert.That(Plate, Is.Not.Null, RecipeDatabase.Instance.GetRecipe(i).recipeName);
            }

            Assert.That(Vector3.Angle(Plate.up, Vector3.up), Is.LessThan(1f), "tilted");
            foreach (string hand in new[] { "LeftHand", "RightHand" })
                Assert.That(Vector3.Distance(Bone(Player, hand).position, Plate.position), Is.LessThan(0.45f), hand);

            Player.CarriedItem.Value = CarriedItemData.Empty;
            yield return new WaitForSeconds(0.6f);
            Assert.That(Plate, Is.Null, "still in the hands");
        }

        [UnityTest]
        public IEnumerator CarriedItem_ChangedInTheMiddleOfAMove_ShowsTheLastOne()
        {
            Player.CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Dish, ItemIndex = 0 };
            yield return new WaitForSeconds(0.1f);
            Player.CarriedItem.Value = CarriedItemData.Empty;
            yield return new WaitForSeconds(0.1f);
            Player.CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Dish, ItemIndex = 1 };
            yield return new WaitForSeconds(1f);

            string model = RecipeDatabase.Instance.GetRecipe(1).model.name;
            Assert.That(Plates.Select(t => t.name), Is.EqualTo(new[] { $"{model}(Clone)" }));
        }

        [UnityTest]
        public IEnumerator CarriedItem_AtTheEndOfTheDay_IsGoneWithoutAMove()
        {
            phases.dayPhaseDuration = 1.5f;
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            yield return Carry(CarriedItemType.Dish, 0);
            Assert.That(Plate, Is.Not.Null, "nothing to clean up");

            yield return WaitUntil(() => GameManager.Instance.CurrentState.Value == GameState.Transition, "the end of the day");
            yield return null;
            Assert.That(Player.CarriedItem.Value.IsEmpty, "the day did not clean up");
            Assert.That(Plate, Is.Null, "still in the hands");

            yield return new WaitForSeconds(0.2f);
            var animator = Player.GetComponentInChildren<Animator>();
            Assert.That(animator.GetCurrentAnimatorStateInfo(animator.GetLayerIndex("Hands")).IsName("Put"), Is.False, "puts down nothing");
        }

        [UnityTest]
        public IEnumerator Customer_SitsOnTheChair_AndWalksAwayWithItsBody()
        {
            settings.eatingDuration = 5f;
            Time.timeScale = 3f;
            yield return WaitUntil(() => RestaurantRegistry.All.Any(r => r.OrderCount > 0), "an order");
            var restaurant = RestaurantRegistry.All.First(r => r.OrderCount > 0);
            var order = restaurant.GetOrder(0);
            var customer = Object.FindObjectsByType<CustomerAgent>(FindObjectsSortMode.None).First(c => c.NetworkObjectId == order.CustomerId);
            var look = customer.GetComponent<CustomerLook>();
            var body = customer.GetComponentInChildren<CharacterBody>();
            var chair = customer.Seat.Chair;
            Vector3 chairHome = chair.position;

            yield return new WaitForSeconds(2.5f);
            Assert.That(look.IsOnChair, "did not sit down");
            Assert.That(Bone(customer, "Hips").position.y, Is.LessThan(0.75f), "sits in the air");
            Assert.That(Vector3.Distance(chair.position, chairHome), Is.GreaterThan(0.1f), "chair not at the table");

            Assert.That(restaurant.TryCompleteOrder(order.CustomerId, order.RecipeIndex));
            yield return new WaitForSeconds(1f);
            string dish = $"{RecipeDatabase.Instance.GetRecipe(order.RecipeIndex).model.name}(Clone)";
            Assert.That(GameObject.Find(dish), Is.Not.Null, "nothing to eat");

            yield return WaitUntil(() => customer.State == CustomerState.Leaving, "the end of the meal");
            yield return new WaitForSeconds(3f);
            Assert.That(look.IsOnChair, Is.False, "still on the chair");
            Assert.That(Vector3.Distance(body.transform.position, customer.transform.position), Is.LessThan(0.1f), "body left behind");
            Assert.That(chair.position, Is.EqualTo(chairHome), "chair not put back");
        }
    }
}
#endif
