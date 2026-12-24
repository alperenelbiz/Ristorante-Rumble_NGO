#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class PaymentTests
    {
        private const ulong CUSTOMER = 1001;
        private const int PIZZA = 0;
        private const int BURGER = 1;

        private Restaurant own;
        private int ownBefore;
        private int rivalBefore;

        private static int Money(int team) => EconomyManager.Instance.GetMoney(team);
        private static int Price(int recipe) => RecipeDatabase.Instance.GetRecipe(recipe).sellPrice;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            own = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A);
            ownBefore = Money(TeamManager.TEAM_A);
            rivalBefore = Money(TeamManager.TEAM_B);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        [UnityTest]
        public IEnumerator CompletedOrder_PaysThePriceOnceAndOnlyToThatTeam()
        {
            Assert.That(Price(PIZZA), Is.Positive);
            own.TryCreateOrder(CUSTOMER, PIZZA, 30f);

            own.TryCompleteOrder(CUSTOMER, PIZZA);
            own.TryCompleteOrder(CUSTOMER, PIZZA);

            Assert.That(Money(TeamManager.TEAM_A), Is.EqualTo(ownBefore + Price(PIZZA)));
            Assert.That(Money(TeamManager.TEAM_B), Is.EqualTo(rivalBefore));
            yield break;
        }

        [UnityTest]
        public IEnumerator WrongDishAndCancelledOrder_PayNothing()
        {
            own.TryCreateOrder(CUSTOMER, PIZZA, 30f);

            own.TryCompleteOrder(CUSTOMER, BURGER);
            own.TryCancelOrder(CUSTOMER);

            Assert.That(Money(TeamManager.TEAM_A), Is.EqualTo(ownBefore));
            yield break;
        }

        [UnityTest]
        public IEnumerator Payment_IsAnnouncedToTheHud()
        {
            int team = -1, amount = 0;
            void Record(int t, int money) => (team, amount) = (t, money);
            GameEvents.OnMoneyChanged += Record;
            own.TryCreateOrder(CUSTOMER, BURGER, 30f);

            own.TryCompleteOrder(CUSTOMER, BURGER);
            GameEvents.OnMoneyChanged -= Record;

            Assert.That(team, Is.EqualTo(TeamManager.TEAM_A));
            Assert.That(amount, Is.EqualTo(ownBefore + Price(BURGER)));
            yield break;
        }
    }
}
#endif
