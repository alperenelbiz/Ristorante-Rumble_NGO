#if UNITY_EDITOR
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace RistoranteRumble.Editor
{
    /// <summary>Turns the arena layout into the prefab, and bakes where customers can walk.</summary>
    public static class NightArenaBuilder
    {
        private const string LAYOUT_PATH = "Assets/Data/Settings/NightArenaLayout.asset";
        private const string PREFAB_PATH = "Assets/Prefabs/Environment/NightArena.prefab";
        private const string MODEL_FOLDER = "Assets/Art/Arena";
        private const string SCENE_PATH = "Assets/Scenes/Game.unity";
        private const string BAKE_PATH = "Assets/NewNavMesh.asset";
        private const int NOT_WALKABLE = 1;

        [MenuItem("Tools/Night Arena/Build Prefab")]
        public static void BuildPrefab()
        {
            var layout = AssetDatabase.LoadAssetAtPath<ArenaLayoutSO>(LAYOUT_PATH);
            var root = new GameObject("NightArena");

            // Customers walk around the blocks, not on top of them
            var modifier = root.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = NOT_WALKABLE;

            foreach (var block in layout.blocks)
            {
                AddBlock(root.transform, layout, block, 1f);
                if (block.mirrored)
                    AddBlock(root.transform, layout, block, -1f);
            }

            PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);
            Object.DestroyImmediate(root);
        }

        private static void AddBlock(Transform parent, ArenaLayoutSO layout, ArenaBlock block, float side)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = !block.mirrored ? block.name : side > 0f ? $"{block.name}_Blue" : $"{block.name}_Red";
            cube.transform.SetParent(parent);
            cube.transform.localPosition = Vector3.Scale(block.Center, new Vector3(side, 1f, 1f));
            cube.transform.localScale = block.Size;
            cube.GetComponent<Collider>().sharedMaterial = layout.surface;
            cube.GetComponent<Renderer>().sharedMaterial =
                side < 0f && block.mirroredMaterial != null ? block.mirroredMaterial : block.material;
            GameObjectUtility.SetStaticEditorFlags(cube, StaticEditorFlags.BatchingStatic);

            var model = AssetDatabase.LoadAllAssetsAtPath($"{MODEL_FOLDER}/{block.name}.fbx").OfType<Mesh>().FirstOrDefault();
            if (model != null)
                ShowModel(cube, model, !block.mirrored ? layout.neutralProps : side > 0f ? layout.blueProps : layout.redProps, side);
            if (block.lamp > 0f)
                AddLamp(cube.transform, layout, block);
        }

        /// <summary>The cube keeps its size and collider, the model takes over its looks.</summary>
        private static void ShowModel(GameObject cube, Mesh model, Material material, float side)
        {
            Object.DestroyImmediate(cube.GetComponent<Renderer>());
            Object.DestroyImmediate(cube.GetComponent<MeshFilter>());

            var visual = AddChild(cube.transform, "Visual", new Vector3(0f, -0.5f, 0f), side);
            visual.AddComponent<MeshFilter>().sharedMesh = model;
            visual.AddComponent<MeshRenderer>().sharedMaterial = material;
            GameObjectUtility.SetStaticEditorFlags(visual, StaticEditorFlags.BatchingStatic);
        }

        private static void AddLamp(Transform cube, ArenaLayoutSO layout, ArenaBlock block)
        {
            var light = AddChild(cube, "Light", Vector3.zero, 1f).AddComponent<Light>();
            light.type = LightType.Point;
            light.color = layout.lampColor;
            light.intensity = block.lamp;
            light.range = layout.lampRange;
            light.gameObject.AddComponent<NightLamp>();
        }

        // Undoes the size of the cube
        private static GameObject AddChild(Transform cube, string name, Vector3 position, float side)
        {
            var child = new GameObject(name).transform;
            child.SetParent(cube, false);
            child.localPosition = position;
            Vector3 size = cube.localScale;
            child.localScale = new Vector3(side / size.x, 1f / size.y, 1f / size.z);
            return child.gameObject;
        }

        /// <summary>Writes into the existing NavMesh file, so the scene itself does not change.</summary>
        [MenuItem("Tools/Night Arena/Bake NavMesh")]
        public static void BakeNavMesh()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var surface = EditorSceneManager.OpenScene(SCENE_PATH).GetRootGameObjects()
                .Select(go => go.GetComponent<NavMeshSurface>()).Single(s => s != null);
            string path = AssetDatabase.GetAssetPath(surface.navMeshData);

            surface.BuildNavMesh();
            AssetDatabase.CreateAsset(surface.navMeshData, BAKE_PATH);
            AssetDatabase.SaveAssets();
            File.Copy(BAKE_PATH, path, true);

            EditorSceneManager.OpenScene(SCENE_PATH);
            AssetDatabase.DeleteAsset(BAKE_PATH);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
    }
}
#endif
