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
            Assert.IsTrue(PlayerSettings.openGLRequireES31);
            Assert.AreEqual(TextureCompressionFormat.ETC2, PlayerSettings.Android.textureCompressionFormats[0]);
            Assert.IsNotNull(GraphicsSettings.defaultRenderPipeline);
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
