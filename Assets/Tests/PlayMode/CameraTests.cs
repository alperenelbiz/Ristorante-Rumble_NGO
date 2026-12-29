#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using static RistoranteRumble.Tests.NetworkTestSession;

namespace RistoranteRumble.Tests
{
    public class CameraTests
    {
        private const ulong HOST = NetworkManager.ServerClientId;
        private static readonly float[] ASPECTS = { 16f / 9f, 16f / 10f, 4f / 3f };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return StartHost("Assets/Scenes/Game.unity");
            GameManager.Instance.DebugForceState(GameState.DayPhase);
        }

        [UnityTearDown]
        public IEnumerator TearDown() => Stop();

        private static IEnumerator LetTheCameraSettle()
        {
            for (int i = 0; i < 5; i++) yield return null;
        }

        private static bool IsInView(Bounds bounds)
        {
            for (int corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1);
                var point = Camera.main.WorldToViewportPoint(bounds.center + Vector3.Scale(bounds.extents, sign));
                if (point.z <= 0f || point.x < 0f || point.x > 1f || point.y < 0f || point.y > 1f) return false;
            }
            return true;
        }

        [UnityTest]
        public IEnumerator Day_ShowsTheWholeOwnRestaurantOnEveryScreenShape(
            [Values(TeamManager.TEAM_A, TeamManager.TEAM_B)] int team)
        {
            TeamManager.Instance.AssignPlayerToTeam(HOST, team);
            yield return LetTheCameraSettle();

            var restaurant = RestaurantRegistry.GetByTeamId(team);
            var parts = restaurant.GetComponentsInChildren<Renderer>();
            Assert.That(parts, Is.Not.Empty);
            foreach (float aspect in ASPECTS)
            {
                Camera.main.aspect = aspect;
                var hidden = parts.Where(p => !IsInView(p.bounds)).Select(p => p.transform.parent.name)
                    .Concat(restaurant.Seats.Where(s => !IsInView(new Bounds(s.SitPoint.position + Vector3.up, new Vector3(0.5f, 2f, 0.5f)))).Select(s => s.name));
                Assert.That(hidden, Is.Empty, $"aspect {aspect:F2}");
            }
        }

        [UnityTest]
        public IEnumerator Day_CameraStaysStillWhileThePlayerWalks()
        {
            yield return LetTheCameraSettle();
            var before = Camera.main.transform.position;

            MoveTo(Player.transform.position + new Vector3(-6f, 0f, 3f));
            yield return new WaitForSeconds(0.5f);

            Assert.That(Vector3.Distance(Camera.main.transform.position, before), Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator PhaseChange_JumpsWithoutATiltedBlend()
        {
            var brain = Camera.main.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            var fade = Object.FindObjectsByType<FadingView>(FindObjectsSortMode.None).Single(v => v.name == "CameraFade");
            yield return LetTheCameraSettle();
            Assert.That(!fade.IsVisible);

            foreach (var state in new[] { GameState.Transition, GameState.GameOver })
            {
                fade.Hide();
                GameManager.Instance.DebugForceState(state);
                Assert.That(fade.IsVisible, $"dark for a moment: {state}");
                for (int i = 0; i < 3; i++)
                {
                    yield return null;
                    Assert.That(!brain.IsBlending, state.ToString());
                }
            }
        }

        [UnityTest]
        public IEnumerator Night_FollowsThePlayerAndDayComesBackToTheRestaurant()
        {
            yield return LetTheCameraSettle();
            var day = Camera.main.transform.position;

            GameManager.Instance.CurrentState.Value = GameState.NightPhase;
            yield return new WaitForSeconds(3f);
            Assert.That(Vector3.Distance(Camera.main.transform.position, Player.transform.position), Is.LessThan(6f), "night");

            GameManager.Instance.CurrentState.Value = GameState.DayPhase;
            yield return new WaitForSeconds(3f);
            Assert.That(Vector3.Distance(Camera.main.transform.position, day), Is.LessThan(0.01f), "back to day");
        }
    }
}
#endif
