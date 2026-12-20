using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Gameplay;
using Arena.Session;

namespace Arena.Networking
{
    public readonly struct HostAvatarPose
    {
        public PlayerId PlayerId { get; }
        public int SlotIndex { get; }
        public string DisplayName { get; }
        public string CharacterId { get; }
        public float PosX { get; }
        public float PosZ { get; }
        public float AimX { get; }
        public float AimZ { get; }
        public float CurrentHp { get; }
        public float MaxHp { get; }
        public byte LifeState { get; }
        public bool IsInvulnerable { get; }
        public bool IsStealthed { get; }

        public HostAvatarPose(
            PlayerId playerId,
            int slotIndex,
            string displayName,
            string characterId,
            float posX,
            float posZ,
            float aimX,
            float aimZ,
            float currentHp,
            float maxHp,
            byte lifeState,
            bool isInvulnerable,
            bool isStealthed = false)
        {
            PlayerId = playerId;
            SlotIndex = slotIndex;
            DisplayName = displayName ?? string.Empty;
            CharacterId = characterId ?? CharacterCatalog.DefaultCharacterId;
            PosX = posX;
            PosZ = posZ;
            AimX = aimX;
            AimZ = aimZ;
            CurrentHp = currentHp;
            MaxHp = maxHp;
            LifeState = lifeState;
            IsInvulnerable = isInvulnerable;
            IsStealthed = isStealthed;
        }
    }

    public sealed class LanArenaSimulation
    {
        private readonly GameConfig _config;
        private readonly ArenaMap _map;
        private readonly GameClock _clock;
        private readonly IGameLogger _logger;
        private readonly CombatSystem _combat;
        private readonly List<SyncedSlotState> _snapshotSlotsBuffer = new List<SyncedSlotState>(7);
        private readonly List<SyncedProjectileState> _snapshotProjectilesBuffer = new List<SyncedProjectileState>(64);

        public ArenaMap Map => _map;
        public CombatSystem Combat => _combat;
        public int ActiveAvatarCount => _combat.CombatantCount;

        public LanArenaSimulation(GameConfig config, GameClock clock = null, GameRandom random = null, IGameLogger logger = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger ?? new InMemoryGameLogger();
            _clock = clock ?? new GameClock(_logger);
            _map = ArenaMap.CreateDefault(_config);
            _combat = new CombatSystem(_config, _map, _clock, random ?? new GameRandom(1L), _logger);
        }

        public void EnsureAvatar(PlayerId playerId, int slotIndex, string displayName = "", string characterId = CharacterCatalog.DefaultCharacterId, RoomState roomState = RoomState.Lobby)
        {
            _combat.AddOrUpdateCombatant(playerId, slotIndex, displayName, characterId, roomState);
        }

        public bool SetCharacter(PlayerId playerId, string characterId, RoomState roomState)
        {
            return _combat.SetCharacterInLobby(playerId, characterId, roomState);
        }

        public void ResetForMatch(bool spawnExpOrbs = false, int participantCount = 0)
        {
            _combat.ResetAllForNewMatch(spawnExpOrbs, participantCount);
        }

        public void RemoveAvatar(PlayerId playerId)
        {
            _combat.RemoveCombatant(playerId);
        }

        public void Clear()
        {
            _combat.Clear();
            _snapshotSlotsBuffer.Clear();
            _snapshotProjectilesBuffer.Clear();
        }

        public GuardResult ApplyMovementCommand(PlayerSlot slot, CharacterCommandDto command, RoomState roomState = RoomState.Lobby)
        {
            if (slot == null)
            {
                return GuardResult.Reject(CommandSequenceGuard.ErrorOutOfOrder);
            }

            GuardResult guard = CommandSequenceGuard.TryAcceptMovementCommand(slot, command.Seq);
            if (!guard.Accepted)
            {
                return guard;
            }

            EnsureAvatar(slot.PlayerId, slot.SlotIndex, slot.DisplayName, slot.CharacterId, roomState);
            _combat.ApplyCommand(
                slot.PlayerId,
                command.MoveX,
                command.MoveY,
                command.AimX,
                command.AimY,
                command.AimTap,
                roomState,
                command.PressK1
            );
            return GuardResult.Ok();
        }

        public K2CastResult TriggerK2(PlayerSlot slot, K2CastDto dto, RoomState roomState)
        {
            if (slot == null)
            {
                return K2CastResult.Reject(dto.K2CommandSeq, GameplayErrorCode.ActionForbiddenInState);
            }

            return _combat.TriggerK2(slot, slot.PlayerId, dto.K2CommandSeq, dto.AimX, dto.AimY, roomState, dto.TargetDistanceRatio);
        }

        public int PruneCombatantsNotInSession(RoomSession session)
        {
            if (session == null || session.State == RoomState.Results)
            {
                return 0;
            }

            var toRemove = new List<PlayerId>();
            IReadOnlyList<PlayerId> keys = _combat.CombatantKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (session.FindSlot(keys[i]) == null)
                {
                    toRemove.Add(keys[i]);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                _combat.RemoveCombatant(toRemove[i]);
            }

            return toRemove.Count;
        }

        public void PrepareMatchStart(RoomSession session, bool spawnExpOrbs = true)
        {
            if (session == null)
            {
                return;
            }

            PruneCombatantsNotInSession(session);
            ResetForMatch(spawnExpOrbs, session.Slots.Count);
        }

        public EndOfTickOutcome HandleExpiredSlots(RoomSession session, IReadOnlyList<PlayerId> expiredPlayers)
        {
            if (session == null || expiredPlayers == null || expiredPlayers.Count == 0)
            {
                return default;
            }

            if (_combat.IsMatchLocked || (session.State != RoomState.Playing && session.State != RoomState.FinalDuel))
            {
                return default;
            }

            bool anyEliminated = false;
            for (int i = 0; i < expiredPlayers.Count; i++)
            {
                if (_combat.ForceEliminateDisconnectedPlayer(expiredPlayers[i]))
                {
                    anyEliminated = true;
                }
            }

            if (!anyEliminated)
            {
                return default;
            }

            EndOfTickOutcome outcome = _combat.EvaluateEndOfTick(session.State);
            if (outcome.MatchEnded)
            {
                session.TransitionToResults(session.HostPlayerId);
            }
            else if (outcome.NextRoomState == RoomState.FinalDuel && session.State == RoomState.Playing)
            {
                session.TransitionToFinalDuel(session.HostPlayerId);
            }

            return outcome;
        }

        public void Step(float deltaSeconds)
        {
            _combat.Step(deltaSeconds);
        }

        public int DrainVisualEvents(List<CombatVisualEvent> target)
        {
            return _combat.DrainVisualEvents(target);
        }

        public List<CombatVisualEvent> DrainVisualEvents()
        {
            return _combat.DrainVisualEvents();
        }

        public bool TryGetPosition(PlayerId playerId, out float posX, out float posZ)
        {
            if (_combat.TryGetCombatant(playerId, out CombatantState state))
            {
                posX = state.PosX;
                posZ = state.PosZ;
                return true;
            }

            posX = 0f;
            posZ = 0f;
            return false;
        }

        public bool TryGetAvatarPose(PlayerId playerId, out HostAvatarPose pose)
        {
            if (_combat.TryGetCombatant(playerId, out CombatantState c))
            {
                double now = _clock.ElapsedSeconds;
                pose = new HostAvatarPose(
                    c.PlayerId,
                    c.SlotIndex,
                    c.DisplayName,
                    c.CharacterId,
                    c.PosX,
                    c.PosZ,
                    c.AimX,
                    c.AimZ,
                    c.CurrentHp,
                    c.MaxHp,
                    (byte)c.LifeState,
                    c.IsInvulnerable(now),
                    c.Status.IsStealthed
                );
                return true;
            }

            pose = default;
            return false;
        }

        public int CopyAvatarPoses(RoomSession session, List<HostAvatarPose> target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            target.Clear();
            if (session == null)
            {
                return 0;
            }

            double now = _clock.ElapsedSeconds;
            for (int i = 0; i < session.Slots.Count; i++)
            {
                PlayerSlot slot = session.Slots[i];
                if (!_combat.TryGetCombatant(slot.PlayerId, out CombatantState c))
                {
                    continue;
                }

                target.Add(new HostAvatarPose(
                    c.PlayerId,
                    c.SlotIndex,
                    c.DisplayName,
                    c.CharacterId,
                    c.PosX,
                    c.PosZ,
                    c.AimX,
                    c.AimZ,
                    c.CurrentHp,
                    c.MaxHp,
                    (byte)c.LifeState,
                    c.IsInvulnerable(now),
                    c.Status.IsStealthed
                ));
            }

            return target.Count;
        }

        public int CopyAvatarPoses(List<HostAvatarPose> target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            target.Clear();
            double now = _clock.ElapsedSeconds;
            IReadOnlyList<PlayerId> keys = _combat.CombatantKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (!_combat.TryGetCombatant(keys[i], out CombatantState c))
                {
                    continue;
                }

                target.Add(new HostAvatarPose(
                    c.PlayerId,
                    c.SlotIndex,
                    c.DisplayName,
                    c.CharacterId,
                    c.PosX,
                    c.PosZ,
                    c.AimX,
                    c.AimZ,
                    c.CurrentHp,
                    c.MaxHp,
                    (byte)c.LifeState,
                    c.IsInvulnerable(now),
                    c.Status.IsStealthed
                ));
            }

            return target.Count;
        }

        public RoomSnapshotMessage BuildSnapshot(RoomSession session)
        {
            if (session.State == RoomState.Lobby || session.State == RoomState.Countdown || session.State == RoomState.Loading)
            {
                PruneCombatantsNotInSession(session);
            }

            _snapshotSlotsBuffer.Clear();
            double now = _clock.ElapsedSeconds;
            for (int i = 0; i < session.Slots.Count; i++)
            {
                PlayerSlot slot = session.Slots[i];
                CombatantState c = _combat.AddOrUpdateCombatant(slot.PlayerId, slot.SlotIndex, slot.DisplayName, slot.CharacterId, session.State);
                _snapshotSlotsBuffer.Add(new SyncedSlotState(
                    slot.SlotIndex,
                    slot.PlayerId,
                    slot.DisplayName,
                    slot.ConnectionState,
                    slot.IsHost,
                    slot.IsBot,
                    c.PosX,
                    c.PosZ,
                    c.CharacterId,
                    slot.IsReady,
                    c.AimX,
                    c.AimZ,
                    c.CurrentHp,
                    c.MaxHp,
                    (byte)c.LifeState,
                    c.IsInvulnerable(now),
                    c.Kills,
                    c.TotalPlayerDamageDealt,
                    c.Level,
                    c.CurrentExp,
                    _config.CalculateExpRequiredForNextLevel(c.Level),
                    c.PendingUpgradeCount,
                    c.K1CooldownRemaining,
                    c.K2Chain.CooldownRemaining,
                    c.K2Chain.Entries.Count,
                    (byte)c.K2Chain.DominantElement,
                    c.Status.ShieldAmount,
                    c.Status.IsStealthed,
                    c.RerollCharges,
                    c.HeartsCollected,
                    c.AltarProgressSeconds,
                    c.UsedAltarRevive,
                    c.Stats.Get(StatId.AreaSize)
                ));
            }

            _snapshotProjectilesBuffer.Clear();
            IReadOnlyList<ActiveProjectile> activeProjectiles = _combat.ActiveProjectiles;
            for (int i = 0; i < activeProjectiles.Count; i++)
            {
                ActiveProjectile p = activeProjectiles[i];
                _snapshotProjectilesBuffer.Add(new SyncedProjectileState(
                    p.Id,
                    p.OwnerSlot,
                    CombatSystem.EncodeProjectileVisualKind(p),
                    p.X,
                    p.Z,
                    p.DirX,
                    p.DirZ,
                    p.Radius
                ));
            }

            return new RoomSnapshotMessage(
                session.RoomId,
                session.RoomName,
                session.State,
                session.MaxPlayers,
                session.ProtocolVersion,
                _snapshotSlotsBuffer,
                _snapshotProjectilesBuffer,
                session.CountdownRemainingSeconds
            );
        }
        public SyncedWorldPropsMessage BuildWorldPropsSnapshot()
        {
            SyncedBossState boss = _combat.Boss.HasSpawned && _combat.Boss.State != null
                ? new SyncedBossState(
                    true,
                    _combat.Boss.IsAlive,
                    _combat.Boss.State.PosX,
                    _combat.Boss.State.PosZ,
                    _combat.Boss.State.CurrentHp,
                    _combat.Boss.State.MaxHp)
                : default;

            var altars = new List<SyncedAltarState>(_combat.Revival.Altars.Count);
            for (int i = 0; i < _combat.Revival.Altars.Count; i++)
            {
                AltarRecord a = _combat.Revival.Altars[i];
                altars.Add(new SyncedAltarState(a.AltarId, a.PosX, a.PosZ, a.Radius, a.IsActive));
            }

            return new SyncedWorldPropsMessage(
                _combat.Revival.RevivesLocked,
                boss,
                Array.Empty<SyncedHeartState>(),
                altars,
                _combat.LastRankings
            );
        }

        public SyncedPrivateHeartsMessage BuildPrivateHeartsForPlayer(PlayerId playerId)
        {
            var ownedRecords = new List<HeartPickupRecord>(_config.HeartsRequired);
            _combat.Revival.CopyPrivateHeartsForOwner(playerId, ownedRecords);
            var synced = new List<SyncedHeartState>(ownedRecords.Count);
            for (int i = 0; i < ownedRecords.Count; i++)
            {
                HeartPickupRecord h = ownedRecords[i];
                synced.Add(new SyncedHeartState(h.HeartId, h.PosX, h.PosZ, h.IsCollected));
            }

            int collected = _combat.TryGetCombatant(playerId, out CombatantState c) ? c.HeartsCollected : 0;
            return new SyncedPrivateHeartsMessage(playerId, collected, _config.HeartsRequired, synced);
        }

        public SyncedK2ChainMessage BuildK2ChainForPlayer(PlayerId playerId, uint syncVersion = 0u)
        {
            if (!_combat.TryGetCombatant(playerId, out CombatantState c) || c.K2Chain == null)
            {
                return new SyncedK2ChainMessage(playerId, Array.Empty<SyncedK2ChainEntry>(), syncVersion);
            }

            IReadOnlyList<K2ChainEntry> src = c.K2Chain.Entries;
            var entries = new List<SyncedK2ChainEntry>(src.Count);
            for (int i = 0; i < src.Count; i++)
            {
                K2ChainEntry e = src[i];
                entries.Add(new SyncedK2ChainEntry(e.EntryId, e.Card.Id, e.IsPlayerChosen));
            }

            return new SyncedK2ChainMessage(playerId, entries, syncVersion);
        }

        public void TickBots(RoomSession session, float dt)
        {
            if (session != null)
            {
                _combat.TickBots(session.Slots, session.State, dt);
            }
        }
    }
}
