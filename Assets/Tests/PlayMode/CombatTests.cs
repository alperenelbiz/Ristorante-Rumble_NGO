#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class CombatTests
    {
        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;
        private const ulong RIVAL_ID = 99; // nobody is connected with it: only the server's copy of that player exists

        // High above the map, so only what a test puts there is in the way
        private static readonly Vector3 HERE = new(0f, 100f, 0f);
        private static readonly Vector3 THERE = HERE + Vector3.forward * 10f;
        private static readonly Vector3 CHEST = Vector3.up * 1.1f;
        private static readonly Vector3 ABROAD = new(3f, 0.1f, 9f);

        private CombatSettingsSO settings;
        private string savedSettings;
        private PlayerCombat shooter;
        private PlayerHealth health;
        private int kills;
        private ulong victim;
        private ulong killer;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            settings = AssetDatabase.LoadAssetAtPath<CombatSettingsSO>("Assets/Data/Settings/CombatSettings.asset");
            savedSettings = JsonUtility.ToJson(settings);
            yield return StartHost("Assets/Scenes/Game.unity");
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, TeamManager.TEAM_A);
            shooter = Player.GetComponent<PlayerCombat>();
            health = Player.GetComponent<PlayerHealth>();
            kills = 0;
            GameEvents.OnPlayerKilled += OnPlayerKilled;
            GameManager.Instance.DebugForceState(GameState.NightPhase);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameEvents.OnPlayerKilled -= OnPlayerKilled;
            JsonUtility.FromJsonOverwrite(savedSettings, settings);
            yield return Stop();
        }

        private void OnPlayerKilled(ulong victimId, ulong killerId)
        {
            kills++;
            victim = victimId;
            killer = killerId;
        }

        private static PlayerHealth SpawnOther(int team, Vector3 position, ulong id = RIVAL_ID)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player Animated.prefab");
            var other = Object.Instantiate(prefab, position, Quaternion.identity);
            TeamManager.Instance.AssignPlayerToTeam(id, team);
            other.GetComponent<NetworkObject>().SpawnWithOwnership(id);
            Physics.SyncTransforms();
            return other.GetComponent<PlayerHealth>();
        }

        private static GameObject Wall(Vector3 position, Vector3 size, Quaternion rotation = default)
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetPositionAndRotation(position, rotation == default ? Quaternion.identity : rotation);
            wall.transform.localScale = size;
            Physics.SyncTransforms();
            return wall;
        }

        private void Call(string method, params object[] args) =>
            typeof(PlayerCombat).GetMethod(method, PRIVATE).Invoke(shooter, args);

        // Like a client that skips every check on its own computer
        private void Shoot(Vector3 from, Vector3 at, PlayerHealth seen = null, Vector3 seenAt = default) =>
            Call("ShootRpc", from, at, new NetworkBehaviourReference(seen != null ? seen.GetComponent<PlayerCombat>() : null), seenAt);

        private void ShootWhenReady(Vector3 from, Vector3 at, PlayerHealth seen = null, Vector3 seenAt = default)
        {
            typeof(PlayerCombat).GetField("nextAcceptedAt", PRIVATE).SetValue(shooter, 0d);
            Shoot(from, at, seen, seenAt);
        }

        private void AssertRefused(PlayerHealth rival, string why)
        {
            int ammo = shooter.Ammo;
            int before = rival.Health.Value;
            ShootWhenReady(HERE + CHEST, THERE + CHEST);
            Assert.That(rival.Health.Value, Is.EqualTo(before), $"health {why}");
            Assert.That(shooter.Ammo, Is.EqualTo(ammo), $"ammo {why}");
        }

        [UnityTest]
        public IEnumerator Shot_HurtsARival_AndTheLastOneKillsOnce()
        {
            MoveTo(HERE);
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);
            int confirmed = 0;
            shooter.OnHitConfirmed += () => confirmed++;
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth));

            int needed = Mathf.CeilToInt((float)rival.MaxHealth / settings.damage);
            for (int i = 1; i <= needed; i++)
            {
                ShootWhenReady(HERE + CHEST, THERE + CHEST);
                Assert.That(rival.Health.Value, Is.EqualTo(Mathf.Max(0, rival.MaxHealth - i * settings.damage)), $"after shot {i}");
                Assert.That(shooter.Ammo, Is.EqualTo(shooter.MagazineSize - i), $"ammo after shot {i}");
                Assert.That(kills, Is.EqualTo(i == needed ? 1 : 0), $"kills after shot {i}");
            }
            Assert.That(rival.IsDead);
            Assert.That((victim, killer), Is.EqualTo((RIVAL_ID, NetworkManager.ServerClientId)));

            ShootWhenReady(HERE + CHEST, THERE + CHEST);
            Assert.That(rival.TakeDamage(10, NetworkManager.ServerClientId), Is.False, "hurts the dead");
            Assert.That(kills, Is.EqualTo(1), "died twice");
            Assert.That(confirmed, Is.EqualTo(needed));
            yield break;
        }

        [UnityTest]
        public IEnumerator Shot_ThatBreaksARuleIsRefused()
        {
            MoveTo(HERE);
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);
            Vector3 from = HERE + CHEST;
            Vector3 at = THERE + CHEST;

            // Rate
            settings.fireInterval = 60f;
            Shoot(from, at);
            Shoot(from, at);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth - settings.damage), "second shot at once");
            Assert.That(shooter.Ammo, Is.EqualTo(shooter.MagazineSize - 1), "ammo of the second shot");

            // Phase
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            AssertRefused(rival, "by day");
            Assert.That(rival.TakeDamage(10, NetworkManager.ServerClientId), Is.False, "damage by day");
            GameManager.Instance.DebugForceState(GameState.Transition);
            AssertRefused(rival, "in the transition");
            GameManager.Instance.DebugForceState(GameState.NightPhase);

            // Place
            ShootWhenReady(at + Vector3.back, at);
            foreach (var impossible in new[] { new Vector3(float.NaN, 0f, 0f), Vector3.positiveInfinity })
            {
                ShootWhenReady(impossible, at);
                ShootWhenReady(from, impossible);
            }
            ShootWhenReady(from, from);
            Assert.That(shooter.Ammo, Is.EqualTo(shooter.MagazineSize), "ammo after impossible shots");
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth), "health after impossible shots");

            // No team
            TeamManager.Instance.RemovePlayer(NetworkManager.ServerClientId);
            AssertRefused(rival, "without a team");
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, TeamManager.TEAM_A);

            // Range: the bullet flies, but not that far
            settings.range = 5f;
            ShootWhenReady(from, at);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth), "out of range");
            settings.range = 40f;

            // The dead
            health.TakeDamage(health.MaxHealth, RIVAL_ID);
            AssertRefused(rival, "by a dead player");
            yield break;
        }

        [UnityTest]
        public IEnumerator Shot_HitsARivalWhoStandsInsideTheShooter()
        {
            MoveTo(HERE);
            var friend = SpawnOther(TeamManager.TEAM_A, HERE, RIVAL_ID + 1);
            var rival = SpawnOther(TeamManager.TEAM_B, HERE + Vector3.right * 0.1f);
            ShootWhenReady(HERE + CHEST, THERE + CHEST);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth - settings.damage), "rival");
            Assert.That(friend.Health.Value, Is.EqualTo(friend.MaxHealth), "friend");
            yield break;
        }

        [UnityTest]
        public IEnumerator Shot_FromTooHighAboveTheShooterIsRefused()
        {
            MoveTo(HERE);
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);
            ShootWhenReady(HERE + CHEST + Vector3.up * (settings.originHeightTolerance + 0.3f), THERE + CHEST);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth));
            ShootWhenReady(HERE + CHEST + Vector3.up * (settings.originHeightTolerance - 0.3f), THERE + CHEST);
            Assert.That(rival.Health.Value, Is.LessThan(rival.MaxHealth));
            yield break;
        }

        // A rival who has just left THERE to the side
        private IEnumerator StepAside(PlayerHealth rival)
        {
            rival.GetComponent<NetworkTransform>().enabled = false; // its owner is not here, so it would put them back
            yield return new WaitForSeconds(0.1f);
            Place(rival, THERE + Vector3.right * 2f);
        }

        private static void Place(PlayerHealth rival, Vector3 position)
        {
            rival.GetComponent<Rigidbody>().position = position;
            rival.transform.position = position;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator Shot_HitsWhereTheShooterSawTheRival_ButNotForLong()
        {
            settings.maxRewind = 0.3f;
            MoveTo(HERE);
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);
            yield return StepAside(rival);
            Vector3 from = HERE + CHEST;

            ShootWhenReady(from, THERE + CHEST);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth), "nobody was seen there");
            ShootWhenReady(from, THERE + CHEST, rival, new Vector3(float.NaN, 0f, 0f));
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth), "no number");

            var wall = Wall((from + THERE + CHEST) / 2f, new Vector3(3f, 3f, 0.2f), Quaternion.LookRotation(THERE - HERE));
            ShootWhenReady(from, THERE + CHEST, rival, THERE);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth), "through a wall");
            Object.DestroyImmediate(wall);

            ShootWhenReady(from, THERE + CHEST, rival, THERE);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth - settings.damage), "in the past");

            yield return new WaitForSeconds(settings.maxRewind + 0.1f);
            ShootWhenReady(from, THERE + CHEST, rival, THERE);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth - settings.damage), "too long ago");
        }

        [UnityTest]
        public IEnumerator Shot_DoesNotHitWhereARivalWasBeforeTheyCameBack()
        {
            settings.maxRewind = 0.5f;
            MoveTo(HERE);
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);
            yield return StepAside(rival);
            rival.Health.Value = 0;
            rival.Health.Value = rival.MaxHealth;

            ShootWhenReady(HERE + CHEST, THERE + CHEST, rival, THERE);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth));
        }

        [UnityTest]
        public IEnumerator FireRate_ForgivesABunchButNotAFastFinger()
        {
            settings.fireInterval = 0.3f;
            settings.fireIntervalGrace = 0.3f;
            settings.magazineSize = 100;
            Call("Refill");
            MoveTo(HERE);

            Shoot(HERE + CHEST, THERE + CHEST);
            Shoot(HERE + CHEST, THERE + CHEST);
            Shoot(HERE + CHEST, THERE + CHEST);
            Assert.That(shooter.Ammo, Is.EqualTo(98), "a bunch");

            double start = Time.timeAsDouble;
            while (Time.timeAsDouble < start + 1.5d)
            {
                yield return null;
                Shoot(HERE + CHEST, THERE + CHEST);
            }
            int most = 2 + (int)((Time.timeAsDouble - start) / settings.fireInterval);
            Assert.That(100 - shooter.Ammo, Is.InRange(most - 2, most));
        }

        [UnityTest]
        public IEnumerator AimPitch_IsAlwaysAnAngle()
        {
            var sent = (NetworkVariable<float>)typeof(PlayerCombat).GetField("aimPitch", PRIVATE).GetValue(shooter);
            foreach (var (value, read) in new[] { (float.NaN, 0f), (float.PositiveInfinity, 0f), (5000f, 90f), (-5000f, -90f), (12f, 12f) })
            {
                sent.Value = value;
                Assert.That(shooter.AimPitch, Is.EqualTo(read), $"{value}");
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator Shot_StopsAtAWall_EvenWhenTheShooterClaimsToStandBehindIt()
        {
            MoveTo(HERE);
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);
            var wall = Wall(HERE + CHEST + Vector3.forward, new Vector3(4f, 4f, 0.2f));

            ShootWhenReady(HERE + CHEST, THERE + CHEST);
            ShootWhenReady(HERE + CHEST + Vector3.forward * 1.5f, THERE + CHEST);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth), "through the wall");
            Assert.That(shooter.Ammo, Is.EqualTo(shooter.MagazineSize - 2), "the shots were real");

            wall.SetActive(false);
            Physics.SyncTransforms();
            ShootWhenReady(HERE + CHEST + Vector3.forward * 1.5f, THERE + CHEST);
            Assert.That(rival.Health.Value, Is.LessThan(rival.MaxHealth), "a step ahead without a wall");
            yield break;
        }

        [UnityTest]
        public IEnumerator Shot_FliesPastTeammatesAndHurtsOnlyRivals()
        {
            MoveTo(HERE);
            var friend = SpawnOther(TeamManager.TEAM_A, HERE + Vector3.forward * 5f, RIVAL_ID + 1);
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);

            ShootWhenReady(HERE + CHEST, THERE + CHEST);
            Assert.That(friend.Health.Value, Is.EqualTo(friend.MaxHealth), "friend");
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth - settings.damage), "rival");
            Assert.That(friend.TakeDamage(10, NetworkManager.ServerClientId), Is.False, "damage by a teammate");
            Assert.That(health.TakeDamage(10, NetworkManager.ServerClientId), Is.False, "damage by oneself");
            yield break;
        }

        [UnityTest]
        public IEnumerator Magazine_RunsEmptyAndIsFullAfterAReload()
        {
            settings.reloadTime = 0.5f;
            MoveTo(HERE);
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);
            Call("ReloadRpc");
            Assert.That(shooter.IsReloading, Is.False, "reloads a full magazine");

            for (int i = 0; i < shooter.MagazineSize; i++)
                ShootWhenReady(HERE + CHEST, HERE + CHEST + Vector3.up);
            Assert.That(shooter.Ammo, Is.Zero);
            AssertRefused(rival, "with an empty magazine");

            Call("ReloadRpc");
            Assert.That(shooter.IsReloading);
            Assert.That(shooter.Ammo, Is.Zero, "full at once");
            yield return WaitUntil(() => !shooter.IsReloading, "the reload");
            Assert.That(shooter.Ammo, Is.EqualTo(shooter.MagazineSize));

            ShootWhenReady(HERE + CHEST, HERE + CHEST + Vector3.up);
            Call("ReloadRpc");
            AssertRefused(rival, "while reloading");
        }

        [UnityTest]
        public IEnumerator Fire_HitsWhatIsUnderTheCrosshair_UnlessTheBodyIsBehindCover()
        {
            yield return new WaitForSeconds(2.5f); // camera blend
            var view = Camera.main.transform;
            var rival = SpawnOther(TeamManager.TEAM_B, view.position + view.forward * 8f + Vector3.down * 0.9f);
            bool? hit = null;
            shooter.OnShot += (_, _, hitPlayer) => hit = hitPlayer;

            Call("Fire");
            Assert.That(hit, Is.True, "shown to the shooter");
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth - settings.damage), "in the open");

            // Someone behind the player, right in front of the camera, does not turn the shot around
            yield return new WaitForSeconds(settings.fireInterval + 0.1f);
            var behind = SpawnOther(TeamManager.TEAM_B, view.position + view.forward * 1.2f + Vector3.down * 0.9f, RIVAL_ID + 1);
            Call("Fire");
            Assert.That(behind.Health.Value, Is.EqualTo(behind.MaxHealth), "behind the player");
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth - 2 * settings.damage), "past the one behind");
            behind.NetworkObject.Despawn();

            // The camera looks over this wall, the body does not
            var body = Player.transform;
            Wall(body.position + CHEST + body.forward, new Vector3(0.5f, 1.2f, 0.2f));
            yield return new WaitForSeconds(settings.fireInterval + 0.1f);
            Call("Fire");
            Assert.That(hit, Is.False, "behind cover, shown to the shooter");
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth - 2 * settings.damage), "behind cover");
        }

        // A wall at the back or at the right shoulder pushes the camera to the player
        [UnityTest]
        public IEnumerator Fire_HitsWhatIsUnderTheCrosshair_WhenAWallPushesTheCameraIn([Values("back", "right")] string side)
        {
            MoveTo(HERE);
            yield return new WaitForSeconds(2.5f); // camera blend
            var body = Player.transform;
            var view = Camera.main.transform;
            float before = Vector3.Distance(view.position, body.position + CHEST);
            Wall(body.position + CHEST - (side == "back" ? body.forward : -body.right) * 0.6f, new Vector3(8f, 8f, 0.2f), side == "back" ? body.rotation : body.rotation * Quaternion.Euler(0f, 90f, 0f));
            yield return new WaitForSeconds(1.5f);
            Assert.That(Vector3.Distance(view.position, body.position + CHEST), Is.LessThan(before - 0.2f), "the camera did not move");

            var rival = SpawnOther(TeamManager.TEAM_B, view.position + view.forward * 6f + Vector3.down * 0.9f);
            Vector3? start = null;
            bool? hit = null;
            shooter.OnShot += (from, _, hitPlayer) => (start, hit) = (from, hitPlayer);
            Call("Fire");
            Assert.That(hit, Is.True, "shown to the shooter");
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth - settings.damage), "on the server");
            Assert.That(Vector3.Distance(start.Value, body.position + CHEST), Is.LessThan(0.1f), "did not leave the player");
        }

        [UnityTest]
        public IEnumerator PauseMenu_SwitchesShootingAndReloadingOff()
        {
            var actions = new[] { InputSystem.actions.FindAction("Attack"), InputSystem.actions.FindAction("Reload") };
            var menu = Object.FindFirstObjectByType<PauseMenuUI>();
            menu.Open();
            Assert.That(actions, Has.All.Property("enabled").False);
            menu.Close();
            Assert.That(actions, Has.All.Property("enabled").True);
            yield break;
        }

        private static bool IsAtHome()
        {
            var points = (Transform[])typeof(PlayerSpawnManager).GetField("teamASpawnPoints", PRIVATE).GetValue(PlayerSpawnManager.Instance);
            return System.Array.Exists(points, p => Vector3.Distance(p.position, Player.transform.position) < 1f);
        }

        // Without MoveTo: the player must stay a body that falls and walks
        private static IEnumerator GoAbroad()
        {
            Player.GetComponent<Rigidbody>().position = ABROAD;
            yield return new WaitForSeconds(0.3f);
            Assert.That(IsAtHome(), Is.False, "did not leave");
        }

        [UnityTest]
        public IEnumerator Death_StopsThePlayer_WhoComesBackAtHomeWithFullHealth()
        {
            settings.respawnDelay = 1f;
            yield return GoAbroad();
            ShootWhenReady(Player.transform.position + CHEST, Player.transform.position + Vector3.up * 5f);

            Assert.That(health.RespawnsIn, Is.Zero, "alive");
            Assert.That(health.TakeDamage(1000, RIVAL_ID));
            Assert.That(health.IsDead);
            Assert.That(health.Health.Value, Is.Zero);
            Assert.That(health.RespawnsIn, Is.InRange(0.5f, 1.1f));
            Assert.That(Player.IsInReach(Player.transform.position), Is.False, "the dead reach something");

            var body = Player.GetComponent<Rigidbody>();
            var movement = Player.GetComponent<PlayerMovement>();
            typeof(PlayerMovement).GetField("moveInput", PRIVATE).SetValue(movement, Vector2.up);
            typeof(PlayerMovement).GetMethod("FixedUpdate", PRIVATE).Invoke(movement, null);
            Assert.That(new Vector2(body.linearVelocity.x, body.linearVelocity.z), Is.EqualTo(Vector2.zero), "walks");
            Assert.That(IsAtHome(), Is.False, "left before the time");

            yield return WaitUntil(() => !health.IsDead, "the respawn");
            yield return null;
            Assert.That(IsAtHome(), $"came back at {Player.transform.position}");
            Assert.That(health.Health.Value, Is.EqualTo(health.MaxHealth));
            Assert.That(shooter.Ammo, Is.EqualTo(shooter.MagazineSize));
            Assert.That(kills, Is.EqualTo(1));
        }

        private IEnumerator DieAndComeBack(PlayerHealth who, ulong attacker)
        {
            Assert.That(who.IsProtected, Is.False, "before the first death");
            Assert.That(who.TakeDamage(who.MaxHealth, attacker));
            Assert.That(who.IsProtected, Is.False, "while dead");
            yield return WaitUntil(() => !who.IsDead, "the respawn");
        }

        [UnityTest]
        public IEnumerator Respawn_ProtectsForAMoment()
        {
            settings.respawnDelay = 0.2f;
            settings.respawnProtection = 0.5f;
            yield return DieAndComeBack(health, RIVAL_ID);

            Assert.That(health.IsProtected);
            Assert.That(health.TakeDamage(10, RIVAL_ID), Is.False, "hurt right after coming back");
            Assert.That(health.Health.Value, Is.EqualTo(health.MaxHealth));

            yield return new WaitForSeconds(0.7f);
            Assert.That(health.IsProtected, Is.False, "for ever");
            Assert.That(health.TakeDamage(10, RIVAL_ID), "after the protection");
        }

        [UnityTest]
        public IEnumerator Respawn_ProtectionEndsWithTheFirstShot()
        {
            settings.respawnDelay = 0.2f;
            settings.respawnProtection = 60f;
            yield return DieAndComeBack(health, RIVAL_ID);
            yield return null;
            Vector3 from = Player.transform.position + CHEST;

            // One the server refuses changes nothing
            Shoot(from + Vector3.up * 50f, from + Vector3.up * 60f);
            Assert.That(health.IsProtected, "after a refused shot");

            ShootWhenReady(from, from + Vector3.up * 5f);
            Assert.That(health.IsProtected, Is.False, "after a shot");
            Assert.That(health.TakeDamage(10, RIVAL_ID));
        }

        [UnityTest]
        public IEnumerator Shot_AtAProtectedRivalIsNoHit()
        {
            settings.respawnDelay = 0.2f;
            settings.respawnProtection = 60f;
            MoveTo(HERE);
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);
            yield return DieAndComeBack(rival, NetworkManager.ServerClientId);
            int confirmed = 0;
            shooter.OnHitConfirmed += () => confirmed++;

            ShootWhenReady(HERE + CHEST, rival.transform.position + CHEST);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth));
            Assert.That(confirmed, Is.Zero, "a hit marker");

            // The same shot counts without the protection
            rival.EndProtection();
            ShootWhenReady(HERE + CHEST, rival.transform.position + CHEST);
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth - settings.damage));
            Assert.That(confirmed, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator NightEnd_BringsTheLivingHomeToo_AndTheNextDeathStillWorks()
        {
            settings.respawnDelay = 0.2f;
            for (int night = 1; night <= 2; night++)
            {
                GameManager.Instance.DebugForceState(GameState.NightPhase);
                yield return GoAbroad();
                GameManager.Instance.DebugForceState(GameState.RoundEnd);
                yield return new WaitForSeconds(0.2f);
                Assert.That(IsAtHome(), $"after night {night}");
            }

            GameManager.Instance.DebugForceState(GameState.NightPhase);
            yield return GoAbroad();
            health.TakeDamage(health.MaxHealth, RIVAL_ID);
            yield return WaitUntil(() => !health.IsDead, "the respawn");
            yield return null;
            Assert.That(IsAtHome(), "after a death");
        }

        [UnityTest]
        public IEnumerator HealthBoost_LastsOneNightAndSurvivesADeath()
        {
            settings.respawnDelay = 0.2f;
            GameManager.Instance.DebugForceState(GameState.DayPhase);
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);
            EconomyManager.Instance.AddMoney(TeamManager.TEAM_A, 10000);
            Assert.That(ShopManager.Instance.TryBuy(TeamManager.TEAM_A, RecipeDatabase.Instance.IngredientCount + (int)NightBoost.ExtraHealth), Is.EqualTo(ShopResult.Bought));
            Assert.That((health.MaxHealth, health.Health.Value), Is.EqualTo((settings.maxHealth, settings.maxHealth)), "still day");

            GameManager.Instance.DebugForceState(GameState.NightPhase);
            int boosted = health.MaxHealth;
            Assert.That(boosted, Is.GreaterThan(settings.maxHealth));
            Assert.That(health.Health.Value, Is.EqualTo(boosted), "at the start of the night");
            Assert.That((rival.MaxHealth, rival.Health.Value), Is.EqualTo((settings.maxHealth, settings.maxHealth)), "the other team");

            health.TakeDamage(settings.maxHealth, RIVAL_ID);
            Assert.That(health.IsDead, Is.False, "the boost did not help");
            health.TakeDamage(boosted, RIVAL_ID);
            yield return WaitUntil(() => !health.IsDead, "the respawn");
            Assert.That(health.Health.Value, Is.EqualTo(boosted), "after the respawn");

            GameManager.Instance.DebugForceState(GameState.RoundEnd);
            Assert.That((health.MaxHealth, health.Health.Value), Is.EqualTo((settings.maxHealth, settings.maxHealth)), "the next day");
        }

        [UnityTest]
        public IEnumerator Death_DoesNotReachTheDay()
        {
            settings.respawnDelay = 1f;
            yield return GoAbroad();
            var rival = SpawnOther(TeamManager.TEAM_B, THERE);
            rival.TakeDamage(10, NetworkManager.ServerClientId);
            health.TakeDamage(1000, RIVAL_ID);

            GameManager.Instance.DebugForceState(GameState.RoundEnd);
            Assert.That(GameManager.Instance.CurrentState.Value, Is.EqualTo(GameState.DayPhase));
            Assert.That(health.IsDead, Is.False);
            Assert.That(health.Health.Value, Is.EqualTo(health.MaxHealth), "the dead");
            Assert.That(rival.Health.Value, Is.EqualTo(rival.MaxHealth), "the wounded");
            yield return new WaitForSeconds(0.2f);
            Assert.That(IsAtHome(), "not at home");

            // The respawn that was on its way must not pull the player out of the kitchen
            MoveTo(ABROAD);
            yield return new WaitForSeconds(1.5f);
            Assert.That(Vector3.Distance(Player.transform.position, ABROAD), Is.LessThan(0.5f), "sent home by day");
        }
    }
}
#endif
