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
        private const string RelativeOutputApk = "../Builds/Android/Development/Arena_Module1_Minimal.apk";

        [MenuItem("Arena/Build/Build Minimal Android APK")]
        public static void BuildMinimalApk()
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

            string apkPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", RelativeOutputApk));
            string apkDirectory = Path.GetDirectoryName(apkPath);
            if (!string.IsNullOrEmpty(apkDirectory))
            {
                Directory.CreateDirectory(apkDirectory);
            }

            EditorUserBuildSettings.buildAppBundle = false;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MinimalScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log(
                $"[AndroidBuildBuilder] Result={summary.result} SizeBytes={summary.totalSize} " +
                $"DurationSec={summary.totalTime.TotalSeconds:F2} Errors={summary.totalErrors} " +
                $"Warnings={summary.totalWarnings} Output={apkPath}"
            );

            if (summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException($"Android minimal build failed: {summary.result} ({summary.totalErrors} errors).");
            }
        }
    }
}
