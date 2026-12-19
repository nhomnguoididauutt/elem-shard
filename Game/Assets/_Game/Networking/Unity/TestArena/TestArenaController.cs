using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Core.Unity;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Arena.Networking.Unity
{
    public sealed class TestArenaController : MonoBehaviour
    {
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

        private readonly Dictionary<PlayerId, GameObject> _avatars = new Dictionary<PlayerId, GameObject>();
        private readonly HashSet<PlayerId> _seenInSnapshot = new HashSet<PlayerId>();

        private PlayerId _localPlayerId;
        private GameConfig _config;
        private string _displayName = "Player";
        private string _roomName = "LAN Test Room";
        private string _ipInput = "127.0.0.1";
        private string _portInput = "7777";
        private string _passwordInput = string.Empty;
        private string _selectedRoomId = string.Empty;
        private LanPermissionStatus _permissionStatus = LanPermissionStatus.Pending;

        private GameObject _floorObject;
        private int _touchFingerId = -1;
        private Vector2 _touchOrigin;
        private Vector2 _touchVector;
        private float _fpsTimer;
        private int _fpsFrames;
        private int _currentFps;

        private void Awake()
        {
            _config = _gameConfigAsset != null ? _gameConfigAsset.ToConfig() : GameConfig.CreateDefault();
            _localPlayerId = PlayerId.NewId();
            _displayName = $"P_{_localPlayerId.ToString().Substring(0, 4)}";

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
                AndroidLanPermissionHelper.RequestIfNeeded(status => _permissionStatus = status);
            }
        }

        private void Start()
        {
            if (_runtime != null)
            {
                _runtime.StartDiscoveryListener();
                ApplyCommandLineArgsIfPresent();
            }
        }

        private void Update()
        {
            UpdateFps();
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
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(14, 14, 340, Screen.height - 28), GUI.skin.box);
            GUILayout.Label($"TestArena LAN — FPS: {_currentFps} | Ping: {(_runtime != null ? _runtime.PingMs : 0)} ms");
            GUILayout.Label($"ID: {_localPlayerId.ToString().Substring(0, 8)} | LAN Perm: {_permissionStatus}");

            if (_permissionStatus != LanPermissionStatus.Granted && GUILayout.Button("Retry LAN Permission"))
            {
                AndroidLanPermissionHelper.RequestIfNeeded(status => _permissionStatus = status);
            }

            GUILayout.Label($"Role: {(_runtime != null ? _runtime.Role.ToString() : "None")} | {(_runtime != null ? _runtime.LastStatusMessage : "No Runtime")}");
            if (_runtime != null && !string.IsNullOrEmpty(_runtime.LastErrorCode))
            {
                GUILayout.Label($"Error: {_runtime.LastErrorCode}");
            }

            if (_runtime != null && _runtime.Role == LanRuntimeRole.None)
            {
                DrawConnectControls();
            }
            else if (_runtime != null)
            {
                DrawActiveControls();
            }

            if (_runtime != null && _runtime.HasSnapshot)
            {
                GUILayout.Space(6);
                RoomSnapshotMessage snap = _runtime.LatestSnapshot;
                GUILayout.Label($"Room: {snap.RoomName} ({snap.Slots.Count}/{snap.MaxPlayers}) [{snap.State}]");
                for (int i = 0; i < snap.Slots.Count; i++)
                {
                    SyncedSlotState s = snap.Slots[i];
                    GUILayout.Label($"  [{s.SlotIndex}] {s.DisplayName} ({s.PlayerId.ToString().Substring(0, 6)}) - {s.ConnectionState}");
                }
            }

            GUILayout.EndArea();
            DrawTouchJoystickHint();
        }

        private void DrawConnectControls()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Name", GUILayout.Width(55));
            _displayName = GUILayout.TextField(_displayName);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Room", GUILayout.Width(55));
            _roomName = GUILayout.TextField(_roomName);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("IP", GUILayout.Width(55));
            _ipInput = GUILayout.TextField(_ipInput, GUILayout.Width(140));
            GUILayout.Label("Port", GUILayout.Width(35));
            _portInput = GUILayout.TextField(_portInput);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Pass", GUILayout.Width(55));
            _passwordInput = GUILayout.PasswordField(_passwordInput, '*');
            GUILayout.EndHorizontal();

            if (!int.TryParse(_portInput, out int parsedPort))
            {
                parsedPort = LanTransportConfigurator.DefaultGamePort;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("HOST", GUILayout.Height(34)))
            {
                _runtime.StartHost(_localPlayerId, _displayName, _roomName, _config.MaxRoomPlayers, _passwordInput, (ushort)parsedPort);
            }

            if (GUILayout.Button("JOIN IP", GUILayout.Height(34)))
            {
                if (LanConnectionEndpoint.TryParse(_ipInput, parsedPort, out LanConnectionEndpoint ep))
                {
                    _runtime.StartClient(_localPlayerId, _displayName, ep, _selectedRoomId, _passwordInput);
                }
            }
            GUILayout.EndHorizontal();

            if (_runtime.RoomRegistry != null && _runtime.RoomRegistry.Rooms.Count > 0)
            {
                GUILayout.Space(4);
                GUILayout.Label("Discovered LAN Rooms:");
                for (int i = 0; i < _runtime.RoomRegistry.Rooms.Count; i++)
                {
                    DiscoveredRoomEntry entry = _runtime.RoomRegistry.Rooms[i];
                    string label = $"{entry.Info.RoomName} {entry.Info.CurrentCount}/{entry.Info.MaxPlayers} ({entry.HostIp}:{entry.Info.GamePort})";
                    if (GUILayout.Button(label))
                    {
                        _ipInput = entry.HostIp;
                        _portInput = entry.Info.GamePort.ToString();
                        _selectedRoomId = entry.Info.RoomId;
                    }
                }
            }
        }

        private void DrawActiveControls()
        {
            GUILayout.BeginHorizontal();
            if (_runtime.Role == LanRuntimeRole.Client && GUILayout.Button("Disconnect & Reconnect", GUILayout.Height(30)))
            {
                _runtime.SimulateNetworkDisconnect();
            }

            if (GUILayout.Button("LEAVE / STOP", GUILayout.Height(30)))
            {
                _runtime.StopSession();
                ClearAvatars();
                _runtime.StartDiscoveryListener();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawTouchJoystickHint()
        {
            float size = 110f;
            var outer = new Rect(Screen.width - size - 28f, Screen.height - size - 28f, size, size);
            GUI.Box(outer, "Move\n(Drag/WASD)");
        }

        private void UpdateMovementInput()
        {
            if (_runtime == null || _runtime.Role == LanRuntimeRole.None)
            {
                return;
            }

            Vector2 move = Vector2.zero;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1f;

            ReadSimpleTouchJoystick(ref move);
            if (move.sqrMagnitude > 1f)
            {
                move.Normalize();
            }

            _runtime.SetMoveInput(move.x, move.y);
        }

        private void ReadSimpleTouchJoystick(ref Vector2 move)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Began && _touchFingerId == -1 && touch.position.x > Screen.width * 0.4f)
                {
                    _touchFingerId = touch.fingerId;
                    _touchOrigin = touch.position;
                    _touchVector = Vector2.zero;
                }
                else if (touch.fingerId == _touchFingerId)
                {
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        _touchFingerId = -1;
                        _touchVector = Vector2.zero;
                    }
                    else
                    {
                        Vector2 delta = touch.position - _touchOrigin;
                        _touchVector = Vector2.ClampMagnitude(delta / 70f, 1f);
                    }
                }
            }

            if (_touchFingerId != -1)
            {
                move = _touchVector;
            }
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

            var toRemove = new List<PlayerId>();
            foreach (var kv in _avatars)
            {
                if (!_seenInSnapshot.Contains(kv.Key))
                {
                    toRemove.Add(kv.Key);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                Destroy(_avatars[toRemove[i]]);
                _avatars.Remove(toRemove[i]);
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
            Renderer renderer = cube.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material.color = SlotColors[Math.Abs(slot.SlotIndex) % SlotColors.Length];
            }

            _avatars[slot.PlayerId] = cube;
            return cube;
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

        private void BuildFlatFloor()
        {
            _floorObject = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _floorObject.name = "TestArenaFloor";
            _floorObject.transform.position = Vector3.zero;
            _floorObject.transform.localScale = new Vector3(_config.ArenaWidth / 10f, 1f, _config.ArenaHeight / 10f);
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
