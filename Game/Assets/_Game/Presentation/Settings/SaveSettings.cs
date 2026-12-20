using System;
using System.IO;
using Arena.Core;
using UnityEngine;
using UniversalRenderPipelineAsset = UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;

namespace Arena.Presentation
{
    [Serializable]
    public sealed class UserSettingsData
    {
        public string PlayerName = "Player";
        public float SfxVolume = 0.8f;
        public int QualityLevel = 0; // 0=Low (Galaxy A12), 1=Medium, 2=High
        public int FpsCap = 60;      // 30 or 60
        public float JoystickSensitivity = 1.0f;
        public float ButtonScale = 1.0f;
        public bool VibrationEnabled = true;
        public int VirtualJoystickMode = -1; // -1=Auto (PC off / Mobile on), 0=Off, 1=On

        public bool ResolveShowVirtualJoysticks(bool isMobilePlatform)
        {
            if (VirtualJoystickMode == 0) return false;
            if (VirtualJoystickMode == 1) return true;
            return isMobilePlatform;
        }

        public UserSettingsData CloneNormalized()
        {
            string trimmedName = string.IsNullOrWhiteSpace(PlayerName) ? "Player" : PlayerName.Trim();
            if (trimmedName.Length > 16) trimmedName = trimmedName.Substring(0, 16);

            return new UserSettingsData
            {
                PlayerName = trimmedName,
                SfxVolume = Mathf.Clamp01(SfxVolume),
                QualityLevel = Mathf.Clamp(QualityLevel, 0, 2),
                FpsCap = FpsCap <= 45 ? 30 : 60,
                JoystickSensitivity = Mathf.Clamp(JoystickSensitivity, 0.5f, 2.0f),
                ButtonScale = Mathf.Clamp(ButtonScale, 0.8f, 1.5f),
                VibrationEnabled = VibrationEnabled,
                VirtualJoystickMode = Mathf.Clamp(VirtualJoystickMode, -1, 1)
            };
        }
    }

    public enum PendingArenaLaunchMode
    {
        None = 0,
        SoloWithSixBots = 1,
        HostLanRoom = 2,
        JoinLanDirect = 3
    }

    public static class PendingSceneLaunch
    {
        public static PendingArenaLaunchMode Mode { get; set; } = PendingArenaLaunchMode.None;
        public static string JoinIp { get; set; } = string.Empty;
        public static int JoinPort { get; set; } = 7777;
        public static string JoinRoomId { get; set; } = string.Empty;
        public static string JoinPassword { get; set; } = string.Empty;

        public static void Clear()
        {
            Mode = PendingArenaLaunchMode.None;
            JoinIp = string.Empty;
            JoinPort = 7777;
            JoinRoomId = string.Empty;
            JoinPassword = string.Empty;
        }
    }

    public readonly struct SaveSettingsResult
    {
        public bool Success { get; }
        public UserSettingsData Settings { get; }
        public string ErrorCode { get; }

        private SaveSettingsResult(bool success, UserSettingsData settings, string errorCode)
        {
            Success = success;
            Settings = settings ?? new UserSettingsData();
            ErrorCode = errorCode ?? string.Empty;
        }

        public static SaveSettingsResult Ok(UserSettingsData settings) => new SaveSettingsResult(true, settings, string.Empty);
        public static SaveSettingsResult Fail(string code, UserSettingsData fallback) => new SaveSettingsResult(false, fallback, code);
    }

    public sealed class SaveSettingsService
    {
        public const string ErrorSettingsIoFailed = "ERR_SETTINGS_IO_FAILED";
        public const string DefaultFileName = "settings.json";

        private readonly string _filePath;
        private readonly IGameLogger _logger;

        public string FilePath => _filePath;
        public static UserSettingsData Current { get; private set; } = new UserSettingsData();

        public SaveSettingsService(string filePath = null, IGameLogger logger = null)
        {
            _filePath = string.IsNullOrWhiteSpace(filePath)
                ? Path.Combine(Application.persistentDataPath, DefaultFileName)
                : filePath;
            _logger = logger;
        }

        public SaveSettingsResult Load()
        {
            try
            {
                if (!File.Exists(_filePath))
                {
                    var defaults = new UserSettingsData().CloneNormalized();
                    Current = defaults;
                    return SaveSettingsResult.Ok(defaults);
                }

                string json = File.ReadAllText(_filePath);
                UserSettingsData parsed = JsonUtility.FromJson<UserSettingsData>(json);
                if (parsed == null)
                {
                    throw new IOException("Parsed settings JSON was null.");
                }

                UserSettingsData clean = parsed.CloneNormalized();
                Current = clean;
                return SaveSettingsResult.Ok(clean);
            }
            catch (Exception ex)
            {
                _logger?.Log(Arena.Core.LogLevel.Warning, ErrorSettingsIoFailed, $"Settings load failed ({ex.Message}); using defaults.");
                var fallback = new UserSettingsData().CloneNormalized();
                Current = fallback;
                return SaveSettingsResult.Fail(ErrorSettingsIoFailed, fallback);
            }
        }

        public SaveSettingsResult Save(UserSettingsData data)
        {
            UserSettingsData clean = (data ?? new UserSettingsData()).CloneNormalized();
            Current = clean;
            try
            {
                string dir = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonUtility.ToJson(clean, prettyPrint: true);
                File.WriteAllText(_filePath, json);
                return SaveSettingsResult.Ok(clean);
            }
            catch (Exception ex)
            {
                _logger?.Log(Arena.Core.LogLevel.Warning, ErrorSettingsIoFailed, $"Settings save failed ({ex.Message}).");
                return SaveSettingsResult.Fail(ErrorSettingsIoFailed, clean);
            }
        }

        // Scale only the 3D render target. IMGUI stays at display resolution.
        public static float SceneScale(int level, bool mobile) => level switch
        {
            0 => mobile ? 0.65f : 0.75f,
            1 => mobile ? 0.80f : 0.90f,
            _ => 1f
        };

        public static void ConfigureScenePipeline(UniversalRenderPipelineAsset pipeline, int level, bool mobile)
        {
            if (pipeline == null) return;
            pipeline.renderScale = SceneScale(level, mobile);
            pipeline.supportsHDR = level == 2;
            pipeline.supportsCameraOpaqueTexture = !mobile && level == 2;
            pipeline.supportsCameraDepthTexture = !mobile && level == 2;
        }

        public static void ApplyRuntimeSettings(UserSettingsData settings)
        {
            if (settings == null) return;
            UserSettingsData clean = settings.CloneNormalized();
            Current = clean;
#if !UNITY_EDITOR
            // Both profiles are shipped on desktop. Only High needs the PC renderer's SSAO.
            // Never mutate the serialized project assets while running in the editor.
            bool mobile = Application.isMobilePlatform;
            string profile = mobile || clean.QualityLevel < 2 ? "Mobile" : "PC";
            int index = Array.IndexOf(QualitySettings.names, profile);
            if (index >= 0 && index != QualitySettings.GetQualityLevel())
                QualitySettings.SetQualityLevel(index, true);
            ConfigureScenePipeline(QualitySettings.renderPipeline as UniversalRenderPipelineAsset,
                clean.QualityLevel, mobile);
#endif
            Application.targetFrameRate = clean.FpsCap;
            QualitySettings.vSyncCount = 0;

            // Keep low-end Android profile lightweight: disable dynamic shadows & soft particles on Low.
            if (clean.QualityLevel == 0)
            {
                QualitySettings.shadows = ShadowQuality.Disable;
                QualitySettings.softParticles = false;
            }
            else if (clean.QualityLevel == 1)
            {
                QualitySettings.shadows = ShadowQuality.HardOnly;
                QualitySettings.softParticles = false;
            }
            else
            {
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.softParticles = true;
            }
        }
    }
}
