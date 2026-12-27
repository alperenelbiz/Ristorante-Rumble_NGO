using System.Collections;
using System.Linq;
using RistoranteRumble;
using UnityEngine;

namespace RRPlay
{
    /// <summary>Cooking by hand: every ingredient from its box to the station, sometimes the dish chosen first, sometimes the first ingredient.</summary>
    public class Carrier : IPlaySystem
    {
        private Bot bot;
        private float cancelAt;

        private static bool On => StockManager.CarryIngredients;
        private static int Ingredients => RecipeDatabase.Instance.IngredientCount;
        private static GameObject Panel => (GameObject)R.Get(RecipeSelectUI.Instance, "panel");

        public IEnumerator Next(Bot b, bool night)
        {
            if (bot == null) { bot = b; b.CookStep = Cook; }
            if (night || Bot.State != GameState.DayPhase || !On || b.Rng.NextDouble() < Args.F("MISCHIEF", 0.12f)) return null;
            var item = b.Item;
            if (item.ItemType == CarriedItemType.Ingredient)
            {
                var wants = b.Own.CookingStations.FirstOrDefault(s => s.Needs(item.ItemIndex));
                return wants != null ? Bring(wants) : PutBack(item.ItemIndex);
            }
            if (!item.IsEmpty) return null;
            if (b.Own.CookingStations.Any(s => s.IsDone)) return null; // the dish first
            foreach (var s in b.Own.CookingStations)
                if (s.IsWaiting && (Fetchable(s) >= 0 || Lacks(s))) return Finish(s);
            return null;
        }

        private int Mates(int ingredient) => Object.FindObjectsByType<PlayerInteraction>(FindObjectsInactive.Exclude)
            .Count(p => p != bot.Me && p.IsSpawned && p.CarriedItem.Value.ItemType == CarriedItemType.Ingredient && p.CarriedItem.Value.ItemIndex == ingredient && TeamManager.Instance.GetPlayerTeam(p.OwnerClientId) == bot.Team);

        // Something this station needs, that is there and that no mate already brings
        private int Fetchable(CookingStation s)
        {
            for (int i = 0; i < Ingredients; i++) if (s.Needs(i) && Mates(i) == 0 && StockManager.Instance.GetStock(bot.Team, i) > 0) return i;
            return -1;
        }

        private bool Lacks(CookingStation s) => Enumerable.Range(0, Ingredients).Any(i => s.Needs(i) && Mates(i) == 0 && StockManager.Instance.GetStock(bot.Team, i) == 0);

        private IEnumerator Cook(CookingStation s, int recipe)
        {
            if (!On) { yield return bot.CookFromPanel(s, recipe); yield break; }
            var parts = Enumerable.Range(0, Ingredients).Where(i => R.Int(R.Call(StockManager.Instance, "Needed", RecipeDatabase.Instance.GetRecipe(recipe), i)) > 0).ToList();
            int first = parts[bot.Rng.Next(parts.Count)];
            s.FindRecipeWith(first, out int recipes);
            if (recipes == 1 && bot.Rng.NextDouble() < 0.6)
            {
                yield return Fetch(first);
                if (bot.Item.ItemType == CarriedItemType.Ingredient && (s.IsIdle || s.Needs(bot.Item.ItemIndex))) yield return Bring(s);
            }
            else yield return bot.CookFromPanel(s, recipe);
            if (s.IsWaiting) yield return Finish(s);
        }

        private IEnumerator Finish(CookingStation s)
        {
            float end = Time.time + 30f;
            while (s.IsWaiting && Time.time < end && bot.Item.IsEmpty)
            {
                int i = Fetchable(s);
                if (i >= 0)
                {
                    yield return Fetch(i);
                    if (bot.Item.ItemType == CarriedItemType.Ingredient && s.Needs(bot.Item.ItemIndex)) yield return Bring(s); else break;
                    continue;
                }
                if (!Lacks(s)) yield break; // mates bring the rest
                int lack = Enumerable.Range(0, Ingredients).First(x => s.Needs(x) && StockManager.Instance.GetStock(bot.Team, x) == 0);
                if (R.Single("ShopManager") is ShopManager shop && EconomyManager.Instance.GetMoney(bot.Team) >= shop.GetPrice(lack))
                {
                    yield return Shopper.Buy(bot, lack, "missing");
                    if (Lacks(s)) yield return new WaitForSeconds(0.5f);
                    continue;
                }
                if (Time.time < cancelAt) yield break;
                cancelAt = Time.time + 10f;
                yield return Cancel(s);
                yield break;
            }
        }

        private IEnumerator Fetch(int ingredient)
        {
            var box = bot.Own.IngredientSources.FirstOrDefault(x => x.IngredientIndex == ingredient);
            yield return bot.Approach(box, "box");
            if (!bot.Arrived || !bot.Item.IsEmpty) yield break;
            bool there = StockManager.Instance.GetStock(bot.Team, ingredient) > 0;
            yield return bot.Press("take ingredient", () => bot.Item.ItemType == CarriedItemType.Ingredient && bot.Item.ItemIndex == ingredient, box.name + (there ? "" : " (empty)"), there);
        }

        private IEnumerator Bring(CookingStation s)
        {
            yield return bot.Approach(s, "station");
            if (!bot.Arrived) yield break;
            bool wanted = s.IsIdle || s.Needs(bot.Item.ItemIndex);
            yield return bot.Press("put into station", () => bot.Item.IsEmpty, $"{s.name} {s.StationState.Value.Status}", wanted);
        }

        private IEnumerator PutBack(int ingredient)
        {
            var box = bot.Own.IngredientSources.FirstOrDefault(x => x.IngredientIndex == ingredient);
            if (box == null || bot.Rng.NextDouble() < 0.3) { yield return bot.Drop(); yield break; }
            yield return bot.Approach(box, "put back");
            if (bot.Arrived) yield return bot.Press("put back", () => bot.Item.IsEmpty, box.name);
        }

        private IEnumerator Cancel(CookingStation s)
        {
            yield return bot.Approach(s, "cancel");
            if (!bot.Arrived || !s.IsWaiting) yield break;
            yield return bot.Press("open waiting station", () => Panel.activeSelf, s.name);
            if (Panel.activeSelf && s.IsWaiting) { yield return new WaitForSeconds(0.3f); yield return bot.Pick(Panel, s.StationState.Value.RecipeIndex, s); }
        }
    }
}
