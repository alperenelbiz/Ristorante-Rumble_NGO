using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace RistoranteRumble.Tests
{
    /// <summary>
    /// Catches broken inspector wiring that compiles fine but breaks the game at runtime.
    /// </summary>
    public class SceneWiringTests
    {
        private const string MAIN_MENU = "Assets/Scenes/MainMenu.unity";
        private const string GAME = "Assets/Scenes/Game.unity";

        private static T[] FindAll<T>() where T : Component =>
            Resources.FindObjectsOfTypeAll<T>().Where(c => c.gameObject.scene.IsValid()).ToArray();

        private static Object Reference(Object target, string field) =>
            new SerializedObject(target).FindProperty(field).objectReferenceValue;

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

        [TestCase(MAIN_MENU)]
        [TestCase(GAME)]
        [TestCase("Assets/Scenes/Tests/Test_Core.unity")]
        [TestCase("Assets/Scenes/Tests/Test_DayPhase.unity")]
        [TestCase("Assets/Scenes/Tests/Test_Economy.unity")]
        [TestCase("Assets/Scenes/Tests/Test_UI.unity")]
        public void Scene_HasNoMissingScripts(string path)
        {
            EditorSceneManager.OpenScene(path);

            var broken = FindAll<Transform>()
                .Where(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)
                .Select(t => t.name);

            Assert.That(broken, Is.Empty);
        }

        // A field that changes its type keeps the old reference in the scene file and is null in the game
        [TestCase(MAIN_MENU)]
        [TestCase(GAME)]
        public void Scene_HasNoReferenceOfTheWrongTypeOrToNothing(string path)
        {
            EditorSceneManager.OpenScene(path);

            Assert.That(FindAll<MonoBehaviour>().SelectMany(BrokenReferences), Is.Empty);
        }

        [Test]
        public void Prefabs_HaveNoReferenceOfTheWrongTypeOrToNothing()
        {
            var behaviours = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MonoBehaviour>(true));

            Assert.That(behaviours.SelectMany(BrokenReferences), Is.Empty);
        }

        private static IEnumerable<string> BrokenReferences(MonoBehaviour behaviour)
        {
            if (behaviour == null || behaviour.GetType().Assembly != typeof(GameManager).Assembly) yield break;

            var property = new SerializedObject(behaviour).GetIterator();
            while (property.NextVisible(true))
                if (property.propertyType == SerializedPropertyType.ObjectReference &&
                    (property.objectReferenceValue == null ? HasReference(property) : !HasRightType(property)))
                    yield return $"{behaviour.name}/{behaviour.GetType().Name}.{property.propertyPath}";
        }

        // The editor still shows the object of the old type here. property.type is like "PPtr<$PlayerItemUI>"
        private static bool HasRightType(SerializedProperty property)
        {
            string wanted = property.type.Replace("PPtr<", "").Trim('$', '>');
            for (var type = property.objectReferenceValue.GetType(); type != null; type = type.BaseType)
                if (type.Name == wanted) return true;
            return false;
        }

        private static bool HasReference(SerializedProperty property) =>
#if UNITY_6000_5_OR_NEWER
            property.objectReferenceEntityIdValue != EntityId.None;
#else
            property.objectReferenceInstanceIDValue != 0;
#endif

        [Test]
        public void MainMenu_NetworkManagerHasTransport()
        {
            EditorSceneManager.OpenScene(MAIN_MENU);

            Assert.That(FindAll<NetworkManager>().Single().NetworkConfig.NetworkTransport, Is.Not.Null);
        }

        // Longer, and a crashed player stands in the kitchen with the stolen money; shorter, and a long hitch throws a player out
        [Test]
        public void MainMenu_NoticesALostPlayerAfterTenSeconds()
        {
            EditorSceneManager.OpenScene(MAIN_MENU);

            Assert.That(FindAll<UnityTransport>().Single().DisconnectTimeoutMS, Is.EqualTo(10_000));
        }

        // Otherwise a player still looks at the loading screen when the host has left long ago
        [Test]
        public void MainMenu_LastTryToConnectEndsBeforeTheHostGivesUp()
        {
            EditorSceneManager.OpenScene(MAIN_MENU);
            var transport = FindAll<UnityTransport>().Single();
            float oneTry = transport.MaxConnectAttempts * transport.ConnectTimeoutMS / 1000f
                + FindAll<NetworkManager>().Single().NetworkConfig.ClientConnectionBufferTimeout;

            Assert.That(AssetDatabase.LoadAssetAtPath<LobbySettingsSO>("Assets/Data/Settings/LobbySettings.asset").connectionTimeLimit + oneTry,
                Is.LessThan(AssetDatabase.LoadAssetAtPath<PhaseSettingsSO>("Assets/Data/Settings/PhaseSettings.asset").giveUpWaitingAfter));
        }

        [Test]
        public void MainMenu_OpensTheSettingsScreen()
        {
            EditorSceneManager.OpenScene(MAIN_MENU);

            Assert.That(Reference(FindAll<MainMenuUI>().Single(), "settings"), Is.EqualTo(FindAll<SettingsUI>().Single()));
        }

        [TestCase(MAIN_MENU)]
        [TestCase(GAME)]
        public void Scene_HasSound(string path)
        {
            EditorSceneManager.OpenScene(path);

            Assert.That(FindAll<AudioManager>().Length, Is.EqualTo(1));
        }

        [Test]
        public void Game_HasOneNetworkedRestaurantPerTeam()
        {
            EditorSceneManager.OpenScene(GAME);
            var restaurants = FindAll<Restaurant>();

            Assert.That(restaurants.Select(r => r.TeamId), Is.EquivalentTo(new[] { TeamManager.TEAM_A, TeamManager.TEAM_B }));
            Assert.That(restaurants.All(r => r.GetComponent<NetworkObject>() != null), "Restaurant without NetworkObject");
        }

        [Test]
        public void Game_MatchRulesAreConfigured()
        {
            EditorSceneManager.OpenScene(GAME);

            Assert.That(FindAll<ReputationManager>().Single().GetComponent<NetworkObject>(), Is.Not.Null);
            Assert.That(Reference(FindAll<ReputationManager>().Single(), "settings"), Is.Not.Null, "reputation");
            Assert.That(Reference(FindAll<GameManager>().Single(), "matchSettings"), Is.Not.Null, "winning");
        }

        [Test]
        public void Game_KitchenIsReachableAndConfigured()
        {
            EditorSceneManager.OpenScene(GAME);
            int interactable = LayerMask.NameToLayer("Interactable");

            foreach (var restaurant in FindAll<Restaurant>())
            {
                Assert.That(restaurant.CookingStations, Is.Not.Empty.And.All.Not.Null, restaurant.name);
                Assert.That(restaurant.IngredientSources, Is.Not.Empty.And.All.Not.Null, restaurant.name);
                Assert.That(restaurant.ServingCounter, Is.Not.Null, restaurant.name);
                Assert.That(restaurant.Vault, Is.Not.Null, $"{restaurant.name} has no vault");

                var equipment = restaurant.CookingStations.Cast<Component>()
                    .Concat(restaurant.IngredientSources)
                    .Append(restaurant.ServingCounter);
                foreach (var item in equipment)
                {
                    string label = $"{restaurant.name}/{item.name}";
                    Assert.That(item.GetComponentInParent<Restaurant>(true), Is.EqualTo(restaurant), $"{label} belongs to another restaurant");
                    Assert.That(item.GetComponent<Collider>(), Is.Not.Null, $"{label} has no collider");
                    Assert.That(item.gameObject.layer, Is.EqualTo(interactable), $"{label} is on the wrong layer");
                }

                Assert.That(Reference(restaurant.ServingCounter, "settings"), Is.Not.Null, $"{restaurant.name}: counter has no settings");
                foreach (var station in restaurant.CookingStations)
                    Assert.That(Reference(station, "settings"), Is.Not.Null, $"{restaurant.name}/{station.name} has no settings");
            }
        }

        [Test]
        public void Game_ShowsWhatStationsNeed()
        {
            EditorSceneManager.OpenScene(GAME);
            var needs = FindAll<StationNeedsUI>().Single();
            Assert.That(Reference(needs, "template"), Is.Not.Null);
        }

        [Test]
        public void Game_IngredientSourcesAreInTheDatabase()
        {
            EditorSceneManager.OpenScene(GAME);
            var database = FindAll<RecipeDatabase>().Single();

            foreach (var source in FindAll<IngredientSource>())
            {
                var ingredient = Reference(source, "ingredient") as IngredientSO;
                Assert.That(ingredient, Is.Not.Null, $"{source.name} has no ingredient");
                Assert.That(database.GetIngredientIndex(ingredient), Is.GreaterThanOrEqualTo(0), $"{ingredient.name} is not in the database");
            }
        }

        [Test]
        public void Game_EveryTeamCanShopAndPayWithIngredients()
        {
            EditorSceneManager.OpenScene(GAME);
            Assert.That(Reference(FindAll<StockManager>().Single(), "settings"), Is.Not.Null);
            Assert.That(Reference(FindAll<ShopManager>().Single(), "settings"), Is.Not.Null);
            Assert.That(FindAll<ShopUI>().Single().isActiveAndEnabled);

            foreach (var restaurant in FindAll<Restaurant>())
            {
                var shop = restaurant.GetComponentsInChildren<ShopPoint>().Single();
                Assert.That(shop.GetComponent<Collider>(), Is.Not.Null, restaurant.name);
                Assert.That(shop.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Interactable")), restaurant.name);
            }

            // An ingredient that is not in the database could never run out
            var database = FindAll<RecipeDatabase>().Single();
            for (int i = 0; i < database.RecipeCount; i++)
            {
                var recipe = database.GetRecipe(i);
                Assert.That(recipe.requiredIngredients, Is.Not.Empty, recipe.name);
                foreach (var part in recipe.requiredIngredients)
                    Assert.That(database.GetIngredientIndex(part.ingredient) >= 0 && part.amount > 0, $"{recipe.name}: {part.ingredient}");
            }
        }

        private static Transform[] References(Object target, string field)
        {
            var property = new SerializedObject(target).FindProperty(field);
            return Enumerable.Range(0, property.arraySize)
                .Select(i => (Transform)property.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        }

        private static void AssertWalkable(Transform from, Transform to)
        {
            var path = new NavMeshPath();
            NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path);
            Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), $"{from.name} to {to.name}");
            Assert.That(Vector3.Distance(path.corners.Last(), to.position), Is.LessThan(0.2f), $"{to.name} is off the walkable area");
        }

        [Test]
        public void Game_CustomersCanWalkToEverySeatAndOut()
        {
            EditorSceneManager.OpenScene(GAME);
            var spawner = FindAll<CustomerSpawner>().Single();
            var spawnPoints = References(spawner, "spawnPoints");
            var exit = (Transform)Reference(spawner, "exitPoint");
            Assert.That(spawnPoints, Is.Not.Empty.And.All.Not.Null);
            Assert.That(exit, Is.Not.Null);

            foreach (var restaurant in FindAll<Restaurant>())
            {
                var entries = References(restaurant, "entryPoints");
                var seats = restaurant.GetComponentsInChildren<SeatAnchor>();
                Assert.That(entries, Is.Not.Empty.And.All.Not.Null, restaurant.name);
                Assert.That(seats, Is.Not.Empty, restaurant.name);

                foreach (var entry in entries)
                {
                    foreach (var spawn in spawnPoints) AssertWalkable(spawn, entry);
                    foreach (var seat in seats) AssertWalkable(entry, seat.SitPoint);
                }
                foreach (var seat in seats) AssertWalkable(seat.SitPoint, exit);
            }
        }

        [Test]
        public void CustomerPrefab_CanBeInteractedWith()
        {
            var customer = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Customer/Customer.prefab");

            Assert.That(customer.GetComponent<Collider>(), Is.Not.Null);
            Assert.That(customer.layer, Is.EqualTo(LayerMask.NameToLayer("Interactable")));
        }

        [Test]
        public void Game_HeistIsWired()
        {
            EditorSceneManager.OpenScene(GAME);
            Assert.That(Reference(FindAll<EconomyManager>().Single(), "nightSettings"), Is.Not.Null);

            var prefabs = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset").PrefabList;
            var player = prefabs.Select(p => p.Prefab.GetComponent<PlayerHeist>()).Single(p => p != null);
            var bag = Reference(player, "droppedMoneyPrefab") as DroppedMoney;
            Assert.That(bag, Is.Not.Null);
            Assert.That(prefabs.Any(p => p.Prefab == bag.gameObject), "clients can not spawn the bag");
            Assert.That(Reference(bag, "settings"), Is.EqualTo(Reference(player, "settings")));
            Assert.That(new SerializedObject(bag.GetComponent<NetworkObject>()).FindProperty("GlobalObjectIdHash").uintValue, Is.Not.Zero);
        }

        [Test]
        public void Game_RecipePanelScriptIsActive()
        {
            EditorSceneManager.OpenScene(GAME);

            // On an inactive object Awake never runs and the panel can not open
            Assert.That(FindAll<RecipeSelectUI>().Single().isActiveAndEnabled);
        }
    }
}
