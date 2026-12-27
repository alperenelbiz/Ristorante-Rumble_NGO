using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RistoranteRumble;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RRPlay
{
    /// <summary>Aims with the mouse and shoots with its button whenever a rival is in sight, while walking or stealing.
    /// HUNTERS=1: every second player of a team looks for rivals instead of money. DEADTRY=1: the dead press everything.</summary>
    public class Fighter : IPlaySystem
    {
        private Bot bot;
        private PlayerCombat combat;
        private PlayerHealth health;
        private CombatWatch watch;
        private PlayerHealth enemy;
        private float nextSearch, fireUntil;
        private int triedDeath = -1;

        public IEnumerator Next(Bot b, bool night)
        {
            if (bot == null)
            {
                bot = b;
                combat = b.Me.GetComponent<PlayerCombat>();
                health = b.Me.GetComponent<PlayerHealth>();
                watch = new GameObject("CombatWatch").AddComponent<CombatWatch>();
                watch.Pointer = b;
                b.LookAt = Target;
                b.ShootStep = Shoot;
            }
            if (!night || Bot.State != GameState.NightPhase) return null;
            if (health.IsDead) return Dead();
            if (Args.I("HUNTERS") == 1 && Mates().IndexOf(b.Client) % 2 == 1) return Hunt();
            return null;
        }

        private List<ulong> Mates() => UnityEngine.Object.FindObjectsByType<PlayerHealth>(FindObjectsInactive.Exclude).Where(p => p.IsSpawned && TeamManager.Instance.GetPlayerTeam(p.OwnerClientId) == bot.Team).Select(p => p.OwnerClientId).OrderBy(x => x).ToList();

        private IEnumerable<PlayerHealth> Rivals() => UnityEngine.Object.FindObjectsByType<PlayerHealth>(FindObjectsInactive.Exclude)
            .Where(p => p.IsSpawned && !p.IsDead && TeamManager.Instance.GetPlayerTeam(p.OwnerClientId) == 1 - bot.Team);

        private static Vector3 Chest(PlayerHealth p) => p.transform.position + Vector3.up * 1f;

        private bool Sees(PlayerHealth p)
        {
            Vector3 from = bot.Pos + Vector3.up * 1.1f, way = Chest(p) - from;
            if (way.magnitude > 20f) return false;
            return !Physics.RaycastAll(from, way, way.magnitude - 0.2f, ~4, QueryTriggerInteraction.Ignore).Any(h => h.collider.GetComponentInParent<PlayerHealth>() == null);
        }

        private Vector3? Target()
        {
            if (health == null || health.IsDead || Bot.State != GameState.NightPhase) return null;
            if (Time.time >= nextSearch)
            {
                nextSearch = Time.time + 0.2f;
                enemy = Rivals().Where(Sees).OrderBy(p => (p.transform.position - bot.Pos).sqrMagnitude).FirstOrDefault();
            }
            return enemy != null && enemy.IsSpawned && !enemy.IsDead ? Chest(enemy) : null;
        }

        // Every frame while the bot does something at night
        private void Shoot()
        {
            var at = Target();
            var cam = Camera.main;
            if (at == null || cam == null) { Keys.I.Fire(false); return; }
            float off = Vector3.Angle(cam.transform.forward, at.Value - cam.transform.position);
            float wide = Mathf.Atan2(0.25f, (at.Value - cam.transform.position).magnitude) * Mathf.Rad2Deg;
            if (off < wide) fireUntil = Time.time + 0.1f;
            Keys.I.Fire(Time.time < fireUntil);
            if (combat.Ammo <= 2 && !combat.IsReloading && off > 20f) Keys.I.Tap(Key.R);
        }

        private IEnumerator Hunt()
        {
            var prey = Rivals().OrderBy(p => (p.transform.position - bot.Pos).sqrMagnitude).FirstOrDefault();
            if (prey == null) yield break;
            if (Sees(prey) && (prey.transform.position - bot.Pos).magnitude < 12f)
            {
                float until = Time.time + 1.2f;
                var side = Quaternion.Euler(0, bot.Rng.NextDouble() < 0.5 ? 90 : -90, 0) * Bot.Flat(prey.transform.position - bot.Pos).normalized;
                while (Time.time < until && prey != null && prey.IsSpawned && !prey.IsDead && !health.IsDead) { bot.Steer(side); Shoot(); yield return null; }
                Keys.I.Move(Vector2.zero);
                yield break;
            }
            yield return bot.Go(() => prey != null && prey.IsSpawned ? prey.transform.position : null, () => prey == null || prey.IsDead || Sees(prey) && (prey.transform.position - bot.Pos).magnitude < 12f, 4f, "wander");
        }

        // The dead press everything; nothing may happen
        private IEnumerator Dead()
        {
            if (triedDeath == watch.OwnDeaths) { yield return null; yield break; }
            triedDeath = watch.OwnDeaths;
            yield return new WaitForSeconds(0.6f); // slides to a halt
            if (!health.IsDead) yield break;
            var last = bot.Pos;
            int shots = watch.OwnShots, loot = bot.Loot;
            float end = Time.time + 1.8f, moved = 0f;
            int shotsDead = 0;
            var k = Keys.I;
            while (Time.time < end && health.IsDead)
            {
                k.Move(Vector2.up); k.Hold(Key.LeftShift, true); k.Fire(true); k.Hold(Key.E, true);
                if (bot.Rng.NextDouble() < 0.05) k.Tap(Key.Space);
                if (bot.Rng.NextDouble() < 0.05) k.Tap(Key.R);
                yield return null;
                if (health.IsDead) { float step = Bot.Flat(bot.Pos - last).magnitude; if (step < 1f) moved += step; last = bot.Pos; /* the respawn jump can come a frame before the health */ shotsDead = watch.OwnShots - shots; }
            }
            bool still = health.IsDead;
            k.ReleaseAll();
            Log.Event("deadtry", $"\"moved\":{J.F(moved)},\"shots\":{shotsDead},\"loot\":{J.B(bot.Loot > loot)},\"dead\":{J.B(still)}");
        }
    }

    /// <summary>Writes down every shot, hit and health change this computer notices, and on the host the state shots are judged by.</summary>
    [DefaultExecutionOrder(-900)]
    public class CombatWatch : MonoBehaviour
    {
        public Bot Pointer;
        public int OwnShots, OwnDeaths;
        private readonly HashSet<PlayerCombat> known = new();
        private float next;
        private bool told;

        private static string V(Vector3 p) => $"[{J.F(p.x)},{J.F(p.y)},{J.F(p.z)}]";

        private void Update()
        {
            if (Pointer == null || Pointer.Me == null || GameManager.Instance == null) { Destroy(gameObject); return; }

            // Without a window the pointer can not be locked, and in front Keys frees it. The unfocused window keeps what the game chose.
            if (Bot.State == GameState.NightPhase && !PauseMenuUI.IsOpen && UnityEngine.Cursor.lockState != CursorLockMode.Locked)
            {
                if (Session.Graphics && !Front.Was && !told) { told = true; Log.Event("problem", "\"what\":\"the pointer is free at night, so nobody can shoot\""); }
                // A process without a window never has a locked pointer, so there the last step of ReadInput is done here
                var own = Pointer.Me.GetComponent<PlayerCombat>();
                if (Keys.I.Firing && InputSystem.actions.FindAction("Attack").IsPressed() && R.Bool(R.Call(own, "CanFight"))) R.Call(own, "Fire");
            }

            foreach (var c in FindObjectsByType<PlayerCombat>(FindObjectsInactive.Exclude))
                if (c.IsSpawned && known.Add(c)) Listen(c);

            if (!Session.Host || Bot.State != GameState.NightPhase || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.03f;
            Log.Event("cs", "\"p\":{" + string.Join(",", known.Where(c => c != null && c.IsSpawned).Select(c => $"\"{c.OwnerClientId}\":[{V(c.transform.position)},{c.GetComponent<PlayerHealth>().Health.Value},{c.Ammo},{J.B(c.IsReloading)}]")) + "}");
        }

        private void Listen(PlayerCombat c)
        {
            ulong id = c.OwnerClientId;
            var health = c.GetComponent<PlayerHealth>();
            c.OnShot += (from, to, hit) =>
            {
                if (c.IsOwner) OwnShots++;
                Log.Event("shot", $"\"by\":{id},\"own\":{J.B(c.IsOwner)},\"from\":{V(from)},\"to\":{V(to)},\"hit\":{J.B(hit)},\"ammo\":{c.Ammo}");
            };
            c.OnHitConfirmed += () => Log.Event("confirmed", $"\"by\":{id}");
            var hurt = typeof(PlayerHealth).GetEvent("OnHurt"); // newer than the first version of the fight
            if (hurt != null) { Log.Event("hurtevent"); hurt.AddEventHandler(health, (System.Action)(() => Log.Event("hurt", $"\"of\":{id},\"state\":\"{Bot.State}\""))); }
            health.Health.OnValueChanged += (was, now) =>
            {
                if (c.IsOwner && now <= 0) OwnDeaths++;
                Log.Event("hp", $"\"of\":{id},\"was\":{was},\"now\":{now},\"state\":\"{Bot.State}\",\"at\":{V(c.transform.position)}");
                if (c.IsOwner && was <= 0 && now > 0) StartCoroutine(Respawned(c, health));
            };
        }

        private IEnumerator Respawned(PlayerCombat c, PlayerHealth h)
        {
            var at = c.transform.position;
            yield return new WaitForSeconds(0.1f);
            if (c == null) yield break;
            var home = RestaurantRegistry.GetByTeamId(Pointer.Team).transform.position;
            var spawns = R.Get(PlayerSpawnManager.Instance, Pointer.Team == 0 ? "teamASpawnPoints" : "teamBSpawnPoints") as Transform[];
            float off = spawns == null || spawns.Length == 0 ? -1f : spawns.Min(s => Bot.Flat(s.position - at).magnitude);
            Log.Event("respawn", $"\"at\":{V(at)},\"fromSpawn\":{J.F(off)},\"soon\":{V(c.transform.position)},\"hp\":{h.Health.Value}");
        }
    }
}
