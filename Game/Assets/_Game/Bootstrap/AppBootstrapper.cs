using System;
using Arena.Networking;
using Arena.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arena.Bootstrap
{
    public enum PendingLaunchIntent
    {
        None = 0,
        SoloWithSixBots = 1,
        HostLanRoom = 2,
        JoinLanMenu = 3
    }

    public sealed class AppBootstrapper : MonoBehaviour
    {
        public const string BootstrapSceneName = "Bootstrap";
        public const string MainMenuSceneName = "MainMenu";
        public const string ArenaSceneName = "TestArena";

        public static PendingLaunchIntent PendingIntent { get; set; } = PendingLaunchIntent.None;
        public static string PendingJoinIp { get; set; } = string.Empty;
        public static int PendingJoinPort { get; set; } = 7777;
        public static string PendingJoinRoomId { get; set; } = string.Empty;
        public static string PendingJoinPassword { get; set; } = string.Empty;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);

            if (AudioManager.Instance == null)
            {
                var audioGo = new GameObject("AudioManager");
                audioGo.transform.SetParent(transform, false);
                audioGo.AddComponent<AudioManager>();
            }

            var settingsSvc = new SaveSettingsService();
            SaveSettingsResult loaded = settingsSvc.Load();
            SaveSettingsService.ApplyRuntimeSettings(loaded.Settings);

            // Automated PC 2-instance launches with -lanMode jump straight into TestArena.
            LanLaunchArgs args = LanLaunchArgs.Parse(Environment.GetCommandLineArgs());
            if (args.Mode != LanLaunchMode.None)
            {
                SceneManager.LoadScene(ArenaSceneName);
            }
            else
            {
                SceneManager.LoadScene(MainMenuSceneName);
            }
        }
    }
}
