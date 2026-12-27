#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class CustomerCountTests : MatchTestBase
    {
        private static int Customers => Object.FindObjectsByType<CustomerAgent>(FindObjectsSortMode.None).Length;

        private static void AddPlayers(int count)
        {
            for (ulong id = 100; id < 100 + (ulong)count; id++)
                TeamManager.Instance.AssignPlayerToTeam(id, id % 2 == 0 ? A : B);
        }

        [UnityTest]
        public IEnumerator Spawner_LetsMoreCustomersInWithMorePlayers()
        {
            Time.timeScale = 4f;
            day.customerSpawnInterval = 0.4f;
            day.moreCustomersPerExtraPlayer = 0.5f;
            day.maxCustomers = 2;
            yield return WaitUntil(() => Customers == 2, "the limit of a small match");
            yield return new WaitForSeconds(2f);
            Assert.That(Customers, Is.EqualTo(2), "alone");

            AddPlayers(5); // 6 with the host
            yield return WaitUntil(() => Customers == 6, "two more for every two players");
            yield return new WaitForSeconds(2f);
            Assert.That(Customers, Is.EqualTo(6), "with 6 players");
        }

        [UnityTest]
        public IEnumerator Spawner_IsFasterWithMorePlayers()
        {
            Time.timeScale = 4f;
            day.customerSpawnInterval = 4f;
            day.moreOftenPerExtraPlayer = 1f;
            AddPlayers(9); // 10 with the host
            yield return new WaitForSeconds(4f); // the pause that began before they came
            day.maxCustomers = 4;
            float start = Time.time;
            yield return WaitUntil(() => Customers >= 4, "four customers");
            Assert.That(Time.time - start, Is.LessThan(4f), "one every 4 / 9 s");
        }

        [UnityTest]
        public IEnumerator Customers_TakeEverySeatOfBothRestaurants()
        {
            Time.timeScale = 4f;
            day.customerSpawnInterval = 0.4f;
            day.maxCustomers = 20;
            var seats = Object.FindObjectsByType<SeatAnchor>(FindObjectsSortMode.None);
            foreach (var restaurant in RestaurantRegistry.All)
                Assert.That(restaurant.Seats.Count, Is.EqualTo(6), restaurant.name);

            var used = new HashSet<SeatAnchor>();
            yield return WaitUntil(() =>
            {
                used.UnionWith(Object.FindObjectsByType<CustomerAgent>(FindObjectsSortMode.None).Select(c => c.Seat).Where(s => s != null));
                return used.Count == seats.Length;
            }, "a customer on every seat");
        }

        [Test]
        public void Settings_StayAsTheyAreInASmallMatch()
        {
            var settings = ScriptableObject.CreateInstance<DayPhaseSettingsSO>();
            foreach (int players in new[] { 0, 1, 2 })
            {
                Assert.That(settings.GetSpawnInterval(players), Is.EqualTo(settings.customerSpawnInterval));
                Assert.That(settings.GetMaxCustomers(players), Is.EqualTo(settings.maxCustomers));
            }
            foreach (int teamSize in new[] { 0, 1 })
                Assert.That(settings.GetPatience(teamSize), Is.EqualTo(settings.customerPatience));

            settings.maxCustomers = 0;
            Assert.That(settings.GetMaxCustomers(10), Is.Zero, "0 switches customers off");
            Object.DestroyImmediate(settings);
        }
    }
}
#endif
