using System;
using System.IO;
using Arena.Core.Unity;
using Arena.Gameplay;
using Arena.Gameplay.Unity;
using Arena.Networking.Unity;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Arena.Editor
{
    public static class TestArenaSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/TestArena.unity";
        public const string FloorMaterialPath = "Assets/_Game/Art/Materials/TestArenaFloor.mat";
        public const string AvatarMaterialPath = "Assets/_Game/Art/Materials/TestArenaAvatar.mat";
        public const string WallMaterialPath = "Assets/_Game/Art/Materials/TestArenaWall.mat";
        public const string CharacterDataDirectory = "Assets/_Game/Gameplay/Data";
        public const string UnlitShaderName = "Universal Render Pipeline/Unlit";
        private const string DefaultConfigPath = "Assets/_Game/Core/Unity/DefaultGameConfig.asset";

        [MenuItem("Arena/Setup/Build TestArena Scene")]
        public static void BuildScene()
        {
            ProjectSettingsConfigurator.ApplyDefaults();

            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Material floorMaterial = EnsureUnlitMaterial(
                FloorMaterialPath,
                new Color(0.722f, 0.808f, 0.745f, 1f),
                enableInstancing: false
            );
            Material avatarMaterial = EnsureUnlitMaterial(
                AvatarMaterialPath,
                Color.white,
                enableInstancing: true
            );
            Material wallMaterial = EnsureUnlitMaterial(
                WallMaterialPath,
                new Color(0.325f, 0.392f, 0.455f, 1f),
                enableInstancing: false
            );
            EnsureCharacterDefinitionAssets();

            GameConfigAsset defaultConfigAsset = AssetDatabase.LoadAssetAtPath<GameConfigAsset>(DefaultConfigPath);
            float orthoSize = defaultConfigAsset != null ? defaultConfigAsset.ToConfig().CameraOrthoHeight * 0.5f : 6.75f;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera cam = cameraGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.18f, 0.23f, 0.28f, 1f);
            cam.orthographic = true;
            cam.orthographicSize = orthoSize;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 60f;
            cameraGo.AddComponent<UniversalAdditionalCameraData>();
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
            serializedController.FindProperty("_floorMaterial").objectReferenceValue = floorMaterial;
            serializedController.FindProperty("_avatarMaterial").objectReferenceValue = avatarMaterial;
            serializedController.FindProperty("_wallMaterial").objectReferenceValue = wallMaterial;
            serializedController.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[TestArenaSceneBuilder] Saved {ScenePath} with URP Unlit materials.");
        }

        private static Material EnsureUnlitMaterial(string assetPath, Color baseColor, bool enableInstancing)
        {
            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Shader shader = Shader.Find(UnlitShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Shader not found: {UnlitShaderName}");
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, assetPath);
            }

            material.shader = shader;
            material.SetColor("_BaseColor", baseColor);
            material.SetColor("_Color", baseColor);
            material.SetFloat("_Surface", 0f);
            material.enableInstancing = enableInstancing;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureCharacterDefinitionAssets()
        {
            Directory.CreateDirectory(CharacterDataDirectory);
            for (int i = 0; i < CharacterCatalog.All.Count; i++)
            {
                CharacterDefinition def = CharacterCatalog.All[i];
                string assetPath = $"{CharacterDataDirectory}/{def.Id}_{def.K1Kind}.asset";
                CharacterDefinitionAsset asset = AssetDatabase.LoadAssetAtPath<CharacterDefinitionAsset>(assetPath);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<CharacterDefinitionAsset>();
                    AssetDatabase.CreateAsset(asset, assetPath);
                }

                asset.CopyFrom(def);
                EditorUtility.SetDirty(asset);
            }
        }
    }
}
