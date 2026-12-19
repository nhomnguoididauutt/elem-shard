using System.IO;
using Arena.Bootstrap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arena.Editor
{
    public static class GameSceneFlowBuilder
    {
        public const string BootstrapScenePath = "Assets/_Game/Scenes/Bootstrap.unity";
        public const string MainMenuScenePath = "Assets/_Game/Scenes/MainMenu.unity";
        public const string ArenaScenePath = "Assets/_Game/Scenes/TestArena.unity";

        [MenuItem("Arena/Scenes/Build All Game Flow Scenes")]
        public static void BuildAllScenes()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BootstrapScenePath));
            BuildBootstrapScene();
            BuildMainMenuScene();
            TestArenaSceneBuilder.BuildScene();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootstrapScenePath, true),
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(ArenaScenePath, true)
            };

            AssetDatabase.SaveAssets();
            Debug.Log("[GameSceneFlowBuilder] Built Bootstrap, MainMenu, and TestArena scenes and updated EditorBuildSettings.");
        }

        private static void BuildBootstrapScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("AppBootstrapper");
            go.AddComponent<AppBootstrapper>();
            EditorSceneManager.SaveScene(scene, BootstrapScenePath);
        }

        private static void BuildMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("MainCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.14f, 0.12f, 1f);
            camGo.AddComponent<AudioListener>();
            camGo.tag = "MainCamera";

            var menuGo = new GameObject("MainMenuController");
            menuGo.AddComponent<MainMenuController>();
            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        }
    }
}
