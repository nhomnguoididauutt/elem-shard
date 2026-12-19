using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Unity;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using InputTouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Arena.Networking.Unity
{
    public sealed class TestArenaController : MonoBehaviour
    {
        private const string UrpUnlitShaderName = "Universal Render Pipeline/Unlit";
        private const float VirtualReferenceHeight = 720f;
        private const float LocalIpRefreshSeconds = 3.0f;

        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorShaderId = Shader.PropertyToID("_Color");

        private static readonly Color[] SlotColors =
        {
            new Color(0.20f, 0.72f, 0.95f),
            new Color(0.95f, 0.35f, 0.30f),
            new Color(0.30f, 0.85f, 0.45f),
            new Color(0.98f, 0.76f, 0.20f),
            new Color(0.70f, 0.42f, 0.96f),
            new Color(0.98f, 0.50f, 0.16f),
            new Color(0.95f, 0.40f, 0.72f)
        };

        [SerializeField] private GameConfigAsset _gameConfigAsset;
        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private UnityTransport _transport;
        [SerializeField] private LanNetworkRuntime _runtime;
        [SerializeField] private Material _floorMaterial;
        [SerializeField] private Material _avatarMaterial;

        private readonly Dictionary<PlayerId, GameObject> _avatars = new Dictionary<PlayerId, GameObject>();
        private readonly HashSet<PlayerId> _seenInSnapshot = new HashSet<PlayerId>();
        private readonly List<PlayerId> _avatarsToRemove = new List<PlayerId>();

        private PlayerId _localPlayerId;
        private GameConfig _config;
        private string _displayName = "Player";
        private string _roomName = "LAN Test Room";
        private string _ipInput = string.Empty;
        private string _portInput = "7777";
        private string _passwordInput = string.Empty;
        private string _selectedRoomId = string.Empty;
        private string _localLanIp = "Unavailable";
        private string _uiValidationError = string.Empty;
        private LanPermissionStatus _permissionStatus = LanPermissionStatus.Pending;
        private int _androidSdkInt;

        private GameObject _floorObject;
        private Material _runtimeFloorFallbackMaterial;
        private Material _runtimeAvatarFallbackMaterial;
        private MaterialPropertyBlock _avatarPropertyBlock;

        private int _touchFingerId = -1;
        private Vector2 _touchOriginScreen;
        private Vector2 _touchCurrentScreen;
        private Vector2 _touchVector;
        private Vector2 _roomsScrollPos;

        private float _fpsTimer;
        private int _fpsFrames;
        private int _currentFps;
        private float _ipRefreshTimer;

        private bool _stylesInitialized;
        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _errorStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _roomButtonStyle;
        private GUIStyle _textFieldStyle;
        private GUIStyle _joystickPadStyle;
        private GUIStyle _joystickKnobStyle;

        private void Awake()
        {
            _config = _gameConfigAsset != null ? _gameConfigAsset.ToConfig() : GameConfig.CreateDefault();
            _localPlayerId = PlayerId.NewId();
            _displayName = $"P_{_localPlayerId.ToString().Substring(0, 4)}";
            _ipInput = LanNetworkAddressHelper.GetDefaultClientIp(Application.isMobilePlatform);
            _localLanIp = LanNetworkAddressHelper.GetPrimaryLanIpv4();
            _androidSdkInt = AndroidLanPermissionHelper.GetAndroidSdkInt();
            _avatarPropertyBlock = new MaterialPropertyBlock();

            if (_networkManager == null)
            {
                _networkManager = GetComponent<NetworkManager>();
            }

            if (_transport == null)
            {
                _transport = GetComponent<UnityTransport>();
            }

            if (_runtime == null)
            {
                _runtime = GetComponent<LanNetworkRuntime>();
            }

            if (_networkManager != null && _transport != null && _runtime != null)
            {
                _runtime.Initialize(_networkManager, _transport, _config);
                _runtime.SnapshotUpdated += HandleSnapshotUpdated;
            }

            BuildFlatFloor();
            _permissionStatus = AndroidLanPermissionHelper.CheckStatus();
            if (_permissionStatus != LanPermissionStatus.Granted)
            {
                RequestLanPermission();
            }
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void OnDisable()
        {
            ResetTouchState();
            EnhancedTouchSupport.Disable();
        }

        private void Start()
        {
            if (_runtime != null)
            {
                EnsureDiscoveryStartedIfPermitted();
                ApplyCommandLineArgsIfPresent();
            }
        }

        private void Update()
        {
            UpdateFps();
            UpdateLocalIpPeriodically();

            if (_runtime != null && _runtime.Role == LanRuntimeRole.None && _permissionStatus == LanPermissionStatus.Granted)
            {
                EnsureDiscoveryStartedIfPermitted();
            }

            UpdateMovementInput();
            UpdateAvatarTransforms();
        }

        private void OnDestroy()
        {
            if (_runtime != null)
            {
                _runtime.SnapshotUpdated -= HandleSnapshotUpdated;
            }

            ClearAvatars();

            if (_runtimeFloorFallbackMaterial != null)
            {
                Destroy(_runtimeFloorFallbackMaterial);
                _runtimeFloorFallbackMaterial = null;
            }

            if (_runtimeAvatarFallbackMaterial != null)
            {
                Destroy(_runtimeAvatarFallbackMaterial);
                _runtimeAvatarFallbackMaterial = null;
            }
        }

        private void OnGUI()
        {
            EnsureGuiStyles();

            float scale = Mathf.Clamp(Screen.height / VirtualReferenceHeight, 0.85f, 2.2f);
            float virtualWidth = Screen.width / scale;
            float virtualHeight = Screen.height / scale;

            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            try
            {
                if (_runtime == null || _runtime.Role == LanRuntimeRole.None)
                {
                    DrawLobbyUi(virtualWidth, virtualHeight);
                }
                else
                {
                    DrawActiveHudUi(virtualWidth, virtualHeight, scale);
                }
            }
            finally
            {
                GUI.matrix = previousMatrix;
            }
        }

        private void DrawLobbyUi(float virtualWidth, float virtualHeight)
        {
            const float margin = 16f;
            float gap = 14f;
            float leftWidth = Mathf.Clamp(virtualWidth * 0.50f, 360f, 560f);
            float rightX = margin + leftWidth + gap;
            float rightWidth = Mathf.Max(260f, virtualWidth - rightX - margin);
            float panelHeight = Mathf.Max(300f, virtualHeight - margin * 2f);

            GUILayout.BeginArea(new Rect(margin, margin, leftWidth, panelHeight), _panelStyle);
            GUILayout.Label($"TestArena LAN  |  FPS: {_currentFps}  |  Ping: 0 ms", _titleStyle);
            GUILayout.Label($"My IP: {_localLanIp}  |  ID: {_localPlayerId.ToString().Substring(0, 8)}", _labelStyle);
            GUILayout.Label(FormatPermissionSummary(), _labelStyle);

            if (_permissionStatus != LanPermissionStatus.Granted)
            {
                if (GUILayout.Button("Retry LAN Permission", _buttonStyle, GUILayout.Height(46f)))
                {
                    RequestLanPermission();
                }
            }

            string statusText = _runtime != null ? _runtime.LastStatusMessage : "No Runtime";
            GUILayout.Label($"Status: {statusText}", _labelStyle);
            if (!string.IsNullOrEmpty(_uiValidationError))
            {
                GUILayout.Label($"Error: {_uiValidationError}", _errorStyle);
            }
            else if (_runtime != null && !string.IsNullOrEmpty(_runtime.LastErrorCode))
            {
                GUILayout.Label($"Error: {_runtime.LastErrorCode}", _errorStyle);
            }

            GUILayout.Space(8f);
            DrawLabeledField("Name", ref _displayName, 92f);
            DrawLabeledField("Room", ref _roomName, 92f);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Host IP", _labelStyle, GUILayout.Width(92f));
            _ipInput = GUILayout.TextField(_ipInput, _textFieldStyle, GUILayout.MinWidth(150f), GUILayout.Height(40f));
            GUILayout.Label("Port", _labelStyle, GUILayout.Width(52f));
            _portInput = GUILayout.TextField(_portInput, _textFieldStyle, GUILayout.Width(88f), GUILayout.Height(40f));
            GUILayout.EndHorizontal();

            if (string.IsNullOrEmpty(_ipInput) && Application.isMobilePlatform)
            {
                GUILayout.Label("Tap a discovered room on the right, or enter Host IPv4.", _labelStyle);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Pass", _labelStyle, GUILayout.Width(92f));
            _passwordInput = GUILayout.PasswordField(_passwordInput, '*', _textFieldStyle, GUILayout.Height(40f));
            GUILayout.EndHorizontal();

            GUILayout.Space(10f);
            int parsedPort = ParsePortOrDefault();

            GUILayout.BeginHorizontal();
            if (_runtime != null && GUILayout.Button("HOST ROOM", _buttonStyle, GUILayout.Height(54f)))
            {
                _uiValidationError = string.Empty;
                _runtime.StartHost(_localPlayerId, _displayName, _roomName, _config.MaxRoomPlayers, _passwordInput, (ushort)parsedPort);
                _localLanIp = !string.IsNullOrEmpty(_runtime.HostLanIpAddress) ? _runtime.HostLanIpAddress : _localLanIp;
            }

            if (_runtime != null && GUILayout.Button("JOIN BY IP", _buttonStyle, GUILayout.Height(54f)))
            {
                TryJoinEndpoint(_ipInput, parsedPort, _selectedRoomId, requirePasswordPrompt: false);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(rightX, margin, rightWidth, panelHeight), _panelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Discovered LAN Rooms", _titleStyle);
            if (GUILayout.Button("Refresh", _buttonStyle, GUILayout.Width(118f), GUILayout.Height(42f)))
            {
                _localLanIp = LanNetworkAddressHelper.GetPrimaryLanIpv4();
                _uiValidationError = string.Empty;
                if (_permissionStatus != LanPermissionStatus.Granted)
                {
                    RequestLanPermission();
                }
                else
                {
                    _runtime?.StartDiscoveryListener();
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            _roomsScrollPos = GUILayout.BeginScrollView(_roomsScrollPos);
            if (_runtime != null && _runtime.RoomRegistry != null && _runtime.RoomRegistry.Rooms.Count > 0)
            {
                for (int i = 0; i < _runtime.RoomRegistry.Rooms.Count; i++)
                {
                    DiscoveredRoomEntry entry = _runtime.RoomRegistry.Rooms[i];
                    string lockTag = entry.Info.HasPassword ? " [LOCK]" : string.Empty;
                    string label = $"{entry.Info.RoomName}{lockTag}  ({entry.Info.CurrentCount}/{entry.Info.MaxPlayers})\n{entry.HostIp}:{entry.Info.GamePort}  -  Tap to Join";
                    if (GUILayout.Button(label, _roomButtonStyle, GUILayout.Height(66f)))
                    {
                        _ipInput = entry.HostIp;
                        _portInput = entry.Info.GamePort.ToString();
                        _selectedRoomId = entry.Info.RoomId;
                        if (entry.Info.HasPassword && string.IsNullOrEmpty(_passwordInput))
                        {
                            _uiValidationError = "Room requires password. Enter Pass and tap JOIN BY IP.";
                        }
                        else
                        {
                            TryJoinEndpoint(entry.HostIp, entry.Info.GamePort, entry.Info.RoomId, requirePasswordPrompt: true);
                        }
                    }

                    GUILayout.Space(6f);
                }
            }
            else
            {
                string emptyMessage = _permissionStatus == LanPermissionStatus.Granted
                    ? "Scanning Wi-Fi / LAN for rooms...\nEnsure Host & Client are on the same network."
                    : "Waiting for LAN permission before scanning.";
                GUILayout.Label(emptyMessage, _labelStyle);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawActiveHudUi(float virtualWidth, float virtualHeight, float scale)
        {
            const float margin = 14f;
            float leftHudWidth = Mathf.Clamp(virtualWidth * 0.44f, 320f, 520f);
            float rightHudWidth = Mathf.Clamp(virtualWidth * 0.34f, 270f, 400f);

            GUILayout.BeginArea(new Rect(margin, margin, leftHudWidth, 168f), _panelStyle);
            ulong pingMs = _runtime != null ? _runtime.PingMs : 0ul;
            GUILayout.Label($"FPS: {_currentFps}  |  Ping: {pingMs} ms  |  Role: {_runtime.Role}", _titleStyle);

            string networkAddressText = _runtime.Role == LanRuntimeRole.Host
                ? $"Host IP: {_runtime.HostLanIpAddress}:{_runtime.ActiveGamePort}"
                : $"Target: {_runtime.ActiveEndpointDisplay}  |  My IP: {_localLanIp}";
            GUILayout.Label(networkAddressText, _labelStyle);
            GUILayout.Label($"Status: {_runtime.LastStatusMessage}", _labelStyle);
            if (!string.IsNullOrEmpty(_runtime.LastErrorCode))
            {
                GUILayout.Label($"Error: {_runtime.LastErrorCode}", _errorStyle);
            }
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(virtualWidth - rightHudWidth - margin, margin, rightHudWidth, Mathf.Min(virtualHeight - margin * 2f, 340f)), _panelStyle);
            GUILayout.BeginHorizontal();
            if (_runtime.Role == LanRuntimeRole.Client && GUILayout.Button("Reconnect", _buttonStyle, GUILayout.Height(44f)))
            {
                _runtime.SimulateNetworkDisconnect();
            }

            if (GUILayout.Button("LEAVE / STOP", _buttonStyle, GUILayout.Height(44f)))
            {
                ResetTouchState();
                _runtime.StopSession();
                ClearAvatars();
                EnsureDiscoveryStartedIfPermitted();
            }
            GUILayout.EndHorizontal();

            if (_runtime.HasSnapshot)
            {
                GUILayout.Space(6f);
                RoomSnapshotMessage snap = _runtime.LatestSnapshot;
                GUILayout.Label($"{snap.RoomName} ({snap.Slots.Count}/{snap.MaxPlayers}) [{snap.State}]", _titleStyle);
                for (int i = 0; i < snap.Slots.Count; i++)
                {
                    SyncedSlotState s = snap.Slots[i];
                    GUILayout.Label($"[{s.SlotIndex}] {s.DisplayName} ({s.PlayerId.ToString().Substring(0, 6)}) - {s.ConnectionState}", _labelStyle);
                }
            }
            GUILayout.EndArea();

            DrawLeftTouchJoystick(virtualHeight, scale);
        }

        private void DrawLeftTouchJoystick(float virtualHeight, float scale)
        {
            const float outerSize = 180f;
            const float knobSize = 72f;
            const float margin = 28f;

            Vector2 defaultCenter = new Vector2(margin + outerSize * 0.5f, virtualHeight - margin - outerSize * 0.5f);
            Vector2 center = defaultCenter;
            if (_touchFingerId != -1)
            {
                float guiX = _touchOriginScreen.x / scale;
                float guiY = (Screen.height - _touchOriginScreen.y) / scale;
                center = new Vector2(
                    Mathf.Clamp(guiX, outerSize * 0.5f + 8f, Screen.width / scale * 0.45f),
                    Mathf.Clamp(guiY, outerSize * 0.5f + 190f, virtualHeight - outerSize * 0.5f - 8f)
                );
            }

            var outerRect = new Rect(center.x - outerSize * 0.5f, center.y - outerSize * 0.5f, outerSize, outerSize);
            GUI.Box(outerRect, _touchFingerId == -1 ? "MOVE\n(Drag)" : string.Empty, _joystickPadStyle);

            Vector2 knobOffset = new Vector2(_touchVector.x, -_touchVector.y) * (outerSize * 0.30f);
            var knobRect = new Rect(
                center.x + knobOffset.x - knobSize * 0.5f,
                center.y + knobOffset.y - knobSize * 0.5f,
                knobSize,
                knobSize
            );
            GUI.Box(knobRect, string.Empty, _joystickKnobStyle);
        }

        private void DrawLabeledField(string label, ref string value, float labelWidth)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle, GUILayout.Width(labelWidth));
            value = GUILayout.TextField(value, _textFieldStyle, GUILayout.Height(40f));
            GUILayout.EndHorizontal();
        }

        private bool TryJoinEndpoint(string ipText, int port, string roomId, bool requirePasswordPrompt)
        {
            if (_runtime == null)
            {
                return false;
            }

            if (!LanConnectionEndpoint.TryParse(ipText, port, out LanConnectionEndpoint endpoint))
            {
                _uiValidationError = $"Invalid IPv4/Port ({ipText}:{port}).";
                return false;
            }

            _uiValidationError = string.Empty;
            if (!requirePasswordPrompt)
            {
                _selectedRoomId = roomId ?? string.Empty;
            }

            return _runtime.StartClient(_localPlayerId, _displayName, endpoint, roomId, _passwordInput);
        }

        private int ParsePortOrDefault()
        {
            return int.TryParse(_portInput, out int parsedPort)
                ? parsedPort
                : LanTransportConfigurator.DefaultGamePort;
        }

        private string FormatPermissionSummary()
        {
            string apiLabel = _androidSdkInt > 0 ? $" (API {_androidSdkInt})" : string.Empty;
            return $"LAN Perm: {_permissionStatus}{apiLabel}";
        }

        private void RequestLanPermission()
        {
            AndroidLanPermissionHelper.RequestIfNeeded(status =>
            {
                _permissionStatus = status;
                if (status == LanPermissionStatus.Granted)
                {
                    EnsureDiscoveryStartedIfPermitted();
                }
            });
        }

        private void EnsureDiscoveryStartedIfPermitted()
        {
            if (_runtime == null || _runtime.Role != LanRuntimeRole.None || _permissionStatus != LanPermissionStatus.Granted)
            {
                return;
            }

            if (!_runtime.IsDiscoveryListening)
            {
                _runtime.StartDiscoveryListener();
            }
        }

        private void UpdateMovementInput()
        {
            if (_runtime == null || _runtime.Role == LanRuntimeRole.None)
            {
                ResetTouchState();
                return;
            }

            Vector2 move = Vector2.zero;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
            }

            ReadLeftTouchJoystick(ref move);
            if (move.sqrMagnitude > 1f)
            {
                move.Normalize();
            }

            _runtime.SetMoveInput(move.x, move.y);
        }

        private void ReadLeftTouchJoystick(ref Vector2 move)
        {
            var touches = EnhancedTouch.activeTouches;
            bool trackedStillActive = false;
            float maxRadiusPx = Mathf.Max(55f, Screen.height * 0.11f);

            for (int i = 0; i < touches.Count; i++)
            {
                EnhancedTouch touch = touches[i];
                if (_touchFingerId == -1 &&
                    touch.phase == InputTouchPhase.Began &&
                    touch.screenPosition.x <= Screen.width * 0.45f &&
                    touch.screenPosition.y <= Screen.height * 0.60f)
                {
                    _touchFingerId = touch.touchId;
                    _touchOriginScreen = touch.screenPosition;
                    _touchCurrentScreen = touch.screenPosition;
                    _touchVector = Vector2.zero;
                    trackedStillActive = true;
                }
                else if (touch.touchId == _touchFingerId)
                {
                    if (touch.phase == InputTouchPhase.Ended || touch.phase == InputTouchPhase.Canceled)
                    {
                        ResetTouchState();
                        return;
                    }

                    _touchCurrentScreen = touch.screenPosition;
                    Vector2 delta = _touchCurrentScreen - _touchOriginScreen;
                    _touchVector = Vector2.ClampMagnitude(delta / maxRadiusPx, 1f);
                    trackedStillActive = true;
                }
            }

            if (_touchFingerId != -1 && !trackedStillActive)
            {
                ResetTouchState();
            }

            if (_touchFingerId != -1)
            {
                move = _touchVector;
            }
        }

        private void ResetTouchState()
        {
            _touchFingerId = -1;
            _touchVector = Vector2.zero;
        }

        private void HandleSnapshotUpdated(RoomSnapshotMessage snapshot)
        {
            _seenInSnapshot.Clear();
            for (int i = 0; i < snapshot.Slots.Count; i++)
            {
                SyncedSlotState slot = snapshot.Slots[i];
                _seenInSnapshot.Add(slot.PlayerId);
                GameObject avatar = GetOrCreateAvatar(slot);
                avatar.transform.position = new Vector3(slot.PosX, 0.5f, slot.PosZ);
            }

            _avatarsToRemove.Clear();
            foreach (var kv in _avatars)
            {
                if (!_seenInSnapshot.Contains(kv.Key))
                {
                    _avatarsToRemove.Add(kv.Key);
                }
            }

            for (int i = 0; i < _avatarsToRemove.Count; i++)
            {
                PlayerId id = _avatarsToRemove[i];
                if (_avatars.TryGetValue(id, out GameObject avatar) && avatar != null)
                {
                    Destroy(avatar);
                }

                _avatars.Remove(id);
            }
        }

        private GameObject GetOrCreateAvatar(SyncedSlotState slot)
        {
            if (_avatars.TryGetValue(slot.PlayerId, out GameObject existing))
            {
                return existing;
            }

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = $"Avatar_{slot.SlotIndex}_{slot.DisplayName}";
            cube.transform.localScale = Vector3.one;

            Collider collider = cube.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }

            Renderer renderer = cube.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = ResolveAvatarMaterial();
                Color slotColor = SlotColors[Math.Abs(slot.SlotIndex) % SlotColors.Length];
                _avatarPropertyBlock.Clear();
                _avatarPropertyBlock.SetColor(BaseColorShaderId, slotColor);
                _avatarPropertyBlock.SetColor(LegacyColorShaderId, slotColor);
                renderer.SetPropertyBlock(_avatarPropertyBlock);
            }

            _avatars[slot.PlayerId] = cube;
            return cube;
        }

        private void BuildFlatFloor()
        {
            _floorObject = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _floorObject.name = "TestArenaFloor";
            _floorObject.transform.position = Vector3.zero;
            _floorObject.transform.localScale = new Vector3(_config.ArenaWidth / 10f, 1f, _config.ArenaHeight / 10f);

            Collider collider = _floorObject.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }

            Renderer renderer = _floorObject.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = ResolveFloorMaterial();
            }
        }

        private Material ResolveFloorMaterial()
        {
            if (_floorMaterial != null)
            {
                return _floorMaterial;
            }

            if (_runtimeFloorFallbackMaterial == null)
            {
                _runtimeFloorFallbackMaterial = CreateUrpUnlitFallbackMaterial(new Color(0.722f, 0.808f, 0.745f, 1f));
            }

            return _runtimeFloorFallbackMaterial;
        }

        private Material ResolveAvatarMaterial()
        {
            if (_avatarMaterial != null)
            {
                return _avatarMaterial;
            }

            if (_runtimeAvatarFallbackMaterial == null)
            {
                _runtimeAvatarFallbackMaterial = CreateUrpUnlitFallbackMaterial(Color.white);
            }

            return _runtimeAvatarFallbackMaterial;
        }

        private static Material CreateUrpUnlitFallbackMaterial(Color baseColor)
        {
            Shader shader = Shader.Find(UrpUnlitShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Missing required URP shader: {UrpUnlitShaderName}");
            }

            var material = new Material(shader)
            {
                color = baseColor
            };
            material.SetColor(BaseColorShaderId, baseColor);
            material.SetColor(LegacyColorShaderId, baseColor);
            return material;
        }

        private void UpdateAvatarTransforms()
        {
            if (_avatars.TryGetValue(_localPlayerId, out GameObject localAvatar) && Camera.main != null)
            {
                Vector3 pos = localAvatar.transform.position;
                Camera.main.transform.position = new Vector3(pos.x, 18f, pos.z);
                Camera.main.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        private void ClearAvatars()
        {
            foreach (var kv in _avatars)
            {
                if (kv.Value != null)
                {
                    Destroy(kv.Value);
                }
            }

            _avatars.Clear();
        }

        private void UpdateFps()
        {
            _fpsFrames += 1;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.5f)
            {
                _currentFps = Mathf.RoundToInt(_fpsFrames / _fpsTimer);
                _fpsFrames = 0;
                _fpsTimer = 0f;
            }
        }

        private void UpdateLocalIpPeriodically()
        {
            _ipRefreshTimer += Time.unscaledDeltaTime;
            if (_ipRefreshTimer >= LocalIpRefreshSeconds)
            {
                _ipRefreshTimer = 0f;
                _localLanIp = LanNetworkAddressHelper.GetPrimaryLanIpv4();
            }
        }

        private void EnsureGuiStyles()
        {
            if (_stylesInitialized)
            {
                return;
            }

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(14, 14, 12, 12)
            };

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(0.95f, 0.98f, 1f) }
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                wordWrap = true,
                normal = { textColor = new Color(0.88f, 0.92f, 0.96f) }
            };

            _errorStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                normal = { textColor = new Color(1f, 0.45f, 0.42f) }
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold
            };

            _roomButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                wordWrap = true,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(14, 14, 8, 8)
            };

            _textFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 19,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 6, 6)
            };

            _joystickPadStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 1f, 1f, 0.85f) }
            };

            _joystickKnobStyle = new GUIStyle(GUI.skin.button);
            _stylesInitialized = true;
        }

        private void ApplyCommandLineArgsIfPresent()
        {
            string[] args = Environment.GetCommandLineArgs();
            string mode = ReadArg(args, "-lanMode");
            if (string.IsNullOrEmpty(mode))
            {
                return;
            }

            string nameArg = ReadArg(args, "-lanName");
            if (!string.IsNullOrEmpty(nameArg))
            {
                _displayName = nameArg;
            }

            string ipArg = ReadArg(args, "-lanIp") ?? "127.0.0.1";
            int portArg = int.TryParse(ReadArg(args, "-lanPort"), out int p) ? p : LanTransportConfigurator.DefaultGamePort;

            if (string.Equals(mode, "host", StringComparison.OrdinalIgnoreCase))
            {
                _runtime.StartHost(_localPlayerId, _displayName, _roomName, _config.MaxRoomPlayers, string.Empty, (ushort)portArg);
            }
            else if (string.Equals(mode, "client", StringComparison.OrdinalIgnoreCase) &&
                     LanConnectionEndpoint.TryParse(ipArg, portArg, out LanConnectionEndpoint ep))
            {
                _runtime.StartClient(_localPlayerId, _displayName, ep);
            }
        }

        private static string ReadArg(string[] args, string flag)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
