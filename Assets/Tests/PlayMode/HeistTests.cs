#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class HeistTests
    {
        private const int START = 1000;
        private const int LIMIT = 300;
        private const int TRIP = 150;
        private const float STEAL_SECONDS = 0.5f;
        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;

        private Restaurant own;
        private Restaurant rival;
        private PlayerHeist thief;
        private NightPhaseSettingsSO settings;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            own = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A);
            rival = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B);

            // Own numbers, so that tuning the game does not break the tests
            settings = ScriptableObject.CreateInstance<NightPhaseSettingsSO>();
            settings.nightlyStealShare = 0.3f;
            settings.tripStealShare = 0.5f;
            settings.stealSeconds = STEAL_SECONDS;
            settings.stealMoveLimit = 1.5f;
            settings.carrySpeedMultiplier = 0.5f;
            settings.pickupRadius = 1.2f;
            Set(EconomyManager.Instance, "nightSettings", settings);

            thief = Player.GetComponent<PlayerHeist>();
            Prepare(thief);
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, TeamManager.TEAM_A);

            EconomyManager.Instance.TeamAMoney.Value = START;
            EconomyManager.Instance.TeamBMoney.Value = START;
            GameManager.Instance.DebugForceState(GameState.NightPhase);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        // --- Helpers ---

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, PRIVATE).SetValue(target, value);

        private static void Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, PRIVATE).Invoke(target, args);

        private void Prepare(PlayerHeist player)
        {
            Set(player, "settings", settings);
            player.GetComponent<PlayerMovement>().enabled = false; // it would move the body
            player.GetComponent<Unity.Netcode.Components.NetworkTransform>().enabled = false; // the server may not move other players
            Place(player, Vector3.zero);
        }

        private static void Place(PlayerHeist player, Vector3 position)
        {
            var body = player.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            body.position = position;
            player.transform.position = position;
            Physics.SyncTransforms();
        }

        /// <summary>A player of another computer, as the server sees it.</summary>
        private PlayerHeist AddPlayer(ulong clientId, int team)
        {
            var prefab = NetworkManager.Singleton.NetworkConfig.Prefabs.Prefabs
                .Select(p => p.Prefab).Single(p => p.GetComponent<PlayerHeist>() != null);
            var player = Object.Instantiate(prefab).GetComponent<PlayerHeist>();
            player.NetworkObject.SpawnWithOwnership(clientId);
            Prepare(player);
            TeamManager.Instance.AssignPlayerToTeam(clientId, team);
            return player;
        }

        private static Vector3 NextTo(Restaurant restaurant) => restaurant.Vault.position + Vector3.back;

        private static void UseVault(PlayerHeist player, Restaurant restaurant)
        {
            Place(player, NextTo(restaurant));
            Call(player, "UseVault");
        }

        private IEnumerator Steal(PlayerHeist player, Restaurant from)
        {
            UseVault(player, from);
            Assert.That(player.IsStealing, "did not start");
            yield return WaitUntil(() => !player.IsStealing, "the money");
            Assert.That(player.CarriedMoney.Value, Is.GreaterThan(0), "stole nothing");
        }

        private static void Kill(PlayerHeist player, ulong killer = ulong.MaxValue) =>
            Assert.That(player.GetComponent<PlayerHealth>().TakeDamage(int.MaxValue, killer), "did not die");

        /// <summary>A respawn without the way home.</summary>
        private static void StandUp(PlayerHeist player)
        {
            var health = player.GetComponent<PlayerHealth>();
            health.Health.Value = health.MaxHealth;
        }

        private static int Money(int team) => EconomyManager.Instance.GetMoney(team);

        private static int Total() => Money(TeamManager.TEAM_A) + Money(TeamManager.TEAM_B)
            + PlayerHeist.All.Sum(p => p.CarriedMoney.Value) + DroppedMoney.All.Sum(b => b.Amount.Value);

        private static void AssertMoney(int teamA, int teamB, int carried, string when)
        {
            Assert.That(Money(TeamManager.TEAM_A), Is.EqualTo(teamA), $"team A {when}");
            Assert.That(Money(TeamManager.TEAM_B), Is.EqualTo(teamB), $"team B {when}");
            Assert.That(Player.GetComponent<PlayerHeist>().CarriedMoney.Value, Is.EqualTo(carried), $"carried {when}");
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        // --- Taking and putting in ---

        [UnityTest]
        public IEnumerator Heist_MovesMoneyFromTheRivalToTheOwnVault()
        {
            var bag = thief.transform.Find("MoneyBag").gameObject;
            Assert.That(!bag.activeSelf, "bag before");

            yield return Steal(thief, rival);
            AssertMoney(START, START - TRIP, TRIP, "after taking");
            Assert.That(bag.activeSelf, "bag while carrying");

            Call(thief, "UseVault");
            Assert.That(!thief.IsStealing, "started again with full hands");

            UseVault(thief, own);
            AssertMoney(START + TRIP, START - TRIP, 0, "after putting in");
            Assert.That(!bag.activeSelf, "bag after");
        }

        [UnityTest]
        public IEnumerator Heist_TakesTimeAndShowsTheProgress()
        {
            settings.stealSeconds = 30f; // long enough that no slow frame finishes it
            UseVault(thief, rival);
            yield return new WaitForSeconds(0.3f);

            AssertMoney(START, START, 0, "while still taking");
            Assert.That(thief.StealProgress, Is.GreaterThan(0f).And.LessThan(1f));

            thief.CancelStealing();
            Assert.That(thief.StealProgress, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Heist_IsCancelledBy([Values("moving", "release", "hit", "death")] string reason)
        {
            UseVault(thief, rival);
            Assert.That(thief.IsStealing);

            if (reason == "moving") Place(thief, NextTo(rival) + Vector3.back * 1.6f); // still in reach of the vault
            if (reason == "release") Call(thief, "StopStealingRpc");
            if (reason == "hit") Assert.That(thief.GetComponent<PlayerHealth>().TakeDamage(1, ulong.MaxValue));
            if (reason == "death") Kill(thief);

            yield return null;
            Assert.That(!thief.IsStealing);
            yield return new WaitForSeconds(STEAL_SECONDS * 1.5f);
            AssertMoney(START, START, 0, "after " + reason);
        }

        [UnityTest]
        public IEnumerator HeldKey_StartsOnArrivalAfterACancelAndWhenTheNightBegins()
        {
            Set(thief, "interactAction", null); // this test holds the key
            IEnumerator Hold(System.Func<bool> until, string what) => WaitUntil(() =>
            {
                Call(thief, "HoldInteract", true);
                return until();
            }, what);

            settings.stealSeconds = 30f;
            Place(thief, Vector3.zero);
            Call(thief, "HoldInteract", true);
            Assert.That(!thief.IsStealing, "far away");
            Place(thief, NextTo(rival));
            yield return Hold(() => thief.IsStealing, "the theft on arrival");

            thief.CancelStealing();
            yield return Hold(() => thief.IsStealing, "the theft after a cancel");

            Call(thief, "HoldInteract", false);
            Assert.That(!thief.IsStealing, "released");

            GameManager.Instance.CurrentState.Value = GameState.Transition;
            Call(thief, "HoldInteract", true);
            Assert.That(!thief.IsStealing, "before the night");
            GameManager.Instance.DebugForceState(GameState.NightPhase);
            settings.stealSeconds = STEAL_SECONDS;
            yield return Hold(() => thief.CarriedMoney.Value > 0, "the money");
        }

        [UnityTest]
        public IEnumerator Heist_OnlyStartsAtNightNextToARivalsVault()
        {
            Place(thief, Vector3.zero);
            Call(thief, "UseVault");
            Assert.That(!thief.IsStealing, "far away");

            UseVault(thief, own);
            Assert.That(!thief.IsStealing, "own vault");

            GameManager.Instance.DebugForceState(GameState.DayPhase);
            Assert.That(EconomyManager.Instance.GetStealable(TeamManager.TEAM_B), Is.Zero);
            UseVault(thief, rival);
            Assert.That(!thief.IsStealing, "by day");
            AssertMoney(START, START, 0, "after all of it");
            yield break;
        }

        [UnityTest]
        public IEnumerator Heist_StopsAtTheLimitOfTheNight()
        {
            Assert.That(EconomyManager.Instance.GetStealable(TeamManager.TEAM_B), Is.EqualTo(LIMIT));
            for (int trip = 0; trip < LIMIT / TRIP; trip++)
            {
                yield return Steal(thief, rival);
                UseVault(thief, own);
            }
            AssertMoney(START + LIMIT, START - LIMIT, 0, "after the last trip");

            Assert.That(EconomyManager.Instance.GetStealable(TeamManager.TEAM_B), Is.Zero);
            UseVault(thief, rival);
            Assert.That(!thief.IsStealing);
        }

        [UnityTest]
        public IEnumerator Thief_IsSlowerAndTheSlowdownMultipliesWithABoost()
        {
            var movement = thief.GetComponent<PlayerMovement>();
            var body = thief.GetComponent<Rigidbody>();
            float Speed()
            {
                body.isKinematic = false;
                Set(movement, "moveInput", Vector2.up);
                Call(movement, "FixedUpdate");
                float speed = new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude;
                body.isKinematic = true;
                return speed;
            }

            float normal = Speed();
            yield return Steal(thief, rival);
            Assert.That(Speed(), Is.EqualTo(normal * 0.5f).Within(0.01f), "carrying");

            movement.SetSpeedMultiplier("shoes", 1.2f);
            Assert.That(Speed(), Is.EqualTo(normal * 0.6f).Within(0.01f), "carrying with a boost");

            UseVault(thief, own);
            Assert.That(Speed(), Is.EqualTo(normal * 1.2f).Within(0.01f), "after putting in");
        }

        // --- Dropped money ---

        [UnityTest]
        public IEnumerator DeadThief_DropsTheMoneyOnTheGroundAndDoesNotPickItUp()
        {
            yield return Steal(thief, rival);
            Place(thief, new Vector3(0f, 1.2f, -5f)); // in the air, in a jump
            Kill(thief);
            AssertMoney(START, START - TRIP, 0, "after dying");

            yield return Frames(5);
            var bag = DroppedMoney.All.Single();
            Assert.That(bag.Amount.Value, Is.EqualTo(TRIP));
            Assert.That(bag.transform.position.y, Is.EqualTo(0f).Within(0.05f), "not on the ground");

            Place(thief, bag.transform.position);
            yield return Frames(2);
            AssertMoney(START, START - TRIP, 0, "while still dead");

            StandUp(thief);
            yield return Frames(2);
            AssertMoney(START, START - TRIP, TRIP, "after getting up on the spot");
            Assert.That(DroppedMoney.All, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Thief_StealsAgainAfterGettingUpOnTheSpot_ButNotBefore()
        {
            Place(thief, NextTo(rival));
            Kill(thief);
            Call(thief, "UseVault");
            Assert.That(!thief.IsStealing, "steals while dead");

            StandUp(thief);
            yield return Steal(thief, rival);
        }

        [UnityTest]
        public IEnumerator DroppedMoney_GoesHomeWithItsOwnersAndOnWithARival()
        {
            var defender = AddPlayer(101, TeamManager.TEAM_B);
            var partner = AddPlayer(102, TeamManager.TEAM_A);
            Vector3 place = new(0f, 0f, -5f);

            yield return Steal(thief, rival);
            Place(thief, place);
            Kill(thief);
            Place(partner, place);
            yield return Frames(2);
            Assert.That(partner.CarriedMoney.Value, Is.EqualTo(TRIP), "partner");
            Assert.That(Money(TeamManager.TEAM_B), Is.EqualTo(START - TRIP));

            Kill(partner, 101);
            Place(defender, place);
            yield return Frames(2);
            Assert.That(defender.CarriedMoney.Value, Is.Zero, "defender");
            AssertMoney(START, START, 0, "after the defender walked over the bag");
            Assert.That(DroppedMoney.All, Is.Empty);
            Assert.That(EconomyManager.Instance.GetStealable(TeamManager.TEAM_B), Is.EqualTo(LIMIT));
        }

        [UnityTest]
        public IEnumerator LeavingThief_DropsTheMoney()
        {
            var partner = AddPlayer(102, TeamManager.TEAM_A);
            yield return Steal(partner, rival);
            Place(partner, new Vector3(0f, 0f, -5f));
            partner.NetworkObject.Despawn();

            Assert.That(DroppedMoney.All.Single().Amount.Value, Is.EqualTo(TRIP));
            Assert.That(Total(), Is.EqualTo(2 * START));
        }

        [UnityTest]
        public IEnumerator DroppedMoney_WithNoGroundBelowGoesHome()
        {
            yield return Steal(thief, rival);
            Place(thief, new Vector3(500f, 0f, 500f));
            Kill(thief);
            AssertMoney(START, START, 0, "after falling off the map");
        }

        [UnityTest]
        public IEnumerator NightEnd_SendsCarriedAndDroppedMoneyHome(
            [Values(GameState.RoundEnd, GameState.GameOver)] GameState next)
        {
            var partner = AddPlayer(102, TeamManager.TEAM_A);
            yield return Steal(partner, rival);
            Place(partner, new Vector3(0f, 0f, -5f));
            Kill(partner);
            yield return Steal(thief, rival);
            AssertMoney(START, START - LIMIT, TRIP, "before the end");

            GameManager.Instance.DebugForceState(next);
            AssertMoney(START, START, 0, "after the night");
            yield return null;
            Assert.That(DroppedMoney.All, Is.Empty);
        }

        // --- Notices ---

        /// <summary>What the local player reads now, null when nothing. Forgets it, so that every notice is seen once.</summary>
        private static string TakeNotice()
        {
            var panel = (GameObject)typeof(NoticeUI).GetField("panel", PRIVATE).GetValue(NoticeUI.Instance);
            string text = panel.activeSelf ? panel.GetComponentInChildren<TMPro.TMP_Text>().text : null;
            panel.SetActive(false);
            return text;
        }

        [UnityTest]
        public IEnumerator Notices_TellTheRobbedTeamAboutTheTheftAndTheReturn([Values] bool alarm)
        {
            settings.stealAlarm = alarm;
            var robber = AddPlayer(101, TeamManager.TEAM_B);
            TakeNotice();

            yield return Steal(robber, own);
            Assert.That(TakeNotice(), Is.EqualTo(alarm ? $"${TRIP} was stolen" : null));

            Place(thief, robber.transform.position); // the defender stands where the bag falls
            Kill(robber, thief.OwnerClientId);
            yield return Frames(3);
            Assert.That(Money(TeamManager.TEAM_A), Is.EqualTo(START));
            Assert.That(TakeNotice(), Is.EqualTo($"${TRIP} is back in the vault"));

            StandUp(robber);
            yield return Steal(robber, own);
            TakeNotice();
            UseVault(robber, rival);
            Assert.That(Money(TeamManager.TEAM_B), Is.EqualTo(START + TRIP));
            yield return Frames(2);
            Assert.That(TakeNotice(), Is.Null, "the rival's delivery");
        }

        [UnityTest]
        public IEnumerator Notices_TellTheThiefsTeamOnlyAboutTheDelivery()
        {
            var defender = AddPlayer(101, TeamManager.TEAM_B);
            var partner = AddPlayer(102, TeamManager.TEAM_A);
            TakeNotice();

            yield return Steal(partner, rival);
            Assert.That(TakeNotice(), Is.Null, "the theft");
            UseVault(partner, own);
            Assert.That(TakeNotice(), Is.EqualTo($"${TRIP} brought home"));

            yield return Steal(partner, rival);
            Place(defender, partner.transform.position);
            Kill(partner, 101);
            yield return Frames(3);
            Assert.That(Money(TeamManager.TEAM_B), Is.EqualTo(START - TRIP), "the bag did not go home");
            Assert.That(TakeNotice(), Is.Null, "the return");
        }

        [UnityTest]
        public IEnumerator Notices_AddUpWhatComesBackWhenTheNightEnds()
        {
            var first = AddPlayer(101, TeamManager.TEAM_B);
            var second = AddPlayer(103, TeamManager.TEAM_B);
            yield return Steal(first, own);
            yield return Steal(second, own);
            TakeNotice();

            GameManager.Instance.DebugForceState(GameState.RoundEnd);
            yield return Frames(2);
            Assert.That(TakeNotice(), Is.EqualTo($"${LIMIT} is back in the vault"));
        }

        [UnityTest]
        public IEnumerator Money_IsNeverCreatedOrLostInWildNights()
        {
            settings.stealSeconds = 0f; // done in the next frame
            var random = new System.Random(4711);
            var ids = new Dictionary<ulong, int>
            {
                { NetworkManager.ServerClientId, TeamManager.TEAM_A },
                { 101, TeamManager.TEAM_B }, { 102, TeamManager.TEAM_A }, { 103, TeamManager.TEAM_B }
            };
            foreach (var id in ids.Where(p => p.Key != NetworkManager.ServerClientId))
                AddPlayer(id.Key, id.Value);

            int thefts = 0, drops = 0, lowestA = 0, lowestB = 0;
            for (int step = 0; step < 600; step++)
            {
                if (step % 60 == 0)
                {
                    GameManager.Instance.DebugForceState(GameState.DayPhase); // not RoundEnd: a match has fewer rounds
                    Assert.That(Money(TeamManager.TEAM_A) + Money(TeamManager.TEAM_B), Is.EqualTo(2 * START), "after a night");
                    GameManager.Instance.DebugForceState(GameState.NightPhase);
                    lowestA = Money(TeamManager.TEAM_A) - EconomyManager.Instance.GetStealable(TeamManager.TEAM_A);
                    lowestB = Money(TeamManager.TEAM_B) - EconomyManager.Instance.GetStealable(TeamManager.TEAM_B);
                    yield return null; // the bags of the last night are gone
                }

                var player = PlayerHeist.All[random.Next(PlayerHeist.All.Count)];
                int bags = DroppedMoney.All.Count;
                int carried = PlayerHeist.All.Sum(p => p.CarriedMoney.Value);
                int action = random.Next(10);
                if (action < 5)
                    UseVault(player, random.Next(2) == 0 ? own : rival);
                else if (action < 7)
                {
                    if (player.GetComponent<PlayerHealth>().IsDead) StandUp(player);
                    else Kill(player);
                }
                else if (action == 7 && DroppedMoney.All.Count > 0)
                    Place(player, DroppedMoney.All[random.Next(DroppedMoney.All.Count)].transform.position);
                else if (action == 8 && player != thief)
                {
                    ulong id = player.OwnerClientId;
                    player.NetworkObject.Despawn();
                    AddPlayer(id, ids[id]);
                }
                else
                    Place(player, new Vector3(random.Next(-10, 10), 0f, random.Next(-9, -4)));

                if (DroppedMoney.All.Count > bags) drops++;
                yield return null;
                if (PlayerHeist.All.Sum(p => p.CarriedMoney.Value) > carried) thefts++;

                string when = $"step {step}, action {action}";
                Assert.That(Total(), Is.EqualTo(2 * START), when);
                Assert.That(Money(TeamManager.TEAM_A), Is.GreaterThanOrEqualTo(lowestA), when);
                Assert.That(Money(TeamManager.TEAM_B), Is.GreaterThanOrEqualTo(lowestB), when);
            }
            Assert.That(thefts, Is.GreaterThan(10), "too few thefts to prove anything");
            Assert.That(drops, Is.GreaterThan(10), "too few drops to prove anything");

            Debug.Log($"OUT {thefts} thefts, {drops} drops");
        }
    }
}
#endif
