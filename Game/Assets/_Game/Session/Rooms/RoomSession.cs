using System;
using System.Collections.Generic;
using System.Linq;
using Arena.Core;

namespace Arena.Session
{
    public readonly struct JoinRequest
    {
        public PlayerId PlayerId { get; }
        public string DisplayName { get; }
        public string ClientVersion { get; }
        public string PasswordSha256 { get; }
        public string ReconnectToken { get; }

        public JoinRequest(
            PlayerId playerId,
            string displayName,
            string clientVersion,
            string passwordSha256,
            string reconnectToken = "")
        {
            PlayerId = playerId;
            DisplayName = displayName ?? string.Empty;
            ClientVersion = clientVersion ?? string.Empty;
            PasswordSha256 = passwordSha256 ?? string.Empty;
            ReconnectToken = reconnectToken ?? string.Empty;
        }
    }

    public readonly struct JoinResult
    {
        public bool Approved { get; }
        public int SlotIndex { get; }
        public bool IsReconnect { get; }
        public string SessionToken { get; }
        public string ErrorCode { get; }
        public string Message { get; }

        private JoinResult(bool approved, int slotIndex, bool isReconnect, string sessionToken, string errorCode, string message)
        {
            Approved = approved;
            SlotIndex = slotIndex;
            IsReconnect = isReconnect;
            SessionToken = sessionToken ?? string.Empty;
            ErrorCode = errorCode;
            Message = message;
        }

        public static JoinResult Approve(int slotIndex, bool isReconnect, string sessionToken) =>
            new JoinResult(true, slotIndex, isReconnect, sessionToken, string.Empty, string.Empty);

        public static JoinResult Reject(SessionErrorCode code, string message) =>
            new JoinResult(false, -1, false, string.Empty, code.ToCodeString(), message ?? string.Empty);
    }

    public sealed class RoomSession
    {
        private const int MaxRoomNameLength = 32;

        private readonly List<PlayerSlot> _slots = new List<PlayerSlot>();
        private readonly GameConfig _config;
        private readonly GameClock _clock;
        private readonly MatchStateMachine _stateMachine;
        private readonly string _passwordHash;

        public string RoomId { get; }
        public string RoomName { get; }
        public string ProtocolVersion { get; }
        public int MaxPlayers { get; }
        public bool HasPassword => !string.IsNullOrEmpty(_passwordHash);
        public bool AutoFillEmptySlots { get; private set; }
        public PlayerId HostPlayerId { get; }
        public MatchId ActiveMatchId { get; private set; }
        public RoomState State => _stateMachine.CurrentState;
        public float CountdownRemainingSeconds =>
            State == RoomState.Countdown
                ? (float)Math.Max(0.0, _config.CountdownSeconds - _stateMachine.PhaseElapsedSeconds)
                : 0f;
        public IReadOnlyList<PlayerSlot> Slots => _slots;

        public event Action<RoomState> StateChanged;
        public event Action<PlayerId> DisconnectWarningRaised;
        public event Action<PlayerId> SlotExpired;

        private RoomSession(
            string roomId,
            string roomName,
            int maxPlayers,
            string passwordHash,
            string protocolVersion,
            PlayerId hostPlayerId,
            string hostName,
            GameConfig config,
            GameClock clock)
        {
            RoomId = roomId;
            RoomName = roomName;
            MaxPlayers = maxPlayers;
            _passwordHash = passwordHash;
            ProtocolVersion = protocolVersion;
            HostPlayerId = hostPlayerId;
            _config = config;
            _clock = clock;
            _stateMachine = new MatchStateMachine(clock, config, RoomState.Lobby);
            _slots.Add(new PlayerSlot(hostPlayerId, hostName, 0, isHost: true, isBot: false));
        }

        public static RoomSession CreateHostRoom(
            PlayerId hostPlayerId,
            string hostName,
            string roomName,
            int maxPlayers,
            string passwordPlain,
            string protocolVersion,
            GameConfig config,
            GameClock clock)
        {
            GameConfigValidator.Validate(config);
            if (clock == null)
            {
                throw new ArgumentNullException(nameof(clock));
            }

            string trimmedName = (roomName ?? string.Empty).Trim();
            if (trimmedName.Length < 1 || trimmedName.Length > MaxRoomNameLength)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, $"RoomName length must be between 1 and {MaxRoomNameLength}.");
            }

            if (maxPlayers < config.MinRoomPlayers || maxPlayers > config.MaxRoomPlayers)
            {
                throw new CoreException(
                    CoreErrorCode.InvalidConfig,
                    $"MaxPlayers ({maxPlayers}) must be within [{config.MinRoomPlayers}, {config.MaxRoomPlayers}]."
                );
            }

            if (string.IsNullOrWhiteSpace(protocolVersion))
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "ProtocolVersion cannot be empty.");
            }

            string roomId = Guid.NewGuid().ToString("N");
            string passwordHash = PasswordHasher.ComputeHash(roomId, passwordPlain);
            return new RoomSession(roomId, trimmedName, maxPlayers, passwordHash, protocolVersion.Trim(), hostPlayerId, hostName, config, clock);
        }

        public JoinResult EvaluateJoin(JoinRequest request)
        {
            if (State == RoomState.Offline)
            {
                return JoinResult.Reject(SessionErrorCode.HostDisconnected, "Room is closed.");
            }

            if (!string.Equals(request.ClientVersion, ProtocolVersion, StringComparison.Ordinal))
            {
                return JoinResult.Reject(
                    SessionErrorCode.VersionMismatch,
                    $"Version mismatch: client '{request.ClientVersion}' vs host '{ProtocolVersion}'."
                );
            }

            if (HasPassword && !PasswordHasher.FixedTimeEquals(_passwordHash, request.PasswordSha256))
            {
                return JoinResult.Reject(SessionErrorCode.PasswordInvalid, "Invalid room password.");
            }

            PlayerSlot existing = FindSlot(request.PlayerId);
            if (existing != null)
            {
                if (existing.ConnectionState == ConnectionState.Connected)
                {
                    return JoinResult.Reject(
                        SessionErrorCode.DuplicateConnection,
                        "Player is already connected; duplicate join request rejected."
                    );
                }

                if (existing.ConnectionState == ConnectionState.Disconnected)
                {
                    return JoinResult.Reject(SessionErrorCode.SessionExpired, "Session has already expired.");
                }

                if (_clock.ElapsedSeconds > existing.ReconnectDeadlineSeconds)
                {
                    existing.ConnectionState = ConnectionState.Disconnected;
                    return JoinResult.Reject(SessionErrorCode.SessionExpired, "Reconnect window expired.");
                }

                if (string.IsNullOrEmpty(request.ReconnectToken) ||
                    !PasswordHasher.FixedTimeEquals(existing.ReconnectToken, request.ReconnectToken))
                {
                    return JoinResult.Reject(
                        SessionErrorCode.ReconnectTokenInvalid,
                        "Invalid or missing reconnect token."
                    );
                }

                existing.ConnectionState = ConnectionState.Connected;
                existing.DisconnectWarningRaised = false;
                return JoinResult.Approve(existing.SlotIndex, isReconnect: true, existing.ReconnectToken);
            }

            if (State != RoomState.Lobby)
            {
                return JoinResult.Reject(SessionErrorCode.MatchInProgress, "Cannot join as a new player while match is in progress.");
            }

            if (_slots.Count >= MaxPlayers)
            {
                return JoinResult.Reject(SessionErrorCode.RoomFull, $"Room is full ({_slots.Count}/{MaxPlayers}).");
            }

            int nextIndex = AllocateNextSlotIndex();
            var slot = new PlayerSlot(request.PlayerId, request.DisplayName, nextIndex, isHost: false, isBot: false);
            _slots.Add(slot);
            return JoinResult.Approve(slot.SlotIndex, isReconnect: false, slot.ReconnectToken);
        }

        public PlayerSlot FindSlot(PlayerId playerId)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].PlayerId == playerId)
                {
                    return _slots[i];
                }
            }

            return null;
        }

        public SessionResult SetCharacter(PlayerId playerId, string characterId)
        {
            if (State != RoomState.Lobby)
            {
                return SessionResult.Fail(SessionErrorCode.InvalidStateTransition, "Character can only be changed in Lobby.");
            }

            PlayerSlot slot = FindSlot(playerId);
            if (slot == null)
            {
                return SessionResult.Fail(SessionErrorCode.SlotNotFound, "Player slot not found.");
            }

            if (string.IsNullOrWhiteSpace(characterId))
            {
                return SessionResult.Fail(SessionErrorCode.InvalidRoomConfig, "CharacterId cannot be empty.");
            }

            slot.CharacterId = characterId.Trim();
            return SessionResult.Ok();
        }

        public SessionResult SetReady(PlayerId playerId, bool isReady)
        {
            if (State != RoomState.Lobby)
            {
                return SessionResult.Fail(SessionErrorCode.InvalidStateTransition, "Ready state can only be changed in Lobby.");
            }

            PlayerSlot slot = FindSlot(playerId);
            if (slot == null)
            {
                return SessionResult.Fail(SessionErrorCode.SlotNotFound, "Player slot not found.");
            }

            slot.IsReady = slot.IsHost || slot.IsBot || isReady;
            return SessionResult.Ok();
        }

        public SessionResult ConfigureBots(PlayerId requesterId, int manualBotCount, bool autoFillEmptySlots)
        {
            if (requesterId != HostPlayerId)
            {
                return SessionResult.Fail(SessionErrorCode.UnauthorizedAction, "Only host can configure bots.");
            }

            if (State != RoomState.Lobby)
            {
                return SessionResult.Fail(SessionErrorCode.InvalidStateTransition, "Bots can only be configured in Lobby.");
            }

            if (manualBotCount < 0)
            {
                return SessionResult.Fail(SessionErrorCode.InvalidRoomConfig, "Bot count cannot be negative.");
            }

            int humanCount = _slots.Count(s => !s.IsBot);
            if (humanCount + manualBotCount > MaxPlayers)
            {
                return SessionResult.Fail(
                    SessionErrorCode.BotSlotOverflow,
                    $"Bots ({manualBotCount}) exceed available slots ({MaxPlayers - humanCount})."
                );
            }

            AutoFillEmptySlots = autoFillEmptySlots;
            SyncBotSlots(manualBotCount);
            return SessionResult.Ok();
        }

        public SessionResult KickPlayer(PlayerId requesterId, PlayerId targetPlayerId)
        {
            if (requesterId != HostPlayerId)
            {
                return SessionResult.Fail(SessionErrorCode.UnauthorizedAction, "Only host can kick players.");
            }

            if (State != RoomState.Lobby)
            {
                return SessionResult.Fail(SessionErrorCode.InvalidStateTransition, "Players can only be kicked in Lobby.");
            }

            if (targetPlayerId == HostPlayerId)
            {
                return SessionResult.Fail(SessionErrorCode.UnauthorizedAction, "Host cannot kick self.");
            }

            int removed = _slots.RemoveAll(s => s.PlayerId == targetPlayerId);
            return removed > 0
                ? SessionResult.Ok()
                : SessionResult.Fail(SessionErrorCode.SlotNotFound, "Target player not found.");
        }

        public SessionResult TryStartMatch(PlayerId requesterId)
        {
            if (requesterId != HostPlayerId)
            {
                return SessionResult.Fail(SessionErrorCode.UnauthorizedAction, "Only host can start the match.");
            }

            if (State != RoomState.Lobby)
            {
                return SessionResult.Fail(SessionErrorCode.InvalidStateTransition, "Match can only start from Lobby.");
            }

            if (AutoFillEmptySlots && _slots.Count < MaxPlayers)
            {
                int currentBots = _slots.Count(s => s.IsBot);
                int missing = MaxPlayers - _slots.Count;
                SyncBotSlots(currentBots + missing);
            }

            if (_slots.Count < _config.MinRoomPlayers)
            {
                return SessionResult.Fail(
                    SessionErrorCode.NotEnoughPlayers,
                    $"Need at least {_config.MinRoomPlayers} participants (have {_slots.Count})."
                );
            }

            bool allHumansReady = _slots.Where(s => !s.IsBot && !s.IsHost).All(s => s.IsReady);
            if (!allHumansReady)
            {
                return SessionResult.Fail(SessionErrorCode.ClientNotReady, "All human clients must be ready before starting.");
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].HasLoadedScene = _slots[i].IsBot;
            }

            ActiveMatchId = MatchId.NewId();
            return TransitionInternal(RoomState.Countdown);
        }

        public SessionResult ReportLoadingCompleted(PlayerId playerId)
        {
            if (State != RoomState.Loading)
            {
                return SessionResult.Fail(SessionErrorCode.InvalidStateTransition, "Not currently in Loading state.");
            }

            PlayerSlot slot = FindSlot(playerId);
            if (slot == null)
            {
                return SessionResult.Fail(SessionErrorCode.SlotNotFound, "Player slot not found.");
            }

            slot.HasLoadedScene = true;
            return SessionResult.Ok();
        }

        public bool HandleVoluntaryLeave(PlayerId playerId)
        {
            if (playerId == HostPlayerId)
            {
                CloseRoom();
                return true;
            }

            PlayerSlot slot = FindSlot(playerId);
            if (slot == null || slot.IsBot || slot.ConnectionState == ConnectionState.Disconnected)
            {
                return false;
            }

            if (State == RoomState.Lobby || State == RoomState.Countdown || State == RoomState.Loading)
            {
                _slots.Remove(slot);
                if ((State == RoomState.Countdown || State == RoomState.Loading) && _slots.Count < _config.MinRoomPlayers)
                {
                    TransitionInternal(RoomState.Lobby);
                    for (int i = 0; i < _slots.Count; i++)
                    {
                        _slots[i].HasLoadedScene = false;
                    }
                }
                return true;
            }

            slot.ConnectionState = ConnectionState.Disconnected;
            slot.ReconnectDeadlineSeconds = 0.0;
            SlotExpired?.Invoke(slot.PlayerId);
            return true;
        }

        public void HandleClientDisconnected(PlayerId playerId)
        {
            if (playerId == HostPlayerId)
            {
                CloseRoom();
                return;
            }

            PlayerSlot slot = FindSlot(playerId);
            if (slot == null || slot.IsBot || slot.ConnectionState == ConnectionState.Disconnected)
            {
                return;
            }

            if (State == RoomState.Lobby)
            {
                _slots.Remove(slot);
                return;
            }

            if (State == RoomState.Countdown || State == RoomState.Loading || State == RoomState.Playing || State == RoomState.FinalDuel)
            {
                slot.ConnectionState = ConnectionState.ReconnectingBot;
                slot.DisconnectedAtSeconds = _clock.ElapsedSeconds;
                slot.DisconnectWarningRaised = false;
                slot.ReconnectDeadlineSeconds = _clock.ElapsedSeconds + _config.ReconnectHoldSeconds;
            }
        }

        public IReadOnlyList<PlayerId> Tick(float deltaTime)
        {
            var expired = new List<PlayerId>();
            if (State == RoomState.Offline)
            {
                return expired;
            }

            _clock.Advance(deltaTime);

            if (State == RoomState.Countdown && _stateMachine.IsCountdownExpired)
            {
                TransitionInternal(RoomState.Loading);
            }
            else if (State == RoomState.Loading)
            {
                bool allLoaded = _slots.Where(s => s.ConnectionState == ConnectionState.Connected).All(s => s.HasLoadedScene);
                if (allLoaded || _stateMachine.IsLoadingTimedOut)
                {
                    TransitionInternal(RoomState.Playing);
                }
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                PlayerSlot slot = _slots[i];
                if (slot.ConnectionState != ConnectionState.ReconnectingBot)
                {
                    continue;
                }

                double silentDuration = _clock.ElapsedSeconds - slot.DisconnectedAtSeconds;
                if (!slot.DisconnectWarningRaised && silentDuration >= ReconnectPolicy.DisconnectWarningSeconds)
                {
                    slot.DisconnectWarningRaised = true;
                    DisconnectWarningRaised?.Invoke(slot.PlayerId);
                }

                if (_clock.ElapsedSeconds >= slot.ReconnectDeadlineSeconds)
                {
                    slot.ConnectionState = ConnectionState.Disconnected;
                    expired.Add(slot.PlayerId);
                    SlotExpired?.Invoke(slot.PlayerId);
                }
            }

            return expired;
        }

        public SessionResult TransitionToFinalDuel(PlayerId requesterId)
        {
            if (requesterId != HostPlayerId)
            {
                return SessionResult.Fail(SessionErrorCode.UnauthorizedAction, "Only host can transition state.");
            }

            return TransitionInternal(RoomState.FinalDuel);
        }

        public SessionResult TransitionToResults(PlayerId requesterId)
        {
            if (requesterId != HostPlayerId)
            {
                return SessionResult.Fail(SessionErrorCode.UnauthorizedAction, "Only host can transition state.");
            }

            return TransitionInternal(RoomState.Results);
        }

        public SessionResult ReturnToLobby(PlayerId requesterId)
        {
            if (requesterId != HostPlayerId)
            {
                return SessionResult.Fail(SessionErrorCode.UnauthorizedAction, "Only host can return room to Lobby.");
            }

            SessionResult result = TransitionInternal(RoomState.Lobby);
            if (!result.Success)
            {
                return result;
            }

            _slots.RemoveAll(s => s.ConnectionState == ConnectionState.Disconnected);
            for (int i = 0; i < _slots.Count; i++)
            {
                PlayerSlot slot = _slots[i];
                slot.IsReady = slot.IsHost || slot.IsBot;
                slot.HasLoadedScene = false;
                slot.DisconnectWarningRaised = false;
            }

            return SessionResult.Ok();
        }

        public void CloseRoom()
        {
            _slots.Clear();
            _stateMachine.TryTransition(RoomState.Offline);
            StateChanged?.Invoke(RoomState.Offline);
            StateChanged = null;
            DisconnectWarningRaised = null;
            SlotExpired = null;
        }

        private SessionResult TransitionInternal(RoomState nextState)
        {
            SessionResult res = _stateMachine.TryTransition(nextState);
            if (res.Success)
            {
                StateChanged?.Invoke(nextState);
            }

            return res;
        }

        private void SyncBotSlots(int targetBotCount)
        {
            List<PlayerSlot> bots = _slots.Where(s => s.IsBot).ToList();
            while (bots.Count > targetBotCount)
            {
                PlayerSlot last = bots[bots.Count - 1];
                bots.RemoveAt(bots.Count - 1);
                _slots.Remove(last);
            }

            int botNumber = bots.Count + 1;
            while (bots.Count < targetBotCount)
            {
                int slotIndex = AllocateNextSlotIndex();
                var botSlot = new PlayerSlot(PlayerId.NewId(), $"Bot {botNumber}", slotIndex, isHost: false, isBot: true);
                bots.Add(botSlot);
                _slots.Add(botSlot);
                botNumber += 1;
            }
        }

        private int AllocateNextSlotIndex()
        {
            var used = new HashSet<int>();
            for (int i = 0; i < _slots.Count; i++)
            {
                used.Add(_slots[i].SlotIndex);
            }

            for (int candidate = 0; candidate < MaxPlayers; candidate++)
            {
                if (!used.Contains(candidate))
                {
                    return candidate;
                }
            }

            return _slots.Count;
        }
    }
}
