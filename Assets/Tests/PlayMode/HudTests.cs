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
    public class HudTests
    {
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            Object.FindFirstObjectByType<CustomerSpawner>().StopAllCoroutines();
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, TeamManager.TEAM_A);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static T Hud<T>() where T : Component => Object.FindFirstObjectByType<T>();

        /// <summary>What the player can read in one part of the screen, or null while it is hidden.</summary>
        private static string Text(Component hud, string parent, string name)
        {
            var text = hud.GetComponentsInChildren<TMP_Text>()
                .SingleOrDefault(t => t.name == name && t.transform.parent.name == parent);
            return text != null ? text.text : null;
        }

        private static IEnumerator Enter(GameState state)
        {
            GameManager.Instance.DebugForceState(state);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Phase_IsNamedWithItsRoundAndItsTask()
        {
            var hud = Hud<MatchHud>();
            var banner = hud.GetComponentInChildren<BannerView>();

            yield return Enter(GameState.DayPhase);
            Assert.That(Text(hud, "MatchHud", "PhaseText"), Is.EqualTo("DAY 1 OF 7"));
            Assert.That(banner.IsVisible);
            Assert.That(Text(hud, "Banner", "Task"), Does.StartWith("Cook"));

            yield return Enter(GameState.NightPhase);
            Assert.That(Text(hud, "Banner", "Title"), Is.EqualTo("NIGHT 1"));
            Assert.That(Text(hud, "Banner", "Task"), Does.Contain("vault"));

            yield return Enter(GameState.RoundEnd); // starts the next day
            Assert.That(Text(hud, "MatchHud", "PhaseText"), Is.EqualTo("DAY 2 OF 7"));
            Assert.That(Text(hud, "Banner", "Title"), Is.EqualTo("DAY 2"));
        }

        [UnityTest]
        public IEnumerator Reputation_IsShownInBothPhasesWithTheLastChance()
        {
            var hud = Hud<MatchHud>();
            yield return Enter(GameState.DayPhase);
            Assert.That(Text(hud, "Reputation", "TeamAText"), Is.EqualTo("RED (YOU) 50%"), "at the start");

            GameEvents.ReputationChanged(56, 44);
            Assert.That(Text(hud, "Reputation", "TeamAText"), Is.EqualTo("RED (YOU) 56%"));
            Assert.That(Text(hud, "Reputation", "TeamBText"), Is.EqualTo("BLUE 44%"));

            yield return Enter(GameState.NightPhase);
            Assert.That(Text(hud, "Reputation", "TeamAText"), Is.EqualTo("RED (YOU) 56%"));

            GameEvents.ReputationChanged(30, 70);
            yield return null;
            Assert.That(Text(hud, "LastChance", "Text"), Does.StartWith("LAST CHANCE!").And.Contain("blue team below 65%").And.Contain("night 2"));
            GameEvents.ReputationChanged(70, 30);
            yield return null;
            Assert.That(Text(hud, "LastChance", "Text"), Does.Contain("blue team").And.Contain("Keep 65%"));
            GameEvents.ReputationChanged(64, 36);
            yield return null;
            Assert.That(Text(hud, "LastChance", "Text"), Is.Null);
        }

        [UnityTest]
        public IEnumerator LastChance_LeavesTheTablesAndThePanelsFree()
        {
            var hud = Hud<MatchHud>().transform;
            var canvas = hud.parent;
            GameManager.Instance.LastChanceRound.Value = 2;
            GameManager.Instance.LastChanceTeam.Value = TeamManager.TEAM_A;
            Rect Part(string path) => ScreenRect((RectTransform)canvas.Find(path));

            yield return Enter(GameState.DayPhase);
            Canvas.ForceUpdateCanvases();
            Rect bar = Part("MatchHud/Reputation/Bar"), line = Part("MatchHud/LastChance");
            Assert.That(canvas.Find("MatchHud/LastChance").gameObject.activeInHierarchy);
            Assert.That(line.xMin, Is.GreaterThan(bar.xMax), "the tables stand below the reputation");
            Assert.That(line.yMax, Is.LessThan(Part("DayPhaseHUD/HUDPanel/MoneyPanel").yMin), "the money");

            yield return Enter(GameState.NightPhase);
            Canvas.ForceUpdateCanvases();
            line = Part("MatchHud/LastChance");
            Assert.That(line.xMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(line.xMax, Is.LessThan(bar.xMin), "at night the vaults are on the right");
        }

        [UnityTest]
        public IEnumerator Night_ShowsTheMoneyOnlyAtNight()
        {
            var hud = Hud<NightHud>();
            yield return Enter(GameState.DayPhase);
            Assert.That(Text(hud, "OwnMoney", "Value"), Is.Null, "by day");

            yield return Enter(GameState.NightPhase);
            Assert.That(Text(hud, "OwnMoney", "Value"), Is.EqualTo("$200"));
            Assert.That(Text(hud, "Bag", "Money"), Is.Null, "with empty hands");

            Player.GetComponent<PlayerHeist>().CarriedMoney.Value = 12345;
            EconomyManager.Instance.AddMoney(TeamManager.TEAM_A, 1000);
            yield return null;
            Assert.That(Text(hud, "Bag", "Money"), Is.EqualTo("$12,345"));
            Assert.That(Text(hud, "OwnMoney", "Value"), Is.EqualTo("$1,200"));

            yield return Enter(GameState.DayPhase);
            Assert.That(Text(hud, "Bag", "Money"), Is.Null, "the next day");
        }

        [UnityTest]
        public IEnumerator Night_SaysWhatEDoesAtEachVault()
        {
            var hud = Hud<NightHud>();
            yield return Enter(GameState.NightPhase);
            Assert.That(Text(hud, "Panel", "Action"), Is.Null, "away from the vaults");

            // 200 at the start, of which a night can take a part
            MoveTo(RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B).Vault.position + Vector3.back);
            yield return null;
            Assert.That(Text(hud, "Panel", "Action"), Is.EqualTo("Hold E to take the money"));
            Assert.That(hud.GetComponentsInChildren<HudBar>().Any(bar => bar.transform.parent.name == "Panel"), Is.False, "bar before holding");

            Player.GetComponent<PlayerHeist>().CarriedMoney.Value = 50;
            yield return null;
            Assert.That(Text(hud, "Panel", "Action"), Does.StartWith("Bring this money home"));

            MoveTo(RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A).Vault.position + Vector3.back);
            yield return null;
            Assert.That(Text(hud, "Panel", "Action"), Is.EqualTo("Press E to put the money in"));

            Player.GetComponent<PlayerHeist>().CarriedMoney.Value = 0;
            yield return null;
            Assert.That(Text(hud, "Panel", "Action"), Is.Null, "nothing to put in");
        }

        [UnityTest]
        public IEnumerator Night_ShowsTheProgressOfAHeist()
        {
            var hud = Hud<NightHud>();
            yield return Enter(GameState.NightPhase);
            MoveTo(RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B).Vault.position + Vector3.back);
            typeof(PlayerHeist).GetMethod("UseVault", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(Player.GetComponent<PlayerHeist>(), null);
            yield return null;

            Assert.That(Text(hud, "Panel", "Action"), Is.EqualTo("Keep holding E"));
            Assert.That(hud.GetComponentsInChildren<HudBar>().Any(bar => bar.transform.parent.name == "Panel"));
        }

        [UnityTest]
        public IEnumerator Night_NamesTheBoostsThatWork()
        {
            var hud = Hud<NightHud>();
            yield return Enter(GameState.DayPhase);
            EconomyManager.Instance.AddMoney(TeamManager.TEAM_A, 1000);
            int ingredients = RecipeDatabase.Instance.IngredientCount;
            Assert.That(ShopManager.Instance.TryBuy(TeamManager.TEAM_A, ingredients), Is.EqualTo(ShopResult.Bought));
            Assert.That(ShopManager.Instance.TryBuy(TeamManager.TEAM_A, ingredients + 1), Is.EqualTo(ShopResult.Bought));

            yield return Enter(GameState.NightPhase);
            Assert.That(Text(hud, "Boosts", "Names"), Is.EqualTo("Extra Health + Fast Shoes"));

            yield return Enter(GameState.DayPhase);
            yield return Enter(GameState.NightPhase);
            Assert.That(Text(hud, "Boosts", "Names"), Is.Null, "one night only");
        }

        [UnityTest]
        public IEnumerator Night_FlashesOnHitsOnly()
        {
            var hud = Hud<NightHud>();
            var health = Player.GetComponent<PlayerHealth>();
            yield return Enter(GameState.NightPhase);
            var flash = hud.GetComponentsInChildren<FadingView>().Single(v => v.name == "DamageFlash");
            Assert.That(!flash.IsVisible, "first value");

            // The end of Extra Health looks like this
            health.Health.Value = 60;
            yield return null;
            Assert.That(Text(hud, "Health", "Number"), Is.EqualTo("60"));
            Assert.That(!flash.IsVisible, "less health without a hit");

            health.TakeDamage(40, ulong.MaxValue);
            Assert.That(flash.IsVisible, "after a hit");
            yield return null;
            Assert.That(Text(hud, "Health", "Number"), Is.EqualTo("! 20"));

            flash.Hide();
            health.Health.Value = health.MaxHealth;
            yield return null;
            Assert.That(!flash.IsVisible, "more health");
        }

        [UnityTest]
        public IEnumerator Night_ShowsRealDamageAndWhoKilled()
        {
            const ulong RIVAL = 1;
            var hud = Hud<NightHud>();
            var health = Player.GetComponent<PlayerHealth>();
            yield return Enter(GameState.NightPhase);
            TeamManager.Instance.AssignPlayerToTeam(RIVAL, TeamManager.TEAM_B);
            Assert.That(Text(hud, "Health", "Number"), Is.EqualTo(health.MaxHealth.ToString()));

            var combat = Player.GetComponent<PlayerCombat>();
            Assert.That(Text(hud, "Ammo", "Count"), Is.EqualTo($"{combat.MagazineSize} / {combat.MagazineSize}"));

            var hitMarker = hud.GetComponentsInChildren<FadingView>().Single(v => v.name == "HitMarker");
            Assert.That(!hitMarker.IsVisible);
            typeof(PlayerCombat).GetMethod("HitConfirmedRpc", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(combat, null);
            Assert.That(hitMarker.IsVisible, "after a hit");

            health.TakeDamage(1, RIVAL);
            yield return null;
            Assert.That(Text(hud, "Health", "Number"), Is.EqualTo((health.MaxHealth - 1).ToString()));

            health.TakeDamage(health.MaxHealth, RIVAL);
            yield return null;
            Assert.That(Text(hud, "Card", "Killer"), Is.EqualTo("Shot by Player 2 (blue team)"));
            Assert.That(Text(hud, "Card", "Countdown"), Does.StartWith("Back in"));

            while (health.IsDead) yield return null;
            yield return null;
            Assert.That(Text(hud, "Card", "Killer"), Is.Null, "back in the game");
        }

        [UnityTest]
        public IEnumerator Night_DeathScreenDoesNotSurviveTheNight()
        {
            var hud = Hud<NightHud>();
            yield return Enter(GameState.NightPhase);

            hud.SetDead("Player 2 (blue team)", 3.2f);
            Assert.That(Text(hud, "Card", "Killer"), Is.EqualTo("Shot by Player 2 (blue team)"));
            Assert.That(Text(hud, "Card", "Countdown"), Is.EqualTo("Back in 4"));

            yield return Enter(GameState.DayPhase);
            yield return Enter(GameState.NightPhase);
            Assert.That(Text(hud, "Card", "Killer"), Is.Null);
        }

        [UnityTest]
        public IEnumerator MatchEnd_ShowsTheResultAndFreesTheMouse()
        {
            var screen = Hud<MatchEndScreen>();
            yield return Enter(GameState.DayPhase);
            var order = new OrderData { RecipeIndex = 0 };
            int price = RecipeDatabase.Instance.GetRecipe(order.RecipeIndex).sellPrice;
            GameEvents.OrderCompleted(TeamManager.TEAM_A, order);
            EconomyManager.Instance.AddMoney(TeamManager.TEAM_A, 300); // for example loot that comes back late

            yield return Enter(GameState.NightPhase);
            EconomyManager.Instance.AddMoney(TeamManager.TEAM_A, 50);
            // Unity does not lock the mouse without a window, but it remembers that it is hidden
            Assert.That(!Cursor.visible, "at night");
            Assert.That(Text(screen, "Ribbon", "Title"), Is.Null, "before the end");

            yield return Enter(GameState.GameOver);
            Assert.That(Text(screen, "Ribbon", "Title"), Is.EqualTo("YOU WIN!"));
            Assert.That(Text(screen, "Reputation", "TeamA"), Is.EqualTo($"{ReputationManager.Instance.GetReputation(TeamManager.TEAM_A)}%"));
            Assert.That(Text(screen, "Money", "TeamA"), Is.EqualTo(HudText.Money(550 + price)));
            Assert.That(Text(screen, "Earned", "TeamA"), Is.EqualTo(HudText.Money(price)), "only what customers paid");
            Assert.That(Text(screen, "Card", "Countdown"), Does.StartWith("Back to the room in"));
            Assert.That(Text(screen, "Card", "Countdown"), Does.Not.Contain("host"), "alone in the match");
            Assert.That(Cursor.visible);

            // On a client the last numbers can come after the end of the match
            EconomyManager.Instance.AddMoney(TeamManager.TEAM_A, 25);
            GameEvents.OrderCompleted(TeamManager.TEAM_B, order);
            yield return null;
            Assert.That(Text(screen, "Money", "TeamA"), Is.EqualTo(HudText.Money(575 + price)));
            Assert.That(Text(screen, "Earned", "TeamB"), Is.EqualTo(HudText.Money(price)));
            Assert.That(Text(screen, "Reputation", "TeamB"), Is.EqualTo($"{ReputationManager.Instance.GetReputation(TeamManager.TEAM_B)}%"));

            yield return Enter(GameState.DayPhase);
            Assert.That(Text(screen, "Ribbon", "Title"), Is.Null, "in the next match");
        }

        [UnityTest]
        public IEnumerator MatchEnd_TellsTheHostThatLeavingEndsItForAll()
        {
            var view = Hud<MatchEndScreen>().GetComponent<MatchEndView>();
            view.Show(TeamManager.TEAM_A, TeamManager.TEAM_A, 7);
            view.ShowCountdown(10f, true);
            yield return null;

            var line = view.GetComponentsInChildren<TMP_Text>().Single(text => text.name == "Countdown");
            Assert.That(line.text, Does.StartWith("Back to the room in 10 s").And.Contain("for all"));
            Assert.That(!line.isTextTruncated, "fits on the card");
        }

        [UnityTest]
        public IEnumerator Night_OnlyBuildsATextWhenItsValueChanges()
        {
            const string MARK = "unchanged";
            var hud = Hud<NightHud>();
            var health = Player.GetComponent<PlayerHealth>();
            yield return Enter(GameState.NightPhase);
            Player.GetComponent<PlayerHeist>().CarriedMoney.Value = 50;
            yield return null;

            var texts = hud.GetComponentsInChildren<TMP_Text>().Where(text => text.name is "Money" or "Value" or "Count").ToArray();
            Assert.That(texts, Has.Length.GreaterThanOrEqualTo(4));
            foreach (var text in texts) text.text = MARK;
            yield return null;
            foreach (var text in texts) Assert.That(text.text, Is.EqualTo(MARK), text.transform.parent.name);

            health.TakeDamage(health.MaxHealth, 1);
            yield return null;
            var killer = hud.GetComponentsInChildren<TMP_Text>().Single(text => text.name == "Killer");
            killer.text = MARK;
            yield return null;
            Assert.That(killer.text, Is.EqualTo(MARK));
        }

        [UnityTest]
        public IEnumerator Hint_StaysAwayFromTheBannerAndTheVaultHint()
        {
            var hints = Hud<HintsUI>();
            var banner = Hud<MatchHud>().GetComponentInChildren<BannerView>();
            yield return Enter(GameState.NightPhase);
            Assert.That(hints.Shown, Is.EqualTo(HintId.Steal));
            Assert.That(Text(hints, "Hint", "Text"), Is.Null, "below the banner");

            banner.Hide();
            yield return null;
            Assert.That(Text(hints, "Hint", "Text"), Is.Not.Null, "after the banner");

            MoveTo(RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B).Vault.position + Vector3.back);
            yield return null;
            Assert.That(Text(hints, "Hint", "Text"), Is.Null, "at the vault");
            Assert.That(Text(Hud<NightHud>(), "Panel", "Action"), Is.EqualTo("Hold E to take the money"));
        }

        [UnityTest]
        public IEnumerator Hint_IsNotDrawnOverTheShop()
        {
            var hints = Hud<HintsUI>();
            yield return Enter(GameState.DayPhase);
            Hud<MatchHud>().GetComponentInChildren<BannerView>().Hide();
            var own = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A);
            own.TryCreateOrder(Player.NetworkObjectId, 0, 60f);
            yield return null;
            Assert.That(Text(hints, "Hint", "Text"), Is.Not.Null, "an order waits");

            var shop = own.GetComponentInChildren<ShopPoint>();
            MoveTo(shop.transform.position + Vector3.back);
            ShopUI.Instance.Toggle(shop, Player);
            yield return null;
            Assert.That(ShopUI.Instance.IsOpen);
            Assert.That(Text(hints, "Hint", "Text"), Is.Null);
        }

        [UnityTest]
        public IEnumerator Hud_NeverTakesAClickFromTheScreenBelow()
        {
            var blocking = new Component[] { Hud<MatchHud>(), Hud<NightHud>() }
                .SelectMany(hud => hud.GetComponentsInChildren<Graphic>(true))
                .Where(graphic => graphic.raycastTarget)
                .Select(graphic => graphic.name);

            Assert.That(blocking, Is.Empty);
            yield break;
        }
    }
}
#endif
