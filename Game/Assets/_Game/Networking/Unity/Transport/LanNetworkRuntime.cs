using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Gameplay;
using Arena.Session;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Arena.Networking.Unity
{
    public enum LanRuntimeRole
    {
        None = 0,
        Host = 1,
        Client = 2
    }

    public sealed class LanNetworkRuntime : MonoBehaviour
    {
        public const string ProtocolVersion = "0.1.0";
        public const string MoveInputMessageName = "Arena.MoveInput";
        public const string RoomSnapshotMessageName = "Arena.RoomSnapshot";
        public const string SessionTokenMessageName = "Arena.SessionToken";
        public const string SelectCharacterMessageName = "Arena.SelectCharacter";
        public const string SetReadyMessageName = "Arena.SetReady";
        public const string CombatEventsMessageName = "Arena.CombatEvents";
        public const string ErrorConnectTimeout = "ERR_CONNECT_TIMEOUT";
        public const string ErrorConnectFailed = "ERR_CONNECT_FAILED";
        public const string ErrorStartClientFailed = "ERR_START_CLIENT_FAILED";
        public const float DefaultConnectTimeoutSeconds = 5.0f;
        private const float BroadcastIntervalSeconds = 1.0f;

        private NetworkManager _networkManager;
        private UnityTransport _transport;
        private GameConfig _config;
        private GameClock _clock;
        private GameRandom _random;
        private InMemoryGameLogger _logger;
        private RoomSession _hostSession;
        private NgoLanSessionBridge _bridge;
        private UdpLanDiscoveryService _discoveryService;
        private LanRoomRegistry _roomRegistry;
        private LanArenaSimulation _simulation;
        private LanClientReconnectController _reconnectController;
        private NetworkTickAccumulator _networkTicks;

        private readonly List<CombatVisualEvent> _visualEventBuffer = new List<CombatVisualEvent>(16);
        private bool _messagesRegistered;
        private bool _clientCallbacksAttached;
        private bool _isManualDisconnect;
        private bool _isConnectingAttempt;
        private double _connectAttemptElapsed;
        private double _broadcastElapsed;
        private ushort _activeGamePort;
        private uint _localMoveSeq;
        private float _pendingMoveX;
        private float _pendingMoveY;
        private float _pendingAimX;
        private float _pendingAimY;
        private bool _pendingAimTap;
        private string _localSelectedCharacterId = CharacterCatalog.DefaultCharacterId;
        private bool _localReady;
        private RoomState _lastHostState = RoomState.Offline;
        private string _lastRoomId = string.Empty;
        private string _lastPasswordPlain = string.Empty;
        private LanConnectionEndpoint _lastEndpoint;

        public LanRuntimeRole Role { get; private set; }
        public PlayerId LocalPlayerId { get; private set; }
        public string LocalDisplayName { get; private set; } = string.Empty;
        public int LocalSlotIndex { get; private set; } = -1;
        public string LocalCharacterId => _localSelectedCharacterId;
        public bool LocalReady => Role == LanRuntimeRole.Host || _localReady;
        public string LastStatusMessage { get; private set; } = "Idle";
        public string LastErrorCode { get; private set; } = string.Empty;
        public bool IsConnected => _networkManager != null && _networkManager.IsConnectedClient;
        public bool IsHostRunning => Role == LanRuntimeRole.Host && _networkManager != null && _networkManager.IsHost;
        public bool IsReconnecting => _reconnectController != null && _reconnectController.IsReconnecting;
        public float ConnectTimeoutSeconds { get; set; } = DefaultConnectTimeoutSeconds;
        public string HostLanIpAddress { get; private set; } = string.Empty;
        public ushort ActiveGamePort => _activeGamePort;
        public bool IsDiscoveryListening => _discoveryService != null && _discoveryService.IsListening;
        public bool IsConnecting => _isConnectingAttempt;
        public string ActiveEndpointDisplay => _lastEndpoint.Port > 0 ? $"{_lastEndpoint.IpAddress}:{_lastEndpoint.Port}" : string.Empty;
        public string SavedReconnectToken => _reconnectController != null ? _reconnectController.SavedReconnectToken : string.Empty;
        public RoomSession HostSession => _hostSession;
        public LanArenaSimulation Simulation => _simulation;
        public LanRoomRegistry RoomRegistry => _roomRegistry;
        public RoomSnapshotMessage LatestSnapshot { get; private set; }
        public bool HasSnapshot { get; private set; }
        public IReadOnlyList<ActiveProjectile> HostActiveProjectiles =>
            Role == LanRuntimeRole.Host && _simulation != null ? _simulation.Combat.ActiveProjectiles : Array.Empty<ActiveProjectile>();

        public bool TryGetHostAvatarPose(PlayerId playerId, out HostAvatarPose pose)
        {
            if (Role == LanRuntimeRole.Host && _simulation != null)
            {
                return _simulation.TryGetAvatarPose(playerId, out pose);
            }

            pose = default;
            return false;
        }

        public int CopyHostAvatarPoses(List<HostAvatarPose> target)
        {
            if (Role == LanRuntimeRole.Host && _simulation != null)
            {
                return _simulation.CopyAvatarPoses(target);
            }

            target?.Clear();
            return 0;
        }

        public void RefreshBroadcastEndpointCache()
        {
            _discoveryService?.InvalidateEndpointCache();
        }

        public ulong PingMs
        {
            get
            {
                if (_transport == null || _networkManager == null || !_networkManager.IsListening || Role == LanRuntimeRole.Host)
                {
                    return 0ul;
                }

                return _transport.GetCurrentRtt(NetworkManager.ServerClientId);
            }
        }

        public event Action<RoomSnapshotMessage> SnapshotUpdated;
        public event Action<List<CombatVisualEvent>> CombatEventsReceived;

        public void Initialize(NetworkManager networkManager, UnityTransport transport, GameConfig config = null)
        {
            _networkManager = networkManager ?? throw new ArgumentNullException(nameof(networkManager));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _config = config ?? GameConfig.CreateDefault();
            GameConfigValidator.Validate(_config);

            _logger = new InMemoryGameLogger();
            _clock = new GameClock(_logger);
            _random = new GameRandom(DateTime.UtcNow.Ticks);
            _roomRegistry = new LanRoomRegistry(_clock);
            _simulation = new LanArenaSimulation(_config, _clock, _random, _logger);
            _reconnectController = new LanClientReconnectController(_clock, _config);
            _networkTicks = new NetworkTickAccumulator(20f);

            if (_networkManager.NetworkConfig == null)
            {
                _networkManager.NetworkConfig = new NetworkConfig();
            }

            _networkManager.NetworkConfig.NetworkTransport = _transport;
            _networkManager.NetworkConfig.ConnectionApproval = true;
            _networkManager.NetworkConfig.EnableSceneManagement = false;
        }

        public void StartDiscoveryListener(int broadcastPort = UdpLanDiscoveryService.DefaultBroadcastPort)
        {
            EnsureInitialized();
            StopDiscovery();
            try
            {
                _discoveryService = new UdpLanDiscoveryService(broadcastPort);
                _discoveryService.StartListening();
                LastStatusMessage = $"Listening LAN broadcast :{broadcastPort}";
            }
            catch (Exception ex)
            {
                LastStatusMessage = $"Discovery failed: {ex.Message}";
                StopDiscovery();
            }
        }

        public bool StartHost(
            PlayerId hostId,
            string hostName,
            string roomName,
            int maxPlayers,
            string passwordPlain = "",
            ushort gamePort = LanTransportConfigurator.DefaultGamePort,
            int broadcastPort = UdpLanDiscoveryService.DefaultBroadcastPort,
            bool enableBroadcast = true)
        {
            EnsureInitialized();
            StopSession();

            Role = LanRuntimeRole.Host;
            LocalPlayerId = hostId;
            LocalDisplayName = hostName;
            LocalSlotIndex = 0;
            _activeGamePort = gamePort;
            _lastRoomId = string.Empty;
            _lastPasswordPlain = passwordPlain ?? string.Empty;
            _isManualDisconnect = false;
            _isConnectingAttempt = false;
            _connectAttemptElapsed = 0.0;
            HostLanIpAddress = LanNetworkAddressHelper.GetPrimaryLanIpv4();
            LastErrorCode = string.Empty;

            _hostSession = RoomSession.CreateHostRoom(hostId, hostName, roomName, maxPlayers, passwordPlain, ProtocolVersion, _config, _clock);
            _hostSession.SetCharacter(hostId, _localSelectedCharacterId);
            _lastHostState = _hostSession.State;
            _simulation.Clear();
            _simulation.EnsureAvatar(hostId, 0, hostName, _localSelectedCharacterId, _hostSession.State);

            _bridge = new NgoLanSessionBridge(_networkManager, _hostSession);
            _bridge.AttachHostCallbacks();
            _networkManager.OnClientConnectedCallback += HandleHostClientConnected;
            _networkManager.OnClientDisconnectCallback += HandleHostClientDisconnected;
            _clientCallbacksAttached = true;

            LanTransportConfigurator.ConfigureHost(_transport, gamePort);
            _networkManager.NetworkConfig.NetworkTransport = _transport;
            _networkManager.NetworkConfig.ConnectionApproval = true;
            _networkManager.NetworkConfig.EnableSceneManagement = false;
            _networkManager.NetworkConfig.ConnectionData = JoinPayloadCodec.Encode(
                new JoinRequestDto(hostId, hostName, ProtocolVersion, string.Empty, string.Empty)
            );

            bool started = _networkManager.StartHost();
            if (!started)
            {
                LastErrorCode = SessionErrorCode.InvalidRoomConfig.ToCodeString();
                LastStatusMessage = "StartHost failed";
                StopSession();
                return false;
            }

            RegisterMessageHandlers();
            if (enableBroadcast)
            {
                try
                {
                    _discoveryService = new UdpLanDiscoveryService(broadcastPort);
                    _broadcastElapsed = BroadcastIntervalSeconds;
                }
                catch (Exception ex)
                {
                    LastStatusMessage = $"Host running (broadcast disabled: {ex.Message})";
                }
            }

            PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            LastStatusMessage = $"Hosting '{roomName}' at {HostLanIpAddress}:{gamePort}";
            return true;
        }

        public bool StartClient(
            PlayerId localId,
            string displayName,
            LanConnectionEndpoint endpoint,
            string roomId = "",
            string passwordPlain = "",
            string reconnectToken = "")
        {
            EnsureInitialized();
            if (!_isManualDisconnect && !string.IsNullOrEmpty(reconnectToken))
            {
                _reconnectController.SetReconnectToken(reconnectToken);
            }

            CleanupNetworkForRestart();
            Role = LanRuntimeRole.Client;
            LocalPlayerId = localId;
            LocalDisplayName = displayName;
            _lastEndpoint = endpoint;
            _lastRoomId = roomId ?? string.Empty;
            _lastPasswordPlain = passwordPlain ?? string.Empty;
            _isManualDisconnect = false;
            _isConnectingAttempt = false;
            _connectAttemptElapsed = 0.0;
            HostLanIpAddress = string.Empty;
            LastErrorCode = string.Empty;

            if (!string.IsNullOrEmpty(reconnectToken))
            {
                _reconnectController.SetReconnectToken(reconnectToken);
            }

            return StartClientInternal();
        }

        public void SimulateNetworkDisconnect()
        {
            if (Role != LanRuntimeRole.Client || _networkManager == null)
            {
                return;
            }

            _isManualDisconnect = false;
            _reconnectController.BeginReconnect();
            UnregisterMessageHandlers();
            if (_networkManager.IsListening)
            {
                _networkManager.Shutdown();
            }

            LastStatusMessage = "Disconnected — auto-reconnecting...";
        }

        public void SetMoveInput(float moveX, float moveY)
        {
            _pendingMoveX = moveX;
            _pendingMoveY = moveY;
        }

        public void SetAimInput(float aimX, float aimY, bool aimTap)
        {
            _pendingAimX = aimX;
            _pendingAimY = aimY;
            if (aimTap)
            {
                _pendingAimTap = true;
            }
        }

        public void SelectLocalCharacter(string characterId)
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault(characterId, _logger, out _);
            _localSelectedCharacterId = def.Id;

            if (Role == LanRuntimeRole.Host && _hostSession != null)
            {
                if (_hostSession.SetCharacter(LocalPlayerId, def.Id).Success)
                {
                    _simulation.SetCharacter(LocalPlayerId, def.Id, _hostSession.State);
                    PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
                }
            }
            else if (Role == LanRuntimeRole.Client && IsConnected && _networkManager != null && _networkManager.CustomMessagingManager != null)
            {
                byte[] payload = LobbyActionCodec.EncodeCharacterId(def.Id);
                using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
                writer.WriteBytesSafe(payload);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    SelectCharacterMessageName,
                    NetworkManager.ServerClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced
                );
            }
        }

        public void ToggleLocalReady()
        {
            if (Role != LanRuntimeRole.Client || !IsConnected || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            _localReady = !_localReady;
            byte[] payload = LobbyActionCodec.EncodeReady(_localReady);
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            _networkManager.CustomMessagingManager.SendNamedMessage(
                SetReadyMessageName,
                NetworkManager.ServerClientId,
                writer,
                NetworkDelivery.ReliableSequenced
            );
        }

        public bool StartMatch()
        {
            if (Role != LanRuntimeRole.Host || _hostSession == null)
            {
                return false;
            }

            SessionResult result = _hostSession.TryStartMatch(LocalPlayerId);
            if (!result.Success)
            {
                LastErrorCode = result.ErrorCode;
                LastStatusMessage = result.Message;
                return false;
            }

            LastErrorCode = string.Empty;
            _simulation.ResetForMatch();
            PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            LastStatusMessage = "Countdown starting...";
            return true;
        }

        public bool ReturnToLobby()
        {
            if (Role != LanRuntimeRole.Host || _hostSession == null)
            {
                return false;
            }

            if (_hostSession.State == RoomState.Playing || _hostSession.State == RoomState.FinalDuel)
            {
                _hostSession.TransitionToResults(LocalPlayerId);
            }

            SessionResult result = _hostSession.ReturnToLobby(LocalPlayerId);
            if (!result.Success)
            {
                LastErrorCode = result.ErrorCode;
                LastStatusMessage = result.Message;
                return false;
            }

            LastErrorCode = string.Empty;
            _simulation.ResetForMatch();
            PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            LastStatusMessage = $"Returned to Lobby ({HostLanIpAddress}:{_activeGamePort})";
            return true;
        }

        public void BroadcastHostSnapshot(bool reliable = true)
        {
            if (!IsHostRunning)
            {
                return;
            }

            PublishHostSnapshot(reliable ? NetworkDelivery.ReliableSequenced : NetworkDelivery.UnreliableSequenced);
        }

        public void StopSession()
        {
            _isManualDisconnect = true;
            _reconnectController?.Cancel();
            StopDiscovery();
            UnregisterMessageHandlers();
            DetachHostCallbacks();

            if (_bridge != null)
            {
                _bridge.Dispose();
                _bridge = null;
            }

            if (_hostSession != null)
            {
                _hostSession.CloseRoom();
                _hostSession = null;
            }

            if (_networkManager != null && _networkManager.IsListening)
            {
                _networkManager.Shutdown();
            }

            _simulation?.Clear();
            _isConnectingAttempt = false;
            _connectAttemptElapsed = 0.0;
            _pendingMoveX = 0f;
            _pendingMoveY = 0f;
            _pendingAimX = 0f;
            _pendingAimY = 0f;
            _pendingAimTap = false;
            _localReady = false;
            _lastHostState = RoomState.Offline;
            HostLanIpAddress = string.Empty;
            Role = LanRuntimeRole.None;
            LocalSlotIndex = -1;
            HasSnapshot = false;
            LastStatusMessage = "Stopped";
        }

        private bool StartClientInternal()
        {
            string passwordHash = string.IsNullOrEmpty(_lastPasswordPlain)
                ? string.Empty
                : PasswordHasher.ComputeHash(_lastRoomId, _lastPasswordPlain);

            LanTransportConfigurator.ConfigureClient(_transport, _lastEndpoint);
            _networkManager.NetworkConfig.NetworkTransport = _transport;
            _networkManager.NetworkConfig.ConnectionApproval = true;
            _networkManager.NetworkConfig.EnableSceneManagement = false;
            _networkManager.NetworkConfig.ConnectionData = JoinPayloadCodec.Encode(
                new JoinRequestDto(LocalPlayerId, LocalDisplayName, ProtocolVersion, passwordHash, _reconnectController.SavedReconnectToken)
            );

            AttachClientCallbacks();
            _isConnectingAttempt = true;
            _connectAttemptElapsed = 0.0;
            bool started = _networkManager.StartClient();
            if (!started)
            {
                _isConnectingAttempt = false;
                Role = LanRuntimeRole.None;
                LastErrorCode = ErrorStartClientFailed;
                LastStatusMessage = $"Failed to start client for {_lastEndpoint.IpAddress}:{_lastEndpoint.Port}";
                return false;
            }

            RegisterMessageHandlers();
            LastStatusMessage = $"Connecting to {_lastEndpoint.IpAddress}:{_lastEndpoint.Port}...";
            return true;
        }

        private void Update()
        {
            if (_clock == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (Role == LanRuntimeRole.Host && _hostSession != null)
            {
                _hostSession.Tick(dt);
                if (_hostSession.State == RoomState.Loading)
                {
                    for (int i = 0; i < _hostSession.Slots.Count; i++)
                    {
                        PlayerSlot s = _hostSession.Slots[i];
                        if (!s.HasLoadedScene && s.ConnectionState == ConnectionState.Connected)
                        {
                            _hostSession.ReportLoadingCompleted(s.PlayerId);
                        }
                    }

                    _hostSession.Tick(0f);
                }

                if (_hostSession.State != _lastHostState)
                {
                    _lastHostState = _hostSession.State;
                    if (_lastHostState == RoomState.Playing)
                    {
                        _simulation.ResetForMatch();
                        LastStatusMessage = "Match PLAYING — Fight!";
                    }
                    else if (_lastHostState == RoomState.Countdown)
                    {
                        LastStatusMessage = "Match starting in 3s...";
                    }

                    PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
                }

                ApplyLocalHostInput();
                _simulation.Step(dt);
                FlushCombatVisualEvents();

                if (_discoveryService != null)
                {
                    _broadcastElapsed += dt;
                    if (_broadcastElapsed >= BroadcastIntervalSeconds)
                    {
                        _broadcastElapsed = 0.0;
                        try
                        {
                            _discoveryService.Broadcast(new RoomBroadcastDto(
                                _hostSession.RoomId,
                                _hostSession.RoomName,
                                _hostSession.Slots.Count,
                                _hostSession.MaxPlayers,
                                _hostSession.HasPassword,
                                _hostSession.State,
                                _hostSession.ProtocolVersion,
                                _activeGamePort
                            ));
                        }
                        catch (Exception ex)
                        {
                            LastStatusMessage = $"Hosting at {HostLanIpAddress}:{_activeGamePort} (broadcast retry: {ex.Message})";
                        }
                    }
                }

                if (_networkTicks.ConsumeTicks(dt) > 0)
                {
                    PublishHostSnapshot(NetworkDelivery.UnreliableSequenced);
                }
            }
            else if (Role == LanRuntimeRole.Client)
            {
                _clock.Advance(dt);
                if (_discoveryService != null && _discoveryService.IsListening)
                {
                    _discoveryService.PollIncoming(_roomRegistry);
                }

                if (_isConnectingAttempt && !IsConnected)
                {
                    _connectAttemptElapsed += dt;
                    if (_connectAttemptElapsed >= ConnectTimeoutSeconds)
                    {
                        _isConnectingAttempt = false;
                        if (string.IsNullOrEmpty(_reconnectController.SavedReconnectToken))
                        {
                            _reconnectController.Cancel();
                            CleanupNetworkForRestart();
                            Role = LanRuntimeRole.None;
                            LastErrorCode = ErrorConnectTimeout;
                            LastStatusMessage = $"Connect timeout ({ConnectTimeoutSeconds:F0}s) to {_lastEndpoint.IpAddress}:{_lastEndpoint.Port}";
                            return;
                        }

                        UnregisterMessageHandlers();
                        if (_networkManager != null && _networkManager.IsListening)
                        {
                            _networkManager.Shutdown();
                        }

                        LastStatusMessage = $"Reconnect attempt timed out — retrying...";
                    }
                }

                if (IsConnected && _networkTicks.ConsumeTicks(dt) > 0)
                {
                    SendClientMoveInput();
                }

                bool expired = false;
                if (!_isManualDisconnect && _reconnectController.ShouldRetryNow(out expired))
                {
                    StartClientInternal();
                }
                else if (expired)
                {
                    LastErrorCode = SessionErrorCode.SessionExpired.ToCodeString();
                    LastStatusMessage = "Reconnect window (30s) expired";
                }
            }
            else
            {
                _clock.Advance(dt);
                if (_discoveryService != null && _discoveryService.IsListening)
                {
                    _discoveryService.PollIncoming(_roomRegistry);
                }
            }
        }

        private void OnDestroy()
        {
            StopSession();
        }

        private void EnsureInitialized()
        {
            if (_networkManager == null || _transport == null || _config == null)
            {
                throw new InvalidOperationException("LanNetworkRuntime must be initialized before use.");
            }
        }

        private void ApplyLocalHostInput()
        {
            PlayerSlot hostSlot = _hostSession.FindSlot(LocalPlayerId);
            if (hostSlot == null)
            {
                return;
            }

            _localMoveSeq += 1u;
            bool tap = _pendingAimTap;
            _pendingAimTap = false;
            _simulation.ApplyMovementCommand(
                hostSlot,
                new CharacterCommandDto(_localMoveSeq, _pendingMoveX, _pendingMoveY, _pendingAimX, _pendingAimY, tap, false),
                _hostSession.State
            );
        }

        private void SendClientMoveInput()
        {
            if (_networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            _localMoveSeq += 1u;
            bool tap = _pendingAimTap;
            _pendingAimTap = false;
            byte[] payload = MovementInputCodec.Encode(
                new CharacterCommandDto(_localMoveSeq, _pendingMoveX, _pendingMoveY, _pendingAimX, _pendingAimY, tap, false)
            );
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            _networkManager.CustomMessagingManager.SendNamedMessage(
                MoveInputMessageName,
                NetworkManager.ServerClientId,
                writer,
                NetworkDelivery.UnreliableSequenced
            );
        }

        private void FlushCombatVisualEvents()
        {
            int eventCount = _simulation.DrainVisualEvents(_visualEventBuffer);
            if (eventCount == 0)
            {
                return;
            }

            CombatEventsReceived?.Invoke(_visualEventBuffer);

            if (_networkManager == null || _networkManager.CustomMessagingManager == null || !_networkManager.IsListening || _networkManager.ConnectedClientsIds.Count <= 1)
            {
                return;
            }

            byte[] payload = CombatVisualEventCodec.EncodeBatch(_visualEventBuffer);
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            _networkManager.CustomMessagingManager.SendNamedMessageToAll(CombatEventsMessageName, writer, NetworkDelivery.Unreliable);
        }

        private void PublishHostSnapshot(NetworkDelivery delivery)
        {
            if (_hostSession == null || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            RoomSnapshotMessage snapshot = _simulation.BuildSnapshot(_hostSession);
            LatestSnapshot = snapshot;
            HasSnapshot = true;
            for (int i = 0; i < snapshot.Slots.Count; i++)
            {
                if (snapshot.Slots[i].PlayerId == LocalPlayerId)
                {
                    _localSelectedCharacterId = snapshot.Slots[i].CharacterId;
                    _localReady = snapshot.Slots[i].IsReady;
                    break;
                }
            }

            SnapshotUpdated?.Invoke(snapshot);

            if (!_networkManager.IsListening || _networkManager.ConnectedClientsIds.Count <= 1)
            {
                return;
            }

            byte[] payload = RoomSnapshotCodec.Encode(snapshot);
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            _networkManager.CustomMessagingManager.SendNamedMessageToAll(RoomSnapshotMessageName, writer, delivery);
        }

        private void RegisterMessageHandlers()
        {
            if (_messagesRegistered || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            if (Role == LanRuntimeRole.Host)
            {
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(MoveInputMessageName, HandleServerMoveInput);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(SelectCharacterMessageName, HandleServerSelectCharacter);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(SetReadyMessageName, HandleServerSetReady);
            }
            else if (Role == LanRuntimeRole.Client)
            {
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(SessionTokenMessageName, HandleClientSessionToken);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(RoomSnapshotMessageName, HandleClientRoomSnapshot);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(CombatEventsMessageName, HandleClientCombatEvents);
            }

            _messagesRegistered = true;
        }

        private void UnregisterMessageHandlers()
        {
            if (!_messagesRegistered || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                _messagesRegistered = false;
                return;
            }

            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(MoveInputMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(SelectCharacterMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(SetReadyMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(SessionTokenMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(RoomSnapshotMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(CombatEventsMessageName);
            _messagesRegistered = false;
        }

        private void HandleHostClientConnected(ulong clientId)
        {
            if (_bridge == null || clientId == NetworkManager.ServerClientId)
            {
                return;
            }

            if (_bridge.TryConsumeApprovedJoin(clientId, out JoinResult joinResult) && _bridge.TryGetPlayerId(clientId, out PlayerId pid))
            {
                PlayerSlot slot = _hostSession.FindSlot(pid);
                _simulation.EnsureAvatar(pid, joinResult.SlotIndex, slot?.DisplayName ?? string.Empty, slot?.CharacterId ?? CharacterCatalog.DefaultCharacterId, _hostSession.State);
                byte[] tokenPayload = SessionTokenCodec.Encode(new SessionTokenMessage(pid, joinResult.SlotIndex, joinResult.SessionToken));
                using var writer = new FastBufferWriter(tokenPayload.Length + 4, Allocator.Temp);
                writer.WriteBytesSafe(tokenPayload);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    SessionTokenMessageName,
                    clientId,
                    writer,
                    NetworkDelivery.ReliableSequenced
                );
            }

            PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
        }

        private void HandleHostClientDisconnected(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId)
            {
                return;
            }

            if (_hostSession != null && _hostSession.State != RoomState.Offline)
            {
                PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            }
        }

        private void HandleServerMoveInput(ulong senderClientId, FastBufferReader reader)
        {
            if (_bridge == null || _hostSession == null || !_bridge.TryGetPlayerId(senderClientId, out PlayerId pid))
            {
                return;
            }

            byte[] bytes = ReadAllBytes(reader);
            if (!MovementInputCodec.TryDecode(bytes, out CharacterCommandDto cmd))
            {
                return;
            }

            PlayerSlot slot = _hostSession.FindSlot(pid);
            if (slot != null && slot.ConnectionState == ConnectionState.Connected)
            {
                _simulation.ApplyMovementCommand(slot, cmd, _hostSession.State);
            }
        }

        private void HandleServerSelectCharacter(ulong senderClientId, FastBufferReader reader)
        {
            if (_bridge == null || _hostSession == null || !_bridge.TryGetPlayerId(senderClientId, out PlayerId pid))
            {
                return;
            }

            byte[] bytes = ReadAllBytes(reader);
            if (!LobbyActionCodec.TryDecodeCharacterId(bytes, out string characterId))
            {
                return;
            }

            CharacterDefinition def = CharacterCatalog.GetOrDefault(characterId, _logger, out _);
            if (_hostSession.SetCharacter(pid, def.Id).Success)
            {
                _simulation.SetCharacter(pid, def.Id, _hostSession.State);
                PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            }
        }

        private void HandleServerSetReady(ulong senderClientId, FastBufferReader reader)
        {
            if (_bridge == null || _hostSession == null || !_bridge.TryGetPlayerId(senderClientId, out PlayerId pid))
            {
                return;
            }

            byte[] bytes = ReadAllBytes(reader);
            if (!LobbyActionCodec.TryDecodeReady(bytes, out bool isReady))
            {
                return;
            }

            if (_hostSession.SetReady(pid, isReady).Success)
            {
                PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            }
        }

        private void HandleClientCombatEvents(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (CombatVisualEventCodec.TryDecodeBatch(bytes, out List<CombatVisualEvent> events) && events.Count > 0)
            {
                CombatEventsReceived?.Invoke(events);
            }
        }

        private void HandleClientSessionToken(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (!SessionTokenCodec.TryDecode(bytes, out SessionTokenMessage tokenMsg))
            {
                return;
            }

            if (tokenMsg.PlayerId == LocalPlayerId)
            {
                LocalSlotIndex = tokenMsg.SlotIndex;
                _reconnectController.SetReconnectToken(tokenMsg.ReconnectToken);
                _reconnectController.MarkConnected();
                if (!string.IsNullOrEmpty(_localSelectedCharacterId) &&
                    !string.Equals(_localSelectedCharacterId, CharacterCatalog.DefaultCharacterId, StringComparison.OrdinalIgnoreCase))
                {
                    SelectLocalCharacter(_localSelectedCharacterId);
                }
            }
        }

        private void HandleClientRoomSnapshot(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (!RoomSnapshotCodec.TryDecode(bytes, out RoomSnapshotMessage snapshot))
            {
                return;
            }

            LatestSnapshot = snapshot;
            HasSnapshot = true;
            for (int i = 0; i < snapshot.Slots.Count; i++)
            {
                if (snapshot.Slots[i].PlayerId == LocalPlayerId)
                {
                    _localSelectedCharacterId = snapshot.Slots[i].CharacterId;
                    _localReady = snapshot.Slots[i].IsReady;
                    break;
                }
            }

            SnapshotUpdated?.Invoke(snapshot);
        }

        private void AttachClientCallbacks()
        {
            if (_clientCallbacksAttached || _networkManager == null)
            {
                return;
            }

            _networkManager.OnClientConnectedCallback += HandleClientConnected;
            _networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            _clientCallbacksAttached = true;
        }

        private void DetachHostCallbacks()
        {
            if (!_clientCallbacksAttached || _networkManager == null)
            {
                _clientCallbacksAttached = false;
                return;
            }

            _networkManager.OnClientConnectedCallback -= HandleHostClientConnected;
            _networkManager.OnClientDisconnectCallback -= HandleHostClientDisconnected;
            _networkManager.OnClientConnectedCallback -= HandleClientConnected;
            _networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            _clientCallbacksAttached = false;
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (_networkManager != null && clientId == _networkManager.LocalClientId)
            {
                _isConnectingAttempt = false;
                _connectAttemptElapsed = 0.0;
                _reconnectController.MarkConnected();
                LastErrorCode = string.Empty;
                LastStatusMessage = $"Connected to {_lastEndpoint.IpAddress}:{_lastEndpoint.Port}";
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (_networkManager == null || clientId != _networkManager.LocalClientId)
            {
                return;
            }

            _isConnectingAttempt = false;
            _connectAttemptElapsed = 0.0;

            string reason = _networkManager.DisconnectReason ?? string.Empty;
            if (!string.IsNullOrEmpty(reason))
            {
                LastErrorCode = reason;
            }

            if (!_isManualDisconnect && string.IsNullOrEmpty(_reconnectController.SavedReconnectToken))
            {
                _reconnectController.Cancel();
                CleanupNetworkForRestart();
                Role = LanRuntimeRole.None;
                LastErrorCode = string.IsNullOrEmpty(reason) ? ErrorConnectFailed : reason;
                LastStatusMessage = $"Connect failed ({_lastEndpoint.IpAddress}:{_lastEndpoint.Port}): {LastErrorCode}";
                return;
            }

            if (_isManualDisconnect || LanClientReconnectController.IsTerminalReason(reason))
            {
                _reconnectController.Cancel();
                LastStatusMessage = string.IsNullOrEmpty(reason) ? "Disconnected" : $"Disconnected: {reason}";
                return;
            }

            _reconnectController.BeginReconnect();
            LastStatusMessage = "Connection lost — reconnecting...";
        }

        private void CleanupNetworkForRestart()
        {
            UnregisterMessageHandlers();
            DetachHostCallbacks();
            if (_bridge != null)
            {
                _bridge.Dispose();
                _bridge = null;
            }

            if (_networkManager != null && _networkManager.IsListening)
            {
                _networkManager.Shutdown();
            }
        }

        private void StopDiscovery()
        {
            if (_discoveryService != null)
            {
                _discoveryService.Dispose();
                _discoveryService = null;
            }
        }

        private static byte[] ReadAllBytes(FastBufferReader reader)
        {
            int length = reader.Length - reader.Position;
            if (length <= 0)
            {
                return Array.Empty<byte>();
            }

            byte[] buffer = new byte[length];
            reader.ReadBytesSafe(ref buffer, length);
            return buffer;
        }
    }
}
