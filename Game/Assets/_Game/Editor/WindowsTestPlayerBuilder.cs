using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Arena.Editor
{
    public static class WindowsTestPlayerBuilder
    {
        private const string LanTestScenePath = "Assets/_Game/Scenes/TestArena.unity";
        private const string RelativeOutputExe = "../Builds/Windows/LanPcTest/ArenaPcTest.exe";
        private const string RelativePlaytestUxExe = "../Builds/Windows/PlaytestUX/ArenaPcTest.exe";
        private const string RelativePlaytestSkillsExe = "../Builds/Windows/PlaytestSkills/ArenaPcTest.exe";
        private const string RelativePlaytestArenaExe = "../Builds/Windows/PlaytestArena/ArenaPcTest.exe";
        private const string RelativePlaytestCombatExe = "../Builds/Windows/PlaytestCombat/ArenaPcTest.exe";
        private const string RelativePlaytestMeleeExe = "../Builds/Windows/PlaytestMelee/ArenaPcTest.exe";
        private const string RelativePlaytestVfxExe = "../Builds/Windows/PlaytestVfx/ArenaPcTest.exe";
        private const string RelativePlaytestResultsExe = "../Builds/Windows/PlaytestResults/ArenaPcTest.exe";
        private const string RelativePlaytestBossNavExe = "../Builds/Windows/PlaytestBossNav/ArenaPcTest.exe";
        private const string RelativePlaytestK2AimExe = "../Builds/Windows/PlaytestK2Aim/ArenaPcTest.exe";
        private const string RelativePlaytestK2AimFixExe = "../Builds/Windows/PlaytestK2AimFix/ArenaPcTest.exe";
        private const string RelativePlaytestGroundVfxExe = "../Builds/Windows/PlaytestGroundVfx/ArenaPcTest.exe";
        private const string RelativePlaytestK2ConfirmExe = "../Builds/Windows/PlaytestK2Confirm/ArenaPcTest.exe";
        private const string RelativePlaytestReconnectExe = "../Builds/Windows/PlaytestReconnect/ArenaPcTest.exe";
        private const string RelativePlaytestFireExe = "../Builds/Windows/PlaytestFire/ArenaPcTest.exe";
        private const string RelativePlaytestFireFixExe = "../Builds/Windows/PlaytestFireFix/ArenaPcTest.exe";
        private const string RelativePlaytestHudExe = "../Builds/Windows/PlaytestHUD/ArenaPcTest.exe";
        private const string RelativePlaytestHudFixExe = "../Builds/Windows/PlaytestHUDFix/ArenaPcTest.exe";
        private const string RelativePlaytestHudReviewExe = "../Builds/Windows/PlaytestHUDReview/ArenaPcTest.exe";
        private const string RelativePlaytestPodiumExe = "../Builds/Windows/PlaytestPodium/ArenaPcTest.exe";
        private const string RelativePlaytestPodiumFixExe = "../Builds/Windows/PlaytestPodiumFix/ArenaPcTest.exe";
        private const string RelativeStampFile = "../Builds/Windows/LanPcTest/.build_stamp.json";

        [MenuItem("Arena/Test/Build PlaytestPodiumFix PC Player (Windows Mono)")]
        public static void BuildPlaytestPodiumFixPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestPodiumFixExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestPodium PC Player (Windows Mono)")]
        public static void BuildPlaytestPodiumPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestPodiumExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestHUDReview PC Player (Windows Mono)")]
        public static void BuildPlaytestHudReviewPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestHudReviewExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestHUDFix PC Player (Windows Mono)")]
        public static void BuildPlaytestHudFixPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestHudFixExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestHUD PC Player (Windows Mono)")]
        public static void BuildPlaytestHudPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestHudExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestFireFix PC Player (Windows Mono)")]
        public static void BuildPlaytestFireFixPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestFireFixExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestFire PC Player (Windows Mono)")]
        public static void BuildPlaytestFirePlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestFireExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestReconnect PC Player (Windows Mono)")]
        public static void BuildPlaytestReconnectPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestReconnectExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestK2Confirm PC Player (Windows Mono)")]
        public static void BuildPlaytestK2ConfirmPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestK2ConfirmExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestGroundVfx PC Player (Windows Mono)")]
        public static void BuildPlaytestGroundVfxPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestGroundVfxExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestK2AimFix PC Player (Windows Mono)")]
        public static void BuildPlaytestK2AimFixPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestK2AimFixExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestK2Aim PC Player (Windows Mono)")]
        public static void BuildPlaytestK2AimPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestK2AimExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestBossNav PC Player (Windows Mono)")]
        public static void BuildPlaytestBossNavPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestBossNavExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestResults PC Player (Windows Mono)")]
        public static void BuildPlaytestResultsPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestResultsExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestVfx PC Player (Windows Mono)")]
        public static void BuildPlaytestVfxPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestVfxExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestMelee PC Player (Windows Mono)")]
        public static void BuildPlaytestMeleePlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestMeleeExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestCombat PC Player (Windows Mono)")]
        public static void BuildPlaytestCombatPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestCombatExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestArena PC Player (Windows Mono)")]
        public static void BuildPlaytestArenaPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestArenaExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestSkills PC Player (Windows Mono)")]
        public static void BuildPlaytestSkillsPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestSkillsExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PlaytestUX PC Player (Windows Mono)")]
        public static void BuildPlaytestUxPlayer()
        {
            BuildPcPlayerToPath(RelativePlaytestUxExe, writeStamp: false);
        }

        [MenuItem("Arena/Test/Build PC LAN Test Player (Windows Mono)")]
        public static void BuildPcTestPlayer()
        {
            BuildPcPlayerToPath(RelativeOutputExe, writeStamp: true);
        }

        private static void BuildPcPlayerToPath(string relativeExe, bool writeStamp)
        {
            if (!File.Exists(LanTestScenePath) || !File.Exists(GameSceneFlowBuilder.BootstrapScenePath) || !File.Exists(GameSceneFlowBuilder.MainMenuScenePath))
            {
                GameSceneFlowBuilder.BuildAllScenes();
            }

            // Configure Standalone ONLY — never alter Android IL2CPP / ARM64|ARMv7 settings.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;

            string exePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", relativeExe));
            string outputDir = Path.GetDirectoryName(exePath);
            if (!string.IsNullOrEmpty(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            var options = new BuildPlayerOptions
            {
                scenes = new[] { GameSceneFlowBuilder.BootstrapScenePath, GameSceneFlowBuilder.MainMenuScenePath, LanTestScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log(
                $"[WindowsTestPlayerBuilder] Result={summary.result} Scene={LanTestScenePath} " +
                $"SizeBytes={summary.totalSize} DurationSec={summary.totalTime.TotalSeconds:F2} " +
                $"Errors={summary.totalErrors} Warnings={summary.totalWarnings} Output={exePath}"
            );

            if (summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException($"Windows PC test build failed: {summary.result} ({summary.totalErrors} errors).");
            }

            if (writeStamp)
            {
                string stampPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", RelativeStampFile));
                string stampJson = $"{{\"builtUtc\":\"{DateTime.UtcNow:O}\",\"exePath\":\"{exePath.Replace("\\", "\\\\")}\",\"durationSec\":{summary.totalTime.TotalSeconds:F2}}}";
                File.WriteAllText(stampPath, stampJson);
            }
        }

        [MenuItem("Arena/Test/Launch 2-Instance PC LAN Test")]
        public static void LaunchTwoInstancePcTest()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string exePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", RelativeOutputExe));
            string scriptPath = Path.Combine(projectRoot, "Tools", "Start-LanPcTest.ps1");

            if (!File.Exists(exePath))
            {
                EditorUtility.DisplayDialog(
                    "PC LAN Test Player chưa tồn tại",
                    "Hãy chạy menu Arena > Test > Build PC LAN Test Player (Windows Mono) trước, hoặc chạy Tools/Start-LanPcTest.ps1 từ terminal.",
                    "OK"
                );
                return;
            }

            if (!File.Exists(scriptPath))
            {
                EditorUtility.DisplayDialog("Thiếu script", $"Không tìm thấy {scriptPath}", "OK");
                return;
            }

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-ExecutionPolicy Bypass -File \"{scriptPath}\" -NoBuild",
                UseShellExecute = true,
                WorkingDirectory = projectRoot
            };
            Process.Start(psi);
        }
    }
}
