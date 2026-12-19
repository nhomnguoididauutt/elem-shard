using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using Arena.Core.Unity;
using Arena.Editor;
using Arena.Networking;
using Arena.Networking.Unity;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class LanHotfixRegressionTests
    {
        [Test]
        public void Graphics_UrpUnlitMaterialsExist_AndShaderIsAlwaysIncluded()
        {
            var floorMat = AssetDatabase.LoadAssetAtPath<Material>(TestArenaSceneBuilder.FloorMaterialPath);
            var avatarMat = AssetDatabase.LoadAssetAtPath<Material>(TestArenaSceneBuilder.AvatarMaterialPath);
            var wallMat = AssetDatabase.LoadAssetAtPath<Material>(TestArenaSceneBuilder.WallMaterialPath);

            Assert.IsNotNull(floorMat, $"Missing floor material: {TestArenaSceneBuilder.FloorMaterialPath}");
            Assert.IsNotNull(avatarMat, $"Missing avatar material: {TestArenaSceneBuilder.AvatarMaterialPath}");
            Assert.IsNotNull(wallMat, $"Missing wall material: {TestArenaSceneBuilder.WallMaterialPath}");
            Assert.AreEqual(TestArenaSceneBuilder.UnlitShaderName, floorMat.shader.name);
            Assert.AreEqual(TestArenaSceneBuilder.UnlitShaderName, avatarMat.shader.name);
            Assert.AreEqual(TestArenaSceneBuilder.UnlitShaderName, wallMat.shader.name);

            Object[] graphicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            Assert.IsNotEmpty(graphicsAssets);

            var serialized = new SerializedObject(graphicsAssets[0]);
            SerializedProperty alwaysIncluded = serialized.FindProperty("m_AlwaysIncludedShaders");
            bool found = false;
            for (int i = 0; i < alwaysIncluded.arraySize; i++)
            {
                var shader = alwaysIncluded.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (shader != null && shader.name == TestArenaSceneBuilder.UnlitShaderName)
                {
                    found = true;
                    break;
                }
            }

            Assert.IsTrue(found, $"GraphicsSettings.m_AlwaysIncludedShaders must contain '{TestArenaSceneBuilder.UnlitShaderName}'.");
        }

        [Test]
        public void Graphics_TestArenaScene_HasUrpCameraAndSerializedMaterials()
        {
            Scene scene = EditorSceneManager.OpenScene(TestArenaSceneBuilder.ScenePath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid());

            Camera mainCamera = Object.FindAnyObjectByType<Camera>();
            Assert.IsNotNull(mainCamera, "TestArena scene must contain a Main Camera.");
            Assert.AreEqual(CameraClearFlags.SolidColor, mainCamera.clearFlags);
            Assert.IsNotNull(mainCamera.GetComponent<UniversalAdditionalCameraData>(), "Main Camera must have UniversalAdditionalCameraData.");
            Assert.IsTrue(mainCamera.orthographic, "Main Camera must be orthographic.");
            Assert.AreEqual(6.75f, mainCamera.orthographicSize, 0.01f, "Orthographic size must be 6.75 for 24x13.5 @ 16:9.");

            var configAsset = AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/_Game/Core/Unity/DefaultGameConfig.asset");
            Assert.IsNotNull(configAsset);
            Assert.AreEqual(13.5f, configAsset.ToConfig().CameraOrthoHeight, 0.01f);

            var controller = Object.FindAnyObjectByType<TestArenaController>();
            Assert.IsNotNull(controller, "TestArena scene must contain TestArenaController.");

            var serialized = new SerializedObject(controller);
            Assert.IsNotNull(serialized.FindProperty("_floorMaterial").objectReferenceValue, "_floorMaterial must be wired in TestArena.unity.");
            Assert.IsNotNull(serialized.FindProperty("_avatarMaterial").objectReferenceValue, "_avatarMaterial must be wired in TestArena.unity.");
        }

        [Test]
        public void InputSystem_ActiveInputHandlerIsNewOnly_AndZeroLegacyInputInGameScripts()
        {
            string projectSettingsPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ProjectSettings", "ProjectSettings.asset"));
            string projectSettingsText = File.ReadAllText(projectSettingsPath);
            Match match = Regex.Match(projectSettingsText, @"activeInputHandler:\s*(\d+)");
            Assert.IsTrue(match.Success, "Could not find activeInputHandler in ProjectSettings.asset.");
            Assert.AreEqual("1", match.Groups[1].Value, "activeInputHandler must be 1 (Input System package only, not Legacy or Both).");

            string scriptsRoot = Path.Combine(Application.dataPath, "_Game");
            string[] csFiles = Directory.GetFiles(scriptsRoot, "*.cs", SearchOption.AllDirectories);
            var forbidden = new Regex(@"\bUnityEngine\.Input\b|\bInput\.(GetKey|GetKeyDown|GetKeyUp|touchCount|GetTouch|GetAxis|mousePosition)\b");

            for (int i = 0; i < csFiles.Length; i++)
            {
                string file = csFiles[i];
                if (file.Contains($"{Path.DirectorySeparatorChar}Tests{Path.DirectorySeparatorChar}"))
                {
                    continue;
                }

                string content = File.ReadAllText(file);
                Assert.IsFalse(forbidden.IsMatch(content), $"Legacy UnityEngine.Input usage found in {file}");
            }
        }

        [Test]
        public void AndroidPermission_SdkIntAware_GrantsBelowApi37AndChecksAtApi37Plus()
        {
            for (int sdk = 28; sdk <= 36; sdk++)
            {
                Assert.IsFalse(AndroidLanPermissionHelper.RequiresLocalNetworkRuntimePermission(sdk), $"API {sdk} should not require runtime ACCESS_LOCAL_NETWORK.");
                Assert.AreEqual(LanPermissionStatus.Granted, AndroidLanPermissionHelper.EvaluatePermissionStatus(true, sdk, hasSystemPermission: false, wasDenied: true));
            }

            Assert.IsTrue(AndroidLanPermissionHelper.RequiresLocalNetworkRuntimePermission(37));
            Assert.AreEqual(LanPermissionStatus.Pending, AndroidLanPermissionHelper.EvaluatePermissionStatus(true, 37, hasSystemPermission: false, wasDenied: false));
            Assert.AreEqual(LanPermissionStatus.Denied, AndroidLanPermissionHelper.EvaluatePermissionStatus(true, 37, hasSystemPermission: false, wasDenied: true));
            Assert.AreEqual(LanPermissionStatus.Granted, AndroidLanPermissionHelper.EvaluatePermissionStatus(true, 37, hasSystemPermission: true, wasDenied: false));
            Assert.AreEqual(LanPermissionStatus.Granted, AndroidLanPermissionHelper.EvaluatePermissionStatus(false, 37, hasSystemPermission: false, wasDenied: true));
        }

        [Test]
        public void LanAddressHelper_ComputesDirectedBroadcast_AndEmptyDefaultOnMobile()
        {
            IPAddress bcast24 = LanNetworkAddressHelper.CalculateSubnetBroadcast(
                IPAddress.Parse("192.168.1.42"),
                IPAddress.Parse("255.255.255.0")
            );
            Assert.AreEqual("192.168.1.255", bcast24.ToString());

            IPAddress bcast16 = LanNetworkAddressHelper.CalculateSubnetBroadcast(
                IPAddress.Parse("10.20.30.40"),
                IPAddress.Parse("255.255.0.0")
            );
            Assert.AreEqual("10.20.255.255", bcast16.ToString());

            Assert.IsTrue(LanNetworkAddressHelper.IsPrivateLanIpv4(IPAddress.Parse("192.168.1.1")));
            Assert.IsTrue(LanNetworkAddressHelper.IsPrivateLanIpv4(IPAddress.Parse("10.0.0.5")));
            Assert.IsTrue(LanNetworkAddressHelper.IsPrivateLanIpv4(IPAddress.Parse("172.16.0.10")));
            Assert.IsFalse(LanNetworkAddressHelper.IsPrivateLanIpv4(IPAddress.Parse("8.8.8.8")));

            Assert.AreEqual(string.Empty, LanNetworkAddressHelper.GetDefaultClientIp(isMobilePlatform: true));
            Assert.AreEqual("127.0.0.1", LanNetworkAddressHelper.GetDefaultClientIp(isMobilePlatform: false));
        }
    }
}
