using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RistoranteRumble;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RRPlay
{
    /// <summary>A file in play/systems adds one of these when the branch has the system.</summary>
    public interface IPlaySystem
    {
        /// <summary>Asked whenever the bot is free. Null = nothing to do.</summary>
        IEnumerator Next(Bot bot, bool night);
    }

    /// <summary>Plays with keys and mouse only. Looks at nothing but this computer's copy of the game.</summary>
    public class Bot : MonoBehaviour
    {
        public static PlayerInteraction Player
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening && nm.LocalClient?.PlayerObject != null ? nm.LocalClient.PlayerObject.GetComponent<PlayerInteraction>() : null;
            }
        }

        public System.Random Rng;
        public PlayerInteraction Me;
        public Vector3 Pos => Me.transform.position;
        public ulong Client => NetworkManager.Singleton.LocalClientId;
        public int Team => TeamManager.Instance.GetPlayerTeam(Client);
        public Restaurant Own => RestaurantRegistry.GetByTeamId(Team);
        public Restaurant Rival => RestaurantRegistry.GetByTeamId(1 - Team);
        public static GameState State => GameManager.Instance.CurrentState.Value;
        public static bool Night => State is GameState.Transition or GameState.NightPhase;
        public bool Arrived;

        private const float WAIT = 1.6f; // plus LATENCY
        private float effectWait;
        private LayerMask interactLayer;
        private PlayerSettingsSO settings;
        private readonly List<IPlaySystem> systems = new();
        private float mischief;
        private Component health, heist;
        private readonly HashSet<string> noSpot = new();

        private static Keys K => Keys.I;
        public bool Dead => health != null && R.Bool(R.Get(health, "IsDead"));
        public int Loot => R.Int(R.Get(heist, "CarriedMoney"), 0);
        public CarriedItemData Item => Me.CarriedItem.Value;

        /// <summary>One match. Ends when the player object is gone.</summary>
        public IEnumerator Play()
        {
            noSpot.Clear();
            Overlay = false;
            pauses = default;
            systems.Clear();
            CookStep = null;
            LookAt = null;
            ShootStep = null;
            path = new NavMeshPath();
            Rng = new System.Random(Args.I("SEED", 1) * 100 + Session.Id.Sum(c => c));
            mischief = Args.F("MISCHIEF", 0.12f);
            effectWait = WAIT + Args.F("LATENCY", 0f) * 0.002f + Args.F("LOSS", 0f) * 0.1f;
            foreach (var t in GetType().Assembly.GetTypes().Where(t => typeof(IPlaySystem).IsAssignableFrom(t) && t.IsClass))
                systems.Add((IPlaySystem)Activator.CreateInstance(t));

            while (Player == null || TeamManager.Instance == null || Team < 0 || Own == null) yield return null;
            yield return new WaitForSeconds(0.5f);
            Me = Player;
            interactLayer = (LayerMask)R.Get(Me, "interactLayer");
            settings = (PlayerSettingsSO)R.Get(Me, "settings");
            heist = Me.GetComponent("PlayerHeist");
            health = Me.GetComponent("PlayerHealth");
            Log.Event("bot", $"\"client\":{Client},\"team\":{Team},\"systems\":{J.Q(string.Join(",", systems.Select(s => s.GetType().Name)))}");

            var leave = Session.Match == 1 ? Args.S("LEAVE").Split(':') : new string[0];
            if (leave.Length == 3) StartCoroutine(Timed(leave));

            while (!Session.Ending && Me != null)
            {
                bool night = Night;
                K.ReleaseAll();
                IEnumerator todo = null;
                if (Args.I("IDLE") == 1 || Overlay) { yield return null; continue; }
                // Esc for the shop can come a frame after the phase has closed it, then it opens the menu. A person sees that.
                if (PauseMenuUI.IsOpen) { Log.Event("pausebyaccident"); yield return new WaitForSeconds(0.5f); if (PauseMenuUI.IsOpen && !Overlay) K.Tap(Key.Escape); yield return new WaitForSeconds(0.3f); continue; }
                if (Args.I("PAUSE") == 1 && pauses != (GameManager.Instance.CurrentRound.Value, night) && State is GameState.DayPhase or GameState.NightPhase && pauses != (GameManager.Instance.CurrentRound.Value, night)) { pauses = (GameManager.Instance.CurrentRound.Value, night); todo = PauseCheck(); }
                if (todo == null) foreach (var s in systems) if ((todo = s.Next(this, night)) != null) break;
                if (todo == null && State == GameState.DayPhase) todo = Day();
                if (todo == null && State == GameState.NightPhase) todo = NightWork();
                if (todo == null) todo = Wander(1.5f);
                yield return Guard(todo, night);
            }
        }

        // Runs a task, but drops it when day turns to night or back. An exception ends the task, not the bot.
        private IEnumerator Guard(IEnumerator task, bool night)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(task);
            while (stack.Count > 0)
            {
                if (Overlay || Session.Ending || Me == null || GameManager.Instance == null || Night != night) yield break;
                object now;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    now = stack.Peek().Current;
                }
                catch (Exception e) { Log.Event("boterror", "\"text\":" + J.Q(e.ToString())); K.ReleaseAll(); yield break; }
                if (now is IEnumerator inner) { stack.Push(inner); continue; }
                yield return now;
            }
        }

        private bool Chance(double p) => Rng.NextDouble() < p;
        private T Any<T>(IReadOnlyList<T> list) => list[Rng.Next(list.Count)];

        // ---------- moving ----------

        /// <summary>Walks until near() is true. Sets Arrived.</summary>
        public IEnumerator Go(Func<Vector3?> target, Func<bool> near, float timeout, string why)
        {
            Arrived = false;
            float end = Time.time + timeout, nextPath = 0f, checkAt = Time.time + 1f;
            Vector3 checkPos = Pos, next = Pos;
            bool sprint = Args.All.ContainsKey("SPRINT") ? Args.I("SPRINT") == 1 : Chance(0.5);
            int stuck = 0;
            while (Time.time < end && !Dead)
            {
                var to = target();
                if (to == null) break;
                if (near()) { Arrived = true; break; }
                if (Time.time >= nextPath) { nextPath = Time.time + 0.15f; next = Corner(to.Value); }
                Steer(next - Pos);
                K.Hold(Key.LeftShift, sprint);
                ShootIfSeen();

                if (Time.time >= checkAt)
                {
                    if (Flat(Pos - checkPos).magnitude < 0.25f)
                    {
                        stuck++;
                        Log.Event("stuck", $"\"why\":{J.Q(why)},\"n\":{stuck},\"at\":[{J.F(Pos.x)},{J.F(Pos.y)},{J.F(Pos.z)}],\"to\":[{J.F(to.Value.x)},{J.F(to.Value.z)}],\"touch\":{J.Q(Touching())}");
                        if (stuck >= 5) break;
                        float turn = Chance(0.5) ? 100f : -100f;
                        float until = Time.time + 0.45f;
                        while (Time.time < until) { Steer(Quaternion.Euler(0, turn, 0) * Flat(next - Pos)); yield return null; }
                    }
                    checkPos = Pos;
                    checkAt = Time.time + 1f;
                }
                yield return null;
            }
            K.Move(Vector2.zero);
            K.Hold(Key.LeftShift, false);
            if (!Arrived && !Dead && Time.time >= end && why != "wander") Log.Event("giveup", $"\"why\":{J.Q(why)},\"at\":[{J.F(Pos.x)},{J.F(Pos.z)}]");
        }

        private string Touching() => string.Join(",", Physics.OverlapCapsule(Pos + Vector3.up * 0.3f, Pos + Vector3.up * 1.4f, 0.4f)
            .Where(c => !c.transform.IsChildOf(Me.transform)).Select(c => c.transform.root == c.transform ? c.name : c.transform.parent.name + "/" + c.name));

        public static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private NavMeshPath path;
        private static Vector3? OnMesh(Vector3 p, float r) => NavMesh.SamplePosition(p, out var h, r, NavMesh.AllAreas) ? h.position : null;

        private Vector3 Corner(Vector3 to)
        {
            var a = OnMesh(Pos, 2f);
            var b = OnMesh(to, 2f);
            if (a == null || b == null || !NavMesh.CalculatePath(a.Value, b.Value, NavMesh.AllAreas, path)) return to;
            if (Flat(a.Value - Pos).magnitude > 0.2f) return a.Value; // pressed against something: step back first
            foreach (var c in path.corners.Skip(1))
                if (Flat(c - Pos).magnitude > 0.25f) return c;
            return to;
        }

        private float yawSeen;
        /// <summary>By day keys mean north, at night the mouse turns and W walks.</summary>
        public void Steer(Vector3 dir)
        {
            dir = Flat(dir);
            if (dir.sqrMagnitude < 0.0004f) { K.Move(Vector2.zero); return; }
            dir = AroundWalls(dir);
            if (!Night) { K.Move(new Vector2(dir.x, dir.z)); return; }
            var look = LookAt?.Invoke();
            var eye = Camera.main;
            float off = look != null && eye != null ? Aim(look.Value - eye.transform.position) : Aim(dir);
            if (look != null) off = 90f;
            var local = Quaternion.Euler(0f, -Yaw, 0f) * dir;
            K.Move(Mathf.Abs(off) < 25f ? Vector2.up : new Vector2(local.x, local.z));
        }

        // The one of the eight directions that leads there without running into a box next to the player
        private Vector3 AroundWalls(Vector3 dir)
        {
            Vector3 best = dir;
            float least = 100f;
            for (int i = 0; i < 8; i++)
            {
                var d = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                float angle = Vector3.Angle(d, dir);
                if (angle >= least) continue;
                bool blocked = Physics.CapsuleCastAll(Pos + Vector3.up * 0.4f, Pos + Vector3.up * 1.4f, 0.27f, d, 0.25f, ~0, QueryTriggerInteraction.Ignore)
                    .Any(h => !h.collider.transform.IsChildOf(Me.transform) && h.collider.GetComponentInParent<NavMeshAgent>() == null);
                if (!blocked) { best = d; least = angle; }
            }
            return best;
        }

        private float Yaw => Convert.ToSingle(R.Get(Me.GetComponent<PlayerMovement>(), "yaw"));

        /// <summary>Turns the mouse towards a direction, at most 500 degrees a second. Returns what is still missing.</summary>
        private float Aim(Vector3 dir)
        {
            float off = Mathf.DeltaAngle(Yaw, Quaternion.LookRotation(Flat(dir)).eulerAngles.y);
            float step = Mathf.Clamp(off * 0.5f, -500f * Time.deltaTime, 500f * Time.deltaTime);
            float up = 0f;
            if (Mathf.Abs(dir.y) > 0.01f)
            {
                float pitch = Convert.ToSingle(R.Get(Me.GetComponent<PlayerMovement>(), "pitch"));
                float want = -Mathf.Atan2(dir.y, Flat(dir).magnitude) * Mathf.Rad2Deg;
                up = -(want - pitch) * 0.5f;
            }
            K.Turn(new Vector2(step, up) / settings.lookSensitivity);
            return off;
        }

        private IEnumerator Wander(float seconds)
        {
            var at = OnMesh(Pos + new Vector3((float)Rng.NextDouble() * 8 - 4, 0, (float)Rng.NextDouble() * 8 - 4), 3f) ?? Pos;
            if (Chance(0.2)) K.Tap(Key.Space);
            yield return Go(() => at, () => Flat(at - Pos).magnitude < 0.4f, seconds, "wander");
        }

        // ---------- pressing E ----------

        private float Hand => R.Get(Me, "HAND_DISTANCE") is float f ? f : 0f; // 0 = before carrying ingredients

        // The choice PlayerInteraction.TryInteract makes from a position, looking in a direction. any = without its rules
        private Collider Chosen(Vector3 from, Vector3? look = null, bool any = false)
        {
            Collider best = null;
            float dist = float.MaxValue;
            bool rules = !any && Hand > 0f;
            var hand = from + (look ?? Me.transform.forward) * (any ? 0f : Hand);
            foreach (var hit in Physics.OverlapSphere(from, settings.interactRange, interactLayer))
            {
                if (hit.TryGetComponent(out CustomerAgent c))
                {
                    if (!(Item.ItemType == CarriedItemType.Dish && Own.TryGetOrder(c.NetworkObjectId, out var o)) || rules && o.RecipeIndex != Item.ItemIndex) continue;
                }
                else if (rules && !R.Bool(R.Call(Me, "IsOwnEquipment", hit))) continue;
                float d = Vector3.Distance(hand, hit.transform.position);
                if (d < dist) { dist = d; best = hit; }
            }
            return best;
        }

        /// <summary>Walks to where E means this thing, the way a person lines up in front of it. any = something E should not work on.</summary>
        public IEnumerator Approach(Component thing, string why, bool any = false)
        {
            Arrived = false;
            if (thing == null) yield break;
            var tr = thing.transform;
            Vector3? spot = null;
            float best = float.MaxValue;
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < 12; i++)
                {
                    var p = tr.position + Quaternion.Euler(0, i * 30, 0) * Vector3.forward * (1.05f + ring * 0.4f);
                    if (NavMesh.SamplePosition(p, out var h, 0.35f, NavMesh.AllAreas) && Chosen(h.position, Flat(tr.position - h.position).normalized, any) is { } c && c.transform == tr)
                    {
                        float d = Flat(h.position - Pos).magnitude + (float)Rng.NextDouble();
                        if (d < best) { best = d; spot = h.position; }
                    }
                }
            if (spot == null)
            {
                if (noSpot.Add(thing.name + why)) Log.Event("nospot", $"\"why\":{J.Q(why)},\"thing\":{J.Q(thing.name)},\"at\":[{J.F(tr.position.x)},{J.F(tr.position.z)}]");
                spot = tr.position;
            }
            yield return Go(() => thing != null ? spot : null, () => (Flat(spot.Value - Pos).magnitude < 0.5f || Flat(tr.position - Pos).magnitude < 1.3f) && Chosen(Pos, Flat(tr.position - Pos).normalized, any) is { } c && c.transform == tr, 12f, why);
            if (!Arrived || Hand == 0f || thing == null) yield break;

            // Look at it
            float until = Time.time + 0.6f;
            while (Time.time < until && thing != null && Vector3.Angle(Me.transform.forward, Flat(tr.position - Pos)) > 25f) { K.Move(new Vector2(tr.position.x - Pos.x, tr.position.z - Pos.z)); yield return null; }
            K.Move(Vector2.zero);
            yield return null;
            Arrived = thing != null && Chosen(Pos, null, any) is { } now && now.transform == tr;
            if (!Arrived && thing != null) Log.Event("notfacing", $"\"why\":{J.Q(why)},\"angle\":{J.F(Vector3.Angle(Me.transform.forward, Flat(tr.position - Pos)))},\"about\":{J.Q(About())}");
        }

        /// <summary>Presses E and waits for what should follow.</summary>
        public IEnumerator Press(string act, Func<bool> done, string about = "", bool expected = true)
        {
            string before = About();
            float start = Time.realtimeSinceStartup;
            K.Tap(Key.E);
            bool ok = false;
            while (Time.realtimeSinceStartup < start + effectWait)
            {
                yield return null;
                if (ok = done()) break;
            }
            Log.Event("act", $"\"act\":{J.Q(act)},\"ok\":{J.B(ok)},\"want\":{J.B(expected)},\"ms\":{(int)((Time.realtimeSinceStartup - start) * 1000)},\"about\":{J.Q(about)},\"before\":{J.Q(before)},\"after\":{J.Q(About())}");
            yield return new WaitForSeconds(0.28f); // cooldown of the game
        }

        private string About()
        {
            var c = Chosen(Pos);
            return $"{State} item {Item.ItemType}/{Item.ItemIndex} loot {Loot} at {Pos.x:0.0},{Pos.z:0.0} E={(c != null ? c.name + "#" + (c.TryGetComponent(out NetworkObject n) ? n.NetworkObjectId : 0) : "-")}";
        }

        // ---------- day ----------

        private IEnumerator Day()
        {
            if (Chance(mischief)) return Mischief();
            var orders = Enumerable.Range(0, Own.OrderCount).Select(Own.GetOrder).OrderBy(o => o.ExpiresAtServerTime).ToList();

            if (Item.ItemType == CarriedItemType.Dish)
            {
                int dish = Item.ItemIndex;
                var mine = orders.Where(o => o.RecipeIndex == dish).ToList();
                // Two waiters may pick the same guest, as people do
                if (mine.Count > 0) return Serve(mine[Chance(0.7) ? 0 : Rng.Next(mine.Count)]);
                if (Own.ServingCounter.GetDishCount() < 3) return Place();
                return Chance(0.3) ? Drop() : Wander(1f);
            }
            if (Item.ItemType == CarriedItemType.Ingredient) return Drop();

            var stations = Own.CookingStations;
            var done = stations.Where(s => s.IsDone).ToList();
            if (done.Count > 0 && Chance(0.85)) return Collect(Any(done));
            if (orders.Any(o => Own.ServingCounter.HasDish(o.RecipeIndex)) && Chance(0.9)) return Take();
            var burned = stations.Where(s => s.IsBurned).ToList();
            if (burned.Count > 0) return Clear(Any(burned));

            // What is ordered and nobody is making
            var idle = stations.Where(s => s.IsIdle).ToList();
            var need = orders.Select(o => o.RecipeIndex).ToList();
            foreach (var s in stations) if (!s.IsIdle && !s.IsBurned) need.Remove(s.StationState.Value.RecipeIndex);
            foreach (var p in FindObjectsByType<PlayerInteraction>(FindObjectsInactive.Exclude))
                if (p.CarriedItem.Value.ItemType == CarriedItemType.Dish && TeamManager.Instance.GetPlayerTeam(p.OwnerClientId) == Team) need.Remove(p.CarriedItem.Value.ItemIndex);
            foreach (int r in need)
            {
                if (!InStock(r)) continue;
                var s = idle.FirstOrDefault(x => Fits(x, r));
                if (s != null) return Cook(s, r);
            }
            if (idle.Count > 0 && Chance(0.1)) { var s = Any(idle); int r = Enumerable.Range(0, RecipeDatabase.Instance.RecipeCount).First(r => Fits(s, r)); if (mischief > 0f || InStock(r)) return Cook(s, r); }
            if (mischief > 0f && Chance(0.15)) return PickUp(Any(Own.IngredientSources), true);
            return Wander(1f);
        }

        private static bool Fits(CookingStation s, int r)
        {
            var need = RecipeDatabase.Instance.GetRecipe(r).requiredStation;
            return need == CookingStationType.Any || need == s.StationType;
        }

        /// <summary>How a dish gets started. A file in systems can put another way here, like carrying ingredients by hand.</summary>
        public Func<CookingStation, int, IEnumerator> CookStep;

        private bool InStock(int recipe) => R.Single("StockManager") is not { } stock || R.Bool(R.Call(stock, "HasAll", Team, RecipeDatabase.Instance.GetRecipe(recipe)));

        public IEnumerator Cook(CookingStation s, int recipe) => CookStep != null ? CookStep(s, recipe) : CookFromPanel(s, recipe);

        public IEnumerator CookFromPanel(CookingStation s, int recipe)
        {
            yield return Approach(s, "cook");
            if (!Arrived || !s.IsIdle) yield break;
            var ui = RecipeSelectUI.Instance;
            var panel = (GameObject)R.Get(ui, "panel");
            yield return Press("open recipes", () => panel.activeSelf, s.name);
            if (!panel.activeSelf) yield break;
            yield return new WaitForSeconds(0.2f + (float)Rng.NextDouble() * 0.5f);
            yield return Pick(panel, recipe, s);
        }

        public IEnumerator Pick(GameObject panel, int recipe, CookingStation s)
        {
            string name = RecipeDatabase.Instance.GetRecipe(recipe).recipeName;
            var container = (Transform)R.Get(RecipeSelectUI.Instance, "buttonContainer");
            var button = container.GetComponentsInChildren<Button>().FirstOrDefault(x => x.GetComponentInChildren<TMP_Text>().text.StartsWith((s.IsIdle ? "" : "Cancel ") + name));
            if (!panel.activeSelf || button == null) { Log.Event("nobutton", $"\"recipe\":{J.Q(name)},\"open\":{J.B(panel.activeSelf)},\"idle\":{J.B(s.IsIdle)}"); yield break; }

            if (!button.interactable) { Log.Event("outofstock", $"\"recipe\":{J.Q(name)},\"label\":{J.Q(button.GetComponentInChildren<TMP_Text>().text)},\"instock\":{J.B(InStock(recipe))}"); K.Tap(Key.Escape); yield return new WaitForSeconds(0.3f); yield break; }

            float start = Time.realtimeSinceStartup;
            var was = s.StationState.Value.Status;
            if (Session.Graphics)
            {
                var corners = new Vector3[4];
                ((RectTransform)button.transform).GetWorldCorners(corners);
                K.Point((corners[0] + corners[2]) / 2f);
                yield return new WaitForSeconds(0.15f);
                K.Fire(true);
                yield return new WaitForSeconds(0.08f);
                K.Fire(false);
                yield return new WaitForSeconds(0.1f);
                if (panel.activeSelf && s.StationState.Value.Status == was) { Log.Event("clickmiss", $"\"recipe\":{J.Q(name)},\"at\":\"{corners[0]} {corners[2]} screen {Screen.width}x{Screen.height}\""); if (button != null) button.onClick.Invoke(); }
            }
            else button.onClick.Invoke();

            bool ok = false;
            while (Time.realtimeSinceStartup < start + effectWait && !(ok = s.StationState.Value.Status != was)) yield return null;
            Log.Event("act", $"\"act\":\"{(was == CookingStatus.Idle ? "start cooking" : "cancel recipe")}\",\"ok\":{J.B(ok)},\"want\":{J.B(s.TeamId == Team && Fits(s, recipe))},\"ms\":{(int)((Time.realtimeSinceStartup - start) * 1000)},\"about\":{J.Q(name)},\"before\":\"\",\"after\":{J.Q(About())}");
        }

        private IEnumerator Collect(CookingStation s)
        {
            yield return Approach(s, "collect");
            if (Arrived && s.IsDone) yield return Press("collect", () => Item.ItemType == CarriedItemType.Dish, s.name);
        }

        private IEnumerator Clear(CookingStation s)
        {
            yield return Approach(s, "clear");
            if (Arrived && s.IsBurned) yield return Press("clear", () => !s.IsBurned, s.name);
        }

        private IEnumerator Take()
        {
            yield return Approach(Own.ServingCounter, "take");
            if (Arrived && Own.ServingCounter.GetDishCount() > 0) yield return Press("take", () => Item.ItemType == CarriedItemType.Dish);
        }

        private IEnumerator Place()
        {
            yield return Approach(Own.ServingCounter, "place");
            if (Arrived && Own.ServingCounter.GetDishCount() < 3) yield return Press("place", () => Item.IsEmpty);
        }

        public IEnumerator Drop()
        {
            yield return new WaitForSeconds(0.4f);
            K.Tap(Key.Q);
            float start = Time.realtimeSinceStartup;
            while (!Item.IsEmpty && Time.realtimeSinceStartup < start + effectWait) yield return null;
            Log.Event("act", $"\"act\":\"drop\",\"ok\":{J.B(Item.IsEmpty)},\"want\":true,\"ms\":{(int)((Time.realtimeSinceStartup - start) * 1000)},\"about\":\"\",\"before\":\"\",\"after\":{J.Q(About())}");
            yield return new WaitForSeconds(0.3f);
        }

        private IEnumerator PickUp(IngredientSource source, bool own)
        {
            yield return Approach(source, "ingredient", !own);
            if (Arrived) yield return Press(own ? "pick up" : "pick up at rival", () => Item.ItemType == CarriedItemType.Ingredient, source.name, own);
        }

        private IEnumerator Serve(OrderData o)
        {
            var guest = FindObjectsByType<CustomerAgent>(FindObjectsInactive.Exclude).FirstOrDefault(c => c.IsSpawned && c.NetworkObjectId == o.CustomerId);
            if (guest == null) { Log.Event("problem", $"\"what\":\"order of customer {o.CustomerId} who is not there\""); yield return new WaitForSeconds(0.5f); yield break; }
            yield return Approach(guest, "serve");
            if (!Arrived || !Own.TryGetOrder(o.CustomerId, out _)) yield break;
            float left = o.SecondsLeft(NetworkManager.Singleton.ServerTime.Time);
            yield return Press("serve", () => Item.IsEmpty, $"customer {o.CustomerId} wants {o.RecipeIndex} left {left:0.0}");
        }

        // Things people try that must not work
        private IEnumerator Mischief()
        {
            switch (Rng.Next(7))
            {
                case 0 when Item.ItemType == CarriedItemType.Dish: // wrong dish
                    var wrong = Enumerable.Range(0, Own.OrderCount).Select(Own.GetOrder).Where(o => o.RecipeIndex != Item.ItemIndex).ToList();
                    if (wrong.Count == 0) break;
                    int id = Item.ItemIndex;
                    var guest = FindObjectsByType<CustomerAgent>(FindObjectsInactive.Exclude).FirstOrDefault(c => c.NetworkObjectId == wrong[0].CustomerId);
                    yield return Approach(guest, "wrong dish", true);
                    if (Arrived) yield return Press("serve wrong dish", () => Item.IsEmpty, "", false);
                    break;
                case 1 when Item.IsEmpty: // the rival's kitchen
                    var s = Any(Rival.CookingStations);
                    yield return Approach(s, "rival station", true);
                    if (!Arrived) break;
                    bool was = s.IsIdle;
                    var panel = (GameObject)R.Get(RecipeSelectUI.Instance, "panel");
                    yield return Press("rival station", () => panel.activeSelf || !Item.IsEmpty, s.name, false);
                    if (panel.activeSelf) { yield return new WaitForSeconds(0.3f); yield return Pick(panel, Enumerable.Range(0, RecipeDatabase.Instance.RecipeCount).First(r => Fits(s, r)), s); }
                    break;
                case 2 when Item.IsEmpty: yield return PickUp(Any(Rival.IngredientSources), false); break;
                case 3: // E many times
                    for (int i = 0; i < 6; i++) { K.Tap(Key.E, 0.04f); yield return new WaitForSeconds(0.09f); }
                    break;
                case 4 when Item.IsEmpty && Own.CookingStations.FirstOrDefault(x => x.IsIdle) is { } mine: // walk away from the open panel
                    yield return Approach(mine, "open and leave");
                    if (!Arrived) break;
                    var p = (GameObject)R.Get(RecipeSelectUI.Instance, "panel");
                    yield return Press("open recipes", () => p.activeSelf, mine.name);
                    var away = OnMesh(mine.transform.position + new Vector3(0, 0, 6), 3f) ?? Pos;
                    yield return Go(() => away, () => Flat(away - Pos).magnitude < 1f, 4f, "leave panel");
                    if (Arrived && p.activeSelf) Log.Event("problem", "\"what\":\"recipe panel stays open far away\"");
                    break;
                case 5: // through the wall of the own or the rival's kitchen
                    var things = (Chance(0.7) ? Own : Rival).CookingStations.Cast<Component>().Append(Own.ServingCounter).ToList();
                    var thing = Any(things);
                    if (BehindWall(thing.transform.position, settings.interactRange) is not { } outside) break;
                    yield return Go(() => outside, () => Flat(outside - Pos).magnitude < 0.3f, 15f, "behind a wall");
                    if (!Arrived || Chosen(Pos) is not { } c || !Blocked(Pos, c.transform.position)) break;
                    var rp = (GameObject)R.Get(RecipeSelectUI.Instance, "panel");
                    bool empty = Item.IsEmpty;
                    yield return Press("E through a wall", () => rp.activeSelf || Item.IsEmpty != empty, $"{c.name} {Vector3.Distance(Pos, c.transform.position):0.0} m", false);
                    break;
                default: yield return Wander(1.5f); break;
            }
        }

        // ---------- night ----------

        private IEnumerator NightWork()
        {
            var bag = R.FindAll("DroppedMoney").Cast<NetworkBehaviour>().Where(d => d.IsSpawned).OrderBy(d => Flat(d.transform.position - Pos).magnitude).FirstOrDefault();
            if (Dead) { yield return null; yield break; }
            if (bag != null && Loot == 0 && Flat(bag.transform.position - Pos).magnitude < 12f)
            {
                yield return Go(() => bag != null && bag.IsSpawned ? bag.transform.position : null, () => Flat(bag.transform.position - Pos).magnitude < 0.6f, 6f, "dropped money");
                if (Arrived && bag != null && bag.IsSpawned) yield return Press("pick up money", () => Loot > 0 || bag == null || !bag.IsSpawned);
                yield break;
            }

            if (Loot == 0 && Stealable() == 0) { yield return Chance(0.1) ? Go(() => Rival.Vault.position, () => Flat(Rival.Vault.position - Pos).magnitude < 3f, 8f, "empty vault") : Wander(2f); yield break; }

            var goal = Loot > 0 ? Own.Vault : Rival.Vault;
            bool take = Loot == 0;
            if (Chance(mischief) && BehindWall(goal.position, 3.6f) is { } outside)
            {
                yield return Go(() => outside, () => Flat(outside - Pos).magnitude < 0.3f, 15f, "behind a wall");
                if (Arrived && Blocked(Pos, goal.position))
                {
                    if (take && R.Get(heist, "IsStealing") != null) yield return HoldToSteal("steal through a wall");
                    else yield return Press(take ? "steal through a wall" : "bring home through a wall", () => take ? Loot > 0 : Loot == 0, $"{Vector3.Distance(Pos, goal.position):0.0} m", false);
                }
                yield break;
            }
            var spot = VaultSpot(goal.position);
            yield return Go(() => spot, () => Flat(goal.position - Pos).magnitude < 1.8f, 15f, take ? "rival vault" : "own vault");
            if (!Arrived) yield break;
            if (mischief > 0f && Chance(0.3)) yield return new WaitForSeconds((float)Rng.NextDouble());
            if (!take) yield return Press("bring home", () => Loot == 0);
            else if (R.Get(heist, "IsStealing") == null) yield return Press("steal", () => Loot > 0);
            else yield return HoldToSteal();
            if (take && Loot > 0)
            {
                LeaveWith("loot");
                if (Chance(mischief * 2)) yield return Press("steal twice", () => false, "", false);
            }
            else if (!take && Loot == 0 && Chance(mischief * 2)) yield return Press("own vault with nothing", () => Loot > 0, "", false);
        }

        // Holding E takes some seconds; letting go or walking away must stop it
        private IEnumerator HoldToSteal(string wrong = null)
        {
            float need = Convert.ToSingle(R.Get(R.Get(heist, "settings"), "stealSeconds"));
            int how = wrong == null && Chance(mischief * 2) ? 1 + Rng.Next(2) : 0;
            string act = wrong ?? (how == 0 ? "steal" : how == 1 ? "steal, let go early" : "steal, walk away");
            string before = About();
            float start = Time.realtimeSinceStartup;
            bool started = false, ok = false;
            float most = 0f;
            K.Hold(Key.E, true);
            var away = OnMesh(Pos + Flat(Pos - Rival.Vault.position).normalized * 6f, 3f) ?? Pos + Vector3.forward * 5f;
            while (Time.realtimeSinceStartup < start + need + effectWait && !(ok = Loot > 0))
            {
                float t = Time.realtimeSinceStartup - start;
                started |= R.Bool(R.Get(heist, "IsStealing"));
                most = Mathf.Max(most, Convert.ToSingle(R.Get(heist, "StealProgress")));
                if (how == 1 && t > need * 0.6f) K.Hold(Key.E, false);
                if (how == 2 && t > need * 0.3f) { if (Flat(away - Pos).magnitude > 0.5f) Steer(away - Pos); else K.Move(Vector2.zero); }
                if (started && how == 0 && !R.Bool(R.Get(heist, "IsStealing")) && t < need * 0.9f) break;
                yield return null;
            }
            int ms = (int)((Time.realtimeSinceStartup - start) * 1000);
            K.Move(Vector2.zero);
            yield return new WaitForSeconds(0.15f);
            K.Hold(Key.E, false);
            Log.Event("act", $"\"act\":{J.Q(act)},\"ok\":{J.B(ok)},\"want\":{J.B(how == 0 && wrong == null)},\"ms\":{ms},\"about\":\"started {started} bar {most:0.00} stealable {Stealable()}\",\"before\":{J.Q(before)},\"after\":{J.Q(About())}");
            yield return new WaitForSeconds(0.2f);
        }

        // What the rival's vault still gives tonight; -1 when the branch has no limit
        private int Stealable() => R.Int(R.Call(EconomyManager.Instance, "GetStealable", 1 - Team), -1);

        private static bool Blocked(Vector3 from, Vector3 to)
        {
            from.y = to.y = 0.9f; // the boxes are lower than walls
            return Physics.RaycastAll(from, to - from, (to - from).magnitude, ~0, QueryTriggerInteraction.Ignore)
                .Any(h => h.collider.bounds.max.y > 2f && h.collider.attachedRigidbody == null && h.collider.GetComponentInParent<NavMeshAgent>() == null);
        }

        // A place from where a thing is near enough but a wall stands between
        private Vector3? BehindWall(Vector3 thing, float reach)
        {
            var places = new List<Vector3>();
            for (int i = 0; i < 24; i++)
                for (float r = 1.4f; r < reach; r += 0.4f)
                    if (OnMesh(thing + Quaternion.Euler(0, i * 15, 0) * Vector3.forward * r, 0.2f) is { } p && Vector3.Distance(p, thing) < reach && Blocked(p, thing)) places.Add(p);
            return places.Count == 0 ? null : Any(places);
        }

        private Vector3 VaultSpot(Vector3 vault)
        {
            for (int i = 0; i < 20; i++)
            {
                var p = OnMesh(vault + Quaternion.Euler(0, Rng.Next(360), 0) * Vector3.forward * 1.3f, 0.4f);
                if (p != null) return p.Value;
            }
            return vault;
        }

        // LEAVE=loot:quit or loot:kill goes away with stolen money in the hands, 1-DayPhase:15:quit at a time
        private void LeaveWith(string when)
        {
            var p = Args.S("LEAVE").Split(':');
            if (p[0] != when || Session.Match > 1) return;
            StartCoroutine(Go(p[^1]));
        }

        private IEnumerator Go(string how)
        {
            yield return new WaitForSeconds(how == "now" ? 0f : 0.3f);
            if (Me == null) yield break;
            Log.Event("leaver", $"\"how\":\"{how}\",\"client\":{Client},\"loot\":{Loot},\"item\":{(int)Item.ItemType}");
            if (how == "kill") Session.Die();
            else Session.I.StartCoroutine(Session.I.Leave());
        }

        private IEnumerator Timed(string[] p)
        {
            yield return Session.After(p[0], float.Parse(p[1]));
            if (Args.I("ALONE") == 1 && TeamManager.Instance.GetTeamCount(Team) != 1) yield break;
            yield return Go(p[2]);
        }

        // ---------- the pause menu ----------

        private (int, bool) pauses;

        private static void Check(string what, bool ok, string detail = "") => Log.Event(ok ? "checked" : "problem", $"\"what\":{J.Q("pause menu: " + what)},\"detail\":{J.Q(detail)},\"state\":\"{State}\"");

        private IEnumerator PauseCheck()
        {
            var menu = R.FindAll("PauseMenuUI").FirstOrDefault();
            if (menu == null) yield break;
            var panel = (GameObject)R.Get(menu, "panel");
            var settingsUi = R.Get(menu, "settings");
            var settingsPanel = (GameObject)R.Get(settingsUi, "panel");
            var recipes = (GameObject)R.Get(RecipeSelectUI.Instance, "panel");
            yield return new WaitForSeconds(2f);
            bool night = State == GameState.NightPhase;
            Cursor(!night, "before");

            if (!night) // Esc first closes the recipes
            {
                var s = Own.CookingStations.FirstOrDefault(x => x.IsIdle);
                if (s != null) yield return Approach(s, "recipes before pause");
                if (s != null && Arrived) yield return Press("open recipes", () => recipes.activeSelf);
                if (recipes.activeSelf)
                {
                    K.Tap(Key.Escape);
                    yield return new WaitForSeconds(0.4f);
                    Check("Esc closes only the recipes", !recipes.activeSelf && !panel.activeSelf, $"recipes {recipes.activeSelf} pause {panel.activeSelf}");
                }
            }
            K.Tap(Key.Escape);
            yield return new WaitForSeconds(0.4f);
            Check("Esc opens it", panel.activeSelf);
            Cursor(true, "open");
            Check("host warning only for the host", ((Component)R.Get(menu, "hostWarning")).gameObject.activeSelf == Session.Host);
            if (Session.Graphics) Session.I.GetComponent<Watcher>().Shoot("pause");

            var from = Pos;
            float yaw = Yaw;
            K.Move(Vector2.up);
            K.Tap(Key.E);
            for (int i = 0; i < 20; i++) { K.Turn(new Vector2(30f, 0f)); yield return null; }
            yield return new WaitForSeconds(0.4f);
            K.Move(Vector2.zero);
            Check("controls stop", Flat(Pos - from).magnitude < 0.15f && Mathf.Abs(Mathf.DeltaAngle(yaw, Yaw)) < 0.5f && !recipes.activeSelf, $"moved {Flat(Pos - from).magnitude:0.00} turned {Yaw - yaw:0.0} recipes {recipes.activeSelf}");

            ((Button)R.Get(menu, "settingsButton")).onClick.Invoke();
            yield return new WaitForSeconds(0.4f);
            Check("settings open", settingsPanel.activeSelf);
            if (Session.Graphics) Session.I.GetComponent<Watcher>().Shoot("pause-settings");
            yield return new WaitForSeconds(0.3f);
            K.Tap(Key.Escape);
            yield return new WaitForSeconds(0.4f);
            Check("Esc closes only the settings", !settingsPanel.activeSelf && panel.activeSelf);
            if (Chance(0.5)) K.Tap(Key.Escape); else ((Button)R.Get(menu, "resumeButton")).onClick.Invoke();
            yield return new WaitForSeconds(0.4f);
            Check("closes", !panel.activeSelf);
            Cursor(!night, "after");
            from = Pos;
            yaw = Yaw;
            for (int i = 0; i < 4 && Flat(Pos - from).magnitude < 0.5f; i++)
            {
                K.Move(i == 0 ? Vector2.up : i == 1 ? Vector2.down : i == 2 ? Vector2.left : Vector2.right);
                K.Turn(new Vector2(100f, 0f));
                yield return new WaitForSeconds(0.4f);
            }
            K.Move(Vector2.zero);
            Check("controls work again", Flat(Pos - from).magnitude > 0.5f && (!night || Mathf.Abs(Mathf.DeltaAngle(yaw, Yaw)) > 1f), $"moved {Flat(Pos - from).magnitude:0.00} turned {Yaw - yaw:0.0}");

            // Open it before the phase changes and close it afterwards
            float left = GameManager.Instance.PhaseTimer.Value;
            if (left > 0f && Args.I("PAUSE_OVER") == 1) Session.I.StartCoroutine(OverTheChange(menu, panel, night, left));
        }

        private IEnumerator OverTheChange(object menu, GameObject panel, bool night, float left)
        {
            yield return new WaitForSeconds(Mathf.Max(0f, left - 2.5f));
            if (Me == null || Night != night || panel == null) yield break;
            Overlay = true;
            K.ReleaseAll();
            var recipes = (GameObject)R.Get(RecipeSelectUI.Instance, "panel");
            yield return new WaitForSeconds(0.2f);
            if (recipes.activeSelf) { K.Tap(Key.Escape); yield return new WaitForSeconds(0.3f); }
            K.Tap(Key.Escape);
            yield return new WaitForSeconds(5f);
            if (panel != null && GameManager.Instance != null && State != GameState.GameOver)
            {
                Check("stays open over the phase change", panel.activeSelf);
                Cursor(true, "open over the phase change");
                ((Button)R.Get(menu, "resumeButton")).onClick.Invoke();
                yield return new WaitForSeconds(0.3f);
                Cursor(!Night, "after the phase change");
            }
            else if (panel != null) { Check("closes at the end of the match", !panel.activeSelf); Cursor(true, "match over"); }
            Overlay = false;
        }
        public bool Overlay;

        // Only with a window that is not in front: without one there is no pointer, and in front the harness keeps it free
        private static void Cursor(bool free, string when)
        {
            if (Session.Graphics && Front.Is) Log.Event("infront");
            if (Session.Graphics && !Front.Was) Check("cursor " + when, (UnityEngine.Cursor.lockState == CursorLockMode.None) == free, $"{UnityEngine.Cursor.lockState}, visible {UnityEngine.Cursor.visible}");
        }

        // ---------- shooting: systems/PlayerCombat.cs ----------

        /// <summary>What to look at while walking at night; null = where the way leads.</summary>
        public Func<Vector3?> LookAt;
        /// <summary>Every frame while walking or stealing at night.</summary>
        public Action ShootStep;

        private void ShootIfSeen() { if (State == GameState.NightPhase) ShootStep?.Invoke(); }
    }
}
