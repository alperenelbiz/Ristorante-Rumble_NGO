#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class OrderDisplayTests
    {
        private const int PIZZA = 0;
        private const int BURGER = 1;

        private Restaurant own;
        private NetworkObject customer;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            Object.FindFirstObjectByType<CustomerSpawner>().StopAllCoroutines();
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, TeamManager.TEAM_A);
            own = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A);

            // Stands still, so the test decides when it orders
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Customer/Customer.prefab");
            customer = Object.Instantiate(prefab, own.transform.position + new Vector3(8f, 0f, 10f), Quaternion.identity).GetComponent<NetworkObject>();
            customer.Spawn();
            customer.GetComponent<CustomerAgent>().StopAllCoroutines();
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static string[] HudLines()
        {
            var text = Object.FindFirstObjectByType<DayPhaseHUD>().GetComponentsInChildren<TMP_Text>().Single(t => t.name == "OrdersText");
            return text.GetParsedText().Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && l != "\u200B").ToArray();
        }

        private TMP_Text Bubble => customer.GetComponentsInChildren<TMP_Text>().SingleOrDefault();

        [UnityTest]
        public IEnumerator Hud_ListsOnlyOwnOrdersWithTheMostUrgentFirst()
        {
            own.TryCreateOrder(1001, PIZZA, 40.5f);
            own.TryCreateOrder(1002, BURGER, 8.5f);
            RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B).TryCreateOrder(1003, PIZZA, 5f);
            yield return new WaitForSecondsRealtime(0.4f);

            var lines = HudLines();
            Assert.That(lines, Has.Length.EqualTo(2));
            Assert.That(lines[0], Does.Match(@"^! Burger +[89] s$"));
            Assert.That(lines[1], Does.Match(@"^Pizza +4[01] s$"));

            own.TryCancelOrder(1001);
            own.TryCancelOrder(1002);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(HudLines(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Bubble_ShowsOnlyWhileTheCustomerWaits()
        {
            yield return null;
            Assert.That(Bubble, Is.Null, "before ordering");

            own.TryCreateOrder(customer.NetworkObjectId, BURGER, 30f);
            yield return null;
            yield return null;
            Assert.That(Bubble, Is.Not.Null, "while waiting");
            Assert.That(Bubble.text, Does.StartWith("Burger").And.Contain("30 s"));

            own.TryCompleteOrder(customer.NetworkObjectId, BURGER);
            yield return null;
            yield return null;
            Assert.That(Bubble, Is.Null, "after serving");
        }
    }
}
#endif
