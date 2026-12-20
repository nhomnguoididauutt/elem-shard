using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Developer;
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
        public const string ProtocolVersion = "0.2.0";
        public const string MoveInputMessageName = "Arena.MoveInput";
        public const string RoomSnapshotMessageName = "Arena.RoomSnapshot";
        public const string ProjectileBatchMessageName = "Arena.ProjectileBatch";
        public const string SessionTokenMessageName = "Arena.SessionToken";
        public const string SelectCharacterMessageName = "Arena.SelectCharacter";
        public const string SetReadyMessageName = "Arena.SetReady";
        public const string CombatEventsMessageName = "Arena.CombatEvents";
        public const string TriggerK2MessageName = "Arena.TriggerK2";
        public const string RequestCardOfferMessageName = "Arena.RequestCardOffer";
        public const string CardOfferMessageName = "Arena.CardOffer";
        public const string CardSelectMessageName = "Arena.CardSelect";
        public const string ExpSyncMessageName = "Arena.ExpSync";
        public const string ExpDeltaMessageName = "Arena.ExpDelta";
        public const string WorldPropsMessageName = "Arena.WorldProps";
        public const string PrivateHeartsMessageName = "Arena.PrivateHearts";
        public const string K2ChainSyncMessageName = "Arena.K2ChainSync";
        public const string DevCommandMessageName = "Arena.DevCmd";
        public const string VoluntaryLeaveMessageName = "Arena.VoluntaryLeave";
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
        private readonly List<ExpOrbRecord> _localExpOrbs = new List<ExpOrbRecord>(64);
        private readonly List<SyncedHeartState> _localPrivateHearts = new List<SyncedHeartState>(8);
        private readonly List<SyncedK2ChainEntry> _localSyncedK2Chain = new List<SyncedK2ChainEntry>(16);
        private readonly Dictionary<ulong, ulong> _lastSentK2ChainHash = new Dictionary<ulong, ulong>(8);
        private uint _hostK2ChainSyncVersion;
        private uint _clientLastAcceptedK2ChainVersion;
        private readonly Dictionary<uint, ExpOrbRecord> _sentOrbSnapshot = new Dictionary<uint, ExpOrbRecord>(200);
        private readonly List<uint> _deltaRemovedBuffer = new List<uint>(16);
        private readonly List<ExpOrbRecord> _deltaAddedBuffer = new List<ExpOrbRecord>(16);
        private readonly ProjectileBatchAssembler _projectileAssembler = new ProjectileBatchAssembler();
        private uint _projectileTickSeq;
        private int _lastSentExpCount = -1;
        private double _worldPropsPublishTimer;
        private DeveloperCommandExecutor _devExecutor;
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
        private bool _pendingPressK1;
        private uint _localK2Seq;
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
        public double ClockElapsedSeconds => _clock != null ? _clock.ElapsedSeconds : 0.0;
        public LanArenaSimulation Simulation => _simulation;
        public LanRoomRegistry RoomRegistry => _roomRegistry;
        public RoomSnapshotMessage LatestSnapshot { get; private set; }
        public bool HasSnapshot { get; private set; }
        public SyncedCardOfferMessage ActiveLocalCardOffer { get; private set; }
        public bool HasActiveLocalCardOffer { get; private set; }
        public SyncedWorldPropsMessage LatestWorldProps { get; private set; }
        public bool HasWorldProps { get; private set; }
        public IReadOnlyList<ExpOrbRecord> LocalExpOrbs => _localExpOrbs;
        public IReadOnlyList<SyncedHeartState> LocalPrivateHearts => _localPrivateHearts;
        public IReadOnlyList<SyncedK2ChainEntry> LocalSyncedK2Chain => _localSyncedK2Chain;
        public int K2ChainSyncMessagesSent { get; private set; }
        public IReadOnlyList<SyncedProjectileState> ClientSyncedProjectiles => _projectileAssembler.ActiveProjectiles;
        public int LastFullExpSyncOrbCount { get; private set; }
        public string LastDevMessage { get; private set; } = string.Empty;
        public int DevUnauthorizedAttemptsReceived { get; private set; }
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
        public event Action<SyncedWorldPropsMessage> WorldPropsUpdated;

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
            bool enableBroadcast = true,
            bool loopbackOnly = false)
        {
            EnsureInitialized();
            StopSession();
            if (loopbackOnly)
            {
                enableBroadcast = false;
            }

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
            HostLanIpAddress = loopbackOnly ? LanTransportConfigurator.LoopbackAddress : LanNetworkAddressHelper.GetPrimaryLanIpv4();
            LastErrorCode = string.Empty;

            _hostSession = RoomSession.CreateHostRoom(hostId, hostName, roomName, maxPlayers, passwordPlain, ProtocolVersion, _config, _clock);
            _hostSession.SetCharacter(hostId, _localSelectedCharacterId);
            _lastHostState = _hostSession.State;
            _simulation.Clear();
            _simulation.EnsureAvatar(hostId, 0, hostName, _localSelectedCharacterId, _hostSession.State);
            _devExecutor = new DeveloperCommandExecutor(_hostSession, _simulation.Combat, _config);
            DevUnauthorizedAttemptsReceived = 0;

            _bridge = new NgoLanSessionBridge(_networkManager, _hostSession);
            _bridge.AttachHostCallbacks();
            _networkManager.OnClientConnectedCallback += HandleHostClientConnected;
            _networkManager.OnClientDisconnectCallback += HandleHostClientDisconnected;
            _clientCallbacksAttached = true;

            LanTransportConfigurator.ConfigureHost(_transport, gamePort, loopbackOnly);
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

            LastErrorCode = string.Empty;
            LastStatusMessage = "Mất kết nối tạm — đang tự nối lại...";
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

        public void TriggerLocalK1()
        {
            _pendingPressK1 = true;
        }

        public bool TryGetLocalK2PreviewSpec(out Arena.Presentation.K2AimPreviewSpec spec)
        {
            spec = default;
            if (Role == LanRuntimeRole.Host && _simulation != null &&
                _simulation.Combat.TryGetCombatant(LocalPlayerId, out CombatantState hostCombatant))
            {
                if (Arena.Presentation.K2AimPreviewModel.TrySelectPreviewSkill(hostCombatant.K2Chain, out CardDefinition hostCard))
                {
                    spec = Arena.Presentation.K2AimPreviewModel.BuildPreview(hostCard, hostCombatant.Stats.Get(StatId.AreaSize));
                    return true;
                }
                return false;
            }

            if (_localSyncedK2Chain.Count == 0)
            {
                return false;
            }

            CardDefinition selected = null;
            for (int i = _localSyncedK2Chain.Count - 1; i >= 0; i--)
            {
                if (_localSyncedK2Chain[i].IsPlayerChosen)
                {
                    selected = CardCatalog.GetById(_localSyncedK2Chain[i].CardId);
                    if (selected != null) break;
                }
            }

            if (selected == null)
            {
                selected = CardCatalog.GetById(_localSyncedK2Chain[_localSyncedK2Chain.Count - 1].CardId);
            }

            if (selected == null)
            {
                return false;
            }

            float clientAreaSize = 1f;
            if (HasSnapshot && LatestSnapshot.Slots != null)
            {
                for (int i = 0; i < LatestSnapshot.Slots.Count; i++)
                {
                    if (LatestSnapshot.Slots[i].PlayerId.Equals(LocalPlayerId))
                    {
                        clientAreaSize = LatestSnapshot.Slots[i].AreaSize;
                        break;
                    }
                }
            }

            spec = Arena.Presentation.K2AimPreviewModel.BuildPreview(selected, clientAreaSize);
            return true;
        }

        public uint LocalK2Seq => _localK2Seq;

        public void SyncLocalK2SeqFloor(uint hostLastProcessedK2Seq)
        {
            if (hostLastProcessedK2Seq > _localK2Seq)
            {
                _localK2Seq = hostLastProcessedK2Seq;
            }
        }

        public uint TriggerLocalK2(uint? explicitSeq = null, float? aimX = null, float? aimZ = null, float targetDistanceRatio = -1f)
        {
            uint seq = explicitSeq.HasValue ? explicitSeq.Value : (++_localK2Seq);
            if (explicitSeq.HasValue && explicitSeq.Value > _localK2Seq)
            {
                _localK2Seq = explicitSeq.Value;
            }

            float castAimX = aimX ?? _pendingAimX;
            float castAimZ = aimZ ?? _pendingAimY;

            if (Role == LanRuntimeRole.Host && _hostSession != null)
            {
                PlayerSlot slot = _hostSession.FindSlot(LocalPlayerId);
                K2CastResult res = _simulation.TriggerK2(slot, new K2CastDto(seq, castAimX, castAimZ, targetDistanceRatio), _hostSession.State);
                if (!res.Accepted)
                {
                    LastErrorCode = res.ErrorCode;
                }
                else
                {
                    LastErrorCode = string.Empty;
                    PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
                }
            }
            else if (Role == LanRuntimeRole.Client && IsConnected && _networkManager != null && _networkManager.CustomMessagingManager != null)
            {
                byte[] payload = K2CastCodec.Encode(new K2CastDto(seq, castAimX, castAimZ, targetDistanceRatio));
                using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
                writer.WriteBytesSafe(payload);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    TriggerK2MessageName,
                    NetworkManager.ServerClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced
                );
            }

            return seq;
        }

        public void RequestLocalCardOffer()
        {
            if (Role == LanRuntimeRole.Host && _hostSession != null)
            {
                if (_simulation.Combat.TryGetCombatant(LocalPlayerId, out CombatantState c))
                {
                    if (_simulation.Combat.Cards.TryCreateOffer(c, out CardOffer offer, out string err))
                    {
                        ApplyLocalCardOffer(ToSyncedOffer(offer));
                        LastErrorCode = string.Empty;
                    }
                    else
                    {
                        LastErrorCode = err;
                    }
                }
            }
            else if (Role == LanRuntimeRole.Client && IsConnected && _networkManager != null && _networkManager.CustomMessagingManager != null)
            {
                using var writer = new FastBufferWriter(4, Allocator.Temp);
                writer.WriteValueSafe((byte)1);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    RequestCardOfferMessageName,
                    NetworkManager.ServerClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced
                );
            }
        }

        public void SelectLocalCard(uint offerId, int selectedIndex, bool isReroll = false)
        {
            if (Role == LanRuntimeRole.Host && _hostSession != null)
            {
                HandleHostCardSelect(LocalPlayerId, NetworkManager.ServerClientId, new CardSelectDto(offerId, selectedIndex, isReroll), isLocalHost: true);
            }
            else if (Role == LanRuntimeRole.Client && IsConnected && _networkManager != null && _networkManager.CustomMessagingManager != null)
            {
                byte[] payload = CardSyncCodec.EncodeSelect(new CardSelectDto(offerId, selectedIndex, isReroll));
                using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
                writer.WriteBytesSafe(payload);
                _networkManager.CustomMessagingManager.SendNamedMessage(
                    CardSelectMessageName,
                    NetworkManager.ServerClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced
                );
            }
        }

        public void DismissLocalCardOffer()
        {
            HasActiveLocalCardOffer = false;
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
            _sentOrbSnapshot.Clear();
            _localExpOrbs.Clear();
            _localPrivateHearts.Clear();
            _localSyncedK2Chain.Clear();
            _lastSentK2ChainHash.Clear();
            K2ChainSyncMessagesSent = 0;
            _hostK2ChainSyncVersion = 0u;
            _clientLastAcceptedK2ChainVersion = 0u;
            HasWorldProps = false;
            LatestWorldProps = default;
            PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            PublishHostWorldProps();
            LastStatusMessage = $"Đã về phòng chờ ({HostLanIpAddress}:{_activeGamePort})";
            return true;
        }

        public bool ConfigureBots(int manualBotCount, bool autoFillEmptySlots)
        {
            if (Role != LanRuntimeRole.Host || _hostSession == null)
            {
                return false;
            }

            SessionResult res = _hostSession.ConfigureBots(LocalPlayerId, manualBotCount, autoFillEmptySlots);
            if (!res.Success)
            {
                LastErrorCode = res.ErrorCode;
                LastStatusMessage = res.Message;
                return false;
            }

            SyncBotAvatarsWithSession();
            PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            return true;
        }

        public bool AddBot()
        {
            if (Role != LanRuntimeRole.Host || _hostSession == null) return false;
            int currentBots = 0;
            for (int i = 0; i < _hostSession.Slots.Count; i++)
            {
                if (_hostSession.Slots[i].IsBot) currentBots += 1;
            }

            return ConfigureBots(currentBots + 1, _hostSession.AutoFillEmptySlots);
        }

        public bool RemoveBot()
        {
            if (Role != LanRuntimeRole.Host || _hostSession == null) return false;
            int currentBots = 0;
            for (int i = 0; i < _hostSession.Slots.Count; i++)
            {
                if (_hostSession.Slots[i].IsBot) currentBots += 1;
            }

            return ConfigureBots(Math.Max(0, currentBots - 1), _hostSession.AutoFillEmptySlots);
        }

        public bool ToggleAutoFillBots()
        {
            if (Role != LanRuntimeRole.Host || _hostSession == null) return false;
            int currentBots = 0;
            for (int i = 0; i < _hostSession.Slots.Count; i++)
            {
                if (_hostSession.Slots[i].IsBot) currentBots += 1;
            }

            return ConfigureBots(currentBots, !_hostSession.AutoFillEmptySlots);
        }

        public DevCommandResult ExecuteHostDevCommand(DeveloperCommand command)
        {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (Role != LanRuntimeRole.Host || _hostSession == null || _devExecutor == null)
            {
                LastErrorCode = GameplayErrorCode.DevCmdUnauthorized.ToCodeString();
                LastDevMessage = "Only Host may execute developer commands.";
                return DevCommandResult.Reject(GameplayErrorCode.DevCmdUnauthorized, LastDevMessage);
            }

            DevCommandResult res = _devExecutor.Execute(LocalPlayerId, command);
            LastErrorCode = res.Accepted ? string.Empty : res.ErrorCode;
            LastDevMessage = string.IsNullOrEmpty(res.Message) ? (res.Accepted ? "OK" : res.ErrorCode) : res.Message;
            if (res.Accepted)
            {
                if (command.Kind == DevCommandKind.AddBot) SyncBotAvatarsWithSession();
                if (command.Kind == DevCommandKind.SpawnBoss) PublishHostExpSync(forceFull: true);
                PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
                PublishHostWorldProps();
            }

            return res;
#else
            LastErrorCode = GameplayErrorCode.DevCmdUnauthorized.ToCodeString();
            return DevCommandResult.Reject(GameplayErrorCode.DevCmdUnauthorized, "Dev mode disabled in release build.");
#endif
        }

        public void SendUnauthorizedDevCommandAttemptForTest(DeveloperCommand command)
        {
            if (Role != LanRuntimeRole.Client || !IsConnected || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            byte[] payload = DevCommandCodec.Encode(command);
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            _networkManager.CustomMessagingManager.SendNamedMessage(
                DevCommandMessageName,
                NetworkManager.ServerClientId,
                writer,
                NetworkDelivery.ReliableSequenced
            );
        }

        private void SyncBotAvatarsWithSession()
        {
            if (_hostSession == null || _simulation == null) return;
            var activeIds = new HashSet<PlayerId>();
            for (int i = 0; i < _hostSession.Slots.Count; i++)
            {
                PlayerSlot s = _hostSession.Slots[i];
                activeIds.Add(s.PlayerId);
                _simulation.EnsureAvatar(s.PlayerId, s.SlotIndex, s.DisplayName, s.CharacterId, _hostSession.State);
            }

            var toRemove = new List<PlayerId>();
            IReadOnlyList<PlayerId> keys = _simulation.Combat.CombatantKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (!activeIds.Contains(keys[i])) toRemove.Add(keys[i]);
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                _simulation.RemoveAvatar(toRemove[i]);
            }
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
            if (Role == LanRuntimeRole.Client && IsConnected && _networkManager != null && _networkManager.CustomMessagingManager != null)
            {
                try
                {
                    using var writer = new FastBufferWriter(4, Allocator.Temp);
                    writer.WriteValueSafe((byte)1);
                    _networkManager.CustomMessagingManager.SendNamedMessage(
                        VoluntaryLeaveMessageName,
                        NetworkManager.ServerClientId,
                        writer,
                        NetworkDelivery.ReliableSequenced
                    );
                }
                catch (Exception)
                {
                }
            }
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
            _pendingPressK1 = false;
            _localExpOrbs.Clear();
            _localPrivateHearts.Clear();
            _localSyncedK2Chain.Clear();
            _lastSentK2ChainHash.Clear();
            K2ChainSyncMessagesSent = 0;
            _hostK2ChainSyncVersion = 0u;
            _clientLastAcceptedK2ChainVersion = 0u;
            _sentOrbSnapshot.Clear();
            _projectileAssembler.Reset();
            _projectileTickSeq = 0u;
            LastFullExpSyncOrbCount = 0;
            _lastSentExpCount = -1;
            HasActiveLocalCardOffer = false;
            ActiveLocalCardOffer = default;
            HasWorldProps = false;
            LatestWorldProps = default;
            _devExecutor = null;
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
                IReadOnlyList<PlayerId> expired = _hostSession.Tick(dt);
                if (expired.Count > 0 && _simulation != null)
                {
                    _simulation.HandleExpiredSlots(_hostSession, expired);
                }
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
                        _simulation.PrepareMatchStart(_hostSession, spawnExpOrbs: true);
                        _sentOrbSnapshot.Clear();
                        _lastSentExpCount = -1;
                        PublishHostExpSync(forceFull: true);
                        PublishHostWorldProps();
                        LastStatusMessage = "Match PLAYING — Fight!";
                    }
                    else if (_lastHostState == RoomState.FinalDuel)
                    {
                        PublishHostWorldProps();
                        LastStatusMessage = "FINAL DUEL — 2 ALIVE!";
                    }
                    else if (_lastHostState == RoomState.Results)
                    {
                        PublishHostWorldProps();
                        LastStatusMessage = "MATCH ENDED — Results";
                    }
                    else if (_lastHostState == RoomState.Lobby)
                    {
                        _simulation.ResetForMatch(spawnExpOrbs: false, participantCount: _hostSession.Slots.Count);
                        HasActiveLocalCardOffer = false;
                        _localExpOrbs.Clear();
                        _localPrivateHearts.Clear();
            _localSyncedK2Chain.Clear();
            _lastSentK2ChainHash.Clear();
            K2ChainSyncMessagesSent = 0;
            _hostK2ChainSyncVersion = 0u;
            _clientLastAcceptedK2ChainVersion = 0u;
                        _sentOrbSnapshot.Clear();
                        HasWorldProps = false;
                        LatestWorldProps = default;
                        PublishHostWorldProps();
                    }
                    else if (_lastHostState == RoomState.Countdown)
                    {
                        LastStatusMessage = "Match starting in 3s...";
                    }

                    PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
                }

                ApplyLocalHostInput();
                if (_hostSession.State == RoomState.Playing || _hostSession.State == RoomState.FinalDuel)
                {
                    _simulation.TickBots(_hostSession, dt);
                }

                if (_hostSession.State != RoomState.Results)
                {
                    _simulation.Step(dt);
                }

                if (_hostSession.State == RoomState.Playing || _hostSession.State == RoomState.FinalDuel)
                {
                    EndOfTickOutcome outcome = _simulation.Combat.EvaluateEndOfTick(_hostSession.State);
                    if (outcome.NextRoomState == RoomState.FinalDuel && _hostSession.State == RoomState.Playing)
                    {
                        _hostSession.TransitionToFinalDuel(LocalPlayerId);
                        _lastHostState = _hostSession.State;
                        PublishHostWorldProps();
                        PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
                        LastStatusMessage = "FINAL DUEL — 2 ALIVE!";
                    }
                    else if (outcome.NextRoomState == RoomState.Results)
                    {
                        _hostSession.TransitionToResults(LocalPlayerId);
                        _lastHostState = _hostSession.State;
                        PublishHostWorldProps();
                        PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
                        LastStatusMessage = "MATCH ENDED — Results";
                    }
                }

                FlushCombatVisualEvents();
                if (_hostSession.State == RoomState.Playing || _hostSession.State == RoomState.FinalDuel)
                {
                    if (_simulation.Combat.ExpOrbsDirty)
                    {
                        _simulation.Combat.ExpOrbsDirty = false;
                        _lastSentExpCount = _simulation.Combat.ExpOrbs.RemainingGroundExp;
                        PublishHostExpSync(forceFull: false);
                    }

                    _worldPropsPublishTimer += dt;
                    if (_simulation.Combat.WorldPropsDirty && _worldPropsPublishTimer >= 0.15)
                    {
                        _worldPropsPublishTimer = 0.0;
                        _simulation.Combat.WorldPropsDirty = false;
                        PublishHostWorldProps();
                    }
                }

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
                    PublishHostProjectileBatch();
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

                        LastStatusMessage = "Thử nối lại quá hạn — đang thử lại...";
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
                    LastStatusMessage = "Hết hạn giữ chỗ (30s) — không thể nối lại";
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
            bool pressK1 = _pendingPressK1;
            _pendingAimTap = false;
            _pendingPressK1 = false;
            _simulation.ApplyMovementCommand(
                hostSlot,
                new CharacterCommandDto(_localMoveSeq, _pendingMoveX, _pendingMoveY, _pendingAimX, _pendingAimY, tap, pressK1),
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
            bool pressK1 = _pendingPressK1;
            _pendingAimTap = false;
            _pendingPressK1 = false;
            byte[] payload = MovementInputCodec.Encode(
                new CharacterCommandDto(_localMoveSeq, _pendingMoveX, _pendingMoveY, _pendingAimX, _pendingAimY, tap, pressK1)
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

            byte[] payload = RoomSnapshotCodec.Encode(new RoomSnapshotMessage(
                snapshot.RoomId,
                snapshot.RoomName,
                snapshot.State,
                snapshot.MaxPlayers,
                snapshot.ProtocolVersion,
                snapshot.Slots,
                Array.Empty<SyncedProjectileState>()));
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            _networkManager.CustomMessagingManager.SendNamedMessageToAll(RoomSnapshotMessageName, writer, delivery);
            PublishChangedK2Chains();
        }

        private void PublishChangedK2Chains()
        {
            IReadOnlyList<ulong> clientIds = _networkManager.ConnectedClientsIds;
            for (int i = 0; i < clientIds.Count; i++)
            {
                ulong cid = clientIds[i];
                if (cid != NetworkManager.ServerClientId && _bridge.TryGetPlayerId(cid, out PlayerId ownerId))
                {
                    SendK2ChainToClient(cid, ownerId, forceSend: false);
                }
            }
        }

        public void PublishHostProjectileBatch()
        {
            if (_hostSession == null || _simulation == null || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            if (!_networkManager.IsListening || _networkManager.ConnectedClientsIds.Count <= 1)
            {
                return;
            }

            IReadOnlyList<ActiveProjectile> live = _simulation.Combat.ActiveProjectiles;
            var buffer = new List<SyncedProjectileState>(live.Count);
            for (int i = 0; i < live.Count; i++)
            {
                ActiveProjectile p = live[i];
                buffer.Add(new SyncedProjectileState(p.Id, p.OwnerSlot, CombatSystem.EncodeProjectileVisualKind(p), p.X, p.Z, p.DirX, p.DirZ, p.Radius));
            }

            _projectileTickSeq += 1u;
            List<byte[]> chunks = ProjectileBatchCodec.EncodeChunks(_projectileTickSeq, buffer);
            for (int i = 0; i < chunks.Count; i++)
            {
                byte[] chunkBytes = chunks[i];
                using var writer = new FastBufferWriter(chunkBytes.Length + 4, Allocator.Temp);
                writer.WriteBytesSafe(chunkBytes);
                _networkManager.CustomMessagingManager.SendNamedMessageToAll(
                    ProjectileBatchMessageName,
                    writer,
                    NetworkDelivery.UnreliableSequenced
                );
            }
        }

        private void HandleClientProjectileBatch(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (ProjectileBatchCodec.TryDecodeChunk(bytes, out ProjectileChunkMessage chunk))
            {
                double now = _clock != null ? _clock.ElapsedSeconds : Time.realtimeSinceStartupAsDouble;
                _projectileAssembler.Ingest(chunk, now);
            }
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
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(TriggerK2MessageName, HandleServerTriggerK2);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(RequestCardOfferMessageName, HandleServerRequestCardOffer);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(CardSelectMessageName, HandleServerCardSelect);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(DevCommandMessageName, HandleServerDevCommand);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(VoluntaryLeaveMessageName, HandleHostVoluntaryLeave);
            }
            else if (Role == LanRuntimeRole.Client)
            {
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(SessionTokenMessageName, HandleClientSessionToken);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(RoomSnapshotMessageName, HandleClientRoomSnapshot);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(ProjectileBatchMessageName, HandleClientProjectileBatch);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(CombatEventsMessageName, HandleClientCombatEvents);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(CardOfferMessageName, HandleClientCardOffer);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(ExpSyncMessageName, HandleClientExpSync);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(ExpDeltaMessageName, HandleClientExpDelta);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(WorldPropsMessageName, HandleClientWorldProps);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(PrivateHeartsMessageName, HandleClientPrivateHearts);
                _networkManager.CustomMessagingManager.RegisterNamedMessageHandler(K2ChainSyncMessageName, HandleClientK2ChainSync);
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
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(TriggerK2MessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(RequestCardOfferMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(CardSelectMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(SessionTokenMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(RoomSnapshotMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(ProjectileBatchMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(CombatEventsMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(CardOfferMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(ExpSyncMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(ExpDeltaMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(WorldPropsMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(PrivateHeartsMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(K2ChainSyncMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(DevCommandMessageName);
            _networkManager.CustomMessagingManager.UnregisterNamedMessageHandler(VoluntaryLeaveMessageName);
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
                uint hostLastK2Seq = slot != null ? slot.LastProcessedK2Seq : 0u;
                byte[] tokenPayload = SessionTokenCodec.Encode(new SessionTokenMessage(pid, joinResult.SlotIndex, joinResult.SessionToken, hostLastK2Seq));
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
            if (_hostSession.State == RoomState.Playing || _hostSession.State == RoomState.FinalDuel || _hostSession.State == RoomState.Results)
            {
                PublishHostExpSync(clientId, forceFull: true);
                PublishHostWorldProps(clientId);
            }
        }

        private void HandleHostVoluntaryLeave(ulong senderClientId, FastBufferReader reader)
        {
            if (_bridge == null || _hostSession == null || senderClientId == NetworkManager.ServerClientId)
            {
                return;
            }

            if (!_bridge.TryGetPlayerId(senderClientId, out PlayerId pid))
            {
                return;
            }

            if (ProcessHostVoluntaryLeave(_hostSession, _simulation, pid))
            {
                PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            }
        }

        public static bool ProcessHostVoluntaryLeave(RoomSession session, LanArenaSimulation simulation, PlayerId playerId)
        {
            if (session == null || playerId == PlayerId.Empty || playerId == session.HostPlayerId)
            {
                return false;
            }

            if (!session.HandleVoluntaryLeave(playerId))
            {
                return false;
            }

            if (simulation != null)
            {
                if (session.State == RoomState.Lobby || session.State == RoomState.Countdown || session.State == RoomState.Loading)
                {
                    simulation.PruneCombatantsNotInSession(session);
                }
                else
                {
                    simulation.HandleExpiredSlots(session, new[] { playerId });
                }
            }

            return true;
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

        private void HandleServerTriggerK2(ulong senderClientId, FastBufferReader reader)
        {
            if (_bridge == null || _hostSession == null || !_bridge.TryGetPlayerId(senderClientId, out PlayerId pid))
            {
                return;
            }

            byte[] bytes = ReadAllBytes(reader);
            if (!K2CastCodec.TryDecode(bytes, out K2CastDto dto))
            {
                return;
            }

            PlayerSlot slot = _hostSession.FindSlot(pid);
            if (slot != null && slot.ConnectionState == ConnectionState.Connected)
            {
                _simulation.TriggerK2(slot, dto, _hostSession.State);
                PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            }
        }

        private void HandleServerRequestCardOffer(ulong senderClientId, FastBufferReader reader)
        {
            if (_bridge == null || _hostSession == null || !_bridge.TryGetPlayerId(senderClientId, out PlayerId pid))
            {
                return;
            }

            if (_simulation.Combat.TryGetCombatant(pid, out CombatantState c) &&
                _simulation.Combat.Cards.TryCreateOffer(c, out CardOffer offer, out _))
            {
                SendCardOfferToClient(senderClientId, offer);
            }
        }

        private void HandleServerCardSelect(ulong senderClientId, FastBufferReader reader)
        {
            if (_bridge == null || _hostSession == null || !_bridge.TryGetPlayerId(senderClientId, out PlayerId pid))
            {
                return;
            }

            byte[] bytes = ReadAllBytes(reader);
            if (!CardSyncCodec.TryDecodeSelect(bytes, out CardSelectDto dto))
            {
                return;
            }

            HandleHostCardSelect(pid, senderClientId, dto, isLocalHost: false);
        }

        private void HandleHostCardSelect(PlayerId pid, ulong targetClientId, CardSelectDto dto, bool isLocalHost)
        {
            if (!_simulation.Combat.TryGetCombatant(pid, out CombatantState c))
            {
                return;
            }

            if (dto.IsReroll)
            {
                if (_simulation.Combat.Cards.TryRerollOffer(c, dto.OfferId, out CardOffer rerolled, out string err))
                {
                    if (isLocalHost) ApplyLocalCardOffer(ToSyncedOffer(rerolled));
                    else SendCardOfferToClient(targetClientId, rerolled);
                    PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
                }
                else if (isLocalHost)
                {
                    LastErrorCode = err;
                }

                return;
            }

            CardSelectionResult res = _simulation.Combat.Cards.TrySelectCard(c, dto.OfferId, dto.SelectedIndex, out bool offerClosed);
            if (res.Accepted)
            {
                if (isLocalHost)
                {
                    if (offerClosed) HasActiveLocalCardOffer = false;
                    else if (c.ActiveCardOffer != null) ApplyLocalCardOffer(ToSyncedOffer(c.ActiveCardOffer));
                    LastErrorCode = string.Empty;
                }
                else
                {
                    SendCardOfferToClient(targetClientId, offerClosed ? null : c.ActiveCardOffer);
                }

                PublishHostSnapshot(NetworkDelivery.ReliableSequenced);
            }
            else if (isLocalHost)
            {
                LastErrorCode = res.ErrorCode;
            }
        }

        private void SendCardOfferToClient(ulong clientId, CardOffer offer)
        {
            if (_networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                return;
            }

            byte[] payload = CardSyncCodec.EncodeOffer(offer);
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            _networkManager.CustomMessagingManager.SendNamedMessage(CardOfferMessageName, clientId, writer, NetworkDelivery.ReliableSequenced);
        }

        private void HandleClientCardOffer(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (CardSyncCodec.TryDecodeOffer(bytes, out SyncedCardOfferMessage msg))
            {
                ApplyLocalCardOffer(msg);
            }
        }

        private void ApplyLocalCardOffer(SyncedCardOfferMessage msg)
        {
            ActiveLocalCardOffer = msg;
            HasActiveLocalCardOffer = !msg.IsClosed && msg.OfferId != 0 && msg.Items.Count > 0;
        }

        private void HandleServerDevCommand(ulong senderClientId, FastBufferReader reader)
        {
            // Strict Host-only enforcement: reject every remote Client attempt regardless of payload.
            if (senderClientId != NetworkManager.ServerClientId)
            {
                DevUnauthorizedAttemptsReceived += 1;
                LastErrorCode = GameplayErrorCode.DevCmdUnauthorized.ToCodeString();
                _logger?.Log(Arena.Core.LogLevel.Warning, LastErrorCode, $"Rejected unauthorized DevCommand from client {senderClientId}.");
            }
        }

        private void PublishHostWorldProps(ulong? specificClientId = null)
        {
            if (_simulation == null)
            {
                return;
            }

            SyncedWorldPropsMessage msg = _simulation.BuildWorldPropsSnapshot();
            LatestWorldProps = msg;
            HasWorldProps = true;
            WorldPropsUpdated?.Invoke(msg);
            PublishHostPrivateHearts(specificClientId);

            if (_networkManager == null || _networkManager.CustomMessagingManager == null || !_networkManager.IsListening)
            {
                return;
            }

            if (!specificClientId.HasValue && _networkManager.ConnectedClientsIds.Count <= 1)
            {
                return;
            }

            byte[] payload = WorldPropsSyncCodec.Encode(msg);
            NetworkDelivery delivery = payload.Length > 1150
                ? NetworkDelivery.ReliableFragmentedSequenced
                : NetworkDelivery.ReliableSequenced;
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            if (specificClientId.HasValue)
            {
                _networkManager.CustomMessagingManager.SendNamedMessage(WorldPropsMessageName, specificClientId.Value, writer, delivery);
            }
            else
            {
                _networkManager.CustomMessagingManager.SendNamedMessageToAll(WorldPropsMessageName, writer, delivery);
            }
        }

        private void PublishHostPrivateHearts(ulong? specificClientId = null)
        {
            if (_simulation == null)
            {
                return;
            }

            SyncedPrivateHeartsMessage hostMsg = _simulation.BuildPrivateHeartsForPlayer(LocalPlayerId);
            _localPrivateHearts.Clear();
            for (int i = 0; i < hostMsg.Hearts.Count; i++)
            {
                _localPrivateHearts.Add(hostMsg.Hearts[i]);
            }

            if (_bridge == null || _networkManager == null || _networkManager.CustomMessagingManager == null || !_networkManager.IsListening)
            {
                return;
            }

            if (specificClientId.HasValue)
            {
                if (specificClientId.Value != NetworkManager.ServerClientId)
                {
                    SendPrivateHeartsToClient(specificClientId.Value, forceK2Sync: true);
                }

                return;
            }

            IReadOnlyList<ulong> clientIds = _networkManager.ConnectedClientsIds;
            for (int i = 0; i < clientIds.Count; i++)
            {
                ulong cid = clientIds[i];
                if (cid != NetworkManager.ServerClientId)
                {
                    SendPrivateHeartsToClient(cid, forceK2Sync: false);
                }
            }
        }

        private void SendPrivateHeartsToClient(ulong clientId, bool forceK2Sync)
        {
            if (!_bridge.TryGetPlayerId(clientId, out PlayerId ownerId))
            {
                return;
            }

            SyncedPrivateHeartsMessage msg = _simulation.BuildPrivateHeartsForPlayer(ownerId);
            byte[] payload = PrivateHeartsSyncCodec.Encode(msg);
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            _networkManager.CustomMessagingManager.SendNamedMessage(PrivateHeartsMessageName, clientId, writer, NetworkDelivery.ReliableSequenced);
            SendK2ChainToClient(clientId, ownerId, forceK2Sync);
        }

        private void SendK2ChainToClient(ulong clientId, PlayerId ownerId, bool forceSend)
        {
            SyncedK2ChainMessage preview = _simulation.BuildK2ChainForPlayer(ownerId);
            ulong hash = ComputeK2ChainHash(preview);
            if (!forceSend && _lastSentK2ChainHash.TryGetValue(clientId, out ulong prevHash) && prevHash == hash)
            {
                return;
            }

            _lastSentK2ChainHash[clientId] = hash;
            _hostK2ChainSyncVersion++;
            var versionedMsg = new SyncedK2ChainMessage(preview.OwnerPlayerId, preview.Entries, _hostK2ChainSyncVersion);
            byte[] payload = K2ChainSyncCodec.Encode(versionedMsg);
            NetworkDelivery delivery = payload.Length > 1000
                ? NetworkDelivery.ReliableFragmentedSequenced
                : NetworkDelivery.ReliableSequenced;
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            _networkManager.CustomMessagingManager.SendNamedMessage(K2ChainSyncMessageName, clientId, writer, delivery);
            K2ChainSyncMessagesSent++;
        }

        private static ulong ComputeK2ChainHash(SyncedK2ChainMessage msg)
        {
            const ulong fnvOffset = 14695981039346656037ul;
            const ulong fnvPrime = 1099511628211ul;
            ulong hash = fnvOffset;
            int count = msg?.Entries != null ? msg.Entries.Count : 0;
            hash = (hash ^ (uint)count) * fnvPrime;
            for (int i = 0; i < count; i++)
            {
                SyncedK2ChainEntry e = msg.Entries[i];
                hash = (hash ^ e.EntryId) * fnvPrime;
                hash = (hash ^ (e.IsPlayerChosen ? 1ul : 0ul)) * fnvPrime;
                string id = e.CardId ?? string.Empty;
                for (int c = 0; c < id.Length; c++)
                {
                    hash = (hash ^ id[c]) * fnvPrime;
                }
            }

            return hash;
        }

        private void HandleClientK2ChainSync(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (!K2ChainSyncCodec.TryDecode(bytes, out SyncedK2ChainMessage msg))
            {
                return;
            }

            if (msg.OwnerPlayerId != LocalPlayerId)
            {
                return;
            }

            if (!K2ChainSyncCodec.TryAcceptInOrder(msg, ref _clientLastAcceptedK2ChainVersion))
            {
                return;
            }

            _localSyncedK2Chain.Clear();
            for (int i = 0; i < msg.Entries.Count; i++)
            {
                _localSyncedK2Chain.Add(msg.Entries[i]);
            }
        }

        private void HandleClientPrivateHearts(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (!PrivateHeartsSyncCodec.TryDecode(bytes, out SyncedPrivateHeartsMessage msg))
            {
                return;
            }

            if (msg.OwnerPlayerId != LocalPlayerId)
            {
                return;
            }

            _localPrivateHearts.Clear();
            for (int i = 0; i < msg.Hearts.Count; i++)
            {
                _localPrivateHearts.Add(msg.Hearts[i]);
            }
        }

        private void HandleClientWorldProps(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (WorldPropsSyncCodec.TryDecode(bytes, out SyncedWorldPropsMessage msg))
            {
                LatestWorldProps = msg;
                HasWorldProps = true;
                WorldPropsUpdated?.Invoke(msg);
            }
        }

        private void PublishHostExpSync(ulong? specificClientId = null, bool forceFull = false)
        {
            _simulation.Combat.ExpOrbs.CopyUncollectedOrbs(_localExpOrbs);
            if (_networkManager == null || _networkManager.CustomMessagingManager == null || !_networkManager.IsListening)
            {
                return;
            }

            if (!specificClientId.HasValue && _networkManager.ConnectedClientsIds.Count <= 1)
            {
                return;
            }

            // Use compact delta updates when broadcasting incremental pickups to connected clients.
            if (!forceFull && !specificClientId.HasValue && _sentOrbSnapshot.Count > 0)
            {
                _deltaRemovedBuffer.Clear();
                _deltaAddedBuffer.Clear();
                var currentIds = new HashSet<uint>(_localExpOrbs.Count);
                for (int i = 0; i < _localExpOrbs.Count; i++)
                {
                    ExpOrbRecord orb = _localExpOrbs[i];
                    currentIds.Add(orb.OrbId);
                    if (!_sentOrbSnapshot.ContainsKey(orb.OrbId))
                    {
                        _deltaAddedBuffer.Add(orb);
                    }
                }

                foreach (uint prevId in _sentOrbSnapshot.Keys)
                {
                    if (!currentIds.Contains(prevId))
                    {
                        _deltaRemovedBuffer.Add(prevId);
                    }
                }

                if (_deltaRemovedBuffer.Count == 0 && _deltaAddedBuffer.Count == 0)
                {
                    return;
                }

                byte[] deltaPayload = ExpOrbDeltaCodec.EncodeDelta(_deltaRemovedBuffer, _deltaAddedBuffer);
                if (deltaPayload.Length <= 1150)
                {
                    using var deltaWriter = new FastBufferWriter(deltaPayload.Length + 4, Allocator.Temp);
                    deltaWriter.WriteBytesSafe(deltaPayload);
                    _networkManager.CustomMessagingManager.SendNamedMessageToAll(ExpDeltaMessageName, deltaWriter, NetworkDelivery.ReliableSequenced);
                    RebuildSentOrbSnapshot();
                    return;
                }
            }

            // Full sync uses ReliableFragmentedSequenced to support 4-player (98 orbs / 1376B) and 7-player (164 orbs / 2300B) rooms safely.
            byte[] payload = ExpOrbSyncCodec.Encode(_localExpOrbs);
            using var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp);
            writer.WriteBytesSafe(payload);
            if (specificClientId.HasValue)
            {
                _networkManager.CustomMessagingManager.SendNamedMessage(ExpSyncMessageName, specificClientId.Value, writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
            else
            {
                _networkManager.CustomMessagingManager.SendNamedMessageToAll(ExpSyncMessageName, writer, NetworkDelivery.ReliableFragmentedSequenced);
                RebuildSentOrbSnapshot();
            }
        }

        private void RebuildSentOrbSnapshot()
        {
            _sentOrbSnapshot.Clear();
            for (int i = 0; i < _localExpOrbs.Count; i++)
            {
                _sentOrbSnapshot[_localExpOrbs[i].OrbId] = _localExpOrbs[i];
            }
        }

        private void HandleClientExpSync(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (ExpOrbSyncCodec.TryDecode(bytes, out List<ExpOrbRecord> orbs))
            {
                _localExpOrbs.Clear();
                _localExpOrbs.AddRange(orbs);
                LastFullExpSyncOrbCount = orbs.Count;
            }
        }

        private void HandleClientExpDelta(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (!ExpOrbDeltaCodec.TryDecodeDelta(bytes, out List<uint> removedIds, out List<ExpOrbRecord> addedOrbs))
            {
                return;
            }

            if (removedIds.Count > 0)
            {
                var removedSet = new HashSet<uint>(removedIds);
                _localExpOrbs.RemoveAll(o => removedSet.Contains(o.OrbId));
            }

            if (addedOrbs.Count > 0)
            {
                var existingIds = new HashSet<uint>(_localExpOrbs.Count);
                for (int i = 0; i < _localExpOrbs.Count; i++) existingIds.Add(_localExpOrbs[i].OrbId);
                for (int i = 0; i < addedOrbs.Count; i++)
                {
                    if (!existingIds.Contains(addedOrbs[i].OrbId)) _localExpOrbs.Add(addedOrbs[i]);
                }
            }
        }

        private static SyncedCardOfferMessage ToSyncedOffer(CardOffer offer)
        {
            var items = new List<SyncedCardOfferItem>(offer.Items.Count);
            for (int i = 0; i < offer.Items.Count; i++)
            {
                items.Add(new SyncedCardOfferItem(offer.Items[i].Card.Id, (byte)offer.Items[i].K2Preview, offer.Items[i].AlreadyPicked));
            }

            return new SyncedCardOfferMessage(offer.OfferId, offer.PicksRequired, offer.PicksMade, offer.IsClosed, items);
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
                SyncLocalK2SeqFloor(tokenMsg.LastProcessedK2Seq);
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
            if (!RoomSnapshotCodec.TryDecode(bytes, out RoomSnapshotMessage snapshot, ProtocolVersion, out string decodeError))
            {
                if (decodeError == SessionErrorCode.VersionMismatch.ToCodeString())
                {
                    LastErrorCode = decodeError;
                    LastStatusMessage = "Phiên bản giao thức không khớp (ERR_VERSION_MISMATCH).";
                }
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

        public static string SanitizeDisconnectReason(string rawReason)
        {
            if (string.IsNullOrWhiteSpace(rawReason))
            {
                return string.Empty;
            }

            if (rawReason.IndexOf("TransportClientId", StringComparison.OrdinalIgnoreCase) >= 0 ||
                rawReason.IndexOf("Disconnected Event", StringComparison.OrdinalIgnoreCase) >= 0 ||
                rawReason.IndexOf('[') >= 0)
            {
                return string.Empty;
            }

            return rawReason.Trim();
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (_networkManager != null && clientId == _networkManager.LocalClientId)
            {
                _isConnectingAttempt = false;
                _connectAttemptElapsed = 0.0;
                bool wasReconnecting = _reconnectController.IsReconnecting;
                _reconnectController.MarkConnected();
                LastErrorCode = string.Empty;
                LastStatusMessage = wasReconnecting
                    ? "Đã nối lại trận đấu thành công"
                    : $"Đã kết nối {_lastEndpoint.IpAddress}:{_lastEndpoint.Port}";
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

            string cleanReason = SanitizeDisconnectReason(_networkManager.DisconnectReason);

            if (!_isManualDisconnect && string.IsNullOrEmpty(_reconnectController.SavedReconnectToken))
            {
                _reconnectController.Cancel();
                CleanupNetworkForRestart();
                Role = LanRuntimeRole.None;
                LastErrorCode = string.IsNullOrEmpty(cleanReason) ? ErrorConnectFailed : cleanReason;
                LastStatusMessage = $"Kết nối thất bại ({_lastEndpoint.IpAddress}:{_lastEndpoint.Port}): {LastErrorCode}";
                return;
            }

            if (_isManualDisconnect || LanClientReconnectController.IsTerminalReason(cleanReason))
            {
                _reconnectController.Cancel();
                LastErrorCode = _isManualDisconnect ? string.Empty : cleanReason;
                LastStatusMessage = _isManualDisconnect
                    ? "Đã rời phòng"
                    : string.IsNullOrEmpty(cleanReason) ? "Đã ngắt kết nối" : $"Ngắt kết nối: {cleanReason}";
                return;
            }

            _reconnectController.BeginReconnect();
            LastErrorCode = string.Empty;
            LastStatusMessage = "Mất kết nối tạm — đang tự nối lại...";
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
