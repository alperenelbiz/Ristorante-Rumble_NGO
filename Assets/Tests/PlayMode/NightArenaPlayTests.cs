#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class NightArenaPlayTests
    {
        private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static void LookTowards(float yaw) =>
            typeof(PlayerMovement).GetField("yaw", PRIVATE).SetValue(Player.GetComponent<PlayerMovement>(), yaw);

        // Back, shoulder and corner against the walls of the blue restaurant, from both sides of the wall
        [UnityTest]
        public IEnumerator NightCamera_NeverLooksThroughAWall()
        {
            GameManager.Instance.DebugForceState(GameState.NightPhase);
            yield return new WaitForSeconds(2.5f); // camera blend

            var rig = Object.FindFirstObjectByType<CinemachineThirdPersonFollow>();
            foreach (var spot in new[] { new Vector3(6.5f, 0f, 0f), new Vector3(5.5f, 0f, 0f), new Vector3(16f, 0f, 9.5f), new Vector3(18.65f, 0f, -4.5f), new Vector3(6f, 0f, 3.25f) })
            {
                MoveTo(spot);
                for (float yaw = 0f; yaw < 360f; yaw += 45f)
                {
                    LookTowards(yaw);
                    yield return new WaitForSeconds(0.7f);

                    // The rig goes from the head over the shoulder to the camera; no part may cross a wall
                    var camera = Camera.main;
                    Vector3 lens = camera.transform.position;
                    rig.GetRigPositions(out var head, out _, out var shoulder);
                    AssertFree(head, shoulder, $"beside the head at {spot}, yaw {yaw}");
                    AssertFree(shoulder, lens, $"in front of the camera at {spot}, yaw {yaw}");
                    foreach (var corner in new[] { Vector2.zero, Vector2.one, Vector2.up, Vector2.right })
                        AssertFree(lens, camera.ViewportToWorldPoint(new Vector3(corner.x, corner.y, camera.nearClipPlane)), $"cut open by the view at {spot}, yaw {yaw}");
                }
            }
        }

        private static void AssertFree(Vector3 from, Vector3 to, string what)
        {
            bool blocked = Physics.Linecast(from, to, out var hit, LayerMask.GetMask("Default", "Ground"));
            Assert.That(blocked, Is.False, blocked ? $"{hit.collider.name} is {what}" : what);
        }

        [UnityTest]
        public IEnumerator Player_DoesNotHangOnAWallItJumpsAgainst()
        {
            Player.GetComponent<PlayerMovement>().enabled = false; // it would overwrite the velocity
            var body = Player.GetComponent<Rigidbody>();
            body.position = new Vector3(5.5f, 1.2f, 1f);
            body.linearVelocity = Vector3.zero;

            float end = Time.time + 1.5f;
            while (Time.time < end)
            {
                body.linearVelocity = new Vector3(8f, body.linearVelocity.y, 0f);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(body.position.x, Is.LessThan(6f), "went through the wall");
            Assert.That(body.position.y, Is.LessThan(0.1f), "still in the air");
        }
    }
}
#endif
