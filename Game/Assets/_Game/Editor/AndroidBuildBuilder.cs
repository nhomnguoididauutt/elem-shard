using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Arena.Editor
{
    public static class AndroidBuildBuilder
    {
        private const string MinimalScenePath = "Assets/Scenes/SampleScene.unity";
        private const string LanTestScenePath = "Assets/_Game/Scenes/TestArena.unity";
        private const string RelativeOutputApk = "../Builds/Android/Development/Arena_Module1_Minimal.apk";
        private const string RelativeLanTestApk = "../Builds/Android/Development/Arena_Team2_5_LanTest.apk";
        private const string RelativeLanHotfixApk = "../Builds/Android/Development/Arena_Team2_6_LanHotfix.apk";
        private const string RelativeTeam3CombatApk = "../Builds/Android/Development/Arena_Team3_Combat.apk";
        private const string RelativeTeam3_1SmoothHostApk = "../Builds/Android/Development/Arena_Team3_1_SmoothHost.apk";
        private const string RelativeInternalRc1Apk = "../Builds/Android/Development/Arena_v1_0_0_rc1.apk";
        private const string RelativeInternalRc2Apk = "../Builds/Android/Development/Arena_v1_0_0_rc2.apk";

        [MenuItem("Arena/Build/Build Minimal Android APK")]
        public static void BuildMinimalApk()
        {
            BuildApkInternal(MinimalScenePath, RelativeOutputApk);
        }

        [MenuItem("Arena/Build/Build LAN Test Android APK")]
        public static void BuildLanTestApk()
        {
            if (!File.Exists(LanTestScenePath))
            {
                TestArenaSceneBuilder.BuildScene();
            }

            BuildApkInternal(LanTestScenePath, RelativeLanTestApk);
        }

        [MenuItem("Arena/Build/Build LAN Hotfix Android APK")]
        public static void BuildLanHotfixApk()
        {
            TestArenaSceneBuilder.BuildScene();
            BuildApkInternal(LanTestScenePath, RelativeLanHotfixApk);
        }

        [MenuItem("Arena/Build/Build Team 3 Combat Android APK")]
        public static void BuildTeam3CombatApk()
        {
            TestArenaSceneBuilder.BuildScene();
            BuildApkInternal(LanTestScenePath, RelativeTeam3CombatApk);
        }

        [MenuItem("Arena/Build/Build Team 3.1 Smooth Host Android APK")]
        public static void BuildTeam3_1SmoothHostApk()
        {
            TestArenaSceneBuilder.BuildScene();
            BuildApkInternal(LanTestScenePath, RelativeTeam3_1SmoothHostApk);
        }

        [MenuItem("Arena/Build/Build Internal RC v1.0.0-rc1 Android APK")]
        public static void BuildInternalRc1Apk()
        {
            GameSceneFlowBuilder.BuildAllScenes();
            BuildApkInternal(
                new[]
                {
                    GameSceneFlowBuilder.BootstrapScenePath,
                    GameSceneFlowBuilder.MainMenuScenePath,
                    LanTestScenePath
                },
                RelativeInternalRc1Apk
            );
        }

        [MenuItem("Arena/Build/Build Internal RC v1.0.0-rc2 Android APK")]
        public static void BuildInternalRc2Apk()
        {
            BuildApkInternal(
                new[]
                {
                    GameSceneFlowBuilder.BootstrapScenePath,
                    GameSceneFlowBuilder.MainMenuScenePath,
                    LanTestScenePath
                },
                RelativeInternalRc2Apk
            );
        }

        private static void BuildApkInternal(string scenePath, string relativeOutputApk)
        {
            BuildApkInternal(new[] { scenePath }, relativeOutputApk);
        }

        private static void BuildApkInternal(string[] scenePaths, string relativeOutputApk)
        {
            ProjectSettingsConfigurator.ApplyDefaults();

            ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            AndroidArchitecture architectures = PlayerSettings.Android.targetArchitectures;
            if (backend != ScriptingImplementation.IL2CPP)
            {
                throw new InvalidOperationException($"Expected IL2CPP backend, got {backend}.");
            }

            if (architectures != (AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7))
            {
                throw new InvalidOperationException($"Expected ARM64|ARMv7 architectures, got {architectures}.");
            }

            string apkPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", relativeOutputApk));
            string apkDirectory = Path.GetDirectoryName(apkPath);
            if (!string.IsNullOrEmpty(apkDirectory))
            {
                Directory.CreateDirectory(apkDirectory);
            }

            EditorUserBuildSettings.buildAppBundle = false;

            var options = new BuildPlayerOptions
            {
                scenes = scenePaths,
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log(
                $"[AndroidBuildBuilder] Result={summary.result} Scenes={string.Join(",", scenePaths)} SizeBytes={summary.totalSize} " +
                $"DurationSec={summary.totalTime.TotalSeconds:F2} Errors={summary.totalErrors} " +
                $"Warnings={summary.totalWarnings} Output={apkPath}"
            );

            if (summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException($"Android build failed: {summary.result} ({summary.totalErrors} errors).");
            }
        }
    }
}
