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
    public class HintTests
    {
        private const int PIZZA = 0;

        private HintsUI hints;
        private Restaurant own;
        private Restaurant rival;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");

            Object.FindFirstObjectByType<CustomerSpawner>().StopAllCoroutines();
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, TeamManager.TEAM_A);
            own = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A);
            rival = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B);
            hints = Object.FindFirstObjectByType<HintsUI>();
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            yield return Frames();
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static IEnumerator Frames()
        {
            for (int i = 0; i < 3; i++) yield return null;
        }

        private static void ChooseRecipe(CookingStation station, Vector3 from)
        {
            MoveTo(from);
            RecipeSelectUI.Instance.Open(station, Player);
            typeof(RecipeSelectUI).GetMethod("OnRecipeSelected", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(RecipeSelectUI.Instance, new object[] { PIZZA });
        }

        private NetworkObject SpawnCustomer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Customer/Customer.prefab");
            var customer = Object.Instantiate(prefab, own.transform.position + new Vector3(3f, 0f, 6f), Quaternion.identity).GetComponent<NetworkObject>();
            customer.Spawn();
            customer.GetComponent<CustomerAgent>().StopAllCoroutines();
            return customer;
        }

        [UnityTest]
        public IEnumerator CookHint_FloatsAboveTheWholeStation()
        {
            own.TryCreateOrder(SpawnCustomer().NetworkObjectId, PIZZA, 60f);
            Object.FindFirstObjectByType<BannerView>().Hide();
            yield return Frames();
            Assert.That(hints.Shown, Is.EqualTo(HintId.Cook));

            var station = own.CookingStations.OrderBy(s => Vector3.Distance(s.transform.position, Player.transform.position)).First();
            var hint = (RectTransform)hints.transform.Find("Hint");
            Assert.That(hint.gameObject.activeInHierarchy);
            Bounds body = station.GetComponentsInChildren<MeshRenderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            Vector3 back = Camera.main.WorldToScreenPoint(new Vector3(body.center.x, body.max.y, body.max.z));
            Assert.That(ScreenRect(hint).yMin, Is.GreaterThan(back.y));
            Assert.That(ScreenRect(hint).center.x, Is.EqualTo(back.x).Within(Screen.width * 0.03f), "not over its neighbour");
        }

        [UnityTest]
        public IEnumerator Day_LeadsFromTheStationToTheCustomerAndThenStaysQuiet()
        {
            Assert.That(hints.Shown, Is.Null, "nobody has ordered");

            var customer = SpawnCustomer();
            own.TryCreateOrder(customer.NetworkObjectId, PIZZA, 60f);
            yield return Frames();
            Assert.That(hints.Shown, Is.EqualTo(HintId.Cook));

            // A team mate cooks: this player has still not learned it
            var oven = System.Array.Find(own.CookingStations, s => s.StationType == RecipeDatabase.Instance.GetRecipe(PIZZA).requiredStation);
            oven.StartCooking(PIZZA);
            yield return Frames();
            Assert.That(!GameSettings.IsHintDone(HintId.Cook), "a team mate cooked");
            oven.ClearStation();

            // The server refuses from here, and then the team mate uses the same station
            ChooseRecipe(oven, oven.transform.position + Vector3.back * 20f);
            Assert.That(oven.IsIdle, "out of reach");
            oven.StartCooking(PIZZA);
            yield return Frames();
            Assert.That(!GameSettings.IsHintDone(HintId.Cook), "a team mate was first");
            oven.ClearStation();

            MoveTo(oven.transform.position + Vector3.back);
            RecipeSelectUI.Instance.Open(oven, Player);
            yield return Frames();
            Assert.That(hints.Shown, Is.Null, "recipe list open");
            ChooseRecipe(oven, oven.transform.position + Vector3.back);
            yield return Frames();
            Assert.That(GameSettings.IsHintDone(HintId.Cook), "cooked");

            oven.enabled = false; // or it would burn at once
            oven.StationState.Value = new CookingStationData { StationId = oven.StationId, RecipeIndex = PIZZA, Status = CookingStatus.Done };
            yield return Frames();
            Assert.That(hints.Shown, Is.EqualTo(HintId.TakeDish));

            Player.CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Dish, ItemIndex = PIZZA };
            yield return Frames();
            Assert.That(GameSettings.IsHintDone(HintId.TakeDish), "took");
            Assert.That(hints.Shown, Is.EqualTo(HintId.Serve));

            // On the counter is not served
            Player.CarriedItem.Value = CarriedItemData.Empty;
            yield return Frames();
            Assert.That(!GameSettings.IsHintDone(HintId.Serve), "put away");

            yield return new WaitForSecondsRealtime(0.4f);
            Player.CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Dish, ItemIndex = PIZZA };
            yield return Frames();
            MoveTo(customer.transform.position + Vector3.back);
            Send("ServeCustomerRpc", customer.NetworkObjectId);
            yield return Frames();
            Assert.That(GameSettings.IsHintDone(HintId.Serve), "served");

            own.TryCreateOrder(customer.NetworkObjectId, PIZZA, 60f);
            yield return Frames();
            Assert.That(hints.Shown, Is.Null, "everything is known");

            GameSettings.ResetHints();
            yield return Frames();
            Assert.That(hints.Shown, Is.Not.Null, "after a reset");
        }

        [UnityTest]
        public IEnumerator Ingredients_LeadFromTheBoxToTheStation()
        {
            SetCarrying(true);
            var recipe = RecipeDatabase.Instance.GetRecipe(PIZZA);
            var oven = System.Array.Find(own.CookingStations, s => s.StationType == recipe.requiredStation);
            int dough = RecipeDatabase.Instance.GetIngredientIndex(recipe.requiredIngredients[0].ingredient);
            var box = System.Array.Find(own.IngredientSources, s => s.IngredientIndex == dough);
            oven.ChooseRecipe(PIZZA);
            yield return Frames();
            Assert.That(hints.Shown, Is.EqualTo(HintId.FetchIngredient));

            MoveTo(box.transform.position + Vector3.back);
            Send("PickUpIngredientRpc", dough);
            yield return Frames();
            Assert.That(hints.Shown, Is.EqualTo(HintId.BringIngredient));

            Send("ReturnIngredientRpc", dough);
            yield return Frames();
            Assert.That(!GameSettings.IsHintDone(HintId.BringIngredient), "back in the box");

            yield return new WaitForSecondsRealtime(0.4f);
            Send("PickUpIngredientRpc", dough);
            yield return Frames();
            MoveTo(oven.transform.position + Vector3.back);
            Send("DeliverIngredientRpc", oven.NetworkObjectId);
            yield return Frames();
            Assert.That(GameSettings.IsHintDone(HintId.BringIngredient) && GameSettings.IsHintDone(HintId.Cook), "brought");
        }

        [UnityTest]
        public IEnumerator Night_LeadsToTheRivalsVaultAndBack()
        {
            var thief = Player.GetComponent<PlayerHeist>();
            GameManager.Instance.DebugForceState(GameState.NightPhase);
            yield return Frames();
            Assert.That(hints.Shown, Is.EqualTo(HintId.Steal));

            var health = Player.GetComponent<PlayerHealth>();
            health.TakeDamage(health.MaxHealth, ulong.MaxValue);
            yield return Frames();
            Assert.That(hints.Shown, Is.Null, "dead");
            health.Health.Value = health.MaxHealth;
            yield return Frames();
            Assert.That(hints.Shown, Is.EqualTo(HintId.Steal), "alive again");

            thief.CarriedMoney.Value = 40;
            yield return Frames();
            Assert.That(hints.Shown, Is.EqualTo(HintId.BringHome));

            thief.CarriedMoney.Value = 0; // lost it
            yield return Frames();
            Assert.That(!GameSettings.IsHintDone(HintId.BringHome), "lost");
            Assert.That(hints.Shown, Is.Null, "stealing is known");

            yield return new WaitForSecondsRealtime(0.4f);
            thief.CarriedMoney.Value = 40;
            yield return Frames();
            EconomyManager.Instance.AddMoney(TeamManager.TEAM_A, 40);
            thief.CarriedMoney.Value = 0;
            yield return Frames();
            Assert.That(GameSettings.IsHintDone(HintId.BringHome), "brought home");
        }
    }
}
#endif
