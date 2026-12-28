#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    /// <summary>What a fighting player looks like must follow what the server says.</summary>
    public class CombatLookTests
    {
        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;
        private const ulong RIVAL_ID = 99;

        private PlayerCombat combat;
        private PlayerHealth health;
        private CharacterPistol pistol;
        private Animator animator;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            TeamManager.Instance.AssignPlayerToTeam(NetworkManager.ServerClientId, TeamManager.TEAM_A);
            combat = Player.GetComponent<PlayerCombat>();
            health = Player.GetComponent<PlayerHealth>();
            pistol = Player.GetComponentInChildren<CharacterPistol>();
            animator = Player.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // no camera draws in a test run
            GameManager.Instance.DebugForceState(GameState.NightPhase);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private Transform Part(string name) =>
            pistol.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        private bool Plays(string layer, string state) =>
            animator.GetCurrentAnimatorStateInfo(animator.GetLayerIndex(layer)).IsName(state);

        private void Call(string method) => typeof(PlayerCombat).GetMethod(method, PRIVATE).Invoke(combat, null);

        // Straight ahead is what matters here, not where the camera of a test run looks
        private IEnumerator AimAt(float pitch)
        {
            var aim = (NetworkVariable<float>)typeof(PlayerCombat).GetField("aimPitch", PRIVATE).GetValue(combat);
            float end = Time.time + 0.5f;
            while (Time.time < end)
            {
                aim.Value = pitch;
                animator.SetFloat("AimPitch", pitch);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Protected_PlayerBlinks_AndIsVisibleAfterwards()
        {
            var body = animator.GetComponentsInChildren<Renderer>(true);
            var until = (NetworkVariable<double>)typeof(PlayerHealth).GetField("protectedUntil", PRIVATE).GetValue(health);
            Assert.That(body, Is.Not.Empty);

            until.Value = NetworkManager.Singleton.ServerTime.Time + 60d;
            for (int i = 0; i < 2; i++)
            {
                yield return WaitUntil(() => body.All(r => r.forceRenderingOff), "the blink");
                yield return WaitUntil(() => body.All(r => !r.forceRenderingOff), "the end of the blink");
            }

            yield return WaitUntil(() => body.All(r => r.forceRenderingOff), "one more blink");
            until.Value = 0d;
            yield return null;
            yield return null;
            Assert.That(body.All(r => !r.forceRenderingOff), "stays hidden");
        }

        [UnityTest]
        public IEnumerator Pistol_IsInTheHandOnlyAtNight_AndPointsWhereThePlayerAims()
        {
            var gun = Part("Pistol");
            yield return WaitUntil(() => pistol.IsInHand && Plays("Aim", "Aim"), "the draw");
            Assert.That(gun.gameObject.activeInHierarchy);
            Assert.That(Vector3.Distance(gun.position, Part("RightHand").position), Is.LessThan(0.15f), "in the hand");

            yield return AimAt(0f);
            Assert.That(Vector3.Angle(gun.right, Player.transform.forward), Is.LessThan(8f), "level");
            yield return AimAt(25f);
            Assert.That(Mathf.Asin(gun.right.y) * Mathf.Rad2Deg, Is.InRange(17f, 33f), "up");

            GameManager.Instance.DebugForceState(GameState.DayPhase);
            yield return WaitUntil(() => !gun.gameObject.activeInHierarchy, "the pistol to go away");
            Assert.That(pistol.IsInHand, Is.False);
        }

        [UnityTest]
        public IEnumerator Shot_DrawsALineThatDisappears()
        {
            var line = Player.GetComponentInChildren<LineRenderer>(true);
            yield return WaitUntil(() => pistol.IsInHand, "the draw");
            Assert.That(line.enabled, Is.False, "before");

            Vector3? end = null;
            combat.OnShot += (_, to, _) => end = to;
            Call("Fire");
            yield return WaitUntil(() => line.enabled, "the line");
            Assert.That(end.HasValue);
            Assert.That(Vector3.Distance(line.GetPosition(1), end.Value), Is.LessThan(0.01f), "ends where the bullet stopped");
            yield return WaitUntil(() => !line.enabled && !Part("Flash").gameObject.activeSelf, "the line to disappear");
        }

        [UnityTest]
        public IEnumerator Reload_BringsTheMagazineBackIntoThePistol()
        {
            var magazine = Part("Magazine");
            yield return WaitUntil(() => Plays("Aim", "Aim"), "the draw");
            Vector3 home = magazine.localPosition;
            Call("Fire");
            Call("ReloadRpc");
            yield return WaitUntil(() => !magazine.gameObject.activeSelf, "the old magazine to leave");
            yield return WaitUntil(() => !combat.IsReloading, "the reload");
            yield return WaitUntil(() => Plays("Aim", "Aim"), "the pistol to be up again");
            Assert.That(magazine.parent, Is.EqualTo(Part("Pistol")));
            Assert.That(Vector3.Distance(magazine.localPosition, home), Is.LessThan(0.001f));
        }

        [UnityTest]
        public IEnumerator Reload_DuringTheDrawWaitsForThePistol()
        {
            yield return WaitUntil(() => pistol.IsInHand, "the first draw");
            pistol.PutAwayAtOnce();
            pistol.Draw();
            pistol.Reload(1f);
            yield return WaitUntil(() => Plays("Aim", "Reload"), "the reload");
            Assert.That(pistol.IsInHand, "in the holster");
            Assert.That(Vector3.Distance(Part("Pistol").position, Part("RightHand").position), Is.LessThan(0.15f), "in the hand");
        }

        [UnityTest]
        public IEnumerator PlayerOnCover_DoesNotLookLikeFalling()
        {
            Vector3 top = new(0f, 100f, 0f);
            var cover = GameObject.CreatePrimitive(PrimitiveType.Cube); // Default layer, like the cover of the arena
            cover.transform.position = top + Vector3.down * 0.5f;
            MoveTo(top + Vector3.up * 3f);
            yield return null;
            yield return null;
            Assert.That(animator.GetBool("Grounded"), Is.False, "in the air");
            MoveTo(top);
            yield return null;
            yield return null;
            Assert.That(animator.GetBool("Grounded"), "on the cover");
        }

        [UnityTest]
        public IEnumerator Death_LaysThePlayerDownWithoutAPistol_UntilTheRespawn()
        {
            yield return WaitUntil(() => pistol.IsInHand, "the draw");
            health.TakeDamage(health.MaxHealth, RIVAL_ID);
            yield return new WaitForSeconds(0.9f);
            Assert.That(Plays("Base Layer", "KnockedOut"));
            Assert.That(Plays("Aim", "None"), "still aims");
            Assert.That(Part("Head").position.y - Player.transform.position.y, Is.LessThan(0.7f), "stands");
            Assert.That(Part("Pistol").gameObject.activeInHierarchy, Is.False, "pistol");

            yield return WaitUntil(() => !health.IsDead, "the respawn");
            yield return WaitUntil(() => pistol.IsInHand && !Plays("Base Layer", "KnockedOut"), "the player to stand up armed");
        }
    }
}
#endif
