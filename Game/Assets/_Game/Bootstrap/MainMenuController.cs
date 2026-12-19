using System;
using Arena.Networking;
using Arena.Networking.Unity;
using Arena.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Arena.Bootstrap
{
    public sealed class MainMenuController : MonoBehaviour
    {
        private UserSettingsData _draftSettings;
        private SaveSettingsService _settingsService;
        private bool _showSettings;
        private bool _showQrJoin;
        private string _qrInput = string.Empty;
        private string _qrPasswordInput = string.Empty;
        private string _statusMessage = string.Empty;
        private RoomQrPayload _parsedQr;
        private bool _hasParsedQr;

        private GUIStyle _titleStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _panelStyle;
        private GUIStyle _errStyle;
        private Texture2D _panelBg;

        private void Awake()
        {
            _settingsService = new SaveSettingsService();
            SaveSettingsResult res = _settingsService.Load();
            _draftSettings = res.Settings;
            SaveSettingsService.ApplyRuntimeSettings(_draftSettings);
            if (AudioManager.Instance == null)
            {
                var go = new GameObject("AudioManager");
                go.AddComponent<AudioManager>();
            }
        }

        private void OnDestroy()
        {
            if (_panelBg != null) Destroy(_panelBg);
        }

        private void OnGUI()
        {
            EnsureStyles();
            Rect safe = Screen.safeArea;
            float scale = Mathf.Clamp(Screen.height / 720f, 0.85f, 2.2f);
            float sx = safe.x / scale;
            float sy = (Screen.height - (safe.y + safe.height)) / scale;
            float vw = safe.width / scale;
            float vh = safe.height / scale;

            Matrix4x4 prev = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            try
            {
                GUILayout.BeginArea(new Rect(sx, sy, vw, vh));
                if (_showSettings)
                {
                    DrawSettingsModal(vw, vh);
                }
                else if (_showQrJoin)
                {
                    DrawQrJoinModal(vw, vh);
                }
                else
                {
                    DrawMainMenu(vw, vh);
                }

                GUILayout.EndArea();
            }
            finally
            {
                GUI.matrix = prev;
            }
        }

        private void DrawMainMenu(float vw, float vh)
        {
            float cardW = Mathf.Clamp(vw * 0.56f, 420f, 620f);
            float cardH = Mathf.Clamp(vh * 0.78f, 380f, 520f);
            GUILayout.BeginArea(new Rect((vw - cardW) * 0.5f, (vh - cardH) * 0.5f, cardW, cardH), _panelStyle);
            GUILayout.Space(12f);
            GUILayout.Label("ĐẤU TRƯỜNG TINH THẠCH NGUYÊN TỐ", _titleStyle);
            GUILayout.Label($"Xin chào: {_draftSettings.PlayerName}  |  Đồ họa: {QualityLabel(_draftSettings.QualityLevel)}  |  {_draftSettings.FpsCap} FPS", _labelStyle);
            if (!string.IsNullOrEmpty(_statusMessage))
            {
                GUILayout.Label(_statusMessage, _errStyle);
            }

            GUILayout.Space(16f);
            if (GUILayout.Button("CHƠI ĐƠN (1 NGƯỜI + 6 BOT)", _btnStyle, GUILayout.Height(58f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                PendingSceneLaunch.Mode = PendingArenaLaunchMode.SoloWithSixBots;
                SceneManager.LoadScene(AppBootstrapper.ArenaSceneName);
            }

            GUILayout.Space(8f);
            if (GUILayout.Button("TẠO PHÒNG LAN (HOST + QR)", _btnStyle, GUILayout.Height(54f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                PendingSceneLaunch.Mode = PendingArenaLaunchMode.HostLanRoom;
                SceneManager.LoadScene(AppBootstrapper.ArenaSceneName);
            }

            GUILayout.Space(8f);
            if (GUILayout.Button("THAM GIA LAN / QUÉT QR", _btnStyle, GUILayout.Height(54f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                _statusMessage = string.Empty;
                _showQrJoin = true;
            }

            GUILayout.Space(8f);
            if (GUILayout.Button("CÀI ĐẶT", _btnStyle, GUILayout.Height(50f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                _showSettings = true;
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label("Phiên bản nội bộ v0.6.0 (Module 6A) — Android 60 FPS target", _labelStyle);
            GUILayout.EndArea();
        }

        private void DrawQrJoinModal(float vw, float vh)
        {
            float cardW = Mathf.Clamp(vw * 0.62f, 440f, 640f);
            float cardH = 380f;
            GUILayout.BeginArea(new Rect((vw - cardW) * 0.5f, (vh - cardH) * 0.5f, cardW, cardH), _panelStyle);
            GUILayout.Label("THAM GIA PHÒNG LAN / NHẬP MÃ QR", _titleStyle);
            GUILayout.Label("Dán chuỗi QR (arena-lan://join?...) hoặc mở trình tìm phòng LAN:", _labelStyle);
            _qrInput = GUILayout.TextField(_qrInput, GUILayout.Height(36f));

            if (GUILayout.Button("PHÂN TÍCH MÃ QR", _btnStyle, GUILayout.Height(42f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                RoomQrParseResult parsed = RoomQrPayloadCodec.TryParse(_qrInput, LanNetworkRuntime.ProtocolVersion);
                if (parsed.Success)
                {
                    _parsedQr = parsed.Payload;
                    _hasParsedQr = true;
                    _statusMessage = $"Đã nhận: {_parsedQr.IpAddress}:{_parsedQr.Port}" + (_parsedQr.HasPassword ? " (cần mật khẩu)" : string.Empty);
                }
                else
                {
                    _hasParsedQr = false;
                    _statusMessage = $"Lỗi QR: {parsed.ErrorCode}";
                }
            }

            if (_hasParsedQr)
            {
                if (_parsedQr.HasPassword)
                {
                    GUILayout.Label("Phòng có mật khẩu (QR không chứa mật khẩu):", _labelStyle);
                    _qrPasswordInput = GUILayout.PasswordField(_qrPasswordInput, '*', GUILayout.Height(34f));
                }

                if (GUILayout.Button($"VÀO PHÒNG {_parsedQr.IpAddress}:{_parsedQr.Port}", _btnStyle, GUILayout.Height(44f)))
                {
                    AudioManager.Play(SfxGroup.UiClick);
                    PendingSceneLaunch.Mode = PendingArenaLaunchMode.JoinLanDirect;
                    PendingSceneLaunch.JoinIp = _parsedQr.IpAddress;
                    PendingSceneLaunch.JoinPort = _parsedQr.Port;
                    PendingSceneLaunch.JoinRoomId = _parsedQr.RoomId;
                    PendingSceneLaunch.JoinPassword = _qrPasswordInput;
                    SceneManager.LoadScene(AppBootstrapper.ArenaSceneName);
                }
            }

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                GUILayout.Label(_statusMessage, _errStyle);
            }

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("MỞ DANH SÁCH PHÒNG LAN", _btnStyle, GUILayout.Height(44f)))
            {
                AppBootstrapper.PendingIntent = PendingLaunchIntent.JoinLanMenu;
                AppBootstrapper.PendingJoinIp = string.Empty;
                SceneManager.LoadScene(AppBootstrapper.ArenaSceneName);
            }

            if (GUILayout.Button("QUAY LẠI", _btnStyle, GUILayout.Height(44f)))
            {
                _showQrJoin = false;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawSettingsModal(float vw, float vh)
        {
            float cardW = Mathf.Clamp(vw * 0.60f, 440f, 620f);
            float cardH = 440f;
            GUILayout.BeginArea(new Rect((vw - cardW) * 0.5f, (vh - cardH) * 0.5f, cardW, cardH), _panelStyle);
            GUILayout.Label("CÀI ĐẶT", _titleStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Tên hiển thị:", _labelStyle, GUILayout.Width(160f));
            _draftSettings.PlayerName = GUILayout.TextField(_draftSettings.PlayerName, 16, GUILayout.Height(34f));
            GUILayout.EndHorizontal();

            GUILayout.Label($"Âm lượng SFX: {Mathf.RoundToInt(_draftSettings.SfxVolume * 100f)}%", _labelStyle);
            _draftSettings.SfxVolume = GUILayout.HorizontalSlider(_draftSettings.SfxVolume, 0f, 1f);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Chất lượng đồ họa:", _labelStyle, GUILayout.Width(160f));
            if (GUILayout.Button("Thấp", _btnStyle, GUILayout.Height(34f))) _draftSettings.QualityLevel = 0;
            if (GUILayout.Button("Vừa", _btnStyle, GUILayout.Height(34f))) _draftSettings.QualityLevel = 1;
            if (GUILayout.Button("Cao", _btnStyle, GUILayout.Height(34f))) _draftSettings.QualityLevel = 2;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Giới hạn FPS ({_draftSettings.FpsCap}):", _labelStyle, GUILayout.Width(160f));
            if (GUILayout.Button("30 FPS", _btnStyle, GUILayout.Height(34f))) _draftSettings.FpsCap = 30;
            if (GUILayout.Button("60 FPS", _btnStyle, GUILayout.Height(34f))) _draftSettings.FpsCap = 60;
            GUILayout.EndHorizontal();

            GUILayout.Label($"Độ nhạy Joystick: {_draftSettings.JoystickSensitivity:F2}x", _labelStyle);
            _draftSettings.JoystickSensitivity = GUILayout.HorizontalSlider(_draftSettings.JoystickSensitivity, 0.5f, 2.0f);

            GUILayout.Label($"Cỡ nút cảm ứng: {_draftSettings.ButtonScale:F2}x", _labelStyle);
            _draftSettings.ButtonScale = GUILayout.HorizontalSlider(_draftSettings.ButtonScale, 0.8f, 1.5f);

            _draftSettings.VibrationEnabled = GUILayout.Toggle(_draftSettings.VibrationEnabled, " Bật rung phản hồi");

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("LƯU CÀI ĐẶT", _btnStyle, GUILayout.Height(46f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                SaveSettingsResult res = _settingsService.Save(_draftSettings);
                _draftSettings = res.Settings;
                SaveSettingsService.ApplyRuntimeSettings(_draftSettings);
                _statusMessage = res.Success ? "Đã lưu cài đặt." : $"Lỗi lưu: {res.ErrorCode}";
                _showSettings = false;
            }

            if (GUILayout.Button("HỦY", _btnStyle, GUILayout.Height(46f)))
            {
                _showSettings = false;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private static string QualityLabel(int q) => q == 0 ? "Thấp" : (q == 1 ? "Vừa" : "Cao");

        private void EnsureStyles()
        {
            if (_panelBg == null)
            {
                _panelBg = new Texture2D(1, 1);
                _panelBg.SetPixel(0, 0, new Color(0.08f, 0.12f, 0.14f, 0.90f));
                _panelBg.Apply();
            }

            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _titleStyle.normal.textColor = new Color(0.98f, 0.88f, 0.42f, 1f);
                _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleLeft, wordWrap = true };
                _labelStyle.normal.textColor = Color.white;
                _errStyle = new GUIStyle(_labelStyle);
                _errStyle.normal.textColor = new Color(1f, 0.48f, 0.40f, 1f);
                _btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 17, fontStyle = FontStyle.Bold };
                _panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(20, 20, 16, 16) };
                _panelStyle.normal.background = _panelBg;
            }
        }
    }
}
