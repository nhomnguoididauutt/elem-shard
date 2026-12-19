using Arena.Core.Unity;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Editor
{
    public static class ProjectSettingsConfigurator
    {
        private const string DefaultGameConfigPath = "Assets/_Game/Core/Unity/DefaultGameConfig.asset";
        private const string MobileRpAssetPath = "Assets/Settings/Mobile_RPAsset.asset";
        public const string UrpUnlitShaderName = "Universal Render Pipeline/Unlit";

        [MenuItem("Arena/Setup/Apply Android & Default Config")]
        public static void ApplyDefaults()
        {
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel28;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel37;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
            PlayerSettings.Android.forceInternetPermission = true;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.textureCompressionFormats = new[] { TextureCompressionFormat.ETC2 };

            if (GraphicsSettings.defaultRenderPipeline == null)
            {
                var mobileRp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(MobileRpAssetPath);
                if (mobileRp != null)
                {
                    GraphicsSettings.defaultRenderPipeline = mobileRp;
                }
            }

            EnsureAlwaysIncludedShader(UrpUnlitShaderName);

            if (AssetDatabase.LoadAssetAtPath<GameConfigAsset>(DefaultGameConfigPath) == null)
            {
                var configAsset = ScriptableObject.CreateInstance<GameConfigAsset>();
                AssetDatabase.CreateAsset(configAsset, DefaultGameConfigPath);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void EnsureAlwaysIncludedShader(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new System.InvalidOperationException($"Required shader not found: {shaderName}");
            }

            Object[] graphicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphicsAssets == null || graphicsAssets.Length == 0)
            {
                throw new System.InvalidOperationException("Unable to load ProjectSettings/GraphicsSettings.asset.");
            }

            var serialized = new SerializedObject(graphicsAssets[0]);
            SerializedProperty alwaysIncluded = serialized.FindProperty("m_AlwaysIncludedShaders");
            for (int i = 0; i < alwaysIncluded.arraySize; i++)
            {
                if (alwaysIncluded.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                {
                    return;
                }
            }

            int index = alwaysIncluded.arraySize;
            alwaysIncluded.InsertArrayElementAtIndex(index);
            alwaysIncluded.GetArrayElementAtIndex(index).objectReferenceValue = shader;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(graphicsAssets[0]);
        }
    }
}
