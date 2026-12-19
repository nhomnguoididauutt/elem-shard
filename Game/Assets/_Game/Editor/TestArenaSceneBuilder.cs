using System.IO;
using Arena.Core.Unity;
using Arena.Networking.Unity;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arena.Editor
{
    public static class TestArenaSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/TestArena.unity";
        private const string DefaultConfigPath = "Assets/_Game/Core/Unity/DefaultGameConfig.asset";

        [MenuItem("Arena/Setup/Build TestArena Scene")]
        public static void BuildScene()
        {
            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6.75f;
            cameraGo.transform.position = new Vector3(0f, 18f, 0f);
            cameraGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var root = new GameObject("LanTestRoot");
            var networkManager = root.AddComponent<NetworkManager>();
            var transport = root.AddComponent<UnityTransport>();
            var runtime = root.AddComponent<LanNetworkRuntime>();
            var controller = root.AddComponent<TestArenaController>();

            networkManager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,
                EnableSceneManagement = false
            };

            var serializedController = new SerializedObject(controller);
            serializedController.FindProperty("_gameConfigAsset").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameConfigAsset>(DefaultConfigPath);
            serializedController.FindProperty("_networkManager").objectReferenceValue = networkManager;
            serializedController.FindProperty("_transport").objectReferenceValue = transport;
            serializedController.FindProperty("_runtime").objectReferenceValue = runtime;
            serializedController.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[TestArenaSceneBuilder] Saved {ScenePath}");
        }
    }
}
