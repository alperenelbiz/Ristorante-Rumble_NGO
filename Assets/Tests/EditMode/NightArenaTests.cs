using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace RistoranteRumble.Tests
{
    /// <summary>The rules of the night arena. They must hold for every layout, not only for today's blocks.</summary>
    public class NightArenaTests
    {
        private const float PLAYER_RADIUS = 0.3f;
        private const float PLAYER_HEIGHT = 1.75f;
        private const float EYE_HEIGHT = 1.7f;
        private const float SHELL_INNER = 6f;
        private const float SHELL_FRONT = 10f;
        private const float SHELL_BACK = -5f;
        private const float FAIR = 0.02f;

        // Middle of each doorway on the blue side; red is the mirror image
        private static readonly Dictionary<string, Vector3> DOORS = new()
        {
            ["front"] = new Vector3(12f, 0f, 10f),
            ["side"] = new Vector3(6f, 0f, 4f),
            ["back"] = new Vector3(8.9f, 0f, -5f),
        };

        private Transform environment;
        private Transform arena;
        private readonly List<NavMeshDataInstance> navMeshes = new();

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
            environment = GameObject.Find("Environment").transform;
            arena = environment.Find("NightArena");
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var instance in navMeshes) instance.Remove();
            navMeshes.Clear();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        private static Vector3 Mirror(Vector3 point) => new(-point.x, point.y, point.z);

        private static Vector3 OnSideOf(int team, Vector3 bluePoint) =>
            team == TeamManager.TEAM_B ? bluePoint : Mirror(bluePoint);

        private static Restaurant RestaurantOf(int team) =>
            Object.FindObjectsByType<Restaurant>(FindObjectsSortMode.None).Single(r => r.TeamId == team);

        private static Vector3[] SpawnsOf(int team)
        {
            var manager = new SerializedObject(Object.FindFirstObjectByType<PlayerSpawnManager>());
            var points = manager.FindProperty(team == TeamManager.TEAM_A ? "teamASpawnPoints" : "teamBSpawnPoints");
            return Enumerable.Range(0, points.arraySize)
                .Select(i => ((Transform)points.GetArrayElementAtIndex(i).objectReferenceValue).position).ToArray();
        }

        /// <summary>Walkable area for a player, with these doors of both restaurants closed.</summary>
        private void BuildWalkableArea(IEnumerable<string> closedDoors)
        {
            NavMesh.RemoveAllNavMeshData();
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(environment, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            foreach (string door in closedDoors)
                foreach (int team in new[] { TeamManager.TEAM_A, TeamManager.TEAM_B })
                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Box,
                        size = door == "side" ? new Vector3(0.3f, 6f, 3f) : new Vector3(5f, 6f, 0.3f),
                        transform = Matrix4x4.Translate(OnSideOf(team, DOORS[door]))
                    });

            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = PLAYER_RADIUS;
            settings.agentHeight = PLAYER_HEIGHT;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.1f;
            navMeshes.Add(NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(settings, sources,
                new Bounds(Vector3.zero, new Vector3(60f, 20f, 60f)), Vector3.zero, Quaternion.identity)));
        }

        /// <summary>Metres to walk, infinite when there is no way.</summary>
        private static float Walk(Vector3 from, Vector3 to)
        {
            Assert.That(NavMesh.SamplePosition(from, out var start, 1f, NavMesh.AllAreas), $"{from} is off the walkable area");
            Assert.That(NavMesh.SamplePosition(to, out var end, 1f, NavMesh.AllAreas), $"{to} is off the walkable area");

            var path = new NavMeshPath();
            NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path);
            if (path.status != NavMeshPathStatus.PathComplete) return float.PositiveInfinity;
            return path.corners.Zip(path.corners.Skip(1), Vector3.Distance).Sum();
        }

        // The vault itself is solid
        private static Vector3 AtVault(int team) => RestaurantOf(team).Vault.position + Vector3.forward * 0.9f;

        private static float HeistLength(int thief)
        {
            Vector3 loot = AtVault(1 - thief);
            return SpawnsOf(thief).Average(spawn => Walk(spawn, loot)) + Walk(loot, AtVault(thief));
        }

        [Test]
        public void BothHalvesAreEqual()
        {
            var bounds = arena.GetComponentsInChildren<Collider>().Select(c => c.bounds).ToArray();
            Assert.That(bounds, Is.Not.Empty);

            var alone = bounds.Where(b => !bounds.Any(other =>
                Vector3.Distance(other.center, Mirror(b.center)) < 0.01f && Vector3.Distance(other.size, b.size) < 0.01f));
            Assert.That(alone, Is.Empty);
        }

        [Test]
        public void PrefabIsBuiltFromTheLayout()
        {
            var layout = AssetDatabase.LoadAssetAtPath<ArenaLayoutSO>("Assets/Data/Settings/NightArenaLayout.asset");
            Assert.That(arena.childCount, Is.EqualTo(layout.blocks.Sum(b => b.mirrored ? 2 : 1)), "Tools > Night Arena > Build Prefab");

            foreach (var block in layout.blocks)
            {
                var built = arena.Find(block.mirrored ? $"{block.name}_Blue" : block.name);
                Assert.That(built, Is.Not.Null, block.name);
                Assert.That(Vector3.Distance(built.position, block.Center), Is.LessThan(0.01f), block.name);
                Assert.That(Vector3.Distance(built.localScale, block.Size), Is.LessThan(0.01f), block.name);
            }
        }

        [Test]
        public void DoorsAreWideAndHighEnough([ValueSource(nameof(DoorNames))] string door)
        {
            foreach (int team in new[] { TeamManager.TEAM_A, TeamManager.TEAM_B })
            {
                var size = door == "side" ? new Vector3(1f, 2.35f, 1.5f) : new Vector3(1.5f, 2.35f, 1f);
                Vector3 middle = OnSideOf(team, DOORS[door]) + Vector3.up * 1.2f;
                Assert.That(Physics.OverlapBox(middle, size * 0.5f).Select(c => c.name), Is.Empty);
            }
        }

        [Test]
        public void EveryDoorAloneLeadsToTheVaultAndIsFair([ValueSource(nameof(DoorNames))] string door)
        {
            BuildWalkableArea(DOORS.Keys.Where(d => d != door));

            float red = HeistLength(TeamManager.TEAM_A);
            float blue = HeistLength(TeamManager.TEAM_B);
            Debug.Log($"[NightArenaTests] {door} door, spawn to rival vault to own vault: red {red:F1} m, blue {blue:F1} m");
            Assert.That(red, Is.LessThan(120f), "red has no way");
            Assert.That(blue, Is.EqualTo(red).Within(red * FAIR));
        }

        [Test]
        public void ShortestWayIsEquallyLongForBothTeams()
        {
            BuildWalkableArea(Enumerable.Empty<string>());

            float red = HeistLength(TeamManager.TEAM_A);
            float blue = HeistLength(TeamManager.TEAM_B);
            Debug.Log($"[NightArenaTests] shortest, spawn to rival vault to own vault: red {red:F1} m, blue {blue:F1} m");
            Assert.That(blue, Is.EqualTo(red).Within(red * FAIR));
        }

        [Test]
        public void TheDoorsAreTheOnlyWaysIn()
        {
            BuildWalkableArea(DOORS.Keys);

            foreach (int team in new[] { TeamManager.TEAM_A, TeamManager.TEAM_B })
                Assert.That(float.IsInfinity(Walk(AtVault(team), new Vector3(0f, 0f, 20f))), $"team {team}");
        }

        [Test]
        public void VaultIsOutOfReachFromOutside()
        {
            BuildWalkableArea(Enumerable.Empty<string>());
            float reach = AssetDatabase.LoadAssetAtPath<PlayerSettingsSO>("Assets/Data/Settings/PlayerSettings.asset").interactRange * 1.5f;

            foreach (int team in new[] { TeamManager.TEAM_A, TeamManager.TEAM_B })
            {
                Vector3 vault = RestaurantOf(team).Vault.position;
                foreach (var point in WalkablePoints(0.25f).Where(p => !IsInside(team, p)))
                    Assert.That(Vector3.Distance(point, vault), Is.GreaterThan(reach), $"team {team}, from {point}");
            }
        }

        private static bool IsInside(int team, Vector3 point)
        {
            float x = OnSideOf(team, point).x;
            return x > SHELL_INNER && point.z > SHELL_BACK && point.z < SHELL_FRONT;
        }

        private static IEnumerable<Vector3> WalkablePoints(float step)
        {
            var street = new Vector3(0f, 0f, 20f);
            var path = new NavMeshPath();
            for (float x = -24f; x <= 24f; x += step)
                for (float z = -24f; z <= 24f; z += step)
                {
                    var point = new Vector3(x, 0f, z);
                    if (NavMesh.SamplePosition(point, out var hit, 0.15f, NavMesh.AllAreas) &&
                        NavMesh.CalculatePath(hit.position, street, NavMesh.AllAreas, path) &&
                        path.status == NavMeshPathStatus.PathComplete)
                        yield return hit.position;
                }
        }

        [Test]
        public void NobodyCanWalkOffTheMap()
        {
            BuildWalkableArea(Enumerable.Empty<string>());

            var points = WalkablePoints(0.5f).ToArray();
            Assert.That(points, Is.Not.Empty);
            Assert.That(points.Where(p => Mathf.Abs(p.x) > 19f || p.z > 24.2f || p.z < -12f), Is.Empty);
        }

        [Test]
        public void SpawnPointsAreFreeAndMirrored()
        {
            var red = SpawnsOf(TeamManager.TEAM_A);
            var blue = SpawnsOf(TeamManager.TEAM_B);
            Assert.That(red, Is.Not.Empty);
            Assert.That(red.Length, Is.EqualTo(blue.Length));
            for (int i = 0; i < red.Length; i++)
                Assert.That(Vector3.Distance(Mirror(red[i]), blue[i]), Is.LessThan(0.01f), $"spawn {i}");

            foreach (var spawn in red.Concat(blue))
            {
                var inTheWay = Physics.OverlapCapsule(spawn + Vector3.up * (PLAYER_RADIUS + 0.25f),
                    spawn + Vector3.up * (PLAYER_HEIGHT - PLAYER_RADIUS), PLAYER_RADIUS + 0.2f);
                Assert.That(inTheWay.Select(c => c.name), Is.Empty, spawn.ToString());
            }
        }

        [Test]
        public void SpawnPointsAreHiddenFromTheRivalHalf([Values(TeamManager.TEAM_A, TeamManager.TEAM_B)] int team)
        {
            BuildWalkableArea(Enumerable.Empty<string>());
            var rivals = WalkablePoints(0.5f).Where(p => OnSideOf(team, p).x < 0f).ToArray();
            Assert.That(rivals, Is.Not.Empty);

            var seen = from spawn in SpawnsOf(team)
                       from rival in rivals
                       from height in new[] { 0.9f, 1.6f }
                       where !Physics.Linecast(rival + Vector3.up * EYE_HEIGHT, spawn + Vector3.up * height)
                       select $"{spawn} from {rival}";
            Assert.That(seen.Take(5), Is.Empty);
        }

        [Test]
        public void DayCamera_SeesEveryStationTableAndSeat([Values(TeamManager.TEAM_A, TeamManager.TEAM_B)] int team)
        {
            var restaurant = RestaurantOf(team);
            var targets = restaurant.GetComponentsInChildren<Collider>()
                .SelectMany(c => new[] { c.bounds.max, new Vector3(c.bounds.min.x, c.bounds.max.y, c.bounds.min.z) })
                .Concat(restaurant.GetComponentsInChildren<SeatAnchor>().Select(s => s.SitPoint.position + Vector3.up));
            var blocks = arena.GetComponentsInChildren<Collider>();

            foreach (var target in targets)
            {
                Vector3 eye = restaurant.DayViewpoint.position;
                var ray = new Ray(eye, target - eye);
                var hiding = blocks.Where(b => b.Raycast(ray, out _, Vector3.Distance(eye, target))).Select(b => b.name);
                Assert.That(hiding, Is.Empty, $"hides {target}");
            }
        }

        private static IEnumerable<string> DoorNames => DOORS.Keys;
    }
}
