#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class NightControlTests
    {
        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;

        private PlayerMovement movement;
        private Rigidbody body;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            movement = Player.GetComponent<PlayerMovement>();
            body = Player.GetComponent<Rigidbody>();
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private IEnumerator Enter(GameState state)
        {
            GameManager.Instance.DebugForceState(state); // also sets the phase length
            yield return new WaitForSeconds(2.5f); // camera blend
        }

        private void Look(float x, float y) =>
            typeof(PlayerMovement).GetMethod("Look", PRIVATE).Invoke(movement, new object[] { new Vector2(x, y) });

        // One physics step with a held key; reading real keys would overwrite the field every frame
        private Vector3 VelocityWhenHolding(Vector2 keys)
        {
            typeof(PlayerMovement).GetField("moveInput", PRIVATE).SetValue(movement, keys);
            typeof(PlayerMovement).GetMethod("FixedUpdate", PRIVATE).Invoke(movement, null);
            return new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z).normalized;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;

        [UnityTest]
        public IEnumerator Night_ForwardIsWhereTheCameraLooks()
        {
            yield return Enter(GameState.NightPhase);
            foreach (float turn in new[] { 750f, 750f, -2000f })
            {
                Look(turn, 0f);
                yield return new WaitForSeconds(1f);

                var view = Flat(Camera.main.transform.forward);
                Assert.That(Vector3.Angle(VelocityWhenHolding(Vector2.up), view), Is.LessThan(3f), "forward");
                Assert.That(Vector3.Angle(VelocityWhenHolding(Vector2.right), Quaternion.Euler(0f, 90f, 0f) * view), Is.LessThan(3f), "right");
                Assert.That(Vector3.Angle(Flat(body.transform.forward), view), Is.LessThan(3f), "body");
            }
        }

        [UnityTest]
        public IEnumerator Night_LookingUpAndDownStopsAtTheLimits()
        {
            yield return Enter(GameState.NightPhase);

            Look(0f, 100000f);
            yield return new WaitForSeconds(1f);
            Assert.That(Camera.main.transform.forward.y, Is.InRange(0.3f, 0.95f), "up");

            Look(0f, -100000f);
            yield return new WaitForSeconds(1f);
            Assert.That(Camera.main.transform.forward.y, Is.InRange(-0.95f, -0.3f), "down");
        }

        [UnityTest]
        public IEnumerator Day_ForwardIsAlwaysUpTheScreenEvenAfterANight()
        {
            yield return Enter(GameState.NightPhase);
            Look(750f, 0f);
            yield return Enter(GameState.DayPhase);

            Assert.That(Vector3.Angle(VelocityWhenHolding(Vector2.up), Vector3.forward), Is.LessThan(1f));
            Assert.That(Vector3.Angle(Flat(Camera.main.transform.forward), Vector3.forward), Is.LessThan(1f));
        }
    }
}
#endif
