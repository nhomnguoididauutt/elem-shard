using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Arena.Core;
using Arena.Core.Unity;
using Arena.Developer;
using Arena.Gameplay;
using Arena.Presentation;
using Arena.Session;
using UnityEngine.SceneManagement;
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
        public const string ErrorUiStackConflict = "ERR_UI_STACK_CONFLICT";
        private const string UrpUnlitShaderName = "Universal Render Pipeline/Unlit";
        private const float VirtualReferenceHeight = 720f;
        private const float LocalIpRefreshSeconds = 8.0f;

        private static TestArenaController s_activeInstance;
        public static int ActiveInstanceCount { get; private set; }

        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorShaderId = Shader.PropertyToID("_Color");

        private static readonly Color SelfHpColor = new Color(0.24f, 0.86f, 0.42f, 1f);
        private static readonly Color EnemyHpColor = new Color(0.95f, 0.28f, 0.26f, 1f);
        private static readonly Color ExpCrystalColor = new Color(0.196f, 0.898f, 1.0f, 1f);
        private static readonly Color GhostTint = new Color(0.75f, 0.90f, 1.0f, 0.55f);
        private static readonly Color BossColor = new Color(0.86f, 0.14f, 0.24f, 1f);
        private static readonly Color HeartColor = new Color(1.0f, 0.36f, 0.62f, 1f);
        private static readonly Color AltarColor = new Color(0.98f, 0.82f, 0.28f, 1f);

        private sealed class AvatarView
        {
            public GameObject Root;
            public Transform VisualRig;
            public GameObject GhostRig;
            public GameObject ShieldBubble;
            public GameObject HitboxRing;
            public Renderer BodyRenderer;
            public GameObject SelfRing;
            public Transform FacingPivot;
            public string CharacterId;
            public Color BaseColor;
            public float PrevShieldAmount;
            public RemotePoseInterpolator Interpolator;
            public ProceduralAnimState AnimState;
            public FootstepDustTracker DustTracker;
            public byte LastLifeState;
            public bool LastIsStealthed;
        }

        private sealed class ActiveVfxInstance
        {
            public GameObject Go;
            public Renderer Renderer;
            public float RemainingSeconds;
            public float MaxSeconds;
            public Color Color;
            public bool IsSlashArc;
        }

        [SerializeField] private GameConfigAsset _gameConfigAsset;
        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private UnityTransport _transport;
        [SerializeField] private LanNetworkRuntime _runtime;
        [SerializeField] private Material _floorMaterial;
        [SerializeField] private Material _avatarMaterial;
        [SerializeField] private Material _wallMaterial;

        private readonly Dictionary<PlayerId, AvatarView> _avatars = new Dictionary<PlayerId, AvatarView>();
        private readonly HashSet<PlayerId> _seenInSnapshot = new HashSet<PlayerId>();
        private readonly List<PlayerId> _avatarsToRemove = new List<PlayerId>();
        private readonly List<GameObject> _wallObjects = new List<GameObject>();
        private readonly List<GameObject> _projectilePool = new List<GameObject>();
        private readonly List<GameObject> _expOrbPool = new List<GameObject>();
        // Orb positions are immutable. A null binding means this pooled crystal is hidden.
        private readonly List<ExpOrbRecord> _visibleOrbBindings = new List<ExpOrbRecord>(164);
        private readonly List<GameObject> _heartPool = new List<GameObject>();
        private readonly List<GameObject> _altarPool = new List<GameObject>();
        private GameObject _bossObject;
        private GameObject _worldPropsRoot;
        private readonly List<ActiveVfxInstance> _activeVfx = new List<ActiveVfxInstance>();
        private readonly List<ActiveVfxInstance> _reusableVfx = new List<ActiveVfxInstance>();
        private readonly List<ActiveVfxInstance> _reusableSlashVfx = new List<ActiveVfxInstance>();
        private VfxRingPool<ActiveVfxInstance> _vfxRingPool;
        private FireVfxPool _fireVfxPool;
        private FootstepDustPool _footstepDustPool;
        private FireFlightBatch _flightBatch;
        private int _usedProjectileRigs;
        private uint _fireVfxSeed;
        private bool _arenaMenuExpanded;
        private readonly UpgradeNoticeState _upgradeNotice = new UpgradeNoticeState();
        private readonly CountdownOverlayModel _countdownOverlay = new CountdownOverlayModel();
        private RoomState _prevHudRoomState = RoomState.Offline;
        private Texture2D _circleJoyBgTex;
        private Texture2D _circleJoyKnobTex;
        private readonly List<HostAvatarPose> _hostPoseBuffer = new List<HostAvatarPose>(7);
        private readonly FrameTimeTracker _frameTimeTracker = new FrameTimeTracker(1.0f, 34.0f);

        private ClientMotionPredictor _localPredictor;
        private readonly K2AimInputController _k2AimController = new K2AimInputController();
        private GameObject _k2PreviewRig;
        private bool _k2UiButtonClickedThisFrame;
        private bool _prevTouchAimActive;
        private Vector2 _lastSentMove;
        private bool _isRegisteredActive;
        private bool _isLeavingScene;
        private bool _hasTrackedAudioState;
        private int _prevLocalLevel;
        private int _prevLocalExp;
        private byte _prevLocalLifeState;
        private RoomState _prevRoomState = RoomState.Offline;
        private bool _prevBossSpawned;
        private float _lastHapticTime = -10f;

        private PlayerId _localPlayerId;
        private GameConfig _config;
        private ArenaMap _arenaMap;
        private string _displayName = "Player";
        private string _roomName = "LAN Arena";
        private string _ipInput = string.Empty;
        private string _portInput = "7777";
        private string _passwordInput = string.Empty;
        private string _selectedRoomId = string.Empty;
        private string _localLanIp = "Unavailable";
        private string _uiValidationError = string.Empty;
        private bool _devPanelOpen;
        private float _devPerfTimer;
        private long _cachedRamMb;
        private int _devCardIndex;
        private float _devCooldownScale = 1f;
        private string _devSim100kSummary = string.Empty;
        private Texture2D _hostQrTexture;
        private string _hostQrEncoded = string.Empty;
        private string _hostQrCacheKey = string.Empty;
        private LanPermissionStatus _permissionStatus = LanPermissionStatus.Pending;
        private int _androidSdkInt;

        private GameObject _floorObject;
        private GameObject _wallsRoot;
        private GameObject _projectilesRoot;
        private GameObject _expOrbsRoot;
        private GameObject _vfxRoot;
        private Material _runtimeFloorFallbackMaterial;
        private Material _runtimeAvatarFallbackMaterial;
        private Material _runtimeWallFallbackMaterial;
        private MaterialPropertyBlock _propertyBlock;
        private Texture2D _whiteTexture;
        private Mesh _sharedSlashArcMesh;

        // Left Move joystick state
        private int _moveTouchId = -1;
        private Vector2 _moveOriginScreen;
        private Vector2 _moveVector;

        // Right Aim/Attack joystick state
        private int _aimTouchId = -1;
        private Vector2 _aimOriginScreen;
        private Vector2 _aimVector;
        private float _aimTouchDownTime;
        private bool _aimDraggedPastDeadzone;
        private bool _pendingAimTap;

        private Vector2 _roomsScrollPos;
        private float _ipRefreshTimer;
        private LanLaunchArgs _launchArgs;
        private bool _autoReadySent;
        private bool _autoStartTriggered;
        private float _stateWriteTimer;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR
        private bool _pcSmokeRematch;
        private bool _pcSmokeCardOffer;
        private bool _pcSmokeCardOfferOpened;
        private bool _pcSmokeRematchKillSent;
        private bool _pcSmokeRematchReturnSent;
        private float _pcSmokeStateTimer;
#endif

        private bool _stylesInitialized;
        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _smallLabelStyle;
        private GUIStyle _errorStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _selectedButtonStyle;
        private GUIStyle _roomButtonStyle;
        private GUIStyle _textFieldStyle;
        private GUIStyle _joystickPadStyle;
        private GUIStyle _joystickKnobStyle;
        private GUIStyle _worldTagStyle;
        private GUIStyle _centerNoticeStyle;
        private GUIStyle _podiumTitleStyle;
        private GUIStyle _podiumFirstRankStyle;
        private GUIStyle _podiumFirstNameStyle;
        private GUIStyle _podiumRankStyle;
        private GUIStyle _podiumNameStyle;

        private void Awake()
        {
            if (s_activeInstance != null && s_activeInstance != this)
            {
                Debug.LogWarning($"[{ErrorUiStackConflict}] Duplicate TestArenaController detected on '{name}' — destroying duplicate.");
                enabled = false;
                Destroy(gameObject);
                return;
            }

            s_activeInstance = this;
            ActiveInstanceCount++;
            _isRegisteredActive = true;

            if (!Application.isMobilePlatform)
            {
                Application.runInBackground = true;
            }

            _config = _gameConfigAsset != null ? _gameConfigAsset.ToConfig() : GameConfig.CreateDefault();
            _arenaMap = ArenaMap.CreateDefault(_config);
            _localPredictor = new ClientMotionPredictor(_arenaMap, _config);
            int vfxCap = GetVfxPoolCapacity(GetSettings().QualityLevel);
            _vfxRingPool = new VfxRingPool<ActiveVfxInstance>(vfxCap);
            _launchArgs = LanLaunchArgs.Parse(Environment.GetCommandLineArgs());
#if UNITY_STANDALONE_WIN || UNITY_EDITOR
            string[] rawArgs = Environment.GetCommandLineArgs();
            for (int i = 0; i < rawArgs.Length; i++)
            {
                if (string.Equals(rawArgs[i], "-lanSmokeRematch", StringComparison.OrdinalIgnoreCase))
                {
                    _pcSmokeRematch = true;
                }
                else if (string.Equals(rawArgs[i], "-lanSmokeCardOffer", StringComparison.OrdinalIgnoreCase))
                {
                    _pcSmokeCardOffer = true;
                }
            }
#endif
            _localPlayerId = PlayerId.NewId();
            _displayName = $"P_{_localPlayerId.ToString().Substring(0, 4)}";
            _ipInput = LanNetworkAddressHelper.GetDefaultClientIp(Application.isMobilePlatform);
            _localLanIp = LanNetworkAddressHelper.GetPrimaryLanIpv4();
            _androidSdkInt = AndroidLanPermissionHelper.GetAndroidSdkInt();
            _propertyBlock = new MaterialPropertyBlock();
            _whiteTexture = Texture2D.whiteTexture;

            if (_networkManager == null) _networkManager = GetComponent<NetworkManager>();
            if (_transport == null) _transport = GetComponent<UnityTransport>();
            if (_runtime == null) _runtime = GetComponent<LanNetworkRuntime>();

            if (_networkManager != null && _transport != null && _runtime != null)
            {
                _runtime.Initialize(_networkManager, _transport, _config);
                _runtime.SnapshotUpdated += HandleSnapshotUpdated;
                _runtime.CombatEventsReceived += HandleCombatEventsReceived;
            }

            ConfigureCamera();
            BuildArenaGeometry();
            _projectilesRoot = new GameObject("ProjectilesRoot");
            _flightBatch = new FireFlightBatch(_projectilesRoot.transform);
            _expOrbsRoot = new GameObject("ExpOrbsRoot");
            _vfxRoot = new GameObject("VfxRoot");
            _fireVfxPool = new FireVfxPool(_vfxRoot.transform, ResolveAvatarMaterial(), SetRendererColor);
            _footstepDustPool = new FootstepDustPool(_vfxRoot.transform, ResolveAvatarMaterial(), SetRendererColor);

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
            ResetAllTouchState();
            EnhancedTouchSupport.Disable();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                ResetAllTouchState();
                _runtime?.SetMoveInput(0f, 0f);
                _runtime?.SetAimInput(0f, 0f, false);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                ResetAllTouchState();
                _runtime?.SetMoveInput(0f, 0f);
                _runtime?.SetAimInput(0f, 0f, false);
            }
        }

        private void Start()
        {
            if (_runtime != null)
            {
                if (_launchArgs == null || !_launchArgs.DisableDiscovery)
                {
                    EnsureDiscoveryStartedIfPermitted();
                }

                ApplyCommandLineArgsIfPresent();
                ApplyPendingMenuLaunchIfPresent();
            }
        }

        private void ApplyPendingMenuLaunchIfPresent()
        {
            if (_runtime == null || _runtime.Role != LanRuntimeRole.None || PendingSceneLaunch.Mode == PendingArenaLaunchMode.None)
            {
                return;
            }

            PendingArenaLaunchMode mode = PendingSceneLaunch.Mode;
            string joinIp = PendingSceneLaunch.JoinIp;
            int joinPort = PendingSceneLaunch.JoinPort;
            string joinRoomId = PendingSceneLaunch.JoinRoomId;
            string joinPass = PendingSceneLaunch.JoinPassword;
            PendingSceneLaunch.Clear();

            string playerName = SaveSettingsService.Current != null && !string.IsNullOrWhiteSpace(SaveSettingsService.Current.PlayerName)
                ? SaveSettingsService.Current.PlayerName
                : _displayName;
            _displayName = playerName;

            if (mode == PendingArenaLaunchMode.SoloWithSixBots)
            {
                if (_runtime.StartHost(_localPlayerId, _displayName, "Solo vs 6 Bots", _config.MaxRoomPlayers, string.Empty, (ushort)ParsePortOrDefault(), enableBroadcast: false))
                {
                    _runtime.ConfigureBots(6, autoFillEmptySlots: false);
                    _runtime.StartMatch();
                }
            }
            else if (mode == PendingArenaLaunchMode.HostLanRoom)
            {
                ResolveUiHostOptions(_launchArgs, out bool enableBroadcast, out bool loopbackOnly);
                _runtime.StartHost(_localPlayerId, _displayName, _roomName, _config.MaxRoomPlayers, _passwordInput, (ushort)ParsePortOrDefault(), enableBroadcast: enableBroadcast, loopbackOnly: loopbackOnly);
                _localLanIp = !string.IsNullOrEmpty(_runtime.HostLanIpAddress) ? _runtime.HostLanIpAddress : _localLanIp;
            }
            else if (mode == PendingArenaLaunchMode.JoinLanDirect && !string.IsNullOrEmpty(joinIp))
            {
                _ipInput = joinIp;
                _portInput = joinPort.ToString();
                _passwordInput = joinPass ?? string.Empty;
                TryJoinEndpoint(joinIp, joinPort, joinRoomId, requirePasswordPrompt: false);
            }
        }

        private void Update()
        {
            if (_isLeavingScene || !_isRegisteredActive)
            {
                return;
            }

            _frameTimeTracker.RecordFrame(Time.unscaledDeltaTime);
            UpdateLocalIpPeriodically();
            HandleBackOrEscapeInput();

            if (_isLeavingScene)
            {
                return;
            }

            if (_runtime != null &&
                _runtime.Role == LanRuntimeRole.None &&
                _permissionStatus == LanPermissionStatus.Granted &&
                (_launchArgs == null || !_launchArgs.DisableDiscovery))
            {
                EnsureDiscoveryStartedIfPermitted();
            }

            UpdatePcAutomationAndStateDump(Time.unscaledDeltaTime);
            UpdateHudOverlays(Time.unscaledDeltaTime);
            UpdateDualInputs();
            UpdateActiveVfx(Time.unscaledDeltaTime);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            _devPerfTimer += Time.unscaledDeltaTime;
            if (_devPerfTimer >= 0.5f)
            {
                _devPerfTimer = 0f;
                _cachedRamMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024L * 1024L);
            }

            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            {
                _devPanelOpen = !_devPanelOpen;
            }
#endif
        }

        private void LateUpdate()
        {
            if (_isLeavingScene || !_isRegisteredActive)
            {
                return;
            }

            // Keep Host avatar poses, projectiles, and camera synchronized on the exact same post-simulation frame.
            if (_runtime != null && _runtime.Role == LanRuntimeRole.Host)
            {
                SyncHostVisualsFromSimulation();
            }

            if (_runtime != null && _runtime.Role != LanRuntimeRole.None)
            {
                if (_runtime.Role == LanRuntimeRole.Client)
                {
                    StepClientRemoteInterpolation(Time.unscaledDeltaTime);
                    SyncProjectileVisuals(_runtime.ClientSyncedProjectiles);
                }

                SyncExpOrbVisuals(_runtime.LocalExpOrbs);
                SyncWorldPropsVisuals();
            }

            UpdateCameraTracking();
        }

        private void OnDestroy()
        {
            _flightBatch?.Dispose();
            _flightBatch = null;
            _fireVfxPool?.Dispose();
            _fireVfxPool = null;
            _footstepDustPool?.Dispose();
            _footstepDustPool = null;
            if (_circleJoyBgTex != null) { Destroy(_circleJoyBgTex); _circleJoyBgTex = null; }
            if (_circleJoyKnobTex != null) { Destroy(_circleJoyKnobTex); _circleJoyKnobTex = null; }
            UnregisterActiveInstance();
            if (_runtime != null)
            {
                _runtime.SnapshotUpdated -= HandleSnapshotUpdated;
                _runtime.CombatEventsReceived -= HandleCombatEventsReceived;
            }

            ClearAvatars();
            ClearProjectiles();
            ClearExpOrbs();
            ClearWorldPropsVisuals();
            ClearVfx();

            if (_runtimeFloorFallbackMaterial != null) Destroy(_runtimeFloorFallbackMaterial);
            if (_runtimeAvatarFallbackMaterial != null) Destroy(_runtimeAvatarFallbackMaterial);
            if (_runtimeWallFallbackMaterial != null) Destroy(_runtimeWallFallbackMaterial);
            if (_hostQrTexture != null) Destroy(_hostQrTexture);
        }

        private void UnregisterActiveInstance()
        {
            if (!_isRegisteredActive)
            {
                return;
            }

            _isRegisteredActive = false;
            if (s_activeInstance == this)
            {
                s_activeInstance = null;
            }

            ActiveInstanceCount = Math.Max(0, ActiveInstanceCount - 1);
        }

        public void ReturnToMainMenu()
        {
            if (_isLeavingScene)
            {
                return;
            }

            _isLeavingScene = true;
            AudioManager.Play(SfxGroup.UiClick);
            ResetAllTouchState();
            ResetAudioEdgeState();
            _runtime?.StopSession();
            if (_runtime != null)
            {
                _runtime.SnapshotUpdated -= HandleSnapshotUpdated;
                _runtime.CombatEventsReceived -= HandleCombatEventsReceived;
            }

            ClearAvatars();
            ClearProjectiles();
            ClearExpOrbs();
            ClearWorldPropsVisuals();
            RecycleAllVfx();
            ClearVfx();
            UnregisterActiveInstance();
            enabled = false;

            GameObject persistentRoot = _networkManager != null ? _networkManager.gameObject : gameObject;
            if (persistentRoot != null)
            {
                Destroy(persistentRoot);
            }

            if (persistentRoot != gameObject)
            {
                Destroy(gameObject);
            }

            SceneManager.LoadScene("MainMenu");
        }

        private void HandleBackOrEscapeInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            {
                return;
            }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (_devPanelOpen)
            {
                _devPanelOpen = false;
                return;
            }
#endif
            if (_runtime != null && _runtime.HasActiveLocalCardOffer)
            {
                _runtime.DismissLocalCardOffer();
                return;
            }

            if (_runtime != null && _runtime.Role != LanRuntimeRole.None)
            {
                LeaveCurrentRoomToLanLobby();
                return;
            }

            ReturnToMainMenu();
        }

        private void LeaveCurrentRoomToLanLobby()
        {
            AudioManager.Play(SfxGroup.UiClick);
            ResetAllTouchState();
            ResetAudioEdgeState();
            _lastSentMove = Vector2.zero;
            _runtime?.StopSession();
            ClearAvatars();
            ClearProjectiles();
            ClearExpOrbs();
            ClearWorldPropsVisuals();
            RecycleAllVfx();
            EnsureDiscoveryStartedIfPermitted();
        }

        private static UserSettingsData GetSettings() => SaveSettingsService.Current ?? new UserSettingsData();

        private static int GetVfxPoolCapacity(int qualityLevel) => qualityLevel <= 0 ? 24 : (qualityLevel == 1 ? 36 : 48);

        private void ResetAudioEdgeState()
        {
            _hasTrackedAudioState = false;
            _prevLocalLevel = 1;
            _prevLocalExp = 0;
            _prevLocalLifeState = (byte)LifeState.Alive;
            _prevRoomState = RoomState.Offline;
            _prevBossSpawned = false;
        }

        private void TriggerHapticIfEnabled()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!GetSettings().VibrationEnabled)
            {
                return;
            }

            if (Time.unscaledTime - _lastHapticTime >= 0.25f)
            {
                _lastHapticTime = Time.unscaledTime;
                Handheld.Vibrate();
            }
#endif
        }

        private void OnGUI()
        {
            if (_isLeavingScene || !_isRegisteredActive)
            {
                return;
            }

            EnsureGuiStyles();

            float scale = ComputeHudGuiScale(Screen.height);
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
                    DrawWorldOverlays(scale);
                    DrawActiveHudUi(virtualWidth, virtualHeight, scale);
                }
            }
            finally
            {
                GUI.matrix = previousMatrix;
            }
        }

        private void ConfigureCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            cam.orthographic = true;
            cam.orthographicSize = _config.CameraOrthoHeight * 0.5f;
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        private void DrawLobbyUi(float virtualWidth, float virtualHeight)
        {
            const float margin = 16f;
            float gap = 14f;
            float leftWidth = Mathf.Clamp(virtualWidth * 0.52f, 380f, 590f);
            float rightX = margin + leftWidth + gap;
            float rightWidth = Mathf.Max(260f, virtualWidth - rightX - margin);
            float panelHeight = Mathf.Max(320f, virtualHeight - margin * 2f);

            GUILayout.BeginArea(new Rect(margin, margin, leftWidth, panelHeight), _panelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("← Về menu chính", _buttonStyle, GUILayout.Width(175f), GUILayout.Height(36f)))
            {
                ReturnToMainMenu();
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }

            if (GUILayout.Button("Thoát game", _buttonStyle, GUILayout.Width(120f), GUILayout.Height(36f)))
            {
                AudioManager.Play(SfxGroup.UiClick);
                Application.Quit();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            GUILayout.Label($"Arena LAN (v1.0+ux)  |  FPS: {_frameTimeTracker.CurrentFps}  |  Ping: 0 ms", _titleStyle);
            GUILayout.Label($"My IP: {_localLanIp}  |  ID: {_localPlayerId.ToString().Substring(0, 8)}", _labelStyle);
            GUILayout.Label(FormatPermissionSummary(), _smallLabelStyle);

            if (_permissionStatus != LanPermissionStatus.Granted)
            {
                if (GUILayout.Button("Retry LAN Permission", _buttonStyle, GUILayout.Height(44f)))
                {
                    RequestLanPermission();
                }
            }

            string statusText = _runtime != null ? _runtime.LastStatusMessage : "No Runtime";
            GUILayout.Label($"Status: {statusText}", _smallLabelStyle);
            if (!string.IsNullOrEmpty(_uiValidationError))
            {
                GUILayout.Label($"Lỗi: {_uiValidationError}", _errorStyle);
            }
            else if (_runtime != null && !string.IsNullOrEmpty(_runtime.LastErrorCode))
            {
                GUILayout.Label($"Lỗi: {_runtime.LastErrorCode}", _errorStyle);
            }

            GUILayout.Space(6f);
            DrawLabeledField("Tên", ref _displayName, 84f);
            DrawLabeledField("Phòng", ref _roomName, 84f);

            GUILayout.BeginHorizontal();
            GUILayout.Label("IP Host", _labelStyle, GUILayout.Width(84f));
            _ipInput = GUILayout.TextField(_ipInput, _textFieldStyle, GUILayout.MinWidth(140f), GUILayout.Height(38f));
            GUILayout.Label("Cổng", _labelStyle, GUILayout.Width(48f));
            _portInput = GUILayout.TextField(_portInput, _textFieldStyle, GUILayout.Width(82f), GUILayout.Height(38f));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Mật khẩu", _labelStyle, GUILayout.Width(84f));
            _passwordInput = GUILayout.PasswordField(_passwordInput, '*', _textFieldStyle, GUILayout.Height(38f));
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("Chọn nhân vật (được chọn trùng):", _smallLabelStyle);
            DrawCharacterSelectorRow();

            GUILayout.Space(8f);
            int parsedPort = ParsePortOrDefault();

            GUILayout.BeginHorizontal();
            Color prevLanBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.20f, 0.78f, 0.52f, 1f);
            if (_runtime != null && GUILayout.Button("TẠO PHÒNG", _buttonStyle, GUILayout.Height(52f)))
            {
                _uiValidationError = string.Empty;
                ResolveUiHostOptions(_launchArgs, out bool enableBroadcast, out bool loopbackOnly);
                _runtime.StartHost(_localPlayerId, _displayName, _roomName, _config.MaxRoomPlayers, _passwordInput, (ushort)parsedPort, enableBroadcast: enableBroadcast, loopbackOnly: loopbackOnly);
                _localLanIp = !string.IsNullOrEmpty(_runtime.HostLanIpAddress) ? _runtime.HostLanIpAddress : _localLanIp;
            }

            GUI.backgroundColor = new Color(0.24f, 0.62f, 0.92f, 1f);
            if (_runtime != null && GUILayout.Button("VÀO BẰNG IP", _buttonStyle, GUILayout.Height(52f)))
            {
                TryJoinEndpoint(_ipInput, parsedPort, _selectedRoomId, requirePasswordPrompt: false);
            }
            GUI.backgroundColor = prevLanBg;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(rightX, margin, rightWidth, panelHeight), _panelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Danh sách phòng LAN", _titleStyle);
            if (GUILayout.Button("Làm mới", _buttonStyle, GUILayout.Width(114f), GUILayout.Height(40f)))
            {
                _uiValidationError = string.Empty;
                if (_launchArgs != null && _launchArgs.LoopbackOnly)
                {
                    _localLanIp = "127.0.0.1";
                }
                else
                {
                    _localLanIp = LanNetworkAddressHelper.GetPrimaryLanIpv4();
                }

                if (ShouldStartDiscoveryOnRefresh(_launchArgs))
                {
                    if (_permissionStatus != LanPermissionStatus.Granted)
                    {
                        RequestLanPermission();
                    }
                    else
                    {
                        _runtime?.StartDiscoveryListener();
                    }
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
                    string lockTag = entry.Info.HasPassword ? " [KHÓA]" : string.Empty;
                    string label = $"{entry.Info.RoomName}{lockTag}  ({entry.Info.CurrentCount}/{entry.Info.MaxPlayers})\n{entry.HostIp}:{entry.Info.GamePort}  -  Chạm để tham gia";
                    if (GUILayout.Button(label, _roomButtonStyle, GUILayout.Height(64f)))
                    {
                        if (!string.Equals(entry.Info.ProtocolVersion, LanNetworkRuntime.ProtocolVersion, StringComparison.Ordinal))
                        {
                            _uiValidationError = $"{SessionErrorCode.VersionMismatch.ToCodeString()}: Phiên bản phòng ({entry.Info.ProtocolVersion}) không khớp ({LanNetworkRuntime.ProtocolVersion}).";
                        }
                        else
                        {
                            _ipInput = entry.HostIp;
                            _portInput = entry.Info.GamePort.ToString();
                            _selectedRoomId = entry.Info.RoomId;
                            if (entry.Info.HasPassword && string.IsNullOrEmpty(_passwordInput))
                            {
                                _uiValidationError = "Phòng có mật khẩu. Nhập Mật khẩu rồi bấm VÀO BẰNG IP.";
                            }
                            else
                            {
                                TryJoinEndpoint(entry.HostIp, entry.Info.GamePort, entry.Info.RoomId, requirePasswordPrompt: true);
                            }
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
            const float margin = 12f;
            RoomSnapshotMessage snap = _runtime.LatestSnapshot;
            bool inLobby = !_runtime.HasSnapshot || snap.State == RoomState.Lobby;
            bool inResults = _runtime.HasSnapshot && snap.State == RoomState.Results;
            bool showJoysticks = GetSettings().ResolveShowVirtualJoysticks(Application.isMobilePlatform);

            // 1. Compact horizontal top-left HUD (portrait + Lv + inline HP/Shield bar + cyan EXP bar, dark beveled frame).
            float leftHudWidth = inLobby ? Mathf.Clamp(virtualWidth * 0.38f, 300f, 420f) : 336f;
            float leftHudHeight = inLobby ? 116f : 78f;
            bool hasLocalSlot = TryFindLocalSlot(out SyncedSlotState localSlot);

            const float portSize = 54f;
            float hpBarX = margin + 10f + portSize + 10f;
            float baseBarW = leftHudWidth - (hpBarX - margin) - 10f;
            float centerHudLeft = (virtualWidth - 300f) * 0.5f;
            float maxBarTotalW = Mathf.Max(baseBarW, centerHudLeft - 24f - hpBarX);

            HudHealthDisplayModel healthModel = default;
            InlineHealthBarRects inlineBars = default;
            float effectiveLeftHudWidth = leftHudWidth;
            if (hasLocalSlot)
            {
                healthModel = HudHealthDisplayModel.Evaluate(localSlot.CurrentHp, localSlot.MaxHp, localSlot.ShieldAmount);
                Rect baseHpRect = new Rect(hpBarX, margin + 12f, baseBarW, 24f);
                inlineBars = healthModel.ComputeInlineBarRects(baseHpRect, maxBarTotalW);
                float requiredPanelWidth = (inlineBars.TrackRect.xMax + 10f) - margin;
                if (requiredPanelWidth > effectiveLeftHudWidth)
                {
                    effectiveLeftHudWidth = requiredPanelWidth;
                }
            }

            Rect leftRect = new Rect(margin, margin, effectiveLeftHudWidth, leftHudHeight);
            GUI.Box(leftRect, string.Empty, _panelStyle);

            if (hasLocalSlot)
            {
                Rect portRect = new Rect(leftRect.x + 10f, leftRect.y + 10f, portSize, portSize);
                GUI.Box(portRect, string.Empty, _buttonStyle);
                Texture2D charIcon = ArenaIconRegistry.Get(localSlot.CharacterId);
                if (charIcon != null)
                {
                    GUI.DrawTexture(new Rect(portRect.x + 4f, portRect.y + 4f, portSize - 8f, portSize - 8f), charIcon, ScaleMode.ScaleToFit);
                }
                GUI.Label(new Rect(portRect.x + 2f, portRect.yMax - 18f, portSize - 4f, 18f), $"Lv.{localSlot.Level}", _smallLabelStyle);

                DrawInlineHpAndShieldBar(inlineBars, healthModel.HasShield);
                string stealthSuffix = localSlot.IsStealthed ? " [ẨN]" : string.Empty;
                GUI.Label(new Rect(inlineBars.TrackRect.x + 6f, inlineBars.TrackRect.y + 2f, inlineBars.TrackRect.width - 12f, 20f),
                    $"{healthModel.HpDisplayText}{stealthSuffix}  |  K:{localSlot.Kills}",
                    _smallLabelStyle);

                float expRatio = localSlot.ExpToNextLevel > 0 ? Mathf.Clamp01((float)localSlot.CurrentExp / localSlot.ExpToNextLevel) : 0f;
                Rect expBarRect = new Rect(hpBarX, inlineBars.TrackRect.yMax + 6f, baseBarW, 10f);
                DrawBar(expBarRect, expRatio, ExpCrystalColor);
                GUI.Label(new Rect(hpBarX, expBarRect.yMax + 2f, baseBarW, 18f),
                    $"EXP {localSlot.CurrentExp}/{localSlot.ExpToNextLevel}",
                    _smallLabelStyle);
            }
            else
            {
                GUI.Label(new Rect(leftRect.x + 12f, leftRect.y + 12f, leftRect.width - 24f, 24f),
                    $"{_runtime.Role} | {_runtime.LastStatusMessage}", _smallLabelStyle);
            }

            if (inLobby)
            {
                string addr = _runtime.Role == LanRuntimeRole.Host
                    ? $"Host IP: {_runtime.HostLanIpAddress}:{_runtime.ActiveGamePort}"
                    : $"Target: {_runtime.ActiveEndpointDisplay}";
                GUI.Label(new Rect(leftRect.x + 10f, leftRect.yMax - 40f, leftRect.width - 20f, 18f), addr, _smallLabelStyle);
                string statusLine = CenterHudNoticeResolver.ShouldShowRawErrorCode(_runtime.LastErrorCode)
                    ? $"Lỗi: {_runtime.LastErrorCode}"
                    : _runtime.LastStatusMessage;
                GUI.Label(new Rect(leftRect.x + 10f, leftRect.yMax - 22f, leftRect.width - 20f, 18f), statusLine, _smallLabelStyle);
            }

            // 2. Top-right controls: full Lobby panel in Lobby, single collapsible "☰ MENU" toggle during Countdown/Playing/FinalDuel.
            if (!inResults)
            {
                if (inLobby)
                {
                    float rightHudWidth = Mathf.Clamp(virtualWidth * 0.34f, 270f, 390f);
                    float rightHudHeight = Mathf.Min(virtualHeight * 0.48f, 300f);
                    GUILayout.BeginArea(new Rect(virtualWidth - rightHudWidth - margin, margin, rightHudWidth, rightHudHeight), _panelStyle);
                    GUILayout.BeginHorizontal();
                    Color prevRoomBtnBg = GUI.backgroundColor;
                    if (_runtime.Role == LanRuntimeRole.Host)
                    {
                        GUI.backgroundColor = new Color(0.20f, 0.80f, 0.52f, 1f);
                        if (GUILayout.Button("BẮT ĐẦU", _selectedButtonStyle, GUILayout.Height(40f))) _runtime.StartMatch();
                    }
                    else
                    {
                        GUI.backgroundColor = _runtime.LocalReady ? new Color(0.92f, 0.68f, 0.18f, 1f) : new Color(0.24f, 0.68f, 0.94f, 1f);
                        if (GUILayout.Button(_runtime.LocalReady ? "HỦY SẴN SÀNG" : "SẴN SÀNG", _runtime.LocalReady ? _selectedButtonStyle : _buttonStyle, GUILayout.Height(40f))) _runtime.ToggleLocalReady();
                    }
                    GUI.backgroundColor = new Color(0.76f, 0.30f, 0.34f, 1f);
                    if (GUILayout.Button("RỜI PHÒNG", _buttonStyle, GUILayout.Height(40f))) LeaveCurrentRoomToLanLobby();
                    GUI.backgroundColor = new Color(0.42f, 0.48f, 0.62f, 1f);
                    if (GUILayout.Button("← MENU", _buttonStyle, GUILayout.Width(74f), GUILayout.Height(40f)))
                    {
                        GUI.backgroundColor = prevRoomBtnBg;
                        ReturnToMainMenu();
                        GUILayout.EndHorizontal();
                        GUILayout.EndArea();
                        return;
                    }
                    GUI.backgroundColor = prevRoomBtnBg;
                    GUILayout.EndHorizontal();

                    if (_runtime.HasSnapshot)
                    {
                        GUILayout.Label("Chọn nhân vật → Khách Sẵn sàng → Chủ phòng Bắt đầu", _smallLabelStyle);
                        if (_runtime.Role == LanRuntimeRole.Host)
                        {
                            GUILayout.BeginHorizontal();
                            if (GUILayout.Button("+Bot", _buttonStyle, GUILayout.Height(30f))) _runtime.AddBot();
                            if (GUILayout.Button("-Bot", _buttonStyle, GUILayout.Height(30f))) _runtime.RemoveBot();
                            bool af = _runtime.HostSession != null && _runtime.HostSession.AutoFillEmptySlots;
                            if (GUILayout.Button(af ? "Tự thêm Bot: BẬT" : "Tự thêm Bot: TẮT", af ? _selectedButtonStyle : _buttonStyle, GUILayout.Height(30f))) _runtime.ToggleAutoFillBots();
                            GUILayout.EndHorizontal();
                            DrawHostQrPreview();
                        }
                        GUILayout.Label($"{snap.RoomName} ({snap.Slots.Count}/{snap.MaxPlayers}) [{snap.State}]", _smallLabelStyle);
                        for (int i = 0; i < snap.Slots.Count; i++)
                        {
                            SyncedSlotState s = snap.Slots[i];
                            string readyMark = s.IsReady ? " [OK]" : " [...]";
                            GUILayout.Label($"[{s.SlotIndex}] {s.DisplayName} ({s.CharacterId}){readyMark}", _smallLabelStyle);
                        }
                    }
                    GUILayout.EndArea();
                }
                else
                {
                    Rect menuBtnRect = ComputeArenaMenuButtonRect(virtualWidth, margin);
                    if (GUI.Button(menuBtnRect, _arenaMenuExpanded ? "✕ ĐÓNG" : "☰ MENU", _buttonStyle))
                    {
                        _arenaMenuExpanded = !_arenaMenuExpanded;
                        ClearHeldInputOnUiToggle();
                    }

                    if (_arenaMenuExpanded)
                    {
                        GUILayout.BeginArea(ComputeArenaMenuDropdownRect(virtualWidth, margin), _panelStyle);
                        ulong pingMs = _runtime != null ? _runtime.PingMs : 0ul;
                        GUILayout.Label($"FPS: {_frameTimeTracker.CurrentFps} | Max: {_frameTimeTracker.LastWindowMaxMs:F1}ms | Ping: {pingMs}ms", _smallLabelStyle);
                        string addr = _runtime.Role == LanRuntimeRole.Host
                            ? $"Host: {_runtime.HostLanIpAddress}:{_runtime.ActiveGamePort}"
                            : $"Target: {_runtime.ActiveEndpointDisplay}";
                        GUILayout.Label($"{addr} | {snap.RoomName} ({snap.Slots.Count}/{snap.MaxPlayers})", _smallLabelStyle);

                        GUILayout.Space(4f);
                        Color prevBg = GUI.backgroundColor;
                        if (_runtime.Role == LanRuntimeRole.Host)
                        {
                            GUI.backgroundColor = new Color(0.20f, 0.80f, 0.52f, 1f);
                            if (GUILayout.Button("CHƠI LẠI (VỀ PHÒNG CHỜ)", _buttonStyle, GUILayout.Height(34f)))
                            {
                                _arenaMenuExpanded = false;
                                ClearHeldInputOnUiToggle();
                                _runtime.ReturnToLobby();
                            }
                        }
                        else
                        {
                            GUI.backgroundColor = new Color(0.24f, 0.68f, 0.94f, 1f);
                            if (GUILayout.Button("KẾT NỐI LẠI", _buttonStyle, GUILayout.Height(34f)))
                            {
                                _arenaMenuExpanded = false;
                                ClearHeldInputOnUiToggle();
                                _runtime.SimulateNetworkDisconnect();
                            }
                        }

                        GUI.backgroundColor = new Color(0.76f, 0.30f, 0.34f, 1f);
                        if (GUILayout.Button("RỜI PHÒNG", _buttonStyle, GUILayout.Height(34f)))
                        {
                            _arenaMenuExpanded = false;
                            ClearHeldInputOnUiToggle();
                            LeaveCurrentRoomToLanLobby();
                        }

                        GUI.backgroundColor = new Color(0.42f, 0.48f, 0.62f, 1f);
                        if (GUILayout.Button("← MENU CHÍNH", _buttonStyle, GUILayout.Height(34f)))
                        {
                            GUI.backgroundColor = prevBg;
                            _arenaMenuExpanded = false;
                            ClearHeldInputOnUiToggle();
                            ReturnToMainMenu();
                            GUILayout.EndArea();
                            return;
                        }
                        GUI.backgroundColor = prevBg;

                        UserSettingsData curSet = GetSettings();
                        string joyLabel = curSet.VirtualJoystickMode < 0 ? "Tự động" : (curSet.VirtualJoystickMode == 1 ? "Hiện" : "Ẩn");
                        if (GUILayout.Button($"Joystick ảo: {joyLabel}", _buttonStyle, GUILayout.Height(30f)))
                        {
                            UserSettingsData next = curSet.CloneNormalized();
                            next.VirtualJoystickMode = next.VirtualJoystickMode < 0 ? 1 : (next.VirtualJoystickMode == 1 ? 0 : -1);
                            new SaveSettingsService().Save(next);
                            ClearHeldInputOnUiToggle();
                        }
                        GUILayout.EndArea();
                    }
                }
            }

            if (inLobby)
            {
                float barWidth = Mathf.Clamp(virtualWidth - 400f, 280f, 580f);
                GUILayout.BeginArea(new Rect((virtualWidth - barWidth) * 0.5f, virtualHeight - 86f, barWidth, 72f), _panelStyle);
                DrawCharacterSelectorRow();
                GUILayout.EndArea();
            }

            if (!inResults && showJoysticks)
            {
                DrawLeftMoveJoystick(virtualWidth, virtualHeight, scale);
                bool localIsGhost = TryFindLocalSlot(out SyncedSlotState joySlot) && joySlot.LifeState == (byte)LifeState.Ghost;
                if (!localIsGhost)
                {
                    DrawRightAimJoystick(virtualWidth, virtualHeight, scale);
                }
            }

            if (!inLobby && !inResults && TryFindLocalSlot(out SyncedSlotState activeSlot))
            {
                if (localSlot.LifeState == (byte)LifeState.Ghost && _runtime.HasWorldProps && !_runtime.LatestWorldProps.RevivesLocked)
            {
                IReadOnlyList<SyncedHeartState> hearts = _runtime.LocalPrivateHearts;
                int shown = 0;
                for (int i = 0; i < hearts.Count; i++)
                {
                    SyncedHeartState h = hearts[i];
                    if (h.IsCollected) continue;
                    DrawSingleEdgeIndicator(virtualWidth, virtualHeight, localSlot.PosX, localSlot.PosZ,
                        h.PosX, h.PosZ, "TIM", HeartColor, (shown - 2) * 34f);
                    shown++;
                }
            }

            if (snap.State == RoomState.FinalDuel)
                {
                    GUIContent duelContent = ArenaIconRegistry.BuildContent(ArenaIconRegistry.IconBoss, "FINAL DUEL — NO REVIVE");
                    GUI.Box(new Rect((virtualWidth - 290f) * 0.5f, 14f, 290f, 34f), duelContent, _panelStyle);
                }

                if (_runtime.HasWorldProps && _runtime.LatestWorldProps.Boss.Spawned && _runtime.LatestWorldProps.Boss.Alive)
                {
                    SyncedBossState b = _runtime.LatestWorldProps.Boss;
                    float barW = 300f;
                    float barX = (virtualWidth - barW) * 0.5f;
                    float barY = snap.State == RoomState.FinalDuel ? 54f : 14f;
                    float hpRatio = b.MaxHp > 0.01f ? Mathf.Clamp01(b.CurrentHp / b.MaxHp) : 0f;
                    GUIContent bossContent = ArenaIconRegistry.BuildContent(
                        ArenaIconRegistry.IconBoss,
                        $"BOSS  {Mathf.CeilToInt(b.CurrentHp)}/{Mathf.CeilToInt(b.MaxHp)} ({Mathf.RoundToInt(hpRatio * 100f)}%)");
                    GUI.Box(new Rect(barX, barY, barW, 30f), bossContent, _panelStyle);
                }

                // Duplicate bottom-center EXP bar removed (EXP is now shown compactly in top-left HUD under HP).

                if (activeSlot.LifeState == (byte)LifeState.Ghost)
                {
                    bool canUseAltar = !activeSlot.UsedAltarRevive && (!_runtime.HasWorldProps || !_runtime.LatestWorldProps.RevivesLocked);
                    string ghostText = canUseAltar
                        ? $"HỒN MA — Tim: {activeSlot.HeartsCollected}/{_config.HeartsRequired}  |  Bàn thờ: {activeSlot.AltarProgressSeconds:F1}/{_config.AltarDurationSeconds:F1}s"
                        : $"HỒN MA — Tim: {activeSlot.HeartsCollected}/{_config.HeartsRequired}";
                    GUIContent ghostContent = ArenaIconRegistry.BuildContent(ArenaIconRegistry.IconHeart, ghostText);
                    GUI.Box(new Rect((virtualWidth - 360f) * 0.5f, virtualHeight - 170f, 360f, 56f), ghostContent, _panelStyle);
                }

                DrawEdgeDirectionalIndicators(virtualWidth, virtualHeight, snap, activeSlot);
                if (activeSlot.LifeState != (byte)LifeState.Ghost)
                {
                    DrawSkillAndUpgradeControls(virtualWidth, virtualHeight, activeSlot);
                    if (_runtime.HasActiveLocalCardOffer)
                    {
                        DrawCardOfferOverlay(virtualWidth, virtualHeight, activeSlot);
                    }
                }
            }

            if (!inLobby && !inResults)
            {
                DrawCenterHudNotice(virtualWidth, virtualHeight);
            }

            if (_countdownOverlay.IsActive)
            {
                DrawCountdownOverlay(virtualWidth, virtualHeight);
            }

            if (snap.State == RoomState.Results && _runtime.HasWorldProps)
            {
                DrawResultsRankingOverlay(virtualWidth, virtualHeight);
            }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            float devY = inLobby ? Mathf.Max(8f, virtualHeight - 76f) : 108f;
            if (GUI.Button(new Rect(Mathf.Max(8f, virtualWidth - 104f), devY, 90f, 32f), _devPanelOpen ? "DEV [X]" : "DEV (F1)", _buttonStyle))
            {
                _devPanelOpen = !_devPanelOpen;
            }

            if (_devPanelOpen)
            {
                DrawDeveloperConsole(virtualWidth, virtualHeight);
            }
#endif
        }

        private void DrawSkillAndUpgradeControls(float virtualWidth, float virtualHeight, SyncedSlotState localSlot)
        {
            float btnScale = Mathf.Clamp(GetSettings().ButtonScale, 0.8f, 1.5f);
            bool showJoysticks = GetSettings().ResolveShowVirtualJoysticks(Application.isMobilePlatform);
            float k1W = 86f * btnScale;
            float k2W = 104f * btnScale;
            float btnH = 78f * btnScale;
            float aimLeftEdge = showJoysticks ? (virtualWidth - 236f) : (virtualWidth - 18f);
            float baseX = Mathf.Max(12f, aimLeftEdge - k1W - k2W - 12f);
            float baseY = virtualHeight - btnH - 22f;

            string k1Text = localSlot.K1Cooldown > 0.05f ? $"K1 {localSlot.K1Cooldown:F1}s" : "K1 (Q)";
            var k1Rect = new Rect(baseX, baseY, k1W, btnH);
            if (GUI.Button(k1Rect, string.Empty, _buttonStyle))
            {
                _runtime.TriggerLocalK1();
            }
            DrawSkillButtonIconAndLabel(k1Rect, ArenaIconRegistry.Get(ArenaIconRegistry.GetK1IconId(localSlot.CharacterId)), k1Text);

            string domName = localSlot.K2SkillCount > 0 ? ((ElementType)localSlot.K2DominantElement).ToDisplayName() : "Rỗng";
            string k2Text = _k2AimController.IsAiming
                ? "NGẮM K2\n(Hủy: E/Chuột phải)"
                : localSlot.K2Cooldown > 0.05f
                    ? $"K2 ({localSlot.K2SkillCount})\n{localSlot.K2Cooldown:F1}s"
                    : $"K2 (E)\n{domName} x{localSlot.K2SkillCount}";
            var k2Rect = new Rect(baseX + k1W + 8f, baseY, k2W, btnH);
            if (GUI.Button(k2Rect, string.Empty, (_k2AimController.IsAiming || localSlot.K2SkillCount > 0) ? _selectedButtonStyle : _buttonStyle))
            {
                _k2UiButtonClickedThisFrame = true;
                ToggleLocalK2AimMode();
            }
            DrawSkillButtonIconAndLabel(k2Rect, ArenaIconRegistry.Get(ArenaIconRegistry.IconK2), k2Text);

            if (localSlot.PendingUpgradeCount > 0 && !_runtime.HasActiveLocalCardOffer)
            {
                float upW = 210f * Mathf.Min(btnScale, 1.25f);
                float upH = 44f * Mathf.Min(btnScale, 1.25f);
                var upRect = new Rect((virtualWidth - upW) * 0.5f, 54f, upW, upH);
                if (GUI.Button(upRect, string.Empty, _selectedButtonStyle))
                {
                    TriggerLocalCardOfferRequest();
                }
                Texture2D upIcon = ArenaIconRegistry.Get(ArenaIconRegistry.IconExp);
                float textX = upRect.x + 10f;
                if (upIcon != null)
                {
                    GUI.DrawTexture(new Rect(upRect.x + 10f, upRect.y + 10f, 24f, 24f), upIcon, ScaleMode.ScaleToFit);
                    textX = upRect.x + 40f;
                }
                GUI.Label(new Rect(textX, upRect.y + 10f, upRect.xMax - textX - 8f, 24f), $"NÂNG CẤP +{localSlot.PendingUpgradeCount} (Tab)", _labelStyle);
            }
        }

        private void DrawCardOfferOverlay(float virtualWidth, float virtualHeight, SyncedSlotState localSlot)
        {
            SyncedCardOfferMessage offer = _runtime.ActiveLocalCardOffer;
            int count = offer.Items.Count;
            if (count <= 0) return;

            float panelW = Mathf.Clamp(virtualWidth * 0.78f, 620f, 860f);
            float panelH = 312f;
            float px = (virtualWidth - panelW) * 0.5f;
            float py = Mathf.Clamp((virtualHeight - panelH) * 0.44f, 56f, Mathf.Max(56f, virtualHeight - panelH - 56f));
            var panelRect = new Rect(px, py, panelW, panelH);

            // Keep world labels and direction indicators from showing through the card text.
            Color previousTint = GUI.color;
            GUI.color = new Color(0.085f, 0.13f, 0.17f, 1f);
            GUI.DrawTexture(panelRect, Texture2D.whiteTexture);
            GUI.color = previousTint;
            GUI.Box(panelRect, string.Empty, _panelStyle);

            float headerY = py + 12f;
            float dismissW = 92f;
            float rerollW = localSlot.RerollCharges > 0 ? 128f : 0f;
            float titleW = panelW - 36f - dismissW - (rerollW > 0f ? rerollW + 8f : 0f);
            GUI.Label(new Rect(px + 14f, headerY + 4f, titleW, 28f), $"LÊN CẤP — Chọn {offer.PicksRequired - offer.PicksMade} lá (phím 1/2/3)", _titleStyle);

            float rightCursor = px + panelW - 14f;
            if (GUI.Button(new Rect(rightCursor - dismissW, headerY, dismissW, 34f), "Để sau", _buttonStyle))
            {
                _runtime.DismissLocalCardOffer();
            }
            rightCursor -= dismissW + 8f;

            if (localSlot.RerollCharges > 0 && GUI.Button(new Rect(rightCursor - rerollW, headerY, rerollW, 34f), $"Đổi bài ({localSlot.RerollCharges})", _buttonStyle))
            {
                _runtime.SelectLocalCard(offer.OfferId, -1, isReroll: true);
            }

            const float padX = 14f;
            const float gapX = 12f;
            float cardY = py + 58f;
            float cardH = panelH - 72f;
            float cardW = (panelW - (padX * 2f) - (gapX * (count - 1))) / count;

            for (int i = 0; i < count; i++)
            {
                SyncedCardOfferItem item = offer.Items[i];
                CardDefinition card = CardCatalog.GetById(item.CardId);
                if (card == null) continue;

                var cardRect = new Rect(px + padX + (i * (cardW + gapX)), cardY, cardW, cardH);
                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = card.Rarity switch
                {
                    CardRarity.Legendary => new Color(0.96f, 0.76f, 0.22f, 1f),
                    CardRarity.Epic => new Color(0.68f, 0.42f, 0.94f, 1f),
                    CardRarity.Rare => new Color(0.28f, 0.68f, 0.96f, 1f),
                    CardRarity.Uncommon => new Color(0.24f, 0.76f, 0.50f, 1f),
                    _ => new Color(0.38f, 0.44f, 0.56f, 1f)
                };

                GUI.enabled = !item.AlreadyPicked;
                GUIStyle cardStyle = card.Rarity == CardRarity.Legendary ? _selectedButtonStyle : _roomButtonStyle;
                if (GUI.Button(cardRect, string.Empty, cardStyle))
                {
                    _runtime.SelectLocalCard(offer.OfferId, i);
                }
                GUI.backgroundColor = prevBg;

                Texture2D cardIcon = ArenaIconRegistry.Get(card.Id);
                if (cardIcon != null)
                {
                    GUI.DrawTexture(new Rect(cardRect.x + (cardW - 48f) * 0.5f, cardRect.y + 10f, 48f, 48f), cardIcon, ScaleMode.ScaleToFit);
                }

                GUI.Label(new Rect(cardRect.x + 8f, cardRect.y + 62f, cardW - 16f, 24f), $"[{i + 1}] {card.DisplayName}", _labelStyle);

                string rarityBadge = card.Rarity switch
                {
                    CardRarity.Legendary => "★ [HUYỀN THOẠI] ★",
                    CardRarity.Epic => "[SỬ THI]",
                    CardRarity.Rare => "[HIẾM]",
                    CardRarity.Uncommon => "[KHÁ]",
                    _ => "[THƯỜNG]"
                };
                Color prevCol = GUI.color;
                GUI.color = card.Rarity switch
                {
                    CardRarity.Legendary => new Color(1f, 0.88f, 0.28f, 1f),
                    CardRarity.Epic => new Color(0.84f, 0.64f, 1f, 1f),
                    CardRarity.Rare => new Color(0.54f, 0.86f, 1f, 1f),
                    CardRarity.Uncommon => new Color(0.46f, 0.95f, 0.68f, 1f),
                    _ => new Color(0.85f, 0.90f, 0.96f, 1f)
                };
                GUI.Label(new Rect(cardRect.x + 8f, cardRect.y + 88f, cardW - 16f, 22f), rarityBadge, _smallLabelStyle);
                GUI.color = prevCol;

                GUI.Label(new Rect(cardRect.x + 8f, cardRect.y + 114f, cardW - 16f, cardH - 146f), card.Description, _smallLabelStyle);

                string k2Tag = (K2PreviewKind)item.K2Preview switch
                {
                    K2PreviewKind.StartChain => "[Mở chuỗi K2]",
                    K2PreviewKind.FuseCompatible => "[Dung hợp K2]",
                    K2PreviewKind.ReplaceOpposing => "[THAY CHUỖI K2!]",
                    _ => string.Empty
                };
                if (!string.IsNullOrEmpty(k2Tag))
                {
                    GUI.Label(new Rect(cardRect.x + 8f, cardRect.yMax - 28f, cardW - 16f, 22f), k2Tag, _smallLabelStyle);
                }
                GUI.enabled = true;
            }
        }

        private void DrawEdgeDirectionalIndicators(float virtualWidth, float virtualHeight, RoomSnapshotMessage snap, SyncedSlotState localSlot)
        {
            if (_runtime.HasWorldProps && _runtime.LatestWorldProps.Boss.Spawned && _runtime.LatestWorldProps.Boss.Alive)
            {
                DrawSingleEdgeIndicator(virtualWidth, virtualHeight, localSlot.PosX, localSlot.PosZ,
                    _runtime.LatestWorldProps.Boss.PosX, _runtime.LatestWorldProps.Boss.PosZ, "BOSS", BossColor, 0f);
            }

            if (localSlot.LifeState == (byte)LifeState.Ghost && _runtime.HasWorldProps && !_runtime.LatestWorldProps.RevivesLocked)
            {
                IReadOnlyList<SyncedHeartState> hearts = _runtime.LocalPrivateHearts;
                int shown = 0;
                for (int i = 0; i < hearts.Count; i++)
                {
                    SyncedHeartState h = hearts[i];
                    if (h.IsCollected) continue;
                    DrawSingleEdgeIndicator(virtualWidth, virtualHeight, localSlot.PosX, localSlot.PosZ,
                        h.PosX, h.PosZ, "TIM", HeartColor, (shown - 2) * 34f);
                    shown++;
                }
            }

            if (snap.State == RoomState.FinalDuel)
            {
                for (int i = 0; i < snap.Slots.Count; i++)
                {
                    SyncedSlotState s = snap.Slots[i];
                    if (s.PlayerId != _localPlayerId && s.LifeState == (byte)LifeState.Alive)
                    {
                        DrawSingleEdgeIndicator(virtualWidth, virtualHeight, localSlot.PosX, localSlot.PosZ,
                            s.PosX, s.PosZ, "ĐỐI THỦ", EnemyHpColor, 26f);
                        break;
                    }
                }
            }
        }

        private void DrawSingleEdgeIndicator(float vw, float vh, float fromX, float fromZ, float toX, float toZ, string label, Color color, float yOffset)
        {
            float dx = toX - fromX;
            float dz = toZ - fromZ;
            float dist = Mathf.Sqrt((dx * dx) + (dz * dz));
            if (dist < 7.5f)
            {
                return;
            }

            float nx = dx / dist;
            float nz = dz / dist;
            float padX = vw * 0.42f;
            float padY = vh * 0.36f;
            float sx = Mathf.Clamp((vw * 0.5f) + (nx * padX), 60f, vw - 140f);
            float sy = Mathf.Clamp((vh * 0.5f) - (nz * padY) + yOffset, 96f, vh - 120f);
            string arrow = Mathf.Abs(nx) > Mathf.Abs(nz)
                ? (nx > 0 ? ">" : "<")
                : (nz > 0 ? "^" : "v");
            var pillRect = new Rect(sx - 56f, sy - 16f, 124f, 32f);
            GUI.Box(pillRect, string.Empty, _panelStyle);
            Color prev = GUI.color;
            GUI.color = new Color(1f, 0.90f, 0.28f, 1f);
            GUI.Label(new Rect(pillRect.x + 6f, pillRect.y + 4f, pillRect.width - 12f, pillRect.height - 8f), $"{label} {arrow} {dist:F0}m", _smallLabelStyle);
            GUI.color = prev;
        }

        private void DrawSkillButtonIconAndLabel(Rect rect, Texture2D icon, string text)
        {
            if (icon != null)
            {
                float iconSize = Mathf.Clamp(rect.height * 0.36f, 20f, 32f);
                GUI.DrawTexture(new Rect(rect.x + (rect.width - iconSize) * 0.5f, rect.y + 5f, iconSize, iconSize), icon, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(rect.x + 4f, rect.y + iconSize + 7f, rect.width - 8f, rect.height - iconSize - 10f), text, _smallLabelStyle);
            }
            else
            {
                GUI.Label(rect, text, _smallLabelStyle);
            }
        }

        private void DrawResultsRankingOverlay(float virtualWidth, float virtualHeight)
        {
            Color dimPrev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(new Rect(0f, 0f, virtualWidth, virtualHeight), _whiteTexture);
            GUI.color = dimPrev;

            List<PodiumSlotEntry> podiumSlots = ResultsPodiumModel.BuildSlots(_runtime.LatestWorldProps.Rankings);
            float panelW = Mathf.Clamp(virtualWidth * 0.64f, 500f, 700f);
            float panelH = Mathf.Clamp(virtualHeight * 0.78f, 430f, 510f);
            Rect panelRect = new Rect((virtualWidth - panelW) * 0.5f, (virtualHeight - panelH) * 0.46f, panelW, panelH);

            GUI.color = new Color(0.09f, 0.12f, 0.16f, 0.96f);
            GUI.DrawTexture(panelRect, _whiteTexture);
            GUI.color = dimPrev;
            GUI.Box(panelRect, string.Empty, _panelStyle);

            GUI.Label(new Rect(panelRect.x + 16f, panelRect.y + 14f, panelRect.width - 32f, 34f), "KẾT QUẢ", _podiumTitleStyle);

            float buttonsAreaH = 104f;
            Rect podiumArea = new Rect(
                panelRect.x + 24f,
                panelRect.y + 56f,
                panelRect.width - 48f,
                panelRect.height - 56f - buttonsAreaH - 18f);
            PodiumLayoutRects layout = ResultsPodiumModel.ComputeLayout(podiumArea, podiumSlots.Count);

            if (layout.HasFirst && podiumSlots.Count >= 1)
            {
                DrawPodiumCard(layout.FirstRect, podiumSlots[0], isFirstPlace: true);
            }

            if (layout.HasSecond && podiumSlots.Count >= 2)
            {
                DrawPodiumCard(layout.SecondRect, podiumSlots[1], isFirstPlace: false);
            }

            if (layout.HasThird && podiumSlots.Count >= 3)
            {
                DrawPodiumCard(layout.ThirdRect, podiumSlots[2], isFirstPlace: false);
            }

            Rect btnArea = new Rect(panelRect.x + 24f, panelRect.yMax - buttonsAreaH - 12f, panelRect.width - 48f, buttonsAreaH);
            GUILayout.BeginArea(btnArea);
            Color prevBg = GUI.backgroundColor;
            if (_runtime.Role == LanRuntimeRole.Host)
            {
                GUI.backgroundColor = new Color(0.20f, 0.80f, 0.52f, 1f);
                if (GUILayout.Button("CHƠI LẠI (VỀ PHÒNG CHỜ)", _selectedButtonStyle, GUILayout.Height(42f)))
                {
                    GUI.backgroundColor = prevBg;
                    _runtime.ReturnToLobby();
                }
            }
            else
            {
                GUILayout.Label("Đang chờ chủ phòng mở lại phòng chờ...", _podiumRankStyle, GUILayout.Height(36f));
            }

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.76f, 0.30f, 0.34f, 1f);
            if (GUILayout.Button("RỜI PHÒNG", _buttonStyle, GUILayout.Height(38f)))
            {
                GUI.backgroundColor = prevBg;
                LeaveCurrentRoomToLanLobby();
            }

            GUI.backgroundColor = new Color(0.42f, 0.48f, 0.62f, 1f);
            if (GUILayout.Button("← MENU CHÍNH", _buttonStyle, GUILayout.Height(38f)))
            {
                GUI.backgroundColor = prevBg;
                ReturnToMainMenu();
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }
            GUI.backgroundColor = prevBg;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawPodiumCard(Rect rect, PodiumSlotEntry entry, bool isFirstPlace)
        {
            Color prev = GUI.color;
            Color borderColor = isFirstPlace
                ? new Color(0.98f, 0.80f, 0.22f, 0.96f)
                : (entry.PositionIndex == 1
                    ? new Color(0.76f, 0.82f, 0.90f, 0.92f)
                    : new Color(0.82f, 0.56f, 0.34f, 0.92f));
            Color fillColor = isFirstPlace
                ? new Color(0.20f, 0.18f, 0.11f, 0.95f)
                : new Color(0.14f, 0.17f, 0.22f, 0.94f);

            DrawFramedRect(rect, fillColor, borderColor, isFirstPlace ? 3f : 2f);

            float cursorY = rect.y + (isFirstPlace ? 10f : 12f);
            if (entry.ShowGoldTrophy)
            {
                Texture2D trophy = PlaytestHudVisuals.GetOrCreateGoldTrophyTexture();
                if (trophy != null)
                {
                    const float trophySize = 48f;
                    GUI.color = Color.white;
                    GUI.DrawTexture(
                        new Rect(rect.x + (rect.width - trophySize) * 0.5f, cursorY, trophySize, trophySize),
                        trophy,
                        ScaleMode.ScaleToFit);
                    cursorY += trophySize + 4f;
                }
            }

            GUI.color = borderColor;
            GUI.Label(
                new Rect(rect.x + 10f, cursorY, rect.width - 20f, isFirstPlace ? 28f : 24f),
                entry.RankLabel,
                isFirstPlace ? _podiumFirstRankStyle : _podiumRankStyle);
            cursorY += isFirstPlace ? 30f : 28f;

            GUI.color = entry.PlayerId == _localPlayerId
                ? new Color(0.62f, 0.98f, 0.82f, 1f)
                : Color.white;
            GUI.Label(
                new Rect(rect.x + 10f, cursorY, rect.width - 20f, isFirstPlace ? 34f : 30f),
                entry.DisplayName,
                isFirstPlace ? _podiumFirstNameStyle : _podiumNameStyle);
            GUI.color = prev;
        }

        private void DrawInlineHpAndShieldBar(InlineHealthBarRects bars, bool hasShield)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.10f, 0.13f, 0.17f, 0.90f);
            GUI.DrawTexture(bars.TrackRect, _whiteTexture);

            if (bars.HpFillRect.width > 0.5f)
            {
                GUI.color = SelfHpColor;
                GUI.DrawTexture(bars.HpFillRect, _whiteTexture);
            }

            if (hasShield && bars.ShieldFillRect.width > 0.5f)
            {
                GUI.color = HudHealthDisplayModel.OceanBlueShieldColor;
                GUI.DrawTexture(bars.ShieldFillRect, _whiteTexture);
            }

            GUI.color = prev;
        }

        private void DrawCenterHudNotice(float virtualWidth, float virtualHeight)
        {
            CenterNoticeDisplay notice = CenterHudNoticeResolver.Resolve(
                _runtime.IsReconnecting,
                _runtime.LastStatusMessage,
                _runtime.LastErrorCode,
                _upgradeNotice);
            if (!notice.IsVisible)
            {
                return;
            }

            Color prev = GUI.color;
            if (notice.Kind == CenterNoticeKind.UpgradeNotice)
            {
                Rect rect = CenterHudNoticeResolver.ComputeUpgradeNoticeRect(virtualWidth, virtualHeight);
                GUI.color = new Color(0.16f, 0.17f, 0.19f, notice.Alpha);
                GUI.Label(rect, notice.Text, _centerNoticeStyle);
            }
            else
            {
                Rect rect = CenterHudNoticeResolver.ComputeCenterNoticeRect(virtualWidth, virtualHeight);
                Color bg = new Color(0.14f, 0.12f, 0.13f, 0.94f * notice.Alpha);
                Color border = new Color(0.95f, 0.42f, 0.36f, 0.94f * notice.Alpha);
                DrawFramedRect(rect, bg, border, 2f);
                GUI.color = new Color(1.0f, 0.92f, 0.88f, notice.Alpha);
                GUI.Label(rect, notice.Text, _centerNoticeStyle);
            }

            GUI.color = prev;
        }

        private void DrawCountdownOverlay(float virtualWidth, float virtualHeight)
        {
            Texture2D digitTex = PlaytestHudVisuals.GetOrCreateCountdownDigitTexture(_countdownOverlay.CurrentStep);
            if (digitTex == null)
            {
                return;
            }

            Color prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, CountdownOverlayModel.BackdropAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, virtualWidth, virtualHeight), _whiteTexture);

            float scale = _countdownOverlay.CurrentScale;
            if (scale > 0.001f)
            {
                float w = 220f * scale;
                float h = 275f * scale;
                Rect digitRect = new Rect((virtualWidth - w) * 0.5f, (virtualHeight - h) * 0.5f, w, h);
                GUI.color = Color.white;
                GUI.DrawTexture(digitRect, digitTex, ScaleMode.ScaleToFit);
            }

            GUI.color = prev;
        }

        private void DrawFramedRect(Rect rect, Color fillColor, Color borderColor, float borderThickness)
        {
            Color prev = GUI.color;
            GUI.color = borderColor;
            GUI.DrawTexture(rect, _whiteTexture);
            GUI.color = fillColor;
            GUI.DrawTexture(
                new Rect(
                    rect.x + borderThickness,
                    rect.y + borderThickness,
                    Mathf.Max(0f, rect.width - (borderThickness * 2f)),
                    Mathf.Max(0f, rect.height - (borderThickness * 2f))),
                _whiteTexture);
            GUI.color = prev;
        }

        private void UpdateHudOverlays(float dt)
        {
            _upgradeNotice.Step(dt);

            if (_runtime == null || _runtime.Role == LanRuntimeRole.None || !_runtime.HasSnapshot)
            {
                _countdownOverlay.Reset();
                _upgradeNotice.Clear();
                _prevHudRoomState = RoomState.Offline;
                return;
            }

            RoomSnapshotMessage snap = _runtime.LatestSnapshot;
            if (snap.State != _prevHudRoomState)
            {
                _prevHudRoomState = snap.State;
                _upgradeNotice.Clear();
            }

            if (_runtime.HasActiveLocalCardOffer)
            {
                _upgradeNotice.Clear();
            }

            float hostRemaining = _runtime.Role == LanRuntimeRole.Host && _runtime.HostSession != null
                ? _runtime.HostSession.CountdownRemainingSeconds
                : snap.CountdownRemainingSeconds;
            if (_countdownOverlay.SyncFromHost(snap.State, hostRemaining, dt))
            {
                AudioManager.Play(SfxGroup.UiClick, 0.85f);
            }
        }

        private void TriggerLocalCardOfferRequest()
        {
            if (_runtime == null || !_runtime.HasSnapshot || _runtime.HasActiveLocalCardOffer)
            {
                return;
            }

            RoomState state = _runtime.LatestSnapshot.State;
            if (state != RoomState.Playing && state != RoomState.FinalDuel)
            {
                return;
            }

            if (!TryFindLocalSlot(out SyncedSlotState localSlot) || localSlot.LifeState == (byte)LifeState.Ghost)
            {
                return;
            }

            if (localSlot.PendingUpgradeCount <= 0)
            {
                _upgradeNotice.Show(UpgradeNoticeState.NoExpMessage, UpgradeNoticeState.DefaultDurationSeconds);
                Debug.Log($"[{CenterHudNoticeResolver.NoPendingUpgradeErrorCode}] No pending upgrade offer available.");
                return;
            }

            _upgradeNotice.Clear();
            _runtime.RequestLocalCardOffer();
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        private void DrawDeveloperConsole(float virtualWidth, float virtualHeight)
        {
            const float w = 310f;
            float h = Mathf.Min(virtualHeight - 64f, 470f);
            GUILayout.BeginArea(new Rect(12f, virtualHeight - h - 12f, w, h), _panelStyle);
            bool isHost = _runtime.Role == LanRuntimeRole.Host;
            GUILayout.Label($"DEV CONSOLE | {(isHost ? "HOST" : "CLIENT READ-ONLY")}", _titleStyle);
            GUILayout.Label($"FPS: {_frameTimeTracker.CurrentFps} | RAM: {_cachedRamMb} MB | Ping: {_runtime.PingMs} ms", _smallLabelStyle);
            if (!string.IsNullOrEmpty(_runtime.LastDevMessage))
            {
                GUILayout.Label(_runtime.LastDevMessage, _smallLabelStyle);
            }

            GUI.enabled = isHost;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+100 EXP", _buttonStyle, GUILayout.Height(30f)))
                _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.AddExp, _localPlayerId, intValue: 100));
            if (GUILayout.Button("+1 Level", _buttonStyle, GUILayout.Height(30f)))
                _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.LevelUp, _localPlayerId));
            GUILayout.EndHorizontal();

            IReadOnlyList<CardDefinition> allCards = CardCatalog.All;
            _devCardIndex = Mathf.Clamp(_devCardIndex, 0, Math.Max(0, allCards.Count - 1));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", _buttonStyle, GUILayout.Width(32f), GUILayout.Height(28f)))
                _devCardIndex = (_devCardIndex - 1 + allCards.Count) % allCards.Count;
            GUILayout.Label(allCards[_devCardIndex].Id, _smallLabelStyle);
            if (GUILayout.Button(">", _buttonStyle, GUILayout.Width(32f), GUILayout.Height(28f)))
                _devCardIndex = (_devCardIndex + 1) % allCards.Count;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Grant Card", _buttonStyle, GUILayout.Height(28f)))
                _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.GrantCard, _localPlayerId, stringValue: allCards[_devCardIndex].Id));
            if (GUILayout.Button("+K2 Fire", _buttonStyle, GUILayout.Height(28f)))
                _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.AddK2Skill, _localPlayerId, stringValue: "K2_FIREBALL"));
            if (GUILayout.Button("-K2 Last", _buttonStyle, GUILayout.Height(28f)))
                _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.RemoveK2Skill, _localPlayerId));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn Boss", _buttonStyle, GUILayout.Height(30f)))
                _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.SpawnBoss, _localPlayerId));
            if (GUILayout.Button("Add Bot", _buttonStyle, GUILayout.Height(30f)))
                _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.AddBot, _localPlayerId, intValue: 1));
            GUILayout.EndHorizontal();

            if (GUILayout.Button("Sim 100k Cards", _buttonStyle, GUILayout.Height(26f)))
            {
                var rng = new GameRandom(DateTime.UtcNow.Ticks).GetStream(RandomStream.Cards);
                var counts = new int[5];
                float[] rarityWeights = CardDrawEngine.ComputeFinalRarityWeights(_config, 0, 0);
                for (int i = 0; i < 100000; i++) counts[rng.NextWeightedIndex(rarityWeights)] += 1;
                _devSim100kSummary = $"C:{counts[0] / 1000f:F1}% U:{counts[1] / 1000f:F1}% R:{counts[2] / 1000f:F1}% E:{counts[3] / 1000f:F1}% L:{counts[4] / 1000f:F1}%";
            }

            if (!string.IsNullOrEmpty(_devSim100kSummary))
            {
                GUILayout.Label(_devSim100kSummary, _smallLabelStyle);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Kill Self", _buttonStyle, GUILayout.Height(30f)))
                _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.KillActor, _localPlayerId));
            if (GUILayout.Button("Revive Self", _buttonStyle, GUILayout.Height(30f)))
                _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.ReviveActor, _localPlayerId));
            GUILayout.EndHorizontal();

            GUILayout.Label($"Cooldown Scale: {_devCooldownScale:F2}x", _smallLabelStyle);
            float nextScale = GUILayout.HorizontalSlider(_devCooldownScale, 0f, 2f);
            if (Mathf.Abs(nextScale - _devCooldownScale) > 0.05f)
            {
                _devCooldownScale = nextScale;
                _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.SetCooldownScale, _localPlayerId, floatValue: _devCooldownScale));
            }
            GUI.enabled = true;
            GUILayout.EndArea();
        }
#endif

        private void SyncWorldPropsVisuals()
        {
            if (_runtime == null || !_runtime.HasWorldProps)
            {
                ClearWorldPropsVisuals();
                return;
            }

            if (_worldPropsRoot == null)
            {
                _worldPropsRoot = new GameObject("WorldProps");
            }

            SyncedWorldPropsMessage wp = _runtime.LatestWorldProps;
            if (wp.Boss.Spawned && !_prevBossSpawned)
            {
                _prevBossSpawned = true;
                AudioManager.Play(SfxGroup.BossSpawn, 0.9f);
            }
            else if (!wp.Boss.Spawned)
            {
                _prevBossSpawned = false;
            }

            if (wp.Boss.Spawned && wp.Boss.Alive)
            {
                if (_bossObject == null)
                {
                    _bossObject = LowPolyVisualFactory.CreateBossGolem(_worldPropsRoot.transform, ResolveAvatarMaterial(), SetRendererColor);
                }

                _bossObject.SetActive(true);
                _bossObject.transform.position = new Vector3(wp.Boss.PosX, 1.1f, wp.Boss.PosZ);
            }
            else if (_bossObject != null)
            {
                _bossObject.SetActive(false);
            }

            Material mat = ResolveAvatarMaterial();
            bool hasLocalSlot = TryFindLocalSlot(out SyncedSlotState localHeartSlot);
            bool showLocalHearts = !wp.RevivesLocked && hasLocalSlot && localHeartSlot.LifeState == (byte)LifeState.Ghost;
            IReadOnlyList<SyncedHeartState> privateHearts = showLocalHearts ? _runtime.LocalPrivateHearts : Array.Empty<SyncedHeartState>();
            int activeHearts = 0;
            for (int i = 0; i < privateHearts.Count; i++)
            {
                SyncedHeartState h = privateHearts[i];
                if (h.IsCollected) continue;
                while (_heartPool.Count <= activeHearts)
                {
                    GameObject heart = LowPolyVisualFactory.CreateRevivalHeart(
                        $"Heart_{_heartPool.Count}",
                        _worldPropsRoot.transform,
                        mat,
                        SetRendererColor);
                    _heartPool.Add(heart);
                }

                GameObject go = _heartPool[activeHearts++];
                go.SetActive(true);
                go.transform.position = new Vector3(h.PosX, 0.35f, h.PosZ);
            }

            for (int i = activeHearts; i < _heartPool.Count; i++)
            {
                _heartPool[i].SetActive(false);
            }

            bool showLocalAltars = showLocalHearts && !localHeartSlot.UsedAltarRevive;
            int activeAltars = 0;
            for (int i = 0; showLocalAltars && i < wp.Altars.Count; i++)
            {
                SyncedAltarState a = wp.Altars[i];
                if (!a.IsActive) continue;
                while (_altarPool.Count <= activeAltars)
                {
                    GameObject altar = LowPolyVisualFactory.CreateRevivalAltar(
                        $"Altar_{_altarPool.Count}",
                        _worldPropsRoot.transform,
                        mat,
                        SetRendererColor);
                    _altarPool.Add(altar);
                }

                GameObject go = _altarPool[activeAltars++];
                go.SetActive(true);
                go.transform.position = new Vector3(a.PosX, 0.04f, a.PosZ);
                go.transform.localScale = new Vector3(a.Radius * 2f, 1f, a.Radius * 2f);
            }

            for (int i = activeAltars; i < _altarPool.Count; i++)
            {
                _altarPool[i].SetActive(false);
            }
        }

        private void ClearWorldPropsVisuals()
        {
            if (_bossObject != null)
            {
                _bossObject.SetActive(false);
            }

            for (int i = 0; i < _heartPool.Count; i++)
            {
                if (_heartPool[i] != null) _heartPool[i].SetActive(false);
            }

            for (int i = 0; i < _altarPool.Count; i++)
            {
                if (_altarPool[i] != null) _altarPool[i].SetActive(false);
            }
        }

        private void DrawHostQrPreview()
        {
            if (_runtime == null || _runtime.HostSession == null) return;
            string key = $"{_runtime.HostLanIpAddress}|{_runtime.ActiveGamePort}|{_runtime.HostSession.RoomId}|{_runtime.HostSession.HasPassword}";
            if (!string.Equals(_hostQrCacheKey, key, StringComparison.Ordinal))
            {
                _hostQrCacheKey = key;
                _hostQrEncoded = RoomQrPayloadCodec.Encode(new RoomQrPayload(
                    _runtime.HostLanIpAddress,
                    _runtime.ActiveGamePort,
                    _runtime.HostSession.RoomId,
                    LanNetworkRuntime.ProtocolVersion,
                    _runtime.HostSession.HasPassword));
                try
                {
                    bool[,] mat = QrMatrixEncoder.Encode(_hostQrEncoded);
                    int n = mat.GetLength(0);
                    int quiet = 2;
                    int texSize = n + (quiet * 2);
                    if (_hostQrTexture != null) Destroy(_hostQrTexture);
                    _hostQrTexture = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                    var pixels = new Color[texSize * texSize];
                    for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                    for (int r = 0; r < n; r++)
                    {
                        for (int c = 0; c < n; c++)
                        {
                            if (mat[r, c])
                            {
                                pixels[((texSize - 1 - (r + quiet)) * texSize) + (c + quiet)] = Color.black;
                            }
                        }
                    }

                    _hostQrTexture.SetPixels(pixels);
                    _hostQrTexture.Apply();
                }
                catch
                {
                    _hostQrTexture = null;
                }
            }

            GUILayout.BeginHorizontal();
            if (_hostQrTexture != null)
            {
                Rect qrRect = GUILayoutUtility.GetRect(64f, 64f, GUILayout.Width(64f), GUILayout.Height(64f));
                GUI.DrawTexture(qrRect, _hostQrTexture);
            }

            if (GUILayout.Button("Sao chép QR", _buttonStyle, GUILayout.Height(30f)))
            {
                GUIUtility.systemCopyBuffer = _hostQrEncoded;
            }
            GUILayout.EndHorizontal();
        }

        private void DrawCharacterSelectorRow()
        {
            string currentChar = _runtime != null && _runtime.Role != LanRuntimeRole.None
                ? _runtime.LocalCharacterId
                : (_runtime != null ? _runtime.LocalCharacterId : CharacterCatalog.DefaultCharacterId);

            int count = CharacterCatalog.All.Count;
            if (count == 0) return;
            Rect row = GUILayoutUtility.GetRect(0f, 46f, GUILayout.ExpandWidth(true));
            const float gap = 4f;
            float width = Mathf.Max(1f, (row.width - gap * (count - 1)) / count);
            for (int i = 0; i < CharacterCatalog.All.Count; i++)
            {
                CharacterDefinition def = CharacterCatalog.All[i];
                bool selected = string.Equals(currentChar, def.Id, StringComparison.OrdinalIgnoreCase);
                Rect cell = new Rect(row.x + i * (width + gap), row.y, width, row.height);
                GUIStyle style = selected ? _selectedButtonStyle : _buttonStyle;
                if (GUI.Button(cell, GUIContent.none, style))
                {
                    _runtime?.SelectLocalCharacter(def.Id);
                }
                if (Event.current.type != EventType.Repaint) continue;
                Texture2D icon = ArenaIconRegistry.Get(def.Id);
                bool showIcon = icon != null && width >= 116f;
                if (showIcon)
                    GUI.DrawTexture(new Rect(cell.x + 5f, cell.y + 7f, 32f, 32f), icon, ScaleMode.ScaleToFit);
                float inset = showIcon ? 38f : 0f;
                string label = width < 94f ? def.Id : $"{def.DisplayName}\n{def.Id}";
                GUI.Label(new Rect(cell.x + inset, cell.y, width - inset, cell.height), label,
                    selected ? _selectedButtonStyle : _buttonStyle);
            }
        }

        private void DrawWorldOverlays(float scale)
        {
            Camera cam = Camera.main;
            if (cam == null || _runtime == null || !_runtime.HasSnapshot || _runtime.LatestSnapshot.State == RoomState.Results)
            {
                return;
            }

            RoomSnapshotMessage snap = _runtime.LatestSnapshot;
            for (int i = 0; i < snap.Slots.Count; i++)
            {
                SyncedSlotState slot = snap.Slots[i];
                if (!_avatars.TryGetValue(slot.PlayerId, out AvatarView view) || view.Root == null)
                {
                    continue;
                }

                Vector3 worldAbove = view.Root.transform.position + new Vector3(0f, 1.15f, 0.9f);
                Vector3 screenPos = cam.WorldToScreenPoint(worldAbove);
                if (screenPos.z <= 0f)
                {
                    continue;
                }

                float guiX = screenPos.x / scale;
                float guiY = (Screen.height - screenPos.y) / scale;
                bool isLocal = slot.PlayerId == _localPlayerId;

                if (slot.LifeState == (byte)LifeState.Ghost)
                {
                    continue;
                }

                var tagRect = new Rect(guiX - 68f, guiY - 30f, 136f, 20f);
                string stateTag = slot.LifeState == (byte)LifeState.Eliminated ? " [KO]" : (slot.IsInvulnerable ? " [INV]" : string.Empty);
                GUI.Label(tagRect, $"{slot.DisplayName} ({slot.CharacterId}){stateTag}", _worldTagStyle);

                if (slot.LifeState != (byte)LifeState.Eliminated)
                {
                    var hpRect = new Rect(guiX - 38f, guiY - 8f, 76f, 9f);
                    DrawBar(hpRect, slot.CurrentHp / Mathf.Max(1f, slot.MaxHp), isLocal ? SelfHpColor : EnemyHpColor);
                }
            }
        }

        private void DrawBar(Rect rect, float ratio, Color fillColor)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.08f, 0.10f, 0.12f, 0.85f);
            GUI.DrawTexture(rect, _whiteTexture);

            float clamped = Mathf.Clamp01(ratio);
            if (clamped > 0f)
            {
                GUI.color = fillColor;
                var fillRect = new Rect(rect.x + 1f, rect.y + 1f, (rect.width - 2f) * clamped, rect.height - 2f);
                GUI.DrawTexture(fillRect, _whiteTexture);
            }

            GUI.color = prev;
        }

        private void DrawLeftMoveJoystick(float virtualWidth, float virtualHeight, float scale)
        {
            float btnScale = Mathf.Clamp(GetSettings().ButtonScale, 0.8f, 1.35f);
            float outerSize = 156f * btnScale;
            float knobSize = 62f * btnScale;
            const float margin = 24f;

            Vector2 center = new Vector2(margin + outerSize * 0.5f, virtualHeight - margin - outerSize * 0.5f);
            if (_moveTouchId != -1)
            {
                center = new Vector2(
                    Mathf.Clamp(_moveOriginScreen.x / scale, outerSize * 0.5f + 8f, virtualWidth * 0.42f),
                    Mathf.Clamp((Screen.height - _moveOriginScreen.y) / scale, outerSize * 0.5f + 170f, virtualHeight - outerSize * 0.5f - 8f)
                );
            }

            DrawJoystickVisual(center, outerSize, knobSize, _moveVector, _moveTouchId == -1 ? "DI CHUYỂN" : string.Empty);
        }

        private void DrawRightAimJoystick(float virtualWidth, float virtualHeight, float scale)
        {
            float btnScale = Mathf.Clamp(GetSettings().ButtonScale, 0.8f, 1.35f);
            float outerSize = 156f * btnScale;
            float knobSize = 62f * btnScale;
            const float margin = 24f;

            Vector2 center = new Vector2(virtualWidth - margin - outerSize * 0.5f, virtualHeight - margin - outerSize * 0.5f);
            if (_aimTouchId != -1)
            {
                center = new Vector2(
                    Mathf.Clamp(_aimOriginScreen.x / scale, virtualWidth * 0.58f, virtualWidth - outerSize * 0.5f - 8f),
                    Mathf.Clamp((Screen.height - _aimOriginScreen.y) / scale, outerSize * 0.5f + 170f, virtualHeight - outerSize * 0.5f - 8f)
                );
            }

            DrawJoystickVisual(center, outerSize, knobSize, _aimVector, _aimTouchId == -1 ? "NGẮM\n(Chạm/Giữ)" : string.Empty);
        }

        public static float ComputeHudGuiScale(float screenHeight)
        {
            return Mathf.Clamp(screenHeight / VirtualReferenceHeight, 0.85f, 2.2f);
        }

        public static Rect ComputeArenaMenuButtonRect(float virtualWidth, float margin = 12f)
        {
            return new Rect(virtualWidth - 110f - margin, margin, 110f, 38f);
        }

        public static Rect ComputeArenaMenuDropdownRect(float virtualWidth, float margin = 12f)
        {
            Rect btn = ComputeArenaMenuButtonRect(virtualWidth, margin);
            return new Rect(virtualWidth - 290f - margin, btn.yMax + 6f, 290f, 236f);
        }

        public static bool IsScreenPointOverArenaMenu(Vector2 screenPos, float screenWidth, float screenHeight, float guiScale, bool menuExpanded)
        {
            if (guiScale <= 0.001f) return false;
            float virtualWidth = screenWidth / guiScale;
            Vector2 guiPos = new Vector2(screenPos.x / guiScale, (screenHeight - screenPos.y) / guiScale);
            if (ComputeArenaMenuButtonRect(virtualWidth).Contains(guiPos))
            {
                return true;
            }
            return menuExpanded && ComputeArenaMenuDropdownRect(virtualWidth).Contains(guiPos);
        }

        private void ClearHeldInputOnUiToggle()
        {
            _moveTouchId = -1;
            _aimTouchId = -1;
            _moveVector = Vector2.zero;
            _aimVector = Vector2.zero;
            _pendingAimTap = false;
            _k2AimController.Cancel();
            _k2UiButtonClickedThisFrame = true;
        }

        private void EnsureCircularJoystickTextures()
        {
            if (_circleJoyBgTex == null)
            {
                _circleJoyBgTex = CreateCircleTexture(128, new Color(0.08f, 0.10f, 0.14f, 0.42f), new Color(1f, 1f, 1f, 0.35f), 3f);
            }
            if (_circleJoyKnobTex == null)
            {
                _circleJoyKnobTex = CreateCircleTexture(64, new Color(0.95f, 0.97f, 1f, 0.72f), new Color(1f, 1f, 1f, 0.90f), 2f);
            }
        }

        private static Texture2D CreateCircleTexture(int size, Color fill, Color rim, float rimPx)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float half = size * 0.5f;
            float outerR = half - 1f;
            float innerR = outerR - rimPx;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    Color c = dist > outerR ? Color.clear : (dist >= innerR ? rim : fill);
                    pixels[(y * size) + x] = (Color32)c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private void DrawJoystickVisual(Vector2 center, float outerSize, float knobSize, Vector2 value, string caption)
        {
            EnsureCircularJoystickTextures();
            var outerRect = new Rect(center.x - outerSize * 0.5f, center.y - outerSize * 0.5f, outerSize, outerSize);
            GUI.DrawTexture(outerRect, _circleJoyBgTex, ScaleMode.ScaleToFit);
            if (!string.IsNullOrEmpty(caption))
            {
                GUI.Label(outerRect, caption, _smallLabelStyle);
            }

            Vector2 clamped = value.sqrMagnitude > 1f ? value.normalized : value;
            Vector2 knobOffset = new Vector2(clamped.x, -clamped.y) * ((outerSize - knobSize) * 0.45f);
            var knobRect = new Rect(
                center.x + knobOffset.x - knobSize * 0.5f,
                center.y + knobOffset.y - knobSize * 0.5f,
                knobSize,
                knobSize
            );
            GUI.DrawTexture(knobRect, _circleJoyKnobTex, ScaleMode.ScaleToFit);
        }

        private void UpdateDualInputs()
        {
            if (_runtime == null || _runtime.Role == LanRuntimeRole.None)
            {
                ResetAllTouchState();
                return;
            }

            Vector2 move = Vector2.zero;
            Vector2 aim = Vector2.zero;
            bool aimTap = false;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
                if (keyboard.spaceKey.wasPressedThisFrame) aimTap = true;
                if (keyboard.qKey.wasPressedThisFrame) _runtime.TriggerLocalK1();
                if (keyboard.eKey.wasPressedThisFrame) ToggleLocalK2AimMode();
                if (keyboard.tabKey.wasPressedThisFrame) TriggerLocalCardOfferRequest();
                if (_runtime.HasActiveLocalCardOffer)
                {
                    if (keyboard.digit1Key.wasPressedThisFrame) _runtime.SelectLocalCard(_runtime.ActiveLocalCardOffer.OfferId, 0);
                    else if (keyboard.digit2Key.wasPressedThisFrame) _runtime.SelectLocalCard(_runtime.ActiveLocalCardOffer.OfferId, 1);
                    else if (keyboard.digit3Key.wasPressedThisFrame) _runtime.SelectLocalCard(_runtime.ActiveLocalCardOffer.OfferId, 2);
                }
                if (keyboard.rKey.wasPressedThisFrame && _runtime.HasSnapshot && _runtime.LatestSnapshot.State == RoomState.Lobby)
                {
                    if (_runtime.Role == LanRuntimeRole.Client) _runtime.ToggleLocalReady();
                    else if (_runtime.Role == LanRuntimeRole.Host) _runtime.StartMatch();
                }

                if (keyboard.f5Key.wasPressedThisFrame && _runtime.Role == LanRuntimeRole.Host && _runtime.HasSnapshot && _runtime.LatestSnapshot.State != RoomState.Lobby)
                {
                    _runtime.ReturnToLobby();
                }
            }

            Mouse mouse = Mouse.current;
            if (!Application.isMobilePlatform && mouse != null && mouse.leftButton.isPressed && Camera.main != null)
            {
                Vector3 screen = mouse.position.ReadValue();
                if (screen.y > Screen.height * 0.25f || (screen.x > Screen.width * 0.2f && screen.x < Screen.width * 0.8f))
                {
                    if (_avatars.TryGetValue(_localPlayerId, out AvatarView localView) && localView.Root != null)
                    {
                        Vector3 playerScreen = Camera.main.WorldToScreenPoint(localView.Root.transform.position);
                        Vector2 delta = new Vector2(screen.x - playerScreen.x, screen.y - playerScreen.y);
                        if (delta.sqrMagnitude > 16f)
                        {
                            aim = delta.normalized;
                        }
                    }
                }
            }

            ReadMultiTouchJoysticks(ref move, ref aim, ref aimTap);

            if (move.sqrMagnitude > 1f)
            {
                move.Normalize();
            }

            bool canAimK2 = CanEnterK2AimMode(out K2AimPreviewSpec previewSpec);
            _k2AimController.SyncValidity(canAimK2);

            bool touchAimActive = _aimTouchId != -1;
            bool touchAimReleased = _prevTouchAimActive && !touchAimActive;
            _prevTouchAimActive = touchAimActive;

            bool hasMouseArenaVector = false;
            float mouseDeltaX = 0f;
            float mouseDeltaZ = 0f;
            bool pointerOverUi = _k2UiButtonClickedThisFrame || GUIUtility.hotControl != 0;
            if (!Application.isMobilePlatform && mouse != null && Camera.main != null &&
                _avatars.TryGetValue(_localPlayerId, out AvatarView aimAvatar) && aimAvatar.Root != null)
            {
                Vector3 screen = mouse.position.ReadValue();
                bool inHudBottomBand = screen.y <= Screen.height * 0.20f && (screen.x <= Screen.width * 0.25f || screen.x >= Screen.width * 0.72f);
                if (inHudBottomBand)
                {
                    pointerOverUi = true;
                }
                else
                {
                    Ray ray = Camera.main.ScreenPointToRay(screen);
                    if (Mathf.Abs(ray.direction.y) > 0.001f)
                    {
                        float t = -ray.origin.y / ray.direction.y;
                        if (t > 0f)
                        {
                            Vector3 worldHit = ray.origin + (ray.direction * t);
                            Vector3 originPos = aimAvatar.Root.transform.position;
                            mouseDeltaX = worldHit.x - originPos.x;
                            mouseDeltaZ = worldHit.z - originPos.z;
                            hasMouseArenaVector = true;
                        }
                    }
                }
            }

            bool leftHeldNow = !Application.isMobilePlatform && mouse != null && mouse.leftButton.isPressed;
            _k2AimController.UpdateReleaseState(leftHeldNow);

            if (_k2AimController.IsAiming)
            {
                bool rightClick = mouse != null && mouse.rightButton.wasPressedThisFrame;
                bool leftPressed = mouse != null && mouse.leftButton.wasPressedThisFrame;
                bool shouldCast = _k2AimController.UpdateFrame(
                    rightClickPressed: rightClick,
                    isMouseLeftHeld: leftHeldNow,
                    mouseLeftPressedThisFrame: leftPressed,
                    pointerOverUi: pointerOverUi,
                    hasMouseArenaVector: hasMouseArenaVector,
                    mouseDeltaX: mouseDeltaX,
                    mouseDeltaZ: mouseDeltaZ,
                    maxPreviewRange: previewSpec.Range,
                    touchAimActive: touchAimActive,
                    touchAimReleasedThisFrame: touchAimReleased,
                    touchAimX: _aimVector.x,
                    touchAimZ: _aimVector.y,
                    touchAimMagnitude: _aimVector.magnitude);

                if (shouldCast)
                {
                    _runtime.TriggerLocalK2(
                        aimX: _k2AimController.AimDirX,
                        aimZ: _k2AimController.AimDirZ,
                        targetDistanceRatio: _k2AimController.TargetDistanceRatio);
                }
            }

            _k2UiButtonClickedThisFrame = false;
            UpdateK2AimPreviewVisual(canAimK2, previewSpec);

            if (K2AimPreviewModel.ShouldSuppressBasicAttack(_k2AimController.ShouldSuppressBasicAttack))
            {
                // UX-004: Zero out basic-attack aim vector & tap while aiming K2 AND while consuming the confirm left-click until mouse release.
                aimTap = false;
                _pendingAimTap = false;
                aim = Vector2.zero;
            }
            else if (_pendingAimTap)
            {
                aimTap = true;
                _pendingAimTap = false;
            }

            _lastSentMove = move;
            _runtime.SetMoveInput(move.x, move.y);
            _runtime.SetAimInput(aim.x, aim.y, aimTap);
        }

        private bool CanEnterK2AimMode(out K2AimPreviewSpec previewSpec)
        {
            previewSpec = default;
            if (_runtime == null || !_runtime.HasSnapshot)
            {
                return false;
            }

            RoomState state = _runtime.LatestSnapshot.State;
            if (state != RoomState.Playing && state != RoomState.FinalDuel)
            {
                return false;
            }

            if (!TryFindLocalSlot(out SyncedSlotState localSlot))
            {
                return false;
            }

            if (localSlot.LifeState != (byte)LifeState.Alive || localSlot.K2SkillCount <= 0 || localSlot.K2Cooldown > 0.05f)
            {
                return false;
            }

            return _runtime.TryGetLocalK2PreviewSpec(out previewSpec);
        }

        private void ToggleLocalK2AimMode()
        {
            bool canAim = CanEnterK2AimMode(out _);
            Mouse mouse = Mouse.current;
            bool leftHeld = !Application.isMobilePlatform && mouse != null && mouse.leftButton.isPressed;
            Vector2 currentAim = _aimVector.sqrMagnitude > 0.01f ? _aimVector : Vector2.up;
            _k2AimController.TryToggleAim(canAim, currentAim.x, currentAim.y, leftHeld);
        }

        private void UpdateK2AimPreviewVisual(bool canAimK2, K2AimPreviewSpec spec)
        {
            if (!_k2AimController.IsAiming || !canAimK2 || !_avatars.TryGetValue(_localPlayerId, out AvatarView localView) || localView.Root == null)
            {
                if (_k2PreviewRig != null && _k2PreviewRig.activeSelf)
                {
                    _k2PreviewRig.SetActive(false);
                }
                return;
            }

            if (_k2PreviewRig == null)
            {
                _k2PreviewRig = LowPolyVisualFactory.CreateK2PreviewRig(_vfxRoot != null ? _vfxRoot.transform : null, ResolveAvatarMaterial(), SetRendererColor);
            }

            Vector3 origin = localView.Root.transform.position;
            _k2PreviewRig.SetActive(true);
            ApplyK2PreviewTransform(
                _k2PreviewRig,
                origin,
                _k2AimController.AimDirX,
                _k2AimController.AimDirZ,
                _k2AimController.TargetDistanceRatio,
                spec,
                _arenaMap.HalfWidth,
                _arenaMap.HalfHeight);

            Color elemColor = ElementVfxPalette.GetColor(spec.Element);
            Color previewTint = new Color(elemColor.r, elemColor.g, elemColor.b, 0.52f);
            Transform lineTf = _k2PreviewRig.transform.Find("PreviewLine");
            if (lineTf != null && lineTf.gameObject.activeSelf)
            {
                SetRendererColor(lineTf.GetComponent<Renderer>(), previewTint);
            }
            Transform ringTf = _k2PreviewRig.transform.Find("PreviewRing");
            if (ringTf != null && ringTf.gameObject.activeSelf)
            {
                SetRendererColor(ringTf.GetComponent<Renderer>(), previewTint);
            }
        }

        public static void ApplyK2PreviewTransform(
            GameObject previewRig,
            Vector3 origin,
            float aimDirX,
            float aimDirZ,
            float targetDistanceRatio,
            K2AimPreviewSpec spec,
            float arenaHalfWidth,
            float arenaHalfHeight)
        {
            if (previewRig == null) return;

            float yaw = Mathf.Atan2(aimDirX, aimDirZ) * Mathf.Rad2Deg;
            previewRig.transform.position = new Vector3(origin.x, 0f, origin.z);
            previewRig.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            Transform lineTf = previewRig.transform.Find("PreviewLine");
            Transform ringTf = previewRig.transform.Find("PreviewRing");
            bool isSelfCentered = K2AimPreviewModel.IsSelfCenteredDelivery(spec.DeliveryKind);
            bool isGroundAoE = K2AimPreviewModel.IsGroundAreaDelivery(spec.DeliveryKind);
            float targetDist = isSelfCentered ? 0f : Mathf.Clamp(spec.Range * targetDistanceRatio, 0f, spec.Range);
            float clampedCx = origin.x;
            float clampedCz = origin.z;
            float clampedDist = targetDist;
            if (isGroundAoE && !isSelfCentered)
            {
                CombatSystem.ResolveGroundZoneCenter(
                    origin.x,
                    origin.z,
                    aimDirX,
                    aimDirZ,
                    targetDist,
                    arenaHalfWidth,
                    arenaHalfHeight,
                    out clampedCx,
                    out clampedCz);
                float dx = clampedCx - origin.x;
                float dz = clampedCz - origin.z;
                clampedDist = Mathf.Sqrt((dx * dx) + (dz * dz));
                if (clampedDist > 0.001f)
                {
                    float clampedYaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                    previewRig.transform.rotation = Quaternion.Euler(0f, clampedYaw, 0f);
                }
            }

            if (lineTf != null)
            {
                bool showLine = !isGroundAoE || (!isSelfCentered && clampedDist > 0.5f);
                lineTf.gameObject.SetActive(showLine);
                if (showLine)
                {
                    float len = isGroundAoE ? clampedDist : spec.Range;
                    float width = isGroundAoE ? 0.20f : Mathf.Max(0.35f, spec.Radius * 0.7f);
                    lineTf.localPosition = new Vector3(0f, 0.08f, len * 0.5f);
                    lineTf.localScale = new Vector3(width, 0.03f, len);
                }
            }

            if (ringTf != null)
            {
                ringTf.gameObject.SetActive(isGroundAoE);
                if (isGroundAoE)
                {
                    float diam = Mathf.Max(0.8f, spec.Radius * 2f);
                    if (isSelfCentered)
                    {
                        ringTf.localPosition = new Vector3(0f, 0.09f, 0f);
                    }
                    else
                    {
                        ringTf.position = new Vector3(clampedCx, 0.09f, clampedCz);
                    }
                    ringTf.localScale = new Vector3(diam, 0.03f, diam);
                }
            }
        }

        private void ReadMultiTouchJoysticks(ref Vector2 move, ref Vector2 aim, ref bool aimTap)
        {
            if (!GetSettings().ResolveShowVirtualJoysticks(Application.isMobilePlatform))
            {
                _moveTouchId = -1;
                _aimTouchId = -1;
                return;
            }

            var touches = EnhancedTouch.activeTouches;
            bool moveStillActive = false;
            bool aimStillActive = false;
            float maxRadiusPx = Mathf.Max(52f, Screen.height * 0.10f);
            float sensitivity = Mathf.Clamp(GetSettings().JoystickSensitivity, 0.5f, 2.0f);
            float deadzone = _config.AimDeadzone;

            for (int i = 0; i < touches.Count; i++)
            {
                EnhancedTouch touch = touches[i];
                if (touch.phase == InputTouchPhase.Began)
                {
                    float guiScale = ComputeHudGuiScale(Screen.height);
                    if (IsScreenPointOverArenaMenu(touch.screenPosition, Screen.width, Screen.height, guiScale, _arenaMenuExpanded))
                    {
                        continue;
                    }
                }
                bool inLowerArea = touch.screenPosition.y <= Screen.height * 0.62f;

                if (_moveTouchId == -1 &&
                    touch.phase == InputTouchPhase.Began &&
                    touch.screenPosition.x <= Screen.width * 0.44f &&
                    inLowerArea)
                {
                    _moveTouchId = touch.touchId;
                    _moveOriginScreen = touch.screenPosition;
                    _moveVector = Vector2.zero;
                    moveStillActive = true;
                }
                else if (touch.touchId == _moveTouchId)
                {
                    if (touch.phase == InputTouchPhase.Ended || touch.phase == InputTouchPhase.Canceled)
                    {
                        _moveTouchId = -1;
                        _moveVector = Vector2.zero;
                    }
                    else
                    {
                        _moveVector = Vector2.ClampMagnitude(((touch.screenPosition - _moveOriginScreen) / maxRadiusPx) * sensitivity, 1f);
                        moveStillActive = true;
                    }
                }
                else if (_aimTouchId == -1 &&
                         touch.phase == InputTouchPhase.Began &&
                         touch.screenPosition.x >= Screen.width * 0.56f &&
                         inLowerArea)
                {
                    _aimTouchId = touch.touchId;
                    _aimOriginScreen = touch.screenPosition;
                    _aimVector = Vector2.zero;
                    _aimTouchDownTime = Time.unscaledTime;
                    _aimDraggedPastDeadzone = false;
                    aimStillActive = true;
                }
                else if (touch.touchId == _aimTouchId)
                {
                    if (touch.phase == InputTouchPhase.Ended || touch.phase == InputTouchPhase.Canceled)
                    {
                        float heldSeconds = Time.unscaledTime - _aimTouchDownTime;
                        if (touch.phase == InputTouchPhase.Ended && !_aimDraggedPastDeadzone && heldSeconds <= _config.AimTapMaxSeconds)
                        {
                            _pendingAimTap = true;
                        }

                        _aimTouchId = -1;
                        _aimVector = Vector2.zero;
                        _aimDraggedPastDeadzone = false;
                    }
                    else
                    {
                        _aimVector = Vector2.ClampMagnitude(((touch.screenPosition - _aimOriginScreen) / maxRadiusPx) * sensitivity, 1f);
                        if (_aimVector.magnitude >= deadzone)
                        {
                            _aimDraggedPastDeadzone = true;
                        }

                        aimStillActive = true;
                    }
                }
            }

            if (_moveTouchId != -1 && !moveStillActive)
            {
                _moveTouchId = -1;
                _moveVector = Vector2.zero;
            }

            if (_aimTouchId != -1 && !aimStillActive)
            {
                _aimTouchId = -1;
                _aimVector = Vector2.zero;
                _aimDraggedPastDeadzone = false;
            }

            if (_moveTouchId != -1)
            {
                move = _moveVector;
            }

            if (_aimTouchId != -1 && _aimVector.magnitude >= deadzone)
            {
                aim = _aimVector;
            }
        }

        private void ResetAllTouchState()
        {
            _moveTouchId = -1;
            _moveVector = Vector2.zero;
            _aimTouchId = -1;
            _aimVector = Vector2.zero;
            _aimDraggedPastDeadzone = false;
            _pendingAimTap = false;
        }

        private void HandleSnapshotUpdated(RoomSnapshotMessage snapshot)
        {
            if (_prevRoomState != snapshot.State)
            {
                if (snapshot.State == RoomState.Lobby && _prevRoomState != RoomState.Offline)
                {
                    RecycleAllVfx();
                    ResetAudioEdgeState();
                }

                if (_localPredictor != null && (snapshot.State == RoomState.Playing || snapshot.State == RoomState.Lobby))
                {
                    for (int i = 0; i < snapshot.Slots.Count; i++)
                    {
                        if (snapshot.Slots[i].PlayerId == _localPlayerId)
                        {
                            _localPredictor.Reset(snapshot.Slots[i].PosX, snapshot.Slots[i].PosZ);
                            break;
                        }
                    }
                }

                _prevRoomState = snapshot.State;
            }

            ProcessLocalAudioEdges(snapshot);

            if (_runtime != null && _runtime.Role == LanRuntimeRole.Host)
            {
                SyncHostAvatarRoster(snapshot);
                return;
            }

            _seenInSnapshot.Clear();
            for (int i = 0; i < snapshot.Slots.Count; i++)
            {
                SyncedSlotState slot = snapshot.Slots[i];
                _seenInSnapshot.Add(slot.PlayerId);
                AvatarView view = GetOrCreateAvatar(slot);
                if (slot.PlayerId == _localPlayerId && _localPredictor != null)
                {
                    if (slot.LifeState != _prevLocalLifeState && slot.LifeState == (byte)LifeState.Ghost)
                    {
                        _localPredictor.Reset(slot.PosX, slot.PosZ);
                    }
                    else
                    {
                        _localPredictor.Reconcile(slot.PosX, slot.PosZ, Time.unscaledDeltaTime);
                    }

                    view.Root.transform.position = new Vector3(_localPredictor.PosX, 0.5f, _localPredictor.PosZ);
                }
                else
                {
                    if (view.Interpolator == null) view.Interpolator = new RemotePoseInterpolator();
                    view.Interpolator.SetTarget(slot.PosX, slot.PosZ, snapImmediately: false);
                    view.Root.transform.position = new Vector3(view.Interpolator.PosX, 0.5f, view.Interpolator.PosZ);
                }

                view.LastLifeState = slot.LifeState;
                view.LastIsStealthed = slot.IsStealthed;
                ProceduralAnimPose animPose = ProceduralCharacterAnimator.Step(
                    ref view.AnimState,
                    slot.PosX,
                    slot.PosZ,
                    slot.CurrentHp,
                    slot.K1Cooldown,
                    slot.K2Cooldown,
                    Time.deltaTime,
                    view.CharacterId);

                float yawDeg = ((slot.AimX * slot.AimX) + (slot.AimZ * slot.AimZ)) > 0.01f
                    ? Mathf.Atan2(slot.AimX, slot.AimZ) * Mathf.Rad2Deg
                    : (view.FacingPivot != null ? view.FacingPivot.eulerAngles.y : 0f);

                if (view.VisualRig != null)
                {
                    view.VisualRig.localPosition = animPose.LocalOffset;
                    view.VisualRig.localScale = animPose.LocalScale;
                    view.VisualRig.localRotation = Quaternion.Euler(animPose.PitchTiltDeg, yawDeg + animPose.BodyTwistDeg, 0f);
                }

                if (view.BodyRenderer != null && animPose.HitFlashAmount > 0.01f)
                {
                    SetRendererColor(view.BodyRenderer, Color.Lerp(view.BaseColor, Color.white, animPose.HitFlashAmount * 0.75f));
                }

                if (view.FacingPivot != null)
                {
                    view.FacingPivot.rotation = Quaternion.Euler(0f, yawDeg + animPose.WeaponSwingDeg, 0f);
                }

                ApplyLifeStateVisuals(view, slot.PlayerId, slot.LifeState, slot.ShieldAmount);

                if (!string.Equals(view.CharacterId, slot.CharacterId, StringComparison.OrdinalIgnoreCase))
                {
                    ApplyAvatarColor(view, slot.CharacterId);
                }
                else if (slot.LifeState == (byte)LifeState.Ghost)
                {
                    SetRendererColor(view.BodyRenderer, GhostTint);
                }
                else
                {
                    SetRendererColor(view.BodyRenderer, view.BaseColor);
                }
            }

            RemoveMissingAvatars();
        }

        private void ProcessLocalAudioEdges(RoomSnapshotMessage snapshot)
        {
            for (int i = 0; i < snapshot.Slots.Count; i++)
            {
                SyncedSlotState slot = snapshot.Slots[i];
                if (slot.PlayerId != _localPlayerId)
                {
                    continue;
                }

                if (!_hasTrackedAudioState)
                {
                    _hasTrackedAudioState = true;
                    _prevLocalLevel = slot.Level;
                    _prevLocalExp = slot.CurrentExp;
                    _prevLocalLifeState = slot.LifeState;
                    return;
                }

                if (slot.Level > _prevLocalLevel)
                {
                    AudioManager.Play(SfxGroup.LevelUp, 0.8f);
                }
                else if (slot.CurrentExp > _prevLocalExp && slot.Level == _prevLocalLevel)
                {
                    AudioManager.Play(SfxGroup.ExpPickup, 0.4f);
                }

                if (_prevLocalLifeState == (byte)LifeState.Ghost && slot.LifeState == (byte)LifeState.Alive)
                {
                    AudioManager.Play(SfxGroup.Revive, 0.85f);
                    TriggerHapticIfEnabled();
                }

                _prevLocalLevel = slot.Level;
                _prevLocalExp = slot.CurrentExp;
                _prevLocalLifeState = slot.LifeState;
                return;
            }
        }

        private void StepClientRemoteInterpolation(float dt)
        {
            float localSpeed = CharacterCatalog.GetOrDefault(CharacterCatalog.DefaultCharacterId, null, out _).BaseStats[(int)StatId.MoveSpeed];
            bool localIsGhost = false;
            if (_runtime != null && _runtime.HasSnapshot && TryFindLocalSlot(out SyncedSlotState localSlot))
            {
                CharacterDefinition def = CharacterCatalog.GetOrDefault(localSlot.CharacterId, null, out _);
                localSpeed = def.BaseStats[(int)StatId.MoveSpeed];
                localIsGhost = localSlot.LifeState == (byte)LifeState.Ghost;
            }

            if (_localPredictor != null && (_lastSentMove.sqrMagnitude > 0.0001f))
            {
                _localPredictor.PredictStep(_lastSentMove.x, _lastSentMove.y, localSpeed, dt, localIsGhost);
            }

            foreach (var kv in _avatars)
            {
                AvatarView view = kv.Value;
                if (view.Root == null) continue;
                if (kv.Key == _localPlayerId && _localPredictor != null)
                {
                    view.Root.transform.position = new Vector3(_localPredictor.PosX, 0.5f, _localPredictor.PosZ);
                }
                else if (view.Interpolator != null)
                {
                    view.Interpolator.Step(dt);
                    view.Root.transform.position = new Vector3(view.Interpolator.PosX, 0.5f, view.Interpolator.PosZ);
                }
            }
        }

        private void SyncHostAvatarRoster(RoomSnapshotMessage snapshot)
        {
            _seenInSnapshot.Clear();
            for (int i = 0; i < snapshot.Slots.Count; i++)
            {
                SyncedSlotState slot = snapshot.Slots[i];
                _seenInSnapshot.Add(slot.PlayerId);
                GetOrCreateAvatar(slot);
            }

            RemoveMissingAvatars();
        }

        private void SyncHostVisualsFromSimulation()
        {
            int count = _runtime.CopyHostAvatarPoses(_hostPoseBuffer);
            for (int i = 0; i < count; i++)
            {
                HostAvatarPose pose = _hostPoseBuffer[i];
                if (!_avatars.TryGetValue(pose.PlayerId, out AvatarView view) ||
                    !string.Equals(view.CharacterId, pose.CharacterId, StringComparison.OrdinalIgnoreCase))
                {
                    view = GetOrCreateAvatar(new SyncedSlotState(
                        pose.SlotIndex, pose.PlayerId, pose.DisplayName, ConnectionState.Connected,
                        pose.PlayerId == _localPlayerId, false, pose.PosX, pose.PosZ, pose.CharacterId));
                }

                view.Root.transform.position = new Vector3(pose.PosX, 0.5f, pose.PosZ);
                view.LastLifeState = pose.LifeState;
                view.LastIsStealthed = pose.IsStealthed;

                ProceduralAnimPose hostAnimPose = ProceduralCharacterAnimator.Step(
                    ref view.AnimState,
                    pose.PosX,
                    pose.PosZ,
                    view.AnimState.PrevHp,
                    view.AnimState.PrevK1Cd,
                    view.AnimState.PrevK2Cd,
                    Time.deltaTime,
                    view.CharacterId);

                float hostYawDeg = ((pose.AimX * pose.AimX) + (pose.AimZ * pose.AimZ)) > 0.01f
                    ? Mathf.Atan2(pose.AimX, pose.AimZ) * Mathf.Rad2Deg
                    : (view.FacingPivot != null ? view.FacingPivot.eulerAngles.y : 0f);

                if (view.VisualRig != null)
                {
                    view.VisualRig.localPosition = hostAnimPose.LocalOffset;
                    view.VisualRig.localScale = hostAnimPose.LocalScale;
                    view.VisualRig.localRotation = Quaternion.Euler(hostAnimPose.PitchTiltDeg, hostYawDeg + hostAnimPose.BodyTwistDeg, 0f);
                }

                if (view.FacingPivot != null)
                {
                    view.FacingPivot.rotation = Quaternion.Euler(0f, hostYawDeg + hostAnimPose.WeaponSwingDeg, 0f);
                }

                ApplyLifeStateVisuals(view, pose.PlayerId, pose.LifeState, view.PrevShieldAmount);
                if (pose.LifeState != (byte)LifeState.Ghost)
                {
                    SetRendererColor(view.BodyRenderer, view.BaseColor);
                }
            }

            SyncHostProjectileVisuals(_runtime.HostActiveProjectiles);
        }

        private void ApplyLifeStateVisuals(AvatarView view, PlayerId playerId, byte lifeState, float shieldAmount)
        {
            bool isEliminated = lifeState == (byte)LifeState.Eliminated;
            bool isGhost = lifeState == (byte)LifeState.Ghost;
            bool isLocal = playerId == _localPlayerId;

            if (isLocal && (isGhost || isEliminated) && !string.IsNullOrEmpty(_uiValidationError))
            {
                _uiValidationError = string.Empty;
            }

            // UX-015: Ghosts are visible ONLY to their owner; other players (including bots & other ghosts) never see them.
            bool visible = !isEliminated && (!isGhost || isLocal);
            view.Root.SetActive(visible);
            if (view.VisualRig != null) view.VisualRig.gameObject.SetActive(!isGhost);
            if (view.FacingPivot != null) view.FacingPivot.gameObject.SetActive(!isGhost);
            if (view.GhostRig != null) view.GhostRig.SetActive(isGhost && isLocal);
            if (view.HitboxRing != null) view.HitboxRing.SetActive(!isGhost && !isEliminated);
            if (view.SelfRing != null) view.SelfRing.SetActive(isLocal && !isGhost && !isEliminated);
            if (view.ShieldBubble != null)
            {
                bool hasShield = !isGhost && !isEliminated && shieldAmount > 0.1f;
                view.ShieldBubble.SetActive(hasShield);
                if (hasShield)
                {
                    Renderer sr = view.ShieldBubble.GetComponent<Renderer>();
                    Color shieldCol = shieldAmount < view.PrevShieldAmount - 0.5f
                        ? Color.white
                        : new Color(0.32f, 0.88f, 1.0f, 0.42f);
                    SetRendererColor(sr, shieldCol);
                }
            }

            view.PrevShieldAmount = shieldAmount;
        }

        private void RemoveMissingAvatars()
        {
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
                if (_avatars.TryGetValue(id, out AvatarView view) && view.Root != null)
                {
                    Destroy(view.Root);
                }

                _avatars.Remove(id);
            }
        }

        private void SyncHostProjectileVisuals(IReadOnlyList<ActiveProjectile> projectiles)
        {
            int count = projectiles != null ? projectiles.Count : 0;
            _flightBatch.Begin(GetSettings().QualityLevel);
            int used = 0;
            for (int i = 0; i < count; i++)
            {
                var p = projectiles[i];
                DrawProjectile(ref used, CombatSystem.EncodeProjectileVisualKind(p), p.X, p.Z, p.DirX, p.DirZ, p.Radius, p.Id);
            }
            EndProjectileFrame(used);
        }

        private void DrawProjectile(ref int used, byte kind, float x, float z, float dx, float dz, float radius, uint id)
        {
            if (_flightBatch.Available && kind == (byte)(10 + (byte)K2DeliveryKind.ProjectileExplosive))
            {
                _flightBatch.Add(x, z, dx, dz, radius, id);
                return;
            }
            if (used == _projectilePool.Count) EnsureProjectilePoolSize(used + 1);
            GameObject go = _projectilePool[used++];
            if (!go.activeSelf) go.SetActive(true);
            ApplyProjectileVisual(go, kind, x, z, dx, dz, radius, id);
        }

        private void EndProjectileFrame(int used)
        {
            for (int i = used; i < _usedProjectileRigs; i++) _projectilePool[i].SetActive(false);
            _usedProjectileRigs = used;
            _flightBatch.Flush();
        }

        private void EnsureProjectilePoolSize(int required)
        {
            Material mat = ResolveAvatarMaterial();
            while (_projectilePool.Count < required)
            {
                GameObject proj = LowPolyVisualFactory.CreateDirectionalProjectileRig(
                    $"Proj_{_projectilePool.Count}",
                    _projectilesRoot.transform,
                    mat,
                    SetRendererColor);
                _projectilePool.Add(proj);
            }
        }

        private int TriggerNearestAvatarAttackAnim(float eventX, float eventZ)
        {
            AvatarView nearest = null;
            float bestDistSq = 4.0f;
            foreach (KeyValuePair<PlayerId, AvatarView> kv in _avatars)
            {
                AvatarView v = kv.Value;
                if (v == null || v.Root == null || !v.Root.activeSelf) continue;
                Vector3 pos = v.Root.transform.position;
                float dx = pos.x - eventX;
                float dz = pos.z - eventZ;
                float dSq = (dx * dx) + (dz * dz);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearest = v;
                }
            }

            if (nearest != null)
            {
                ProceduralCharacterAnimator.TriggerAttack(ref nearest.AnimState);
                return nearest.AnimState.AttackComboIndex;
            }

            return 0;
        }

        private void SpawnSlashArcVfx(Vector3 origin, float radius, float yawDeg, bool flipHorizontal, Color color, float duration)
        {
            if (_vfxRoot == null || _vfxRingPool == null)
            {
                return;
            }

            if (_sharedSlashArcMesh == null)
            {
                _sharedSlashArcMesh = LowPolyVisualFactory.CreateSlashArcMesh(0.42f, 1.0f, 115f, 8);
            }

            ActiveVfxInstance inst = null;
            for (int i = _reusableSlashVfx.Count - 1; i >= 0; i--)
            {
                ActiveVfxInstance candidate = _reusableSlashVfx[i];
                _reusableSlashVfx.RemoveAt(i);
                if (candidate != null && candidate.Go != null && candidate.IsSlashArc)
                {
                    inst = candidate;
                    break;
                }
            }

            if (inst == null)
            {
                var go = new GameObject("MeleeSlashArc");
                go.transform.SetParent(_vfxRoot.transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _sharedSlashArcMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ResolveAvatarMaterial();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                inst = new ActiveVfxInstance { Go = go, Renderer = mr, IsSlashArc = true };
            }

            _vfxRingPool.Acquire(inst, out ActiveVfxInstance evicted, out _);
            if (evicted != null && evicted != inst && evicted.Go != null)
            {
                _activeVfx.Remove(evicted);
                ReturnVfxToPool(evicted);
            }

            float r = Mathf.Max(0.9f, radius * 0.72f);
            inst.Go.SetActive(true);
            inst.Go.transform.position = origin;
            inst.Go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            inst.Go.transform.localScale = new Vector3(flipHorizontal ? -r : r, 1f, r);
            inst.Color = color;
            inst.RemainingSeconds = duration;
            inst.MaxSeconds = duration;
            SetRendererColor(inst.Renderer, color);

            if (!_activeVfx.Contains(inst))
            {
                _activeVfx.Add(inst);
            }
        }

        private void HandleCombatEventsReceived(List<CombatVisualEvent> events)
        {
            int localSlotIndex = _runtime != null ? _runtime.LocalSlotIndex : -1;
            for (int i = 0; i < events.Count; i++)
            {
                CombatVisualEvent ev = events[i];
                switch (ev.Kind)
                {
                    case CombatVisualEventKind.MeleeSlash:
                        int comboParity = TriggerNearestAvatarAttackAnim(ev.X, ev.Z);
                        AudioManager.Play(SfxGroup.BasicMelee, 0.55f);
                        float slashYaw = Mathf.Atan2(ev.DirX, ev.DirZ) * Mathf.Rad2Deg;
                        SpawnSlashArcVfx(
                            new Vector3(ev.X, 0.42f, ev.Z),
                            ev.Radius,
                            slashYaw,
                            flipHorizontal: (comboParity & 1) == 1,
                            new Color(0.96f, 0.98f, 1.0f, 0.92f),
                            0.14f
                        );
                        break;

                    case CombatVisualEventKind.RangedShot:
                        TriggerNearestAvatarAttackAnim(ev.X, ev.Z);
                        AudioManager.Play(SfxGroup.BasicRanged, 0.42f);
                        SpawnVfxDisc(
                            new Vector3(ev.X + ev.DirX * 0.7f, 0.55f, ev.Z + ev.DirZ * 0.7f),
                            new Vector3(0.42f, 0.08f, 0.42f),
                            Quaternion.identity,
                            ev.Value == (int)AttackKind.RangedExplosiveOrb
                                ? new Color(0.75f, 0.42f, 1.0f, 1f)
                                : new Color(0.88f, 1.0f, 0.78f, 1f),
                            0.10f
                        );
                        break;

                    case CombatVisualEventKind.LightningBeam:
                        AudioManager.Play(SfxGroup.K2Cast, 0.72f);
                        float beamYaw = Mathf.Atan2(ev.DirX, ev.DirZ) * Mathf.Rad2Deg;
                        float beamLen = Mathf.Max(0.8f, ev.Radius);
                        SpawnVfxDisc(
                            new Vector3(ev.X + ev.DirX * (beamLen * 0.5f), 0.45f, ev.Z + ev.DirZ * (beamLen * 0.5f)),
                            new Vector3(0.26f, 0.08f, beamLen),
                            Quaternion.Euler(0f, beamYaw, 0f),
                            ElementVfxPalette.GetColor(ElementType.Lightning),
                            0.20f
                        );
                        break;

                    case CombatVisualEventKind.GroundZone:
                        AudioManager.Play(SfxGroup.K2Cast, 0.65f);
                        ElementType zoneElem = (ElementType)Mathf.Clamp(ev.Value, 0, 8);
                        float zoneDuration = Mathf.Clamp(ev.AngleDeg, 0.25f, 15f);
                        if (zoneElem == ElementType.Fire && _fireVfxPool != null)
                        {
                            _fireVfxPool.SpawnFireTrail(
                                new Vector3(ev.X, 0f, ev.Z),
                                ev.Radius,
                                zoneDuration,
                                GetSettings().QualityLevel,
                                ++_fireVfxSeed);
                        }
                        else
                        {
                            Color zoneColor = ElementVfxPalette.GetColor(zoneElem);
                            SpawnVfxDisc(
                                new Vector3(ev.X, 0.12f, ev.Z),
                                new Vector3(ev.Radius * 2f, 0.05f, ev.Radius * 2f),
                                Quaternion.identity,
                                zoneColor,
                                zoneDuration
                            );
                        }
                        break;

                    case CombatVisualEventKind.Explosion:
                        AudioManager.Play(SfxGroup.K2Cast, 0.7f);
                        ElementType blastElem = (ElementType)Mathf.Clamp(ev.Value, 0, 8);
                        if (blastElem == ElementType.Fire && _fireVfxPool != null)
                        {
                            _fireVfxPool.SpawnFireExplosion(
                                new Vector3(ev.X, 0f, ev.Z),
                                ev.Radius,
                                GetSettings().QualityLevel,
                                ++_fireVfxSeed);
                        }
                        else
                        {
                            Color blastColor = ElementVfxPalette.GetColor(blastElem);
                            SpawnVfxDisc(
                                new Vector3(ev.X, 0.16f, ev.Z),
                                new Vector3(ev.Radius * 2f, 0.10f, ev.Radius * 2f),
                                Quaternion.identity,
                                blastColor,
                                0.30f
                            );
                        }
                        break;

                    case CombatVisualEventKind.DamageHit:
                        AudioManager.Play(SfxGroup.HitImpact, 0.45f);
                        if (ev.ActorSlot == localSlotIndex)
                        {
                            TriggerHapticIfEnabled();
                        }
                        break;

                    case CombatVisualEventKind.SkillCast:
                        AudioManager.Play(SfxGroup.K1Cast, 0.65f);
                        SpawnVfxDisc(
                            new Vector3(ev.X, 0.18f, ev.Z),
                            new Vector3(ev.Radius * 1.4f, 0.06f, ev.Radius * 1.4f),
                            Quaternion.identity,
                            new Color(0.50f, 0.90f, 1.0f, 1f),
                            0.22f
                        );
                        break;
                }
            }
        }

        private void SyncProjectileVisuals(IReadOnlyList<SyncedProjectileState> projectiles)
        {
            int count = projectiles != null ? projectiles.Count : 0;
            _flightBatch.Begin(GetSettings().QualityLevel);
            int used = 0;
            for (int i = 0; i < count; i++)
            {
                var p = projectiles[i];
                DrawProjectile(ref used, p.Kind, p.X, p.Z, p.DirX, p.DirZ, p.Radius, p.Id);
            }
            EndProjectileFrame(used);
        }

        private void ApplyProjectileVisual(GameObject go, byte encodedKind, float x, float z, float dirX, float dirZ, float radius, uint projectileId = 0u)
        {
            float baseDiam = Mathf.Max(0.32f, radius * 2f);
            float yaw = Mathf.Atan2(dirX, dirZ) * Mathf.Rad2Deg;
            Color color;
            Vector3 scale;

            if (encodedKind < 10)
            {
                if (encodedKind == (byte)AttackKind.RangedExplosiveOrb)
                {
                    color = new Color(0.68f, 0.32f, 1.0f, 1f);
                    scale = new Vector3(baseDiam * 1.2f, baseDiam * 1.2f, baseDiam * 1.2f);
                }
                else
                {
                    color = new Color(0.86f, 1.0f, 0.72f, 1f);
                    scale = new Vector3(baseDiam * 0.55f, baseDiam * 0.55f, baseDiam * 2.1f);
                }
            }
            else
            {
                var k2Kind = (K2DeliveryKind)(encodedKind - 10);
                ElementType elem = ElementalVfxCatalog.GetElementForK2Delivery(k2Kind);
                ElementalVfxSpec spec = ElementalVfxCatalog.GetForElement(elem);
                color = spec.PrimaryColor;
                scale = new Vector3(
                    baseDiam * spec.ProjectileScaleFactor.x,
                    baseDiam * spec.ProjectileScaleFactor.y,
                    baseDiam * spec.ProjectileScaleFactor.z);
            }

            go.transform.position = new Vector3(x, 0.55f, z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            Transform headTf = go.transform.Find("ProjHead");
            Transform tailTf = go.transform.Find("ProjTail");
            if (encodedKind == (byte)(10 + (byte)K2DeliveryKind.ProjectileExplosive))
            {
                FireVfxPool.ApplyFireballVisual(go, projectileId, Time.unscaledTime, radius, GetSettings().QualityLevel, SetRendererColor);
            }
            else if (headTf != null && tailTf != null)
            {
                // Restore original directional projectile rig transforms when reused after Fireball.
                LowPolyVisualFactory.ResetDirectionalProjectileRig(headTf, tailTf);
                // UX-016: Bright white-tinted leading core + saturated element tail for clear flight direction.
                SetRendererColor(headTf.GetComponent<Renderer>(), Color.Lerp(color, Color.white, 0.45f));
                SetRendererColor(tailTf.GetComponent<Renderer>(), new Color(color.r, color.g, color.b, 0.72f));
            }
            else
            {
                SetRendererColor(go.GetComponent<Renderer>(), color);
            }
        }

        private void SpawnVfxDisc(Vector3 pos, Vector3 scale, Quaternion rot, Color color, float duration)
        {
            if (_vfxRoot == null || _vfxRingPool == null)
            {
                return;
            }

            ActiveVfxInstance inst = null;
            for (int i = _reusableVfx.Count - 1; i >= 0; i--)
            {
                ActiveVfxInstance candidate = _reusableVfx[i];
                _reusableVfx.RemoveAt(i);
                if (candidate != null && candidate.Go != null && !candidate.IsSlashArc)
                {
                    inst = candidate;
                    break;
                }
            }

            if (inst == null)
            {
                inst = CreateVfxInstance();
            }

            _vfxRingPool.Acquire(inst, out ActiveVfxInstance evicted, out _);
            if (evicted != null && evicted != inst && evicted.Go != null)
            {
                _activeVfx.Remove(evicted);
                ReturnVfxToPool(evicted);
            }

            inst.Go.SetActive(true);
            inst.Go.transform.position = pos;
            inst.Go.transform.rotation = rot;
            inst.Go.transform.localScale = scale;
            inst.Color = color;
            inst.RemainingSeconds = duration;
            inst.MaxSeconds = duration;
            SetRendererColor(inst.Renderer, color);
            if (!_activeVfx.Contains(inst))
            {
                _activeVfx.Add(inst);
            }
        }

        private ActiveVfxInstance CreateVfxInstance()
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "CombatVfx";
            go.transform.SetParent(_vfxRoot.transform, false);
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = ResolveAvatarMaterial();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return new ActiveVfxInstance { Go = go, Renderer = r, IsSlashArc = false };
        }

        private void ReturnVfxToPool(ActiveVfxInstance inst)
        {
            if (inst == null || inst.Go == null)
            {
                return;
            }

            inst.Go.SetActive(false);
            inst.Go.transform.localScale = Vector3.one;
            inst.Go.transform.localRotation = Quaternion.identity;
            List<ActiveVfxInstance> targetPool = inst.IsSlashArc ? _reusableSlashVfx : _reusableVfx;
            if (!targetPool.Contains(inst))
            {
                targetPool.Add(inst);
            }
        }

        private void UpdateActiveVfx(float dt)
        {
            _fireVfxPool?.Step(dt);
            if (_footstepDustPool != null)
            {
                int q = GetSettings().QualityLevel;
                foreach (KeyValuePair<PlayerId, AvatarView> kv in _avatars)
                {
                    AvatarView av = kv.Value;
                    if (av == null || av.Root == null || !av.Root.activeSelf) continue;
                    Vector3 pos = av.Root.transform.position;
                    av.DustTracker.Step(_footstepDustPool, pos.x, pos.z, av.LastLifeState, av.LastIsStealthed, q);
                }
                _footstepDustPool.Step(dt);
            }
            for (int i = _activeVfx.Count - 1; i >= 0; i--)
            {
                ActiveVfxInstance inst = _activeVfx[i];
                if (inst == null || inst.Go == null)
                {
                    _activeVfx.RemoveAt(i);
                    continue;
                }

                inst.RemainingSeconds -= dt;
                if (inst.RemainingSeconds <= 0f)
                {
                    ReturnVfxToPool(inst);
                    _activeVfx.RemoveAt(i);
                }
            }
        }

        private void RecycleAllVfx()
        {
            for (int i = _activeVfx.Count - 1; i >= 0; i--)
            {
                ReturnVfxToPool(_activeVfx[i]);
            }

            _activeVfx.Clear();
            _vfxRingPool?.Clear();
            _fireVfxPool?.ClearAll();
            _footstepDustPool?.ClearAll();
            foreach (KeyValuePair<PlayerId, AvatarView> kv in _avatars)
            {
                kv.Value?.DustTracker.Reset();
            }
        }

        private AvatarView GetOrCreateAvatar(SyncedSlotState slot)
        {
            if (_avatars.TryGetValue(slot.PlayerId, out AvatarView existing))
            {
                // UX-009: Rebuild rig completely when CharacterId changes so body, weapon, and anim match new character.
                if (string.Equals(existing.CharacterId, slot.CharacterId, StringComparison.OrdinalIgnoreCase))
                {
                    return existing;
                }

                if (existing.Root != null)
                {
                    Destroy(existing.Root);
                }
                _avatars.Remove(slot.PlayerId);
            }

            var root = new GameObject($"Avatar_{slot.SlotIndex}_{slot.DisplayName}");
            Material sharedMat = ResolveAvatarMaterial();
            CharacterDefinition charDef = CharacterCatalog.GetOrDefault(slot.CharacterId, null, out _);

            GameObject visualRig = LowPolyVisualFactory.CreateCharacterSilhouette(charDef.Id, root.transform, sharedMat, SetRendererColor, out Renderer bodyRenderer);
            GameObject ghostRig = LowPolyVisualFactory.CreateGhostSilhouette(root.transform, sharedMat, SetRendererColor);
            GameObject shieldBubble = LowPolyVisualFactory.CreateShieldBubble(root.transform, sharedMat, SetRendererColor);
            GameObject hitboxRing = LowPolyVisualFactory.CreateHitboxRing(_config.DefaultCharacterRadius, root.transform, sharedMat, SetRendererColor);

            var facingPivot = new GameObject("FacingPivot");
            facingPivot.transform.SetParent(root.transform, false);
            LowPolyVisualFactory.CreateWeaponProp(charDef.AttackKind, facingPivot.transform, sharedMat, SetRendererColor, charDef.Id);

            GameObject selfRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            selfRing.name = "SelfRing";
            selfRing.transform.SetParent(root.transform, false);
            selfRing.transform.localPosition = new Vector3(0f, -0.46f, 0f);
            selfRing.transform.localScale = new Vector3(1.55f, 0.03f, 1.55f);
            Collider ringCol = selfRing.GetComponent<Collider>();
            if (ringCol != null) Destroy(ringCol);
            Renderer ringRenderer = selfRing.GetComponent<Renderer>();
            if (ringRenderer != null)
            {
                ringRenderer.sharedMaterial = sharedMat;
                ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ringRenderer.receiveShadows = false;
                SetRendererColor(ringRenderer, SelfHpColor);
            }

            var view = new AvatarView
            {
                Root = root,
                VisualRig = visualRig != null ? visualRig.transform : null,
                GhostRig = ghostRig,
                ShieldBubble = shieldBubble,
                HitboxRing = hitboxRing,
                BodyRenderer = bodyRenderer,
                SelfRing = selfRing,
                FacingPivot = facingPivot.transform,
                Interpolator = new RemotePoseInterpolator()
            };
            view.Interpolator.SetTarget(slot.PosX, slot.PosZ, snapImmediately: true);
            ApplyAvatarColor(view, slot.CharacterId);
            _avatars[slot.PlayerId] = view;
            return view;
        }

        private void ApplyAvatarColor(AvatarView view, string characterId)
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault(characterId, null, out _);
            view.CharacterId = def.Id;
            if (!ColorUtility.TryParseHtmlString(def.PrimaryColorHex, out Color parsed))
            {
                parsed = Color.white;
            }

            view.BaseColor = parsed;
            SetRendererColor(view.BodyRenderer, parsed);
        }

        private void SetRendererColor(Renderer renderer, Color color)
        {
            if (renderer == null)
            {
                return;
            }

            _propertyBlock.Clear();
            _propertyBlock.SetColor(BaseColorShaderId, color);
            _propertyBlock.SetColor(LegacyColorShaderId, color);
            renderer.SetPropertyBlock(_propertyBlock);
        }

        private void BuildArenaGeometry()
        {
            _floorObject = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _floorObject.name = "ArenaFloor";
            _floorObject.transform.position = Vector3.zero;
            _floorObject.transform.localScale = new Vector3(_config.ArenaWidth / 10f, 1f, _config.ArenaHeight / 10f);
            Collider floorCol = _floorObject.GetComponent<Collider>();
            if (floorCol != null) Destroy(floorCol);
            Renderer floorRenderer = _floorObject.GetComponent<Renderer>();
            if (floorRenderer != null)
            {
                Material baseFloorMat = ResolveFloorMaterial();
                if (baseFloorMat != null)
                {
                    if (_runtimeFloorFallbackMaterial != null && _runtimeFloorFallbackMaterial != baseFloorMat)
                    {
                        Destroy(_runtimeFloorFallbackMaterial);
                    }
                    _runtimeFloorFallbackMaterial = new Material(baseFloorMat) { name = "MasonryFloorRuntimeMat" };
                    _runtimeFloorFallbackMaterial.mainTexture = LowPolyVisualFactory.GetOrCreateMasonryBeigeFloorTexture();
                    _runtimeFloorFallbackMaterial.mainTextureScale = new Vector2(14f, 14f);
                    floorRenderer.sharedMaterial = _runtimeFloorFallbackMaterial;
                }
                floorRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                floorRenderer.receiveShadows = false;
                SetRendererColor(floorRenderer, Color.white);
            }

            _wallsRoot = new GameObject("ArenaWalls");
            Material wallMat = ResolveWallMaterial();

            for (int i = 0; i < _arenaMap.Walls.Count; i++)
            {
                ArenaWallRect w = _arenaMap.Walls[i];
                GameObject wall = LowPolyVisualFactory.CreateBeveledWall(
                    $"Wall_{i}",
                    new Vector3(w.CenterX, w.Height * 0.5f, w.CenterZ),
                    w.HalfWidth * 2f,
                    w.Height,
                    w.HalfDepth * 2f,
                    _wallsRoot.transform,
                    wallMat,
                    SetRendererColor);
                _wallObjects.Add(wall);
            }

            float hw = _arenaMap.HalfWidth;
            float hh = _arenaMap.HalfHeight;
            const float thickness = 1.2f;
            CreateBorderStrip("Border_North", new Vector3(0f, 0.5f, hh + thickness * 0.5f), new Vector3(_arenaMap.Width + thickness * 2f, 1f, thickness), wallMat);
            CreateBorderStrip("Border_South", new Vector3(0f, 0.5f, -hh - thickness * 0.5f), new Vector3(_arenaMap.Width + thickness * 2f, 1f, thickness), wallMat);
            CreateBorderStrip("Border_East", new Vector3(hw + thickness * 0.5f, 0.5f, 0f), new Vector3(thickness, 1f, _arenaMap.Height), wallMat);
            CreateBorderStrip("Border_West", new Vector3(-hw - thickness * 0.5f, 0.5f, 0f), new Vector3(thickness, 1f, _arenaMap.Height), wallMat);
        }

        private void CreateBorderStrip(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = name;
            strip.transform.SetParent(_wallsRoot.transform, false);
            strip.transform.position = pos;
            strip.transform.localScale = scale;
            Collider col = strip.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = strip.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        private Material ResolveFloorMaterial()
        {
            if (_floorMaterial != null) return _floorMaterial;
            if (_runtimeFloorFallbackMaterial == null)
                _runtimeFloorFallbackMaterial = CreateUrpUnlitFallbackMaterial(new Color(0.722f, 0.808f, 0.745f, 1f));
            return _runtimeFloorFallbackMaterial;
        }

        private Material ResolveAvatarMaterial()
        {
            if (_avatarMaterial != null) return _avatarMaterial;
            if (_runtimeAvatarFallbackMaterial == null)
                _runtimeAvatarFallbackMaterial = CreateUrpUnlitFallbackMaterial(Color.white);
            return _runtimeAvatarFallbackMaterial;
        }

        private Material ResolveWallMaterial()
        {
            if (_wallMaterial != null) return _wallMaterial;
            if (_runtimeWallFallbackMaterial == null)
                _runtimeWallFallbackMaterial = CreateUrpUnlitFallbackMaterial(new Color(0.325f, 0.392f, 0.455f, 1f));
            return _runtimeWallFallbackMaterial;
        }

        private static Material CreateUrpUnlitFallbackMaterial(Color baseColor)
        {
            Shader shader = Shader.Find(UrpUnlitShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"Missing required URP shader: {UrpUnlitShaderName}");
            }

            var material = new Material(shader) { color = baseColor };
            material.SetColor(BaseColorShaderId, baseColor);
            material.SetColor(LegacyColorShaderId, baseColor);
            return material;
        }

        private void UpdateCameraTracking()
        {
            if (_avatars.TryGetValue(_localPlayerId, out AvatarView localView) && localView.Root != null && Camera.main != null)
            {
                Vector3 pos = localView.Root.transform.position;
                Camera.main.transform.position = new Vector3(pos.x, 18f, pos.z);
                Camera.main.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        private bool TryFindLocalSlot(out SyncedSlotState found)
        {
            found = default;
            if (_runtime == null || !_runtime.HasSnapshot)
            {
                return false;
            }

            IReadOnlyList<SyncedSlotState> slots = _runtime.LatestSnapshot.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].PlayerId == _localPlayerId)
                {
                    found = slots[i];
                    return true;
                }
            }

            return false;
        }

        private void ClearAvatars()
        {
            foreach (var kv in _avatars)
            {
                if (kv.Value.Root != null) Destroy(kv.Value.Root);
            }

            _avatars.Clear();
        }

        private void ClearProjectiles()
        {
            for (int i = 0; i < _projectilePool.Count; i++)
            {
                if (_projectilePool[i] != null) Destroy(_projectilePool[i]);
            }

            _projectilePool.Clear();
            _usedProjectileRigs = 0;
            _flightBatch?.Begin(GetSettings().QualityLevel);
            _flightBatch?.Flush();
        }

        private void SyncExpOrbVisuals(IReadOnlyList<ExpOrbRecord> orbs)
        {
            if (_expOrbsRoot == null) return;
            int count = orbs != null ? orbs.Count : 0;
            while (_expOrbPool.Count < count)
            {
                GameObject crystal = LowPolyVisualFactory.CreateExpCrystal(
                    $"ExpOrb_{_expOrbPool.Count}",
                    _expOrbsRoot.transform,
                    ResolveAvatarMaterial(),
                    SetRendererColor);
                _expOrbPool.Add(crystal);
                crystal.SetActive(false);
                _visibleOrbBindings.Add(null);
            }

            for (int i = 0; i < _expOrbPool.Count; i++)
            {
                ExpOrbRecord next = i < count && !orbs[i].IsCollected ? orbs[i] : null;
                ExpOrbRecord previous = _visibleOrbBindings[i];
                if (ReferenceEquals(previous, next)) continue;
                _visibleOrbBindings[i] = next;
                GameObject go = _expOrbPool[i];
                if (next != null)
                    go.transform.position = new Vector3(next.PosX, 0.25f, next.PosZ);
                if ((previous == null) != (next == null)) go.SetActive(next != null);
            }
        }

        private void ClearExpOrbs()
        {
            for (int i = 0; i < _expOrbPool.Count; i++)
            {
                if (_expOrbPool[i] != null) Destroy(_expOrbPool[i]);
            }

            _expOrbPool.Clear();
            _visibleOrbBindings.Clear();
        }

        private void ClearVfx()
        {
            for (int i = 0; i < _activeVfx.Count; i++)
            {
                if (_activeVfx[i] != null && _activeVfx[i].Go != null) Destroy(_activeVfx[i].Go);
            }

            _activeVfx.Clear();
            for (int i = 0; i < _reusableVfx.Count; i++)
            {
                if (_reusableVfx[i] != null && _reusableVfx[i].Go != null) Destroy(_reusableVfx[i].Go);
            }

            _reusableVfx.Clear();
            for (int i = 0; i < _reusableSlashVfx.Count; i++)
            {
                if (_reusableSlashVfx[i] != null && _reusableSlashVfx[i].Go != null) Destroy(_reusableSlashVfx[i].Go);
            }

            _reusableSlashVfx.Clear();
            _vfxRingPool?.Clear();
            _fireVfxPool?.ClearAll();
            _footstepDustPool?.ClearAll();
        }

        private void DrawLabeledField(string label, ref string value, float labelWidth)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle, GUILayout.Width(labelWidth));
            value = GUILayout.TextField(value, _textFieldStyle, GUILayout.Height(38f));
            GUILayout.EndHorizontal();
        }

        private bool TryJoinEndpoint(string ipText, int port, string roomId, bool requirePasswordPrompt)
        {
            if (_runtime == null) return false;

            if (!LanConnectionEndpoint.TryParse(ipText, port, out LanConnectionEndpoint endpoint))
            {
                _uiValidationError = $"Invalid IPv4/Port ({ipText}:{port}).";
                return false;
            }

            _uiValidationError = string.Empty;
            if (!requirePasswordPrompt) _selectedRoomId = roomId ?? string.Empty;
            return _runtime.StartClient(_localPlayerId, _displayName, endpoint, roomId, _passwordInput);
        }

        private int ParsePortOrDefault()
        {
            return int.TryParse(_portInput, out int parsedPort) ? parsedPort : LanTransportConfigurator.DefaultGamePort;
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
                if (status == LanPermissionStatus.Granted) EnsureDiscoveryStartedIfPermitted();
            });
        }

        private void EnsureDiscoveryStartedIfPermitted()
        {
            if (!ShouldStartDiscoveryOnRefresh(_launchArgs))
            {
                return;
            }

            if (_runtime == null || _runtime.Role != LanRuntimeRole.None || _permissionStatus != LanPermissionStatus.Granted)
            {
                return;
            }

            if (!_runtime.IsDiscoveryListening) _runtime.StartDiscoveryListener();
        }

        private void UpdateLocalIpPeriodically()
        {
            // Never scan NetworkInterface synchronously on the main thread during active matches.
            if (_runtime != null && _runtime.Role != LanRuntimeRole.None && _runtime.HasSnapshot && _runtime.LatestSnapshot.State != RoomState.Lobby)
            {
                return;
            }

            _ipRefreshTimer += Time.unscaledDeltaTime;
            if (_ipRefreshTimer >= LocalIpRefreshSeconds)
            {
                _ipRefreshTimer = 0f;
                _localLanIp = LanNetworkAddressHelper.GetPrimaryLanIpv4();
                _runtime?.RefreshBroadcastEndpointCache();
            }
        }

        private void EnsureGuiStyles()
        {
            if (_stylesInitialized) return;

            _panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(0.95f, 0.98f, 1f) } };
            _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, normal = { textColor = new Color(0.90f, 0.94f, 0.97f) } };
            _smallLabelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, normal = { textColor = new Color(0.84f, 0.89f, 0.94f) } };
            _errorStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(1f, 0.45f, 0.42f) } };
            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 16, fontStyle = FontStyle.Bold };
            _selectedButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 16, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.35f, 1f, 0.55f) } };
            _roomButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 17, wordWrap = true, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 12, 6, 6) };
            _textFieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = 17, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 5, 5) };
            _joystickPadStyle = new GUIStyle(GUI.skin.box) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 1f, 1f, 0.85f) } };
            _joystickKnobStyle = new GUIStyle(GUI.skin.button);
            _worldTagStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            _centerNoticeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Overflow,
                padding = new RectOffset(14, 14, 6, 6),
                normal = { textColor = Color.white }
            };
            _podiumTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.98f, 0.96f, 0.90f) } };
            _podiumFirstRankStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            _podiumFirstNameStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip, normal = { textColor = Color.white } };
            _podiumRankStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            _podiumNameStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip, normal = { textColor = Color.white } };
            _stylesInitialized = true;
        }

        private void ApplyCommandLineArgsIfPresent()
        {
            LanLaunchArgs args = _launchArgs ?? LanLaunchArgs.Parse(Environment.GetCommandLineArgs());
            if (args.Mode == LanLaunchMode.None) return;

            if (!string.IsNullOrEmpty(args.DisplayName)) _displayName = args.DisplayName;
            if (!string.IsNullOrEmpty(args.RoomName)) _roomName = args.RoomName;
            _ipInput = args.IpAddress;
            _portInput = args.GamePort.ToString();

            if (!string.IsNullOrEmpty(args.CharacterId))
            {
                _runtime.SelectLocalCharacter(args.CharacterId);
            }

            if (args.Mode == LanLaunchMode.Host)
            {
                _runtime.StartHost(
                    _localPlayerId,
                    _displayName,
                    _roomName,
                    args.MaxPlayers,
                    string.Empty,
                    (ushort)args.GamePort,
                    args.BroadcastPort,
                    enableBroadcast: !args.DisableDiscovery,
                    loopbackOnly: args.LoopbackOnly
                );
            }
            else if (args.Mode == LanLaunchMode.Client &&
                     LanConnectionEndpoint.TryParse(args.IpAddress, args.GamePort, out LanConnectionEndpoint ep))
            {
                _runtime.StartClient(_localPlayerId, _displayName, ep);
            }
        }

        private void UpdatePcAutomationAndStateDump(float dt)
        {
            if (_runtime == null || _launchArgs == null)
            {
                return;
            }

            if (_runtime.HasSnapshot)
            {
                RoomSnapshotMessage snap = _runtime.LatestSnapshot;
                if (snap.State != RoomState.Lobby)
                {
                    _autoReadySent = false;
                    _autoStartTriggered = false;
                }
                else
                {
                    if (_launchArgs.AutoReady && _runtime.Role == LanRuntimeRole.Client && _runtime.IsConnected && !_runtime.LocalReady && !_autoReadySent)
                    {
                        _autoReadySent = true;
                        _runtime.ToggleLocalReady();
                    }

                    if (_launchArgs.AutoStart && _runtime.Role == LanRuntimeRole.Host && !_autoStartTriggered && snap.Slots.Count >= 2)
                    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR
                        if (_pcSmokeRematch && _pcSmokeRematchReturnSent)
                        {
                            goto SkipAutoStart;
                        }
#endif
                        bool allReady = true;
                        for (int i = 0; i < snap.Slots.Count; i++)
                        {
                            if (!snap.Slots[i].IsHost && !snap.Slots[i].IsBot && !snap.Slots[i].IsReady)
                            {
                                allReady = false;
                                break;
                            }
                        }

                        if (allReady)
                        {
                            _autoStartTriggered = true;
                            _runtime.StartMatch();
                        }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR
                        SkipAutoStart: ;
#endif
                    }
                }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR
                if (_pcSmokeCardOffer && !_pcSmokeCardOfferOpened && _runtime.Role == LanRuntimeRole.Host &&
                    (snap.State == RoomState.FinalDuel || snap.State == RoomState.Playing))
                {
                    _pcSmokeCardOfferOpened = true;
                    _runtime.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.LevelUp, _localPlayerId));
                    _runtime.RequestLocalCardOffer();
                }

                if (_pcSmokeRematch && _runtime.Role == LanRuntimeRole.Host)
                {
                    if (snap.State == RoomState.FinalDuel && !_pcSmokeRematchKillSent)
                    {
                        _pcSmokeStateTimer += dt;
                        if (_pcSmokeStateTimer >= 3.0f)
                        {
                            _pcSmokeRematchKillSent = true;
                            _pcSmokeStateTimer = 0f;
                            for (int i = 0; i < snap.Slots.Count; i++)
                            {
                                if (snap.Slots[i].PlayerId != _localPlayerId && snap.Slots[i].LifeState == (byte)LifeState.Alive)
                                {
                                    _runtime.Simulation.Combat.KillForTest(snap.Slots[i].PlayerId, _localPlayerId);
                                    break;
                                }
                            }
                        }
                    }
                    else if (snap.State == RoomState.Results && !_pcSmokeRematchReturnSent)
                    {
                        _pcSmokeStateTimer += dt;
                        if (_pcSmokeStateTimer >= 3.5f)
                        {
                            _pcSmokeRematchReturnSent = true;
                            _pcSmokeStateTimer = 0f;
                            _runtime.ReturnToLobby();
                        }
                    }
                }
#endif
            }

            if (string.IsNullOrEmpty(_launchArgs.StateFilePath))
            {
                return;
            }

            _stateWriteTimer += dt;
            if (_stateWriteTimer < 0.25f)
            {
                return;
            }

            _stateWriteTimer = 0f;
            WriteStateFile(_launchArgs.StateFilePath);
        }

        private void WriteStateFile(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string stateName = _runtime.HasSnapshot ? _runtime.LatestSnapshot.State.ToString() : "None";
                int slotCount = _runtime.HasSnapshot ? _runtime.LatestSnapshot.Slots.Count : 0;
                int maxPlayers = _runtime.HasSnapshot ? _runtime.LatestSnapshot.MaxPlayers : _config.MaxRoomPlayers;
                float hp = 0f, maxHp = 0f, px = 0f, pz = 0f, dmg = 0f;
                int kills = 0, slotIndex = -1, level = 1, k2Count = 0;
                string charId = _runtime.LocalCharacterId;
                if (TryFindLocalSlot(out SyncedSlotState localSlot))
                {
                    slotIndex = localSlot.SlotIndex;
                    level = localSlot.Level;
                    k2Count = localSlot.K2SkillCount;
                    hp = localSlot.CurrentHp;
                    maxHp = localSlot.MaxHp;
                    px = localSlot.PosX;
                    pz = localSlot.PosZ;
                    dmg = localSlot.TotalPlayerDamageDealt;
                    kills = localSlot.Kills;
                    charId = localSlot.CharacterId;
                }

                string slotsJson = (_runtime.Role == LanRuntimeRole.Host && _runtime.HostSession != null)
                    ? SerializeHostSlotsJson(_runtime.HostSession.Slots, _runtime.ClockElapsedSeconds)
                    : "[]";

                string json = BuildStateFileJson(
                    _runtime.Role.ToString(),
                    _localPlayerId.ToString(),
                    _displayName,
                    _runtime.IsConnected,
                    _runtime.IsReconnecting,
                    _runtime.LastStatusMessage,
                    _runtime.LastErrorCode,
                    stateName,
                    slotIndex,
                    slotCount,
                    maxPlayers,
                    charId,
                    level,
                    k2Count,
                    hp,
                    maxHp,
                    px,
                    pz,
                    kills,
                    dmg,
                    _frameTimeTracker.CurrentFps,
                    _runtime.PingMs,
                    slotsJson
                );
                File.WriteAllText(path, json);
            }
            catch (Exception)
            {
            }
        }

        public static void ResolveUiHostOptions(LanLaunchArgs args, out bool enableBroadcast, out bool loopbackOnly)
        {
            loopbackOnly = args != null && args.LoopbackOnly;
            enableBroadcast = args == null || (!args.DisableDiscovery && !args.LoopbackOnly);
        }

        public static bool ShouldStartDiscoveryOnRefresh(LanLaunchArgs args)
        {
            return args == null || (!args.DisableDiscovery && !args.LoopbackOnly);
        }

        public static string EscapeJsonString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder(value.Length + 8);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            return sb.ToString();
        }

        public static string BuildStateFileJson(
            string role,
            string playerId,
            string displayName,
            bool connected,
            bool isReconnecting,
            string statusMessage,
            string errorCode,
            string roomState,
            int slotIndex,
            int slotCount,
            int maxPlayers,
            string characterId,
            int level,
            int k2SkillCount,
            float hp,
            float maxHp,
            float posX,
            float posZ,
            int kills,
            float dmgDealt,
            int fps,
            ulong pingMs,
            string slotsJson)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{{\"role\":\"{0}\",\"playerId\":\"{1}\",\"displayName\":\"{2}\",\"connected\":{3},\"isReconnecting\":{4},\"statusMessage\":\"{5}\",\"errorCode\":\"{6}\",\"roomState\":\"{7}\",\"slotIndex\":{8},\"slotCount\":{9},\"maxPlayers\":{10},\"characterId\":\"{11}\",\"level\":{12},\"k2SkillCount\":{13},\"hp\":{14},\"maxHp\":{15},\"posX\":{16},\"posZ\":{17},\"kills\":{18},\"dmgDealt\":{19},\"fps\":{20},\"pingMs\":{21},\"slots\":{22}}}",
                EscapeJsonString(role),
                EscapeJsonString(playerId),
                EscapeJsonString(displayName),
                connected ? "true" : "false",
                isReconnecting ? "true" : "false",
                EscapeJsonString(statusMessage),
                EscapeJsonString(errorCode),
                EscapeJsonString(roomState),
                slotIndex,
                slotCount,
                maxPlayers,
                EscapeJsonString(characterId),
                level,
                k2SkillCount,
                hp.ToString("F2", CultureInfo.InvariantCulture),
                maxHp.ToString("F2", CultureInfo.InvariantCulture),
                posX.ToString("F2", CultureInfo.InvariantCulture),
                posZ.ToString("F2", CultureInfo.InvariantCulture),
                kills,
                dmgDealt.ToString("F2", CultureInfo.InvariantCulture),
                fps,
                pingMs,
                string.IsNullOrEmpty(slotsJson) ? "[]" : slotsJson
            );
        }

        public static string SerializeHostSlotsJson(IReadOnlyList<PlayerSlot> slots, double nowSec)
        {
            var sb = new System.Text.StringBuilder("[");
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    PlayerSlot ps = slots[i];
                    if (ps == null) continue;
                    double graceRem = ps.ReconnectDeadlineSeconds > nowSec ? ps.ReconnectDeadlineSeconds - nowSec : 0.0;
                    if (sb.Length > 1) sb.Append(',');
                    sb.Append("{\"slotIndex\":");
                    sb.Append(ps.SlotIndex.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",\"connectionState\":\"");
                    sb.Append(ps.ConnectionState);
                    sb.Append("\",\"graceRemainingSec\":");
                    sb.Append(graceRem.ToString("F2", CultureInfo.InvariantCulture));
                    sb.Append('}');
                }
            }
            sb.Append(']');
            return sb.ToString();
        }
    }
}
