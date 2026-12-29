#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>Players carry the ingredients from the boxes to the stations.</summary>
    public class CarryTests
    {
        private const int OWN = TeamManager.TEAM_A;
        private const int RIVAL = TeamManager.TEAM_B;
        private const ulong HOST = NetworkManager.ServerClientId;

        private Restaurant own;
        private CookingStation oven;
        private CookingStation grill;
        private int pizza;
        private int burger;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            Object.FindFirstObjectByType<CustomerSpawner>().StopAllCoroutines();
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            TeamManager.Instance.AssignPlayerToTeam(HOST, OWN);
            SetCarrying(true);
            own = RestaurantRegistry.GetByTeamId(OWN);
            oven = own.CookingStations.First(s => s.StationType == CookingStationType.Oven);
            grill = own.CookingStations.First(s => s.StationType == CookingStationType.Grill);
            pizza = RecipeFor(oven);
            burger = RecipeFor(grill);
            DoNotQueueNotices();
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static RecipeDatabase Database => RecipeDatabase.Instance;

        private static int RecipeFor(CookingStation station) =>
            Enumerable.Range(0, Database.RecipeCount).First(i => Database.GetRecipe(i).requiredStation == station.StationType);

        private static int[] PartsOf(int recipe) =>
            Database.GetRecipe(recipe).EachIngredient().Select(Database.GetIngredientIndex).ToArray();

        // Something the other recipe needs and this one does not
        private static int NotIn(int recipe) => Enumerable.Range(0, Database.IngredientCount).First(i => !PartsOf(recipe).Contains(i));

        private static int[] StockOf(int team) =>
            Enumerable.Range(0, Database.IngredientCount).Select(i => StockManager.Instance.GetStock(team, i)).ToArray();

        private static void EmptyStock(int ingredient)
        {
            while (StockManager.Instance.TryTake(OWN, ingredient)) { }
        }

        private static string Notice => NoticeUI.Instance.GetComponentsInChildren<TMP_Text>().Select(t => t.text).LastOrDefault();

        private static void Send(PlayerInteraction who, string rpc, params object[] args) => typeof(PlayerInteraction)
            .GetMethod(rpc, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(who, args);

        private static PlayerInteraction SpawnMate()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player Animated.prefab");
            var mate = Object.Instantiate(prefab, Player.transform.position, Quaternion.identity);
            mate.GetComponent<NetworkObject>().Spawn();
            return mate.GetComponent<PlayerInteraction>();
        }

        private static void StandAt(Component target) => MoveTo(target.transform.position + Vector3.back);
        private IngredientSource BoxOf(int ingredient) => own.IngredientSources.First(s => s.IngredientIndex == ingredient);

        private void Take(int ingredient, PlayerInteraction who = null)
        {
            StandAt(BoxOf(ingredient));
            Send(who != null ? who : Player, "PickUpIngredientRpc", ingredient);
        }

        private static void Deliver(CookingStation station, PlayerInteraction who = null)
        {
            StandAt(station);
            Send(who != null ? who : Player, "DeliverIngredientRpc", station.NetworkObjectId);
        }

        private static void Choose(CookingStation station, int recipe)
        {
            StandAt(station);
            NetworkTestSession.Send("StartCookingRpc", station.NetworkObjectId, recipe);
        }

        private static void Cancel(CookingStation station, int recipe)
        {
            StandAt(station);
            NetworkTestSession.Send("CancelRecipeRpc", station.NetworkObjectId, recipe);
        }

        private static IEnumerator PressE()
        {
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            NetworkTestSession.Send("TryInteract");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Box_GivesOneFromTheStockAndTakesItBack()
        {
            int[] before = StockOf(OWN), rival = StockOf(RIVAL);
            int ingredient = PartsOf(pizza)[0], other = PartsOf(pizza)[1];

            Take(ingredient);
            Assert.That(Player.CarriedItem.Value.ItemIndex, Is.EqualTo(ingredient));
            Assert.That(StockOf(OWN)[ingredient], Is.EqualTo(before[ingredient] - 1));
            Assert.That(StockOf(OWN).Sum(), Is.EqualTo(before.Sum() - 1));

            StandAt(BoxOf(other));
            NetworkTestSession.Send("ReturnIngredientRpc", other);
            Assert.That(Player.IsCarrying, "wrong box");
            Assert.That(Notice, Does.StartWith("This box is not for"));

            StandAt(BoxOf(ingredient));
            NetworkTestSession.Send("ReturnIngredientRpc", ingredient);
            Assert.That(!Player.IsCarrying);
            Assert.That(StockOf(OWN), Is.EqualTo(before), "put back");

            Take(ingredient);
            NetworkTestSession.Send("DropItemRpc");
            Assert.That(!Player.IsCarrying);
            Assert.That(StockOf(OWN), Is.EqualTo(before), "dropped");
            Assert.That(StockOf(RIVAL), Is.EqualTo(rival), "rival");
            yield break;
        }

        [UnityTest]
        public IEnumerator EmptyBox_GivesNothingAndSaysWhy()
        {
            int ingredient = PartsOf(pizza)[0];
            EmptyStock(ingredient);
            Take(ingredient);
            Assert.That(!Player.IsCarrying);
            Assert.That(StockOf(OWN)[ingredient], Is.Zero);
            Assert.That(Notice, Is.EqualTo($"No {Database.GetIngredient(ingredient).ingredientName} left, the shop sells more"));
            yield break;
        }

        [UnityTest]
        public IEnumerator Cooking_StartsWithTheLastIngredientInAnyOrder()
        {
            foreach (bool reversed in new[] { false, true })
            {
                int[] before = StockOf(OWN);
                Choose(oven, pizza);
                Assert.That(oven.IsWaiting);
                Assert.That(StockOf(OWN), Is.EqualTo(before), "choosing is free");

                int[] parts = reversed ? PartsOf(pizza).Reverse().ToArray() : PartsOf(pizza);
                foreach (int part in parts)
                {
                    Assert.That(oven.IsWaiting, "started too early");
                    Assert.That(oven.Needs(part));
                    Take(part);
                    Deliver(oven);
                    Assert.That(!Player.IsCarrying);
                }

                Assert.That(oven.IsCooking);
                Assert.That(StockOf(OWN), Is.EqualTo(before.Select((amount, i) => amount - parts.Count(p => p == i))));
                oven.ClearStation();
                Assert.That(StockOf(OWN).Sum(), Is.EqualTo(before.Sum() - parts.Length), "cooked ingredients are gone");
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator WrongOrSecondIngredient_IsRefusedAndStaysInTheHand()
        {
            int part = PartsOf(pizza)[0], wrong = NotIn(pizza);
            Choose(oven, pizza);

            Take(wrong);
            Deliver(oven);
            Assert.That(Player.CarriedItem.Value.ItemIndex, Is.EqualTo(wrong));
            Assert.That(Notice, Does.Contain("does not need"));
            NetworkTestSession.Send("DropItemRpc");

            Take(part);
            Deliver(oven);
            int delivered = oven.StationState.Value.Delivered;
            Take(part);
            Deliver(oven);
            Assert.That(Player.IsCarrying, "second one");
            Assert.That(oven.StationState.Value.Delivered, Is.EqualTo(delivered));
            Assert.That(Notice, Does.Contain("already has"));

            oven.StationState.Value = new CookingStationData { StationId = oven.StationId, RecipeIndex = pizza, Status = CookingStatus.Done };
            Deliver(oven);
            Assert.That(Player.IsCarrying && oven.IsDone, "at a finished dish");
            Assert.That(Notice, Does.Contain("empty hands"));
            yield break;
        }

        [UnityTest]
        public IEnumerator FittingIngredient_ChoosesTheOnlyRecipeThatNeedsIt()
        {
            Take(NotIn(pizza));
            Deliver(oven);
            Assert.That(oven.IsIdle && Player.IsCarrying, "nothing fits");
            Assert.That(Notice, Does.StartWith("Nothing cooked here needs"));
            NetworkTestSession.Send("DropItemRpc");

            Take(PartsOf(pizza)[1]);
            Deliver(oven);
            Assert.That(oven.IsWaiting && !Player.IsCarrying);
            Assert.That(oven.StationState.Value.RecipeIndex, Is.EqualTo(pizza));
            Assert.That(!oven.Needs(PartsOf(pizza)[1]) && oven.Needs(PartsOf(pizza)[0]));
            yield break;
        }

        [UnityTest]
        public IEnumerator FittingIngredient_WithTwoPossibleRecipesOpensThePanel()
        {
            int shared = PartsOf(pizza).Intersect(PartsOf(burger)).First();
            var other = Database.GetRecipe(burger);
            var station = other.requiredStation;
            other.requiredStation = CookingStationType.Any;
            try
            {
                Take(shared);
                Deliver(oven);
                Assert.That(oven.IsIdle && Player.IsCarrying);
                Assert.That(Notice, Is.EqualTo("Choose a recipe first"));

                yield return PressE();
                Assert.That(RecipeSelectUI.Instance.IsOpen);
                Assert.That(RecipeSelectUI.Instance.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("RecipeButton")), Is.EqualTo(2));
            }
            finally
            {
                other.requiredStation = station;
            }
        }

        [UnityTest]
        public IEnumerator Cancel_GivesTheIngredientsBack()
        {
            int[] before = StockOf(OWN);
            Take(PartsOf(pizza)[0]);
            Deliver(oven);
            Take(PartsOf(pizza)[2]);
            Deliver(oven);

            Cancel(oven, burger);
            Assert.That(oven.IsWaiting, "somebody else's idea of the recipe");

            Cancel(oven, pizza);
            Assert.That(oven.IsIdle);
            Assert.That(StockOf(OWN), Is.EqualTo(before));

            foreach (int part in PartsOf(pizza))
            {
                Take(part);
                Deliver(oven);
            }
            Cancel(oven, pizza);
            Assert.That(oven.IsCooking, "too late to cancel");
            yield break;
        }

        [UnityTest]
        public IEnumerator EndOfTheDay_BringsHandsAndStationsBackToTheStock()
        {
            int[] before = StockOf(OWN);
            Take(PartsOf(pizza)[0]);
            Deliver(oven);
            Take(PartsOf(burger)[1]);
            Deliver(grill);
            Take(PartsOf(pizza)[1]);

            GameEvents.DayPhaseCleanup();

            Assert.That(oven.IsIdle && grill.IsIdle && !Player.IsCarrying);
            Assert.That(StockOf(OWN), Is.EqualTo(before));

            GameEvents.DayPhaseCleanup();
            Assert.That(StockOf(OWN), Is.EqualTo(before), "only once");
            yield break;
        }

        [UnityTest]
        public IEnumerator CarrierWhoLeaves_LeavesTheIngredientToTheTeam([Values] bool teamForgetsFirst)
        {
            int[] before = StockOf(OWN);
            var mate = SpawnMate();
            Take(PartsOf(pizza)[0], mate);
            Assert.That(mate.IsCarrying);
            Assert.That(StockOf(OWN).Sum(), Is.EqualTo(before.Sum() - 1));

            if (teamForgetsFirst) TeamManager.Instance.RemovePlayer(HOST);
            mate.NetworkObject.Despawn();

            Assert.That(StockOf(OWN), Is.EqualTo(before));
            yield break;
        }

        [UnityTest]
        public IEnumerator CarrierWhoLeaves_LeavesTheDishToTheTeam([Values] bool teamForgetsFirst, [Values] bool counterIsFull)
        {
            var counter = own.ServingCounter;
            if (counterIsFull)
                while (counter.AddDish(burger)) { }
            int[] before = StockOf(OWN);
            int dishes = counter.GetDishCount();
            var mate = SpawnMate();
            oven.StationState.Value = new CookingStationData { StationId = oven.StationId, RecipeIndex = pizza, Status = CookingStatus.Done };
            StandAt(oven);
            Send(mate, "CollectDishRpc", oven.NetworkObjectId);
            Assert.That(mate.IsCarrying);

            if (teamForgetsFirst) TeamManager.Instance.RemovePlayer(HOST);
            mate.NetworkObject.Despawn();

            Assert.That(counter.GetDishCount(), Is.EqualTo(counterIsFull ? dishes : dishes + 1));
            Assert.That(counter.HasDish(pizza), Is.EqualTo(!counterIsFull));
            Assert.That(StockOf(OWN), Is.EqualTo(before.Select((amount, i) =>
                amount + (counterIsFull ? PartsOf(pizza).Count(p => p == i) : 0))));
            yield break;
        }

        [UnityTest]
        public IEnumerator FreeIngredientAfterADish_AddsNothingToTheStock()
        {
            SetCarrying(false);
            own.ServingCounter.AddDish(pizza);
            StandAt(own.ServingCounter);
            NetworkTestSession.Send("TakeDishRpc", own.ServingCounter.NetworkObjectId);
            NetworkTestSession.Send("PlaceDishRpc", own.ServingCounter.NetworkObjectId);
            int[] before = StockOf(OWN);

            Take(PartsOf(pizza)[0]);
            Assert.That(Player.IsCarrying);
            NetworkTestSession.Send("DropItemRpc");
            Assert.That(StockOf(OWN), Is.EqualTo(before));
            yield break;
        }

        [Test]
        public void OnlyTheServerSendsMessagesToPlayers()
        {
            var open = from type in typeof(PlayerInteraction).Assembly.GetTypes()
                       from method in type.GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                                                      System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly)
                       from rpc in method.GetCustomAttributesData().Where(a => a.AttributeType == typeof(RpcAttribute))
                       where (SendTo)System.Convert.ToInt32(rpc.ConstructorArguments[0].Value) != SendTo.Server
                       where !rpc.NamedArguments.Any(a => a.MemberName == "InvokePermission" &&
                                                          System.Convert.ToInt32(a.TypedValue.Value) == (int)RpcInvokePermission.Server)
                       select $"{type.Name}.{method.Name}";
            Assert.That(open, Is.Empty);
        }

        [UnityTest]
        public IEnumerator TwoPlayersWithTheLastIngredient_OneStartsTheOtherKeepsIt()
        {
            var mate = SpawnMate();
            int[] parts = PartsOf(burger);
            Take(parts[0]);
            Deliver(grill);
            int[] before = StockOf(OWN);

            Take(parts[1]);
            Take(parts[1], mate);
            Deliver(grill);
            Deliver(grill, mate);

            Assert.That(grill.IsCooking);
            Assert.That(!Player.IsCarrying && mate.IsCarrying);
            Assert.That(Notice, Does.Contain("in use"));
            Assert.That(StockOf(OWN)[parts[1]], Is.EqualTo(before[parts[1]] - 2));
            yield break;
        }

        [UnityTest]
        public IEnumerator TwoPlayers_FillOneStationTogether()
        {
            var mate = SpawnMate();
            int[] parts = PartsOf(pizza);
            Choose(oven, pizza);
            Take(parts[2], mate);
            Take(parts[0]);
            Deliver(oven, mate);
            Deliver(oven);
            Assert.That(oven.IsWaiting);
            Take(parts[1], mate);
            Deliver(oven, mate);
            Assert.That(oven.IsCooking);
            yield break;
        }

        [UnityTest]
        public IEnumerator NothingIsLostOrDoubled_WhateverThePlayersDo([Values(1, 2, 3)] int seed)
        {
            var random = new System.Random(seed);
            var stations = new[] { oven, grill };
            var players = new List<PlayerInteraction> { Player, SpawnMate(), SpawnMate() };
            int[] cooked = new int[Database.IngredientCount];
            for (int i = 0; i < cooked.Length; i++) StockManager.Instance.Add(OWN, i, 20);
            int[] start = StockOf(OWN);
            int started = 0;

            for (int step = 0; step < 2000; step++)
            {
                var who = players[random.Next(players.Count)];
                var station = stations[random.Next(2)];
                int ingredient = random.Next(cooked.Length);
                int action = random.Next(20);
                bool wasWaiting = station.IsWaiting;

                if (action < 7) Take(ingredient, who);
                else if (action < 14) Deliver(station, who);
                else if (action == 14) { StandAt(BoxOf(ingredient)); Send(who, "ReturnIngredientRpc", ingredient); }
                else if (action == 15) Send(who, "DropItemRpc");
                else if (action == 16) Choose(station, random.Next(Database.RecipeCount));
                else if (action == 17) Cancel(station, station.StationState.Value.RecipeIndex);
                else if (action == 18 && random.Next(4) == 0) GameEvents.DayPhaseCleanup();
                else if (action == 19 && who != Player)
                {
                    who.NetworkObject.Despawn();
                    players.Remove(who);
                    MoveTo(own.transform.position);
                    players.Add(SpawnMate());
                }

                if (station.IsCooking)
                {
                    Assert.That(wasWaiting, $"step {step}: cooking without waiting");
                    foreach (int part in PartsOf(station.StationState.Value.RecipeIndex)) cooked[part]++;
                    started++;
                    station.ClearStation();
                }

                int[] all = StockOf(OWN);
                foreach (var player in players.Where(p => p.IsCarrying)) all[player.CarriedItem.Value.ItemIndex]++;
                foreach (var waiting in stations.Where(s => s.IsWaiting))
                {
                    int[] parts = PartsOf(waiting.StationState.Value.RecipeIndex);
                    for (int i = 0; i < parts.Length; i++)
                        if ((waiting.StationState.Value.Delivered & 1 << i) != 0) all[parts[i]]++;
                }
                for (int i = 0; i < all.Length; i++) all[i] += cooked[i];
                Assert.That(all, Is.EqualTo(start), $"step {step}, action {action}");
            }
            Assert.That(started, Is.GreaterThan(3), "the test hardly cooked");
            yield break;
        }

        [UnityTest]
        public IEnumerator Carrying_IsRefusedAtNightOutOfReachAndAtTheRivals()
        {
            int part = PartsOf(pizza)[0];
            var rivalOven = RestaurantRegistry.GetByTeamId(RIVAL).CookingStations.First(s => s.StationType == CookingStationType.Oven);
            Take(part);

            Deliver(rivalOven);
            Assert.That(rivalOven.IsIdle && Player.IsCarrying, "rival");

            MoveTo(oven.transform.position + Vector3.back * 20f);
            NetworkTestSession.Send("DeliverIngredientRpc", oven.NetworkObjectId);
            NetworkTestSession.Send("ReturnIngredientRpc", part);
            Assert.That(oven.IsIdle && Player.IsCarrying, "far away");

            GameManager.Instance.CurrentState.Value = GameState.NightPhase;
            Deliver(oven);
            Assert.That(oven.IsIdle && Player.IsCarrying, "night");
            yield break;
        }

        [UnityTest]
        public IEnumerator E_BetweenTwoBoxesTakesFromTheOneThePlayerLooksAt()
        {
            var boxes = own.IngredientSources.OrderBy(s => s.transform.position.z).Take(2).ToArray();
            foreach (var box in boxes.Concat(boxes.Reverse()))
            {
                // A little closer to the other one
                var other = boxes[0] == box ? boxes[1] : boxes[0];
                MoveTo(Vector3.Lerp(box.transform.position, other.transform.position, 0.6f));
                Player.GetComponent<PlayerMovement>().Face(box.transform.position);
                Player.transform.LookAt(box.transform.position);
                yield return PressE();
                Assert.That(Player.CarriedItem.Value.ItemIndex, Is.EqualTo(box.IngredientIndex), box.name);
                NetworkTestSession.Send("DropItemRpc");
            }
        }

        private static bool HasCheck(IngredientRow row) => row.GetComponentsInChildren<Image>().Any(image => image.name == "Check");

        [UnityTest]
        public IEnumerator E_LeadsFromTheBoxToTheStationAndCancels()
        {
            int part = PartsOf(pizza)[0];
            int stock = StockOf(OWN)[part];

            StandAt(BoxOf(part));
            yield return PressE();
            Assert.That(Player.CarriedItem.Value.ItemIndex, Is.EqualTo(part), "took");
            yield return PressE();
            Assert.That(!Player.IsCarrying, "put back");
            yield return PressE();

            StandAt(oven);
            yield return PressE();
            Assert.That(oven.IsWaiting && !Player.IsCarrying, "delivered");
            Assert.That(!RecipeSelectUI.Instance.IsOpen);

            var rows = Object.FindFirstObjectByType<StationNeedsUI>().GetComponentsInChildren<IngredientRow>();
            Assert.That(rows.Select(row => row.GetComponentInChildren<TMP_Text>().text),
                Is.EqualTo(PartsOf(pizza).Select(p => Database.GetIngredient(p).ingredientName)));
            Assert.That(rows.Select(HasCheck), Is.EqualTo(PartsOf(pizza).Select((_, place) => place == 0)), "only the first is there");

            yield return PressE();
            Assert.That(RecipeSelectUI.Instance.IsOpen, "empty hands at a waiting station");
            var button = RecipeSelectUI.Instance.GetComponentsInChildren<Button>().Single(b => b.name.StartsWith("RecipeButton"));
            Assert.That(button.GetComponentInChildren<TMP_Text>().text, Does.StartWith("Cancel"));
            button.onClick.Invoke();
            Assert.That(oven.IsIdle);
            Assert.That(StockOf(OWN)[part], Is.EqualTo(stock));
            yield return null;
            Assert.That(Object.FindFirstObjectByType<StationNeedsUI>().GetComponentInChildren<TMP_Text>(), Is.Null, "list is gone");
        }

        [UnityTest]
        public IEnumerator Panel_LetsChooseWhatTheStockLacksAndClosesWhenAnotherStarts()
        {
            EmptyStock(PartsOf(pizza)[0]);
            StandAt(oven);
            yield return PressE();
            var button = RecipeSelectUI.Instance.GetComponentsInChildren<Button>().First(b => b.name.StartsWith("RecipeButton"));
            Assert.That(button.interactable, "a team mate can have it in their hands");
            Assert.That(button.GetComponentInChildren<TMP_Text>().text, Does.Contain("Missing"));

            oven.ChooseRecipe(pizza);
            yield return null;
            Assert.That(!RecipeSelectUI.Instance.IsOpen);
        }

        [UnityTest]
        public IEnumerator SwitchedOff_CookingUsesTheStockAndBoxesDoNot()
        {
            SetCarrying(false);
            int[] before = StockOf(OWN);

            Take(PartsOf(pizza)[0]);
            Assert.That(Player.IsCarrying);
            Deliver(oven);
            Assert.That(oven.IsIdle && Player.IsCarrying, "nothing is delivered");
            NetworkTestSession.Send("DropItemRpc");
            Assert.That(StockOf(OWN), Is.EqualTo(before));

            Choose(oven, pizza);
            Assert.That(oven.IsCooking);
            Assert.That(StockOf(OWN).Sum(), Is.EqualTo(before.Sum() - PartsOf(pizza).Length));
            yield break;
        }

        [UnityTest]
        public IEnumerator TheSwitch_ComesFromTheSettings()
        {
            yield return Stop();
            var settings = AssetDatabase.LoadAssetAtPath<ShopSettingsSO>("Assets/Data/Settings/ShopSettings.asset");
            bool normal = settings.carryIngredients;
            Assert.That(normal, "the default");
            try
            {
                settings.carryIngredients = false;
                yield return StartHost("Assets/Scenes/Game.unity");
                Assert.That(!StockManager.CarryIngredients);
            }
            finally
            {
                settings.carryIngredients = normal;
            }
        }

        [UnityTest]
        public IEnumerator RivalEquipment_DoesNotReactToE()
        {
            var rival = RestaurantRegistry.GetByTeamId(RIVAL);
            var places = rival.CookingStations.Cast<Component>().Concat(rival.IngredientSources)
                .Append(rival.ServingCounter).Append(rival.GetComponentInChildren<ShopPoint>());
            foreach (var place in places)
            {
                StandAt(place);
                yield return PressE();
                Assert.That(!RecipeSelectUI.Instance.IsOpen && !ShopUI.Instance.IsOpen && !Player.IsCarrying, place.name);
            }
        }
    }
}
#endif
