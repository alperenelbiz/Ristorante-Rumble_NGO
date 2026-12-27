using System;
using System.Linq;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlayBuild
{
    public static void Go()
    {
        string app = Environment.GetEnvironmentVariable("RR_PLAY_APP");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var boot = new GameObject("PlayBoot").AddComponent<RRPlay.Boot>();
        boot.prefabs = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
        boot.settings = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Data" })
            .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ScriptableObject>).Where(s => s != null).ToArray();
        EditorSceneManager.SaveScene(scene, "Assets/_Play/Boot.unity");
        Debug.Log($"OUT prefabs {boot.prefabs.PrefabList.Count} settings {boot.settings.Length}");

        string name = System.IO.Path.GetFileNameWithoutExtension(app); // RRPlay or RRLobby
        PlayerSettings.productName = name;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "local." + name.ToLowerInvariant());
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Disabled);
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.runInBackground = true;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/_Play/Boot.unity", "Assets/Scenes/MainMenu.unity", "Assets/Scenes/Game.unity" },
            locationPathName = app,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.Development,
        });
        Debug.Log($"OUT build {report.summary.result} errors {report.summary.totalErrors} size {report.summary.totalSize / 1000000} MB time {report.summary.totalTime.TotalSeconds:0} s");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(3);
    }
}
