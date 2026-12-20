using System;
using Arena.Networking;
using Arena.Networking.Unity;
using Arena.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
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
        private CameraQrScannerGate _cameraGate;
        private WebCamTexture _webcam;
        private Color32[] _webcamPixelBuffer;
        private byte[] _webcamLumaBuffer;
        private float _nextCameraDecodeTime;

        private sealed class UnityCameraPermissionProvider : ICameraPermissionProvider
        {
            public bool HasCameraPermission()
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera);
#else
                return true;
#endif
            }

            public bool HasCameraDevice() => WebCamTexture.devices != null && WebCamTexture.devices.Length > 0;

            public void RequestCameraPermission()
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera);
#endif
            }
        }

        private GUIStyle _titleStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _panelStyle;
        private GUIStyle _errStyle;
        private Texture2D _panelBg;

        private void Awake()
        {
            _cameraGate = new CameraQrScannerGate(new UnityCameraPermissionProvider());
            _settingsService = new SaveSettingsService();
            SaveSettingsResult res = _settingsService.Load();
            _draftSettings = res.Settings;
            SaveSettingsService.ApplyRuntimeSettings(_draftSettings);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-openSettings", StringComparison.OrdinalIgnoreCase))
                {
                    _showSettings = true;
                    break;
                }
            }
#endif
            if (AudioManager.Instance == null)
            {
                var go = new GameObject("AudioManager");
                go.AddComponent<AudioManager>();
            }
        }

        private void OnDisable()
        {
            StopCameraScan();
        }

        private void OnDestroy()
        {
            StopCameraScan();
            if (_panelBg != null) Destroy(_panelBg);
        }

        private void StartCameraScan()
        {
            if (_cameraGate == null)
            {
                _cameraGate = new CameraQrScannerGate(new UnityCameraPermissionProvider());
            }

            if (!_cameraGate.TryBeginScan(out string err))
            {
                StopCameraScan();
                _statusMessage = $"Không thể mở camera ({err}). Hãy dán mã QR hoặc mở Danh sách phòng LAN.";
                return;
            }

            WebCamDevice[] devices = WebCamTexture.devices;
            string deviceName = devices[0].name;
            for (int i = 0; i < devices.Length; i++)
            {
                if (!devices[i].isFrontFacing)
                {
                    deviceName = devices[i].name;
                    break;
                }
            }

            StopCameraScan();
            _webcam = new WebCamTexture(deviceName, 640, 480, 15);
            _webcam.Play();
            _cameraGate.TryBeginScan(out _);
            _nextCameraDecodeTime = Time.unscaledTime + 0.25f;
            _statusMessage = "Đang quét QR bằng camera...";
        }

        private void StopCameraScan()
        {
            _cameraGate?.StopScan();
            if (_webcam != null)
            {
                if (_webcam.isPlaying) _webcam.Stop();
                Destroy(_webcam);
                _webcam = null;
            }
        }

        private void StepCameraQrDecode()
        {
            if (_webcam == null || !_webcam.isPlaying || _cameraGate == null || !_cameraGate.IsScanning)
            {
                return;
            }

            if (Time.unscaledTime < _nextCameraDecodeTime || _webcam.width < 32 || _webcam.height < 32)
            {
                return;
            }

            _nextCameraDecodeTime = Time.unscaledTime + 0.20f;
            int w = _webcam.width;
            int h = _webcam.height;
            int count = w * h;
            if (_webcamPixelBuffer == null || _webcamPixelBuffer.Length != count)
            {
                _webcamPixelBuffer = new Color32[count];
                _webcamLumaBuffer = new byte[count];
            }

            _webcam.GetPixels32(_webcamPixelBuffer);
            for (int i = 0; i < count; i++)
            {
                Color32 p = _webcamPixelBuffer[i];
                _webcamLumaBuffer[i] = QrMatrixDecoder.RgbToLuma(p.r, p.g, p.b);
            }

            if (_cameraGate.ProcessGrayscaleFrame(_webcamLumaBuffer, w, h, LanNetworkRuntime.ProtocolVersion, out RoomQrParseResult parsed))
            {
                _parsedQr = parsed.Payload;
                _hasParsedQr = true;
                _qrInput = RoomQrPayloadCodec.Encode(_parsedQr);
                _statusMessage = $"Quét QR thành công: {_parsedQr.IpAddress}:{_parsedQr.Port}" + (_parsedQr.HasPassword ? " (cần mật khẩu)" : string.Empty);
                StopCameraScan();
            }
        }

        private void Update()
        {
            StepCameraQrDecode();
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (_showSettings)
                {
                    _showSettings = false;
                }
                else if (_showQrJoin)
                {
                    _showQrJoin = false;
                }
            }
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
                if (_showSettings)
                {
                    DrawSettingsModal(sx, sy, vw, vh);
                }
                else if (_showQrJoin)
                {
                    DrawQrJoinModal(sx, sy, vw, vh);
                }
                else
                {
                    DrawMainMenu(sx, sy, vw, vh);
                }
            }
            finally
            {
                GUI.matrix = prev;
            }
        }

        private void DrawMainMenu(float sx, float sy, float vw, float vh)
        {
            float cardW = Mathf.Clamp(vw * 0.56f, 420f, 620f);
            float cardH = Mathf.Clamp(vh * 0.84f, 420f, 560f);
            GUILayout.BeginArea(new Rect(sx + (vw - cardW) * 0.5f, sy + (vh - cardH) * 0.5f, cardW, cardH), _panelStyle);
            GUILayout.Space(12f);
            GUILayout.Label("ĐẤU TRƯỜNG TINH THẠCH NGUYÊN TỐ", _titleStyle);
            GUILayout.Label($"Xin chào: {_draftSettings.PlayerName}  |  Đồ họa: {QualityLabel(_draftSettings.QualityLevel)}  |  {_draftSettings.FpsCap} FPS", _labelStyle);
            if (!string.IsNullOrEmpty(_statusMessage))
            {
                GUILayout.Label(_statusMessage, _errStyle);
            }

            GUILayout.Space(14f);
            if (GUILayout.Button("CHƠI ĐƠN (1 NGƯỜI + 6 BOT)", _btnStyle, GUILayout.Height(56f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                PendingSceneLaunch.Mode = PendingArenaLaunchMode.SoloWithSixBots;
                SceneManager.LoadScene(AppBootstrapper.ArenaSceneName);
            }

            GUILayout.Space(8f);
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.20f, 0.78f, 0.56f, 1f);
            if (GUILayout.Button("TẠO PHÒNG LAN (CHỦ PHÒNG + QR)", _btnStyle, GUILayout.Height(52f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                PendingSceneLaunch.Mode = PendingArenaLaunchMode.HostLanRoom;
                SceneManager.LoadScene(AppBootstrapper.ArenaSceneName);
            }

            GUILayout.Space(8f);
            GUI.backgroundColor = new Color(0.24f, 0.62f, 0.92f, 1f);
            if (GUILayout.Button("THAM GIA PHÒNG LAN / QUÉT & DÁN QR", _btnStyle, GUILayout.Height(52f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                _statusMessage = string.Empty;
                _showQrJoin = true;
            }

            GUILayout.Space(8f);
            GUI.backgroundColor = new Color(0.45f, 0.50f, 0.64f, 1f);
            if (GUILayout.Button("CÀI ĐẶT", _btnStyle, GUILayout.Height(46f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                _showSettings = true;
            }

            GUILayout.Space(8f);
            GUI.backgroundColor = new Color(0.72f, 0.24f, 0.30f, 1f);
            if (GUILayout.Button("THOÁT GAME", _btnStyle, GUILayout.Height(42f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                Application.Quit();
            }
            GUI.backgroundColor = prevBg;

            GUILayout.FlexibleSpace();
            GUILayout.Label("Đấu Trường Tinh Thạch Nguyên Tố — v1.0.0-rc1+ux", _labelStyle);
            GUILayout.EndArea();
        }

        private void DrawQrJoinModal(float sx, float sy, float vw, float vh)
        {
            float cardW = Mathf.Clamp(vw * 0.64f, 440f, 660f);
            float cardH = 440f;
            GUILayout.BeginArea(new Rect(sx + (vw - cardW) * 0.5f, sy + (vh - cardH) * 0.5f, cardW, cardH), _panelStyle);
            GUILayout.Label("THAM GIA PHÒNG LAN / QUÉT & DÁN MÃ QR", _titleStyle);
            GUILayout.BeginHorizontal();
            if (_webcam != null && _webcam.isPlaying)
            {
                if (GUILayout.Button("TẮT CAMERA QUÉT QR", _btnStyle, GUILayout.Height(38f)))
                {
                    AudioManager.Play(SfxGroup.UiClick);
                    StopCameraScan();
                }
            }
            else if (GUILayout.Button("QUÉT QR BẰNG CAMERA", _btnStyle, GUILayout.Height(38f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                StartCameraScan();
            }
            GUILayout.EndHorizontal();

            if (_webcam != null && _webcam.isPlaying)
            {
                Rect previewRect = GUILayoutUtility.GetRect(cardW - 40f, 120f);
                GUI.DrawTexture(previewRect, _webcam, ScaleMode.ScaleToFit);
            }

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
                PendingSceneLaunch.Clear();
                AppBootstrapper.PendingIntent = PendingLaunchIntent.JoinLanMenu;
                AppBootstrapper.PendingJoinIp = string.Empty;
                SceneManager.LoadScene(AppBootstrapper.ArenaSceneName);
            }

            if (GUILayout.Button("QUAY LẠI", _btnStyle, GUILayout.Height(44f)))
            {
                StopCameraScan();
                _showQrJoin = false;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawSettingsModal(float sx, float sy, float vw, float vh)
        {
            float cardW = Mathf.Clamp(vw * 0.62f, 480f, 660f);
            float cardH = Mathf.Min(vh - 48f, 490f);
            GUILayout.BeginArea(new Rect(sx + (vw - cardW) * 0.5f, sy + (vh - cardH) * 0.5f, cardW, cardH), _panelStyle);
            GUILayout.Label("CÀI ĐẶT", _titleStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Tên hiển thị:", _labelStyle, GUILayout.Width(170f));
            _draftSettings.PlayerName = GUILayout.TextField(_draftSettings.PlayerName, 16, GUILayout.Height(34f));
            GUILayout.EndHorizontal();

            GUILayout.Label($"Âm lượng SFX: {Mathf.RoundToInt(_draftSettings.SfxVolume * 100f)}%", _labelStyle);
            _draftSettings.SfxVolume = GUILayout.HorizontalSlider(_draftSettings.SfxVolume, 0f, 1f);

            Color prevBg = GUI.backgroundColor;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Chất lượng đồ họa:", _labelStyle, GUILayout.Width(170f));
            GUI.backgroundColor = _draftSettings.QualityLevel == 0 ? new Color(0.20f, 0.78f, 0.52f, 1f) : prevBg;
            if (GUILayout.Button("Thấp", _btnStyle, GUILayout.Height(34f))) _draftSettings.QualityLevel = 0;
            GUI.backgroundColor = _draftSettings.QualityLevel == 1 ? new Color(0.20f, 0.78f, 0.52f, 1f) : prevBg;
            if (GUILayout.Button("Vừa", _btnStyle, GUILayout.Height(34f))) _draftSettings.QualityLevel = 1;
            GUI.backgroundColor = _draftSettings.QualityLevel == 2 ? new Color(0.20f, 0.78f, 0.52f, 1f) : prevBg;
            if (GUILayout.Button("Cao", _btnStyle, GUILayout.Height(34f))) _draftSettings.QualityLevel = 2;
            GUI.backgroundColor = prevBg;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Giới hạn FPS ({_draftSettings.FpsCap}):", _labelStyle, GUILayout.Width(170f));
            GUI.backgroundColor = _draftSettings.FpsCap == 30 ? new Color(0.20f, 0.78f, 0.52f, 1f) : prevBg;
            if (GUILayout.Button("30 FPS", _btnStyle, GUILayout.Height(34f))) _draftSettings.FpsCap = 30;
            GUI.backgroundColor = _draftSettings.FpsCap == 60 ? new Color(0.20f, 0.78f, 0.52f, 1f) : prevBg;
            if (GUILayout.Button("60 FPS", _btnStyle, GUILayout.Height(34f))) _draftSettings.FpsCap = 60;
            GUI.backgroundColor = prevBg;
            GUILayout.EndHorizontal();

            GUILayout.Label($"Độ nhạy Joystick: {_draftSettings.JoystickSensitivity:F2}x", _labelStyle);
            _draftSettings.JoystickSensitivity = GUILayout.HorizontalSlider(_draftSettings.JoystickSensitivity, 0.5f, 2.0f);

            GUILayout.Label($"Cỡ nút cảm ứng: {_draftSettings.ButtonScale:F2}x", _labelStyle);
            _draftSettings.ButtonScale = GUILayout.HorizontalSlider(_draftSettings.ButtonScale, 0.8f, 1.5f);

            _draftSettings.VibrationEnabled = GUILayout.Toggle(_draftSettings.VibrationEnabled, " Bật rung phản hồi");

            GUILayout.BeginHorizontal();
            GUILayout.Label("Joystick ảo:", _labelStyle, GUILayout.Width(170f));
            GUI.backgroundColor = _draftSettings.VirtualJoystickMode < 0 ? new Color(0.20f, 0.78f, 0.52f, 1f) : prevBg;
            if (GUILayout.Button("Tự động", _btnStyle, GUILayout.Height(34f))) _draftSettings.VirtualJoystickMode = -1;
            GUI.backgroundColor = _draftSettings.VirtualJoystickMode == 1 ? new Color(0.20f, 0.78f, 0.52f, 1f) : prevBg;
            if (GUILayout.Button("Hiện", _btnStyle, GUILayout.Height(34f))) _draftSettings.VirtualJoystickMode = 1;
            GUI.backgroundColor = _draftSettings.VirtualJoystickMode == 0 ? new Color(0.20f, 0.78f, 0.52f, 1f) : prevBg;
            if (GUILayout.Button("Ẩn", _btnStyle, GUILayout.Height(34f))) _draftSettings.VirtualJoystickMode = 0;
            GUI.backgroundColor = prevBg;
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("LƯU CÀI ĐẶT", _btnStyle, GUILayout.Height(46f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                SaveSettingsResult res = _settingsService.Save(_draftSettings);
                _draftSettings = res.Settings;
                SaveSettingsService.ApplyRuntimeSettings(_draftSettings);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-openSettings", StringComparison.OrdinalIgnoreCase))
                {
                    _showSettings = true;
                    break;
                }
            }
#endif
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
