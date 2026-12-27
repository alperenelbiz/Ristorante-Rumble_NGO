#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class ShopTests
    {
        private const int OWN = TeamManager.TEAM_A;
        private const int RIVAL = TeamManager.TEAM_B;
        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, OWN);
            MoveTo(InFrontOfShop(OWN));
            DoNotQueueNotices();
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static ShopManager Shop => ShopManager.Instance;
        private static int Item(NightBoost boost) => RecipeDatabase.Instance.IngredientCount + (int)boost;
        private static Vector3 InFrontOfShop(int team) =>
            RestaurantRegistry.GetByTeamId(team).GetComponentInChildren<ShopPoint>().transform.position + Vector3.back;

        private static void Buy(Component player, int item) => typeof(PlayerShopping)
            .GetMethod("BuyRpc", PRIVATE).Invoke(player.GetComponent<PlayerShopping>(), new object[] { item });

        private static void SetMoney(int team, int amount)
        {
            EconomyManager.Instance.SpendMoney(team, EconomyManager.Instance.GetMoney(team));
            EconomyManager.Instance.AddMoney(team, amount);
        }

        // Everything a purchase can change, for both teams
        private static string Everything() => string.Join(" ", new[] { OWN, RIVAL }.Select(team =>
            $"${EconomyManager.Instance.GetMoney(team)}" +
            $"/{string.Join(",", Enumerable.Range(0, RecipeDatabase.Instance.IngredientCount).Select(i => StockManager.Instance.GetStock(team, i)))}" +
            $"/{Shop.IsBought(team, NightBoost.ExtraHealth)},{Shop.IsBought(team, NightBoost.FastShoes)}"));

        private static string Notice => NoticeUI.Instance.GetComponentsInChildren<TMP_Text>().Select(t => t.text).LastOrDefault();

        [UnityTest]
        public IEnumerator Pack_CostsItsPriceAndFillsOnlyTheOwnStock()
        {
            int packSize = AssetDatabase.LoadAssetAtPath<ShopSettingsSO>("Assets/Data/Settings/ShopSettings.asset").packSize;
            int money = EconomyManager.Instance.GetMoney(OWN), stock = StockManager.Instance.GetStock(OWN, 2);
            int rivalMoney = EconomyManager.Instance.GetMoney(RIVAL), rivalStock = StockManager.Instance.GetStock(RIVAL, 2);

            Buy(Player, 2);

            Assert.That(EconomyManager.Instance.GetMoney(OWN), Is.EqualTo(money - packSize * RecipeDatabase.Instance.GetIngredient(2).purchasePrice));
            Assert.That(StockManager.Instance.GetStock(OWN, 2), Is.EqualTo(stock + packSize));
            Assert.That(EconomyManager.Instance.GetMoney(RIVAL), Is.EqualTo(rivalMoney));
            Assert.That(StockManager.Instance.GetStock(RIVAL, 2), Is.EqualTo(rivalStock));
            Assert.That(Notice, Does.StartWith("Bought"));
            yield break;
        }

        [UnityTest]
        public IEnumerator TwoPlayersAtTheSameMoment_CanNotSpendTheMoneyTwice()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player Animated.prefab");
            var mate = Object.Instantiate(prefab, InFrontOfShop(OWN), Quaternion.identity).GetComponent<PlayerShopping>();
            mate.GetComponent<NetworkObject>().Spawn();
            SetMoney(OWN, Shop.GetPrice(0) * 2 - 1); // enough for one pack, not for two
            int stock = StockManager.Instance.GetStock(OWN, 0);

            Buy(Player, 0);
            string afterOne = Everything();
            Buy(mate, 0);

            Assert.That(Everything(), Is.EqualTo(afterOne), "second pack");
            Assert.That(Notice, Does.StartWith("Not enough money"));
            Assert.That(StockManager.Instance.GetStock(OWN, 0), Is.GreaterThan(stock));

            int boost = Item(NightBoost.ExtraHealth);
            SetMoney(OWN, Shop.GetPrice(boost) * 2);
            Buy(Player, boost);
            afterOne = Everything();
            Buy(mate, boost);
            Assert.That(Everything(), Is.EqualTo(afterOne), "second boost");
            Assert.That(EconomyManager.Instance.GetMoney(OWN), Is.EqualTo(Shop.GetPrice(boost)));
            yield break;
        }

        [UnityTest]
        public IEnumerator RefusedPurchases_ChangeNothingAndSayWhy()
        {
            SetMoney(OWN, 10000);

            void Refuse(int item, string when, string reason)
            {
                string before = Everything();
                Buy(Player, item);
                Assert.That(Everything(), Is.EqualTo(before), when);
                Assert.That(Notice, Does.Contain(reason), when);
            }

            Refuse(-1, "negative item", "does not sell");
            Refuse(Shop.ItemCount, "item that does not exist", "does not sell");

            MoveTo(InFrontOfShop(OWN) + Vector3.back * 10f);
            Refuse(0, "far away", "Too far");
            MoveTo(InFrontOfShop(RIVAL));
            Refuse(0, "at the rival's shop", "Too far");
            MoveTo(InFrontOfShop(OWN));

            foreach (var state in new[] { GameState.WaitingForPlayers, GameState.Starting, GameState.Transition, GameState.NightPhase, GameState.GameOver })
            {
                GameManager.Instance.CurrentState.Value = state;
                Refuse(0, $"pack in {state}", "only open by day");
                Refuse(Item(NightBoost.FastShoes), $"boost in {state}", "only open by day");
            }

            GameManager.Instance.CurrentState.Value = GameState.DayPhase;
            SetMoney(OWN, 0);
            for (int item = 0; item < Shop.ItemCount; item++)
                Refuse(item, $"item {item} without money", "Not enough money");
            yield break;
        }

        [UnityTest]
        public IEnumerator Boost_WorksForTheWholeNextNightAndOnlyThatOne([Values] NightBoost boost)
        {
            SetMoney(OWN, 1000);
            var game = GameManager.Instance;
            Buy(Player, Item(boost));

            Assert.That(Shop.IsBought(OWN, boost));
            Assert.That(Shop.HasBoost(OWN, boost), Is.False, "still day");

            GameEvents.DayPhaseCleanup(); // the end of the day, like GameManager does it
            game.DebugForceState(GameState.Transition);
            Assert.That(Shop.HasBoost(OWN, boost), "on the way into the night");
            game.DebugForceState(GameState.NightPhase);
            Assert.That(Shop.HasBoost(OWN, boost), "night");
            Assert.That(Shop.HasBoost(RIVAL, boost), Is.False, "rival");
            Assert.That(Shop.HasBoost(OWN, 1 - boost), Is.False, "the other boost");
            Assert.That(Shop.HasBoost(-1, boost), Is.False, "no team");

            game.DebugForceState(GameState.RoundEnd); // starts the next day
            Assert.That(Shop.IsBought(OWN, boost), Is.False, "next day");
            game.DebugForceState(GameState.NightPhase);
            Assert.That(Shop.HasBoost(OWN, boost), Is.False, "next night");
            yield break;
        }

        [UnityTest]
        public IEnumerator FastShoes_MakeThePlayerFasterAtNightOnly()
        {
            SetMoney(OWN, 1000);
            float normal = SpeedWhenWalking();
            Buy(Player, Item(NightBoost.FastShoes));
            yield return null;
            Assert.That(SpeedWhenWalking(), Is.EqualTo(normal).Within(0.01f), "by day");

            GameManager.Instance.DebugForceState(GameState.NightPhase);
            yield return null;
            Assert.That(SpeedWhenWalking(), Is.EqualTo(normal * Shop.GetSpeedMultiplier(OWN)).Within(0.01f).And.GreaterThan(normal * 1.05f), "at night");

            GameManager.Instance.DebugForceState(GameState.RoundEnd);
            yield return null;
            Assert.That(SpeedWhenWalking(), Is.EqualTo(normal).Within(0.01f), "next day");
        }

        private static float SpeedWhenWalking()
        {
            var movement = Player.GetComponent<PlayerMovement>();
            var body = Player.GetComponent<Rigidbody>();
            body.isKinematic = false;
            typeof(PlayerMovement).GetField("moveInput", PRIVATE).SetValue(movement, Vector2.up);
            typeof(PlayerMovement).GetMethod("FixedUpdate", PRIVATE).Invoke(movement, null);
            float speed = new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude;
            body.isKinematic = true;
            return speed;
        }

        private static IEnumerator PressE()
        {
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Send("TryInteract");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Panel_OpensAtTheOwnShopAndSells([Values(OWN, RIVAL)] int team)
        {
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, team);
            MoveTo(InFrontOfShop(team));
            yield return PressE();
            Assert.That(ShopUI.Instance.IsOpen);

            var buttons = ShopUI.Instance.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("RecipeButton")).ToArray();
            Assert.That(buttons.Length, Is.EqualTo(Shop.ItemCount));
            int stock = StockManager.Instance.GetStock(team, 1);
            buttons[1].onClick.Invoke();
            int now = StockManager.Instance.GetStock(team, 1);
            Assert.That(now, Is.GreaterThan(stock));
            Assert.That(buttons[1].GetComponentInChildren<TMP_Text>().text, Does.Contain($"have {now}"));

            SetMoney(team, 1000);
            buttons[Item(NightBoost.ExtraHealth)].onClick.Invoke();
            Assert.That(!buttons[Item(NightBoost.ExtraHealth)].interactable, "a boost is sold once");
        }

        [UnityTest]
        public IEnumerator Panel_ClosesOnEOnWalkingAwayAndWhenTheDayEnds()
        {
            yield return PressE();
            Assert.That(ShopUI.Instance.IsOpen);
            yield return PressE();
            Assert.That(!ShopUI.Instance.IsOpen, "second E");

            yield return PressE();
            MoveTo(InFrontOfShop(OWN) + Vector3.back * 10f);
            yield return null;
            Assert.That(!ShopUI.Instance.IsOpen, "walked away");

            MoveTo(InFrontOfShop(OWN));
            yield return PressE();
            Assert.That(ShopUI.Instance.IsOpen);
            GameManager.Instance.DebugForceState(GameState.Transition);
            Assert.That(!ShopUI.Instance.IsOpen, "end of the day");
        }

        [UnityTest]
        public IEnumerator Escape_LeavesThePauseMenuClosedWhileTheShopIsOpen()
        {
            var menu = Object.FindFirstObjectByType<PauseMenuUI>();
            var escape = typeof(PauseMenuUI).GetMethod("OnEscape", PRIVATE);
            yield return PressE();
            Assert.That(ShopUI.Instance.IsOpen);

            escape.Invoke(menu, null);
            Assert.That(!PauseMenuUI.IsOpen, "shop open");

            ShopUI.Instance.Close();
            escape.Invoke(menu, null);
            Assert.That(PauseMenuUI.IsOpen, "shop closed");
        }

        [UnityTest]
        public IEnumerator Panel_DoesNotOpenAtTheRivalsShop()
        {
            MoveTo(InFrontOfShop(RIVAL));
            yield return PressE();
            Assert.That(!ShopUI.Instance.IsOpen);
        }
    }
}
#endif
