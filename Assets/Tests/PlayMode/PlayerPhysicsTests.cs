#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class PlayerPhysicsTests
    {
        private Rigidbody body;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            body = Player.GetComponent<Rigidbody>();
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private void AssertOnTheFloor(string when) =>
            Assert.That(body.position.y, Is.GreaterThan(-0.5f), $"{when}, at {body.position}");

        // Every computer shows the other players a moment late. If they could push, two players who touch
        // would each be pushed away from where the other one was, and slide across the map together.
        [UnityTest]
        public IEnumerator Player_IsNotPushedByAnotherPlayer()
        {
            body.position = new Vector3(0f, 0f, -5f);
            yield return new WaitForSeconds(0.5f);
            Vector3 before = body.position;

            // How this computer sees a player of another one: a kinematic body of the same size
            var own = Player.GetComponent<CapsuleCollider>();
            var other = new GameObject("Other player") { layer = Player.gameObject.layer };
            other.transform.position = before + Vector3.right * 2f;
            var otherBody = other.AddComponent<Rigidbody>();
            otherBody.isKinematic = true;
            var capsule = other.AddComponent<CapsuleCollider>();
            capsule.center = own.center;
            capsule.height = own.height;
            capsule.radius = own.radius;

            while (otherBody.position.x > before.x - 2f)
            {
                otherBody.MovePosition(otherBody.position + Vector3.left * 0.1f);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(Vector3.Distance(body.position, before), Is.LessThan(0.05f), $"moved to {body.position}");
        }

        [UnityTest]
        public IEnumerator Player_StaysOnTheMapAtEveryEdge()
        {
            Player.GetComponent<PlayerMovement>().enabled = false; // it would overwrite the velocity
            foreach (var (start, direction) in new[]
                     {
                         (new Vector3(0f, 0f, 20f), Vector3.forward), (new Vector3(3f, 0f, -9f), Vector3.back),
                         (new Vector3(-18f, 0f, 3f), Vector3.left), (new Vector3(18f, 0f, 3f), Vector3.right)
                     })
            {
                body.position = start;
                float end = Time.time + 3f;
                while (Time.time < end)
                {
                    body.linearVelocity = direction * 8f + Vector3.up * body.linearVelocity.y;
                    yield return new WaitForFixedUpdate();
                }
                AssertOnTheFloor($"after walking {direction}");
                Assert.That(Vector3.Distance(body.position, start), Is.LessThan(6f), $"left the map at {body.position}");
            }
        }
    }
}
#endif
