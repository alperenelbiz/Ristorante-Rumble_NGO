using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RistoranteRumble;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RRPlay
{
    /// <summary>Buys what the kitchen is missing, boosts when rich, and tries what must not work.
    /// DUEL=1: two of a team buy at the same moment with money for one (odd rounds two boosts, even rounds the same one).</summary>
    public class Shopper : IPlaySystem
    {
        private int duelled;
        private float nextLook;
        private bool told;
        private static string lastEmpty;

        private static Keys K => Keys.I;
        private static ShopManager Shop => ShopManager.Instance;
        private static int Ingredients => RecipeDatabase.Instance.IngredientCount;
        private static float HideAt => Convert.ToSingle(R.Get(NoticeUI.Instance, "shownAt") ?? R.Get(NoticeUI.Instance, "hideAt"));
        private static string Notice => ((TMP_Text)R.Get(NoticeUI.Instance, "text")).text;

        public IEnumerator Next(Bot b, bool night)
        {
            if (Shop == null || !Shop.IsSpawned || StockManager.Instance == null || !StockManager.Instance.IsSpawned) return null;
            var db = RecipeDatabase.Instance;
            if (!told)
            {
                told = true;
                var s = (ShopSettingsSO)R.Get(Shop, "settings");
                string recipes = string.Join(",", Enumerable.Range(0, db.RecipeCount).Select(r => "[" + J.Q(db.GetRecipe(r).recipeName) + "," + db.GetRecipe(r).sellPrice + ",[" + string.Join(",", Enumerable.Range(0, Ingredients).Select(i => R.Int(R.Call(StockManager.Instance, "Needed", db.GetRecipe(r), i)))) + "]]"));
                Log.Event("stockdb", $"\"ingredients\":[{string.Join(",", Enumerable.Range(0, Ingredients).Select(i => J.Q(db.GetIngredient(i).ingredientName)))}],\"items\":[{string.Join(",", Enumerable.Range(0, Shop.ItemCount).Select(i => $"[{J.Q(Shop.GetName(i))},{Shop.GetPrice(i)}]"))}],\"recipes\":[{recipes}],\"pack\":{s.packSize},\"starting\":{s.startingStock},\"morning\":{s.morningStock},\"carry\":{J.B(R.Bool(R.Get(StockManager.Instance, "carryIngredients")))}");
            }
            if (night || Bot.State != GameState.DayPhase) return null;
            int round = GameManager.Instance.CurrentRound.Value;
            if (Args.I("DUEL") == 1 && duelled != round) { duelled = round; return Duel(b, round); }
            if (Time.time < nextLook || !b.Me.CarriedItem.Value.IsEmpty) return null;
            nextLook = Time.time + 1.5f + (float)b.Rng.NextDouble();

            float mischief = Args.F("MISCHIEF", 0.12f);
            int money = EconomyManager.Instance.GetMoney(b.Team);
            if (b.Rng.NextDouble() < mischief * 0.4) return Buy(b, b.Rng.Next(Shop.ItemCount), "any");
            if (b.Rng.NextDouble() < mischief * 0.2) return FromAfar(b);

            foreach (int missing in Missing(b))
            {
                bool can = money >= Shop.GetPrice(missing);
                string what = $"{b.Team} {missing} {can} {round}";
                if (lastEmpty != what) { lastEmpty = what; Log.Event("empty", $"\"team\":{b.Team},\"ingredient\":{missing},\"money\":{money},\"canBuy\":{J.B(can)}"); }
                if (can) return Buy(b, missing, "missing");
            }
            if (Args.I("BOOSTS", 1) == 1 && money > Args.I("BOOST_FROM", 600) && b.Rng.NextDouble() < (Args.All.ContainsKey("BOOST_FROM") ? 0.8 : 0.15))
            {
                int item = Ingredients + b.Rng.Next(Shop.ItemCount - Ingredients);
                if (!Shop.IsBought(b.Team, (NightBoost)(item - Ingredients))) return Buy(b, item, "boost");
            }
            return null;
        }

        // What the kitchen lacks for the orders nobody is making yet, and for stations that wait
        private static List<int> Missing(Bot b)
        {
            var db = RecipeDatabase.Instance;
            var lack = new List<int>();
            var left = Enumerable.Range(0, Ingredients).Select(i => StockManager.Instance.GetStock(b.Team, i)).ToArray();
            var orders = Enumerable.Range(0, b.Own.OrderCount).Select(b.Own.GetOrder).OrderBy(o => o.ExpiresAtServerTime).Select(o => o.RecipeIndex).ToList();
            foreach (var p in UnityEngine.Object.FindObjectsByType<PlayerInteraction>(FindObjectsInactive.Exclude))
            {
                if (!p.IsSpawned || TeamManager.Instance.GetPlayerTeam(p.OwnerClientId) != b.Team) continue;
                var item = p.CarriedItem.Value;
                if (item.ItemType == CarriedItemType.Dish) orders.Remove(item.ItemIndex);
                if (item.ItemType == CarriedItemType.Ingredient) left[item.ItemIndex]++;
            }
            foreach (var s in b.Own.CookingStations)
            {
                if (s.IsIdle || s.IsBurned) continue;
                orders.Remove(s.StationState.Value.RecipeIndex);
                for (int i = 0; i < Ingredients; i++) if (R.Bool(R.Call(s, "Needs", i)) && --left[i] < 0) lack.Add(i);
            }
            foreach (int r in orders)
            {
                if (b.Own.ServingCounter.HasDish(r)) continue;
                for (int i = 0; i < Ingredients; i++) if ((left[i] -= R.Int(R.Call(StockManager.Instance, "Needed", db.GetRecipe(r), i))) < 0) lack.Add(i);
            }
            return lack.Distinct().ToList();
        }

        private static ShopPoint Point(Restaurant r) => r.GetComponentInChildren<ShopPoint>();

        private static IEnumerator Open(Bot b)
        {
            if (ShopUI.Instance.IsOpen) yield break;
            var point = Point(b.Own);
            yield return b.Approach(point, "shop");
            if (b.Arrived) yield return b.Press("open shop", () => ShopUI.Instance.IsOpen);
        }

        private static void Close() { if (ShopUI.Instance.IsOpen) K.Tap(Key.Escape); }

        public static IEnumerator Buy(Bot b, int item, string why)
        {
            yield return Open(b);
            if (!ShopUI.Instance.IsOpen) yield break;
            yield return new WaitForSeconds(0.2f + (float)b.Rng.NextDouble() * 0.4f);
            if (why == "missing" && !Missing(b).Contains(item)) { Close(); yield return new WaitForSeconds(0.2f); yield break; } // a mate was faster
            yield return PressNumber(b, item, why);
            if (why == "any" && b.Rng.NextDouble() < 0.4) { yield return new WaitForSeconds(0.3f); yield return PressNumber(b, item, "again"); }
            yield return new WaitForSeconds(0.2f);
            Close();
            yield return new WaitForSeconds(0.2f);
        }

        // The number key of an item that is bought already does nothing, the button is grey
        private static IEnumerator PressNumber(Bot b, int item, string why)
        {
            bool boost = ShopManager.IsBoost(item, out var kind);
            bool had = boost && Shop.IsBought(b.Team, kind);
            int money = EconomyManager.Instance.GetMoney(b.Team), price = Shop.GetPrice(item);
            float before = HideAt, start = Time.realtimeSinceStartup;
            bool open = ShopUI.Instance.IsOpen;
            K.Tap(Key.Digit1 + item);
            bool answered = false;
            while (!answered && Time.realtimeSinceStartup < start + 1.6f + Args.F("LATENCY", 0f) * 0.002f + Args.F("LOSS", 0f) * 0.1f) { yield return null; answered = HideAt > before; }
            Log.Event("buy", $"\"why\":{J.Q(why)},\"team\":{b.Team},\"item\":{item},\"name\":{J.Q(Shop.GetName(item))},\"price\":{price},\"money\":{money},\"had\":{J.B(had)},\"open\":{J.B(open)},\"answered\":{J.B(answered)},\"answer\":{J.Q(answered ? Notice : "")},\"ms\":{(int)((Time.realtimeSinceStartup - start) * 1000)}");
        }

        // Walks away with the panel open: it must close, and the number must buy nothing
        private IEnumerator FromAfar(Bot b)
        {
            yield return Open(b);
            if (!ShopUI.Instance.IsOpen) yield break;
            var from = b.Pos;
            yield return b.Go(() => b.Own.Vault.position, () => Bot.Flat(b.Pos - from).magnitude > 4.5f, 5f, "leave shop");
            if (!b.Arrived) yield break;
            if (ShopUI.Instance.IsOpen) Log.Event("problem", "\"what\":\"shop panel stays open far away\"");
            yield return PressNumber(b, 0, "far away");
        }

        private IEnumerator Duel(Bot b, int round)
        {
            var mates = NetworkManager.Singleton.LocalClientId;
            int place = R.FindAll("PlayerShopping").Cast<NetworkBehaviour>().Where(p => p.IsSpawned && TeamManager.Instance.GetPlayerTeam(p.OwnerClientId) == b.Team).Select(p => p.OwnerClientId).OrderBy(x => x).ToList().IndexOf(mates);
            if (place > 1) yield break;
            yield return Open(b);
            float at = Args.F("DAY", 60f) - Args.F("DUEL_AT", 14f);
            while (GameManager.Instance.PhaseTimer.Value > at) yield return null;
            if (!ShopUI.Instance.IsOpen) { Log.Event("problem", "\"what\":\"duel: not in the shop in time\""); yield break; }
            yield return PressNumber(b, Ingredients + (round % 2 == 1 ? place : 0), "duel");
            Close();
            yield return new WaitForSeconds(0.3f);
        }
    }
}
