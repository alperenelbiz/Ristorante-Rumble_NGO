#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>Which sounds start when. Counts what AudioManager keeps track of, so no sound card is needed.</summary>
    public class SoundTests
    {
        private const int PIZZA = 0;

        private AudioManager Sounds => AudioManager.Instance;
        private Restaurant own;
        private Restaurant rival;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // It outlives scenes, and the last test may still be heard
            if (Sounds != null) Object.DestroyImmediate(Sounds.gameObject);
            yield return StartHost("Assets/Scenes/Game.unity");
            Object.FindFirstObjectByType<CustomerSpawner>().StopAllCoroutines();
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, TeamManager.TEAM_A);
            own = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_A);
            rival = RestaurantRegistry.GetByTeamId(TeamManager.TEAM_B);
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            MoveTo(own.transform.position + new Vector3(3f, 0f, 3f));
            yield return Frames(3);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        private static CustomerAgent SpawnSeatedCustomer(Restaurant restaurant)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Customer/Customer.prefab");
            var customer = Object.Instantiate(prefab, restaurant.transform.position + new Vector3(3f, 0f, 5f), Quaternion.identity).GetComponent<CustomerAgent>();
            customer.NetworkObject.Spawn();
            customer.StopAllCoroutines();
            SetState(customer, CustomerState.Seated);
            return customer;
        }

        private static void SetState(CustomerAgent customer, CustomerState state) =>
            ((NetworkVariable<CustomerState>)typeof(CustomerAgent).GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(customer)).Value = state;

        private static void SetStatus(CookingStation station, CookingStatus status) =>
            station.StationState.Value = new CookingStationData { StationId = station.StationId, RecipeIndex = PIZZA, Status = status };

        [UnityTest]
        public IEnumerator Kitchen_SizzlesWhileCookingThenRingsOnce()
        {
            var station = own.CookingStations[0];
            station.enabled = false; // stays in the state this test gives it

            SetStatus(station, CookingStatus.Cooking);
            yield return Frames(3);
            Assert.That(Sounds.CountPlaying(SoundId.CookingLoop), Is.EqualTo(1), "sizzle");

            SetStatus(station, CookingStatus.Done);
            yield return Frames(3);
            Assert.That(Sounds.CountPlaying(SoundId.CookingLoop), Is.Zero, "sizzle after it is done");
            Assert.That(Sounds.CountPlaying(SoundId.DishReady), Is.EqualTo(1), "ready");
            Assert.That(Sounds.CountPlaying(SoundId.Burned), Is.Zero, "burned too early");

            SetStatus(station, CookingStatus.Burned);
            yield return Frames(3);
            Assert.That(Sounds.CountPlaying(SoundId.Burned), Is.EqualTo(1), "burned");
        }

        [UnityTest]
        public IEnumerator Orders_OnlyOfTheOwnRestaurantRing()
        {
            rival.TryCreateOrder(1001, PIZZA, 30f);
            yield return Frames(2);
            Assert.That(Sounds.CountPlaying(SoundId.OrderArrived), Is.Zero, "rival");

            own.TryCreateOrder(1002, PIZZA, 30f);
            yield return Frames(2);
            Assert.That(Sounds.CountPlaying(SoundId.OrderArrived), Is.EqualTo(1), "own");
        }

        [UnityTest]
        public IEnumerator Money_OnlyRingsWhenTheOwnTeamGetsSome()
        {
            EconomyManager.Instance.AddMoney(TeamManager.TEAM_B, 50);
            EconomyManager.Instance.SpendMoney(TeamManager.TEAM_A, 50);
            yield return Frames(2);
            Assert.That(Sounds.CountPlaying(SoundId.Money), Is.Zero);

            EconomyManager.Instance.AddMoney(TeamManager.TEAM_A, 10);
            yield return Frames(2);
            Assert.That(Sounds.CountPlaying(SoundId.Money), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Customer_WhoIsServedOrLosesPatienceIsHeard()
        {
            var served = SpawnSeatedCustomer(own);
            var angry = SpawnSeatedCustomer(own);
            yield return Frames(2);

            SetState(served, CustomerState.Eating);
            SetState(angry, CustomerState.Leaving);
            yield return Frames(2);
            Assert.That(Sounds.CountPlaying(SoundId.Served), Is.EqualTo(1));
            yield return WaitUntil(() => Sounds.CountPlaying(SoundId.CustomerAngry) == 1, "the angry customer");
        }

        [UnityTest]
        public IEnumerator EndOfDay_IsNotAngerOrPuttingDown()
        {
            Player.CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Dish, ItemIndex = PIZZA };
            SpawnSeatedCustomer(own);
            SpawnSeatedCustomer(own);
            yield return Frames(2);

            GameEvents.DayPhaseCleanup();
            GameManager.Instance.CurrentState.Value = GameState.Transition;

            Assert.That(!Player.IsCarrying);
            float end = Time.time + 0.6f;
            while (Time.time < end)
            {
                yield return null;
                Assert.That(Sounds.CountPlaying(SoundId.CustomerAngry), Is.Zero, "anger");
                Assert.That(Sounds.CountPlaying(SoundId.Put), Is.Zero, "putting down");
            }
        }

        [UnityTest]
        public IEnumerator Hands_TakingAndPuttingAreHeard()
        {
            Player.CarriedItem.Value = new CarriedItemData { ItemType = CarriedItemType.Ingredient, ItemIndex = 0 };
            yield return Frames(2);
            Assert.That(Sounds.CountPlaying(SoundId.Take), Is.EqualTo(1));

            Player.CarriedItem.Value = CarriedItemData.Empty;
            yield return Frames(3);
            Assert.That(Sounds.CountPlaying(SoundId.Put), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Phases_ChangeTheMusicAndAnnounceTheNightOnce()
        {
            Assert.That(Sounds.Track, Is.EqualTo(MusicTrack.Day));

            GameManager.Instance.CurrentState.Value = GameState.Transition;
            Assert.That(Sounds.Track, Is.EqualTo(MusicTrack.Night));
            Assert.That(Sounds.CountPlaying(SoundId.PhaseNight), Is.EqualTo(1));

            GameManager.Instance.CurrentState.Value = GameState.GameOver;
            Assert.That(Sounds.Track, Is.EqualTo(MusicTrack.Menu));
            yield break;
        }

        [UnityTest]
        public IEnumerator MatchEnd_StopsTheKitchenAndPlaysOneJingle()
        {
            own.CookingStations[0].StartCooking(PIZZA);
            own.CookingStations[1].StartCooking(1);
            yield return Frames(3);
            Assert.That(Sounds.CountPlaying(SoundId.CookingLoop), Is.GreaterThan(0), "before");

            EconomyManager.Instance.AddMoney(TeamManager.TEAM_A, 500); // decides a match with equal reputation
            GameManager.Instance.DebugForceState(GameState.GameOver);
            yield return Frames(3);
            Assert.That(Sounds.CountPlaying(SoundId.CookingLoop), Is.Zero, "after");
            Assert.That(Sounds.CountPlaying(SoundId.Win), Is.EqualTo(1));
            Assert.That(Sounds.CountPlaying(SoundId.Lose), Is.Zero);
            Assert.That(Sounds.Track, Is.EqualTo(MusicTrack.Menu));
        }

        [UnityTest]
        public IEnumerator LastSeconds_TickOncePerSecondEvenWhenTheClockIsCorrected()
        {
            GameManager.Instance.enabled = false; // its own clock would tick in between
            GameEvents.PhaseTimerUpdated(Sounds.Library.tickFromSeconds + 1f);
            Assert.That(Sounds.CountPlaying(SoundId.Tick), Is.Zero, "too early");

            GameEvents.PhaseTimerUpdated(4.9f);
            Assert.That(Sounds.CountPlaying(SoundId.Tick), Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(0.3f); // the tick is over

            GameEvents.PhaseTimerUpdated(5.1f);
            GameEvents.PhaseTimerUpdated(4.9f);
            GameEvents.PhaseTimerUpdated(-0.1f);
            Assert.That(Sounds.CountPlaying(SoundId.Tick), Is.Zero, "same second again");

            GameEvents.PhaseTimerUpdated(3.9f);
            Assert.That(Sounds.CountPlaying(SoundId.Tick), Is.EqualTo(1), "next second");
        }

        [UnityTest]
        public IEnumerator Shots_TheNearestOnesWinAndFarOnesAreNotPlayed()
        {
            Vector3 here = Player.transform.position;
            var shot = Sounds.Library.Get(SoundId.Shot);
            yield return Frames(2);

            Assert.That(!Sounds.Play(SoundId.Shot, here + Vector3.right * (shot.silentDistance + 5f)), "out of earshot");

            for (int i = 0; i < shot.maxSimultaneous + 4; i++)
                Sounds.Play(SoundId.Shot, here + Vector3.right * 20f);
            Assert.That(Sounds.CountPlaying(SoundId.Shot), Is.EqualTo(shot.maxSimultaneous));

            Assert.That(!Sounds.Play(SoundId.Shot, here + Vector3.right * 25f), "farther than all others");
            Assert.That(Sounds.Play(SoundId.Shot, here), "the own shot");
            Assert.That(Sounds.CountPlaying(SoundId.Shot), Is.EqualTo(shot.maxSimultaneous));
        }

        [UnityTest]
        public IEnumerator Health_TellsHitDeathAndRespawnApart()
        {
            var player = Player.GetComponent<PlayerSounds>();
            player.OnHealthChanged(100, 100);
            player.OnHealthChanged(60, 100); // healed at the start of a phase
            Assert.That(Sounds.CountPlaying(SoundId.Hit) + Sounds.CountPlaying(SoundId.Respawn), Is.Zero);

            player.OnHealthChanged(150, 100); // the boost ends in the morning
            Assert.That(Sounds.CountPlaying(SoundId.Hit), Is.Zero, "by day");

            GameManager.Instance.DebugForceState(GameState.NightPhase);
            player.OnHealthChanged(100, 60);
            Assert.That(Sounds.CountPlaying(SoundId.Hit), Is.EqualTo(1));
            player.OnHealthChanged(60, 0);
            Assert.That(Sounds.CountPlaying(SoundId.Death), Is.EqualTo(1));
            player.OnHealthChanged(0, 100);
            Assert.That(Sounds.CountPlaying(SoundId.Respawn), Is.EqualTo(1));
            yield break;
        }

        [UnityTest]
        public IEnumerator Fight_IsHeard()
        {
            var combat = Player.GetComponent<PlayerCombat>();
            var health = Player.GetComponent<PlayerHealth>();
            void Call(string method) => typeof(PlayerCombat).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(combat, null);
            GameManager.Instance.DebugForceState(GameState.NightPhase);
            yield return Frames(2);

            Call("Fire");
            Assert.That(Sounds.CountPlaying(SoundId.Shot), Is.EqualTo(1));
            Call("HitConfirmedRpc");
            Assert.That(Sounds.CountPlaying(SoundId.HitConfirmed), Is.EqualTo(1));
            Call("ReloadRpc");
            yield return Frames(2);
            Assert.That(Sounds.CountPlaying(SoundId.Reload), Is.EqualTo(1));
            health.TakeDamage(1, ulong.MaxValue);
            Assert.That(Sounds.CountPlaying(SoundId.Hit), Is.EqualTo(1));
            health.TakeDamage(health.MaxHealth, ulong.MaxValue);
            Assert.That(Sounds.CountPlaying(SoundId.Death), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator OneListener_StandsAtThePlayer()
        {
            yield return Frames(2);
            var listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
            Assert.That(System.Array.FindAll(listeners, l => l.enabled).Length, Is.EqualTo(1));
            var ears = System.Array.Find(listeners, l => l.enabled);
            Assert.That(Vector3.Distance(ears.transform.position, Player.transform.position), Is.LessThan(2f));
        }
    }
}
#endif
