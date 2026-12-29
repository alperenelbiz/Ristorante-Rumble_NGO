using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RistoranteRumble;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace RRPlay
{
    /// <summary>Writes what this computer sees, how fast it draws, and pictures.</summary>
    [DefaultExecutionOrder(1000)]
    public class Watcher : MonoBehaviour
    {
        private float nextSnap, nextShot, second;
        private int frames, shot, skipFrames;
        private float worst, sum;
        private readonly List<float> times = new();
        private GameState lastState = (GameState)(-1);
        private DayPhaseHUD hud;
        private RecipeSelectUI recipes;
        private SeatAnchor[] seats;
        private readonly List<string> shotQueue = new();
        private long gcStart;
        private float noticeUntil;

        private void Awake()
        {
            GameEvents.OnOrderCompleted += (team, o) => Order("completed", team, o);
            GameEvents.OnOrderCreated += (team, o) => Order("created", team, o);
            GameEvents.OnOrderCancelled += (team, o) => Order("cancelled", team, o);
            GameEvents.OnPlayerKilled += (v, k) => Log.Event("death", $"\"victim\":{v},\"killer\":{(k == ulong.MaxValue ? "-1" : k.ToString())}");
            GameEvents.OnCookingStarted += (team, station) => Log.Event("cookstart", $"\"team\":{team},\"station\":{station}");
            GameEvents.OnMatchEnded += w => Log.Event("matchend", $"\"winner\":{w}");
        }

        private static void Order(string what, int team, OrderData o) => Log.Event("order",
            $"\"what\":\"{what}\",\"team\":{team},\"customer\":{o.CustomerId},\"recipe\":{o.RecipeIndex},\"price\":{RecipeDatabase.Instance.GetRecipe(o.RecipeIndex).sellPrice},\"gain\":{J.F(RecipeDatabase.Instance.GetRecipe(o.RecipeIndex).reputationGain)},\"left\":{J.F(o.SecondsLeft(NetworkManager.Singleton.ServerTime.Time))}");

        public void Shoot(string name) { if (Session.Graphics && (!Session.Human || Args.I("SHOTS") == 1)) shotQueue.Add(name); }

        private void Update()
        {
            Log.Tick();
            FrameTime();
            var g = GameManager.Instance;
            if (g == null || !g.IsSpawned || Session.Ending) { lastState = (GameState)(-1); return; }

            var state = g.CurrentState.Value;
            Notices(state);
            if (state != lastState)
            {
                lastState = state;
                Log.Event("phase", $"\"round\":{g.CurrentRound.Value},\"state\":\"{state}\"");
                if (Session.Host)
                {
                    File.WriteAllText(Path.Combine(Session.Out, $"phase-{g.CurrentRound.Value}-{state}"), "");
                    File.WriteAllText(Path.Combine(Session.Out, $"phase-any-{state}"), "");
                }
                StartCoroutine(Later(1.2f, Name(g, state)));
                nextShot = Time.unscaledTime + 7f;
            }
            if (Time.unscaledTime >= nextShot) { nextShot = Time.unscaledTime + Args.F("SHOT_EVERY", 9f); Shoot(Name(g, state)); }
        }

        private static string Name(GameManager g, GameState state) => $"{g.CurrentRound.Value}-{state}" + (R.Int(R.Get(g, "LastChanceTeam"), -1) >= 0 ? "-lastchance" : "");

        // The line for the local player, as it is on the screen of this computer
        private void Notices(GameState state)
        {
            if (NoticeUI.Instance == null || (R.Get(NoticeUI.Instance, "shownAt") ?? R.Get(NoticeUI.Instance, "hideAt")) is not float until || until == noticeUntil) return;
            noticeUntil = until;
            string text = (R.Get(NoticeUI.Instance, "text") as TMP_Text)?.text ?? "";
            var teams = TeamManager.Instance;
            var nm = NetworkManager.Singleton;
            Log.Event("notice", $"\"client\":{nm.LocalClientId},\"team\":{(teams != null && teams.IsSpawned ? teams.GetPlayerTeam(nm.LocalClientId) : -1)},\"state\":\"{state}\",\"text\":{J.Q(text)}");
            if (text.StartsWith("$")) StartCoroutine(Later(0.4f, "notice"));
        }

        private IEnumerator Later(float seconds, string name)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Shoot(name);
        }

        private void LateUpdate()
        {
            if (!Session.Human) AudioListener.volume = 0f; // after AudioManager: nobody wants to hear four robots
            if (!Session.Human && !Session.Graphics) // the game sets its own frame rate when it starts: ten robots at 1000 frames a second fill the computer
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = Args.I("HEADLESS_FPS", 60);
            }
            if (shotQueue.Count > 0)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(Session.Out, $"{shot++:00}-{shotQueue[0]}.png"));
                shotQueue.RemoveAt(0);
                skipFrames = 4;
            }
            if (Time.unscaledTime < nextSnap || Session.Ending) return;
            nextSnap = Time.unscaledTime + (Session.Host ? 0.1f : 0.2f);
            Snap();
        }

        private void OnApplicationFocus(bool front) => Log.Event("focus", $"\"front\":{(front ? 1 : 0)}");

        private void FrameTime()
        {
            float dt = Time.unscaledDeltaTime * 1000f;
            if (skipFrames > 0) skipFrames--;
            else { times.Add(dt); }
            if (dt > 250f) Log.Event("stall", $"\"ms\":{J.F(dt)},\"front\":{(Application.isFocused ? 1 : 0)},\"state\":\"{lastState}\"");
            if (Time.unscaledTime < second) return;
            second = Time.unscaledTime + 2f;
            if (times.Count > 0)
            {
                times.Sort();
                Log.Event("fps", $"\"n\":{times.Count},\"avg\":{J.F(times.Average())},\"p95\":{J.F(times[(int)(times.Count * 0.95f)])},\"max\":{J.F(times[^1])},\"state\":\"{lastState}\"");
            }
            times.Clear();
        }

        private static string List<T>(IEnumerable<T> items) => "[" + string.Join(",", items) + "]";
        private static string V(Vector3 p) => $"{J.F(p.x)},{J.F(p.y)},{J.F(p.z)}";

        private void Snap()
        {
            var nm = NetworkManager.Singleton;
            var g = GameManager.Instance;
            var e = EconomyManager.Instance;
            var teams = TeamManager.Instance;
            if (nm == null || g == null || !g.IsSpawned || e == null || !e.IsSpawned || teams == null || !teams.IsSpawned) return;

            var b = new StringBuilder(1024);
            b.Append($"\"state\":\"{g.CurrentState.Value}\",\"round\":{g.CurrentRound.Value},\"timer\":{J.F(g.PhaseTimer.Value)}");
            b.Append($",\"money\":[{e.TeamAMoney.Value},{e.TeamBMoney.Value}]");
            if (R.Get(teams, "members") is List<ulong>[] members) b.Append(",\"teams\":[" + List(members[0]) + "," + List(members[1]) + "]");
            else b.Append(",\"teams\":[" + Ulongs(R.Get(teams, "teamAPlayers")) + "," + Ulongs(R.Get(teams, "teamBPlayers")) + "]");

            b.Append(",\"rest\":[");
            for (int t = 0; t < 2; t++)
            {
                var r = RestaurantRegistry.GetByTeamId(t);
                if (t > 0) b.Append(',');
                if (r == null) { b.Append("null"); continue; }
                b.Append("{\"orders\":" + List(Enumerable.Range(0, r.OrderCount).Select(r.GetOrder).OrderBy(o => o.CustomerId).Select(o => $"[{o.CustomerId},{o.RecipeIndex}]")));
                b.Append(",\"left\":" + List(Enumerable.Range(0, r.OrderCount).Select(r.GetOrder).OrderBy(o => o.CustomerId).Select(o => J.F(o.SecondsLeft(nm.ServerTime.Time)))));
                var dishes = (NetworkList<int>)R.Get(r.ServingCounter, "platedDishes");
                var plates = new List<int>();
                for (int i = 0; i < dishes.Count; i++) if (dishes[i] >= 0) plates.Add(dishes[i]); // -1 = an empty place
                b.Append(",\"counter\":" + List(plates));
                b.Append(",\"stations\":" + List(r.CookingStations.Select(s => $"[{(int)s.StationState.Value.Status},{s.StationState.Value.RecipeIndex},{R.Int(R.Get(s.StationState.Value, "Delivered"), 0)}]")) + "}");
            }
            b.Append("]");

            if (seats == null || seats.Length == 0 || seats[0] == null)
                seats = FindObjectsByType<SeatAnchor>(FindObjectsInactive.Exclude).OrderBy(s => s.NetworkObjectId).ThenBy(s => s.NetworkBehaviourId).ToArray();
            b.Append(",\"seats\":" + List(seats.Select(s => { ulong o = (ulong)R.Get(s, "_occupantNetworkObjectId"); return o == SeatAnchor.EMPTY_SEAT ? "-1" : o.ToString(); })));

            var customers = FindObjectsByType<CustomerAgent>(FindObjectsInactive.Exclude).Where(c => c.IsSpawned).OrderBy(c => c.NetworkObjectId).ToArray();
            b.Append(",\"cust\":{" + string.Join(",", customers.Select(c =>
                $"\"{c.NetworkObjectId}\":[\"{c.State}\",{(c.Seat == null ? -1 : System.Array.IndexOf(seats, c.Seat))},{V(c.transform.position)}]")) + "}");
            b.Append($",\"bubbles\":{FindObjectsByType<OrderBubbleUI>(FindObjectsInactive.Exclude).Count(x => ((GameObject)R.Get(x, "panel")).activeSelf)}");

            b.Append(",\"players\":{");
            bool first = true;
            foreach (var p in FindObjectsByType<PlayerInteraction>(FindObjectsInactive.Exclude))
            {
                if (!p.IsSpawned) continue;
                if (!first) b.Append(',');
                first = false;
                var c = p.CarriedItem.Value;
                var health = R.Type("PlayerHealth") != null ? p.GetComponent(R.Type("PlayerHealth")) : null;
                b.Append($"\"{p.OwnerClientId}\":[{V(p.transform.position)},{(int)c.ItemType},{c.ItemIndex},{R.Int(R.Get(p.GetComponent("PlayerHeist"), "CarriedMoney"), 0)},{R.Int(R.Get(health, "Health"), -1)},{J.B(p.GetComponentInChildren<CharacterHands>() is { } h && h.IsHolding)}]");
            }
            b.Append("}");
            if (R.Type("PlayerCombat") != null)
                b.Append(",\"ammo\":{" + string.Join(",", R.FindAll("PlayerCombat").Where(c => ((NetworkBehaviour)c).IsSpawned).OrderBy(c => ((NetworkBehaviour)c).OwnerClientId).Select(c => $"\"{((NetworkBehaviour)c).OwnerClientId}\":[{R.Int(R.Get(c, "Ammo"))},{J.B(R.Bool(R.Get(c, "IsReloading")))}]")) + "}");
            Optional(b);
            if (R.Single("AudioManager") is { } audio) b.Append($",\"track\":\"{R.Get(audio, "Track")}\",\"loops\":{Session.Loops()}");
            Hud(b);
            Log.Event("snap", b.ToString());
        }

        private static string Ulongs(object list)
        {
            var l = (NetworkList<ulong>)list;
            var ids = new List<ulong>();
            for (int i = 0; i < l.Count; i++) ids.Add(l[i]);
            return List(ids);
        }

        // Systems of later branches, by the names in the brief
        private static void Optional(StringBuilder b)
        {
            var opt = new List<string>();
            if (R.Single("ReputationManager") is { } rep)
                opt.Add($"\"rep\":[{R.Int(R.Call(rep, "GetReputation", 0))},{R.Int(R.Call(rep, "GetReputation", 1))}]");
            if (R.Single("StockManager") is { } stock)
                opt.Add("\"stock\":" + List(Enumerable.Range(0, 2).Select(t => List(Enumerable.Range(0, RecipeDatabase.Instance.IngredientCount).Select(i => R.Int(R.Call(stock, "GetStock", t, i)))))));
            if (R.Single("ShopManager") is { } shop)
                opt.Add("\"boost\":" + List(Enumerable.Range(0, 2).Select(t => List(Enumerable.Range(0, 2).Select(i => J.B(R.Bool(R.Call(shop, "IsBought", t, i) ?? R.Call(shop, "HasBoost", t, i))))))));
            if (R.Call(EconomyManager.Instance, "GetStealable", 0) is { } take) opt.Add($"\"stealable\":[{R.Int(take)},{R.Int(R.Call(EconomyManager.Instance, "GetStealable", 1))}]");
            if (R.Get(GameManager.Instance, "Winner") is { } w) opt.Add("\"winner\":" + R.Int(w));
            if (R.Get(GameManager.Instance, "LastChanceTeam") is { } l) opt.Add("\"last\":" + R.Int(l));
            var bags = R.FindAll("DroppedMoney").Where(d => ((NetworkBehaviour)d).IsSpawned).ToArray();
            if (R.Type("DroppedMoney") != null) opt.Add("\"dropped\":" + List(bags.OrderBy(d => ((NetworkBehaviour)d).NetworkObjectId).Select(d => R.Int(R.Get(d, "Amount")))));
            b.Append(",\"opt\":{" + string.Join(",", opt) + "}");
        }

        private void Hud(StringBuilder b)
        {
            if (hud == null) hud = FindAnyObjectByType<DayPhaseHUD>();
            if (recipes == null) recipes = FindAnyObjectByType<RecipeSelectUI>();
            if (hud == null) return;
            var orders = Text("ordersText");
            b.Append($",\"hud\":{{\"on\":{J.B(((GameObject)R.Get(hud, "hudPanel")).activeSelf)},\"money\":{J.Q(Text("moneyText"))},\"timer\":{J.Q(Text("timerText"))}");
            b.Append($",\"orders\":{orders.Split('\n').Count(l => l.Trim() != "")},\"carry\":{J.B(((GameObject)R.Get(hud, "carriedItemPanel")).activeSelf)}");
            b.Append($",\"recipes\":{J.B(recipes != null && ((GameObject)R.Get(recipes, "panel")).activeSelf)}}}");
        }

        private string Text(string field) => (R.Get(hud, field) as TMP_Text)?.text ?? "";
    }
}
