using Arena.Core.Unity;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Arena.Tests.EditMode
{
    public sealed class AndroidProjectTests
    {
        [Test]
        public void Android_TargetsRequiredDevicesAndApiLevels()
        {
            Assert.AreEqual(AndroidSdkVersions.AndroidApiLevel28, PlayerSettings.Android.minSdkVersion);
            Assert.AreEqual(AndroidSdkVersions.AndroidApiLevel37, PlayerSettings.Android.targetSdkVersion);
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android));
            Assert.AreEqual(AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7, PlayerSettings.Android.targetArchitectures);
            Assert.AreEqual(AndroidApplicationEntry.GameActivity, PlayerSettings.Android.applicationEntry);
            Assert.IsTrue(PlayerSettings.Android.forceInternetPermission);
        }

        [Test]
        public void Android_UsesLandscapeAndMobileGraphics()
        {
            Assert.AreEqual(UIOrientation.AutoRotation, PlayerSettings.defaultInterfaceOrientation);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortrait);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortraitUpsideDown);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToLandscapeLeft);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToLandscapeRight);
            Assert.AreEqual(GraphicsDeviceType.OpenGLES3, PlayerSettings.GetGraphicsAPIs(BuildTarget.Android)[0]);
            Assert.IsFalse(PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android));
            Assert.AreEqual(TextureCompressionFormat.ETC2, PlayerSettings.Android.textureCompressionFormats[0]);
            Assert.IsNotNull(GraphicsSettings.defaultRenderPipeline);
        }

        [Test]
        public void AndroidManifest_ContainsRequiredLanPermissions()
        {
            string manifestPath = System.IO.Path.Combine(Application.dataPath, "Plugins/Android/AndroidManifest.xml");
            Assert.IsTrue(System.IO.File.Exists(manifestPath), $"Missing AndroidManifest.xml at {manifestPath}");
            string content = System.IO.File.ReadAllText(manifestPath);
            StringAssert.Contains("android.permission.INTERNET", content);
            StringAssert.Contains("android.permission.ACCESS_NETWORK_STATE", content);
            StringAssert.Contains("android.permission.ACCESS_WIFI_STATE", content);
            StringAssert.Contains("android.permission.ACCESS_LOCAL_NETWORK", content);
        }

        [Test]
        public void DefaultGameConfig_LoadsAndValidatesFromDisk()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Game/Core/Unity/DefaultGameConfig.asset");
            Assert.IsNotNull(asset);
            Assert.DoesNotThrow(() => asset.ToConfig());
        }
    }
}
