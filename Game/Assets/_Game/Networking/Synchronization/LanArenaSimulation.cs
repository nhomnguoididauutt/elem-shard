using System;
using System.Collections.Generic;
using Arena.Core;
using Arena.Session;

namespace Arena.Networking
{
    public struct PlayerTransformState
    {
        public float PosX;
        public float PosZ;
        public float MoveX;
        public float MoveZ;
    }

    public sealed class LanArenaSimulation
    {
        public const float DefaultMoveSpeed = 6.0f;

        private readonly GameConfig _config;
        private readonly float _halfWidth;
        private readonly float _halfHeight;
        private readonly Dictionary<PlayerId, PlayerTransformState> _positions = new Dictionary<PlayerId, PlayerTransformState>();

        public int ActiveAvatarCount => _positions.Count;

        public LanArenaSimulation(GameConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _halfWidth = (_config.ArenaWidth * 0.5f) - 1.0f;
            _halfHeight = (_config.ArenaHeight * 0.5f) - 1.0f;
        }

        public void EnsureAvatar(PlayerId playerId, int slotIndex)
        {
            if (_positions.ContainsKey(playerId))
            {
                return;
            }

            float angle = slotIndex * (MathF.PI * 2f / Math.Max(1, _config.MaxRoomPlayers));
            const float spawnRadius = 3.5f;
            _positions[playerId] = new PlayerTransformState
            {
                PosX = MathF.Cos(angle) * spawnRadius,
                PosZ = MathF.Sin(angle) * spawnRadius,
                MoveX = 0f,
                MoveZ = 0f
            };
        }

        public void RemoveAvatar(PlayerId playerId)
        {
            _positions.Remove(playerId);
        }

        public void Clear()
        {
            _positions.Clear();
        }

        public GuardResult ApplyMovementCommand(PlayerSlot slot, CharacterCommandDto command)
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

            EnsureAvatar(slot.PlayerId, slot.SlotIndex);
            PlayerTransformState state = _positions[slot.PlayerId];

            float mx = float.IsNaN(command.MoveX) || float.IsInfinity(command.MoveX) ? 0f : command.MoveX;
            float mz = float.IsNaN(command.MoveY) || float.IsInfinity(command.MoveY) ? 0f : command.MoveY;
            float magnitude = MathF.Sqrt((mx * mx) + (mz * mz));
            if (magnitude > 1f)
            {
                mx /= magnitude;
                mz /= magnitude;
            }

            state.MoveX = mx;
            state.MoveZ = mz;
            _positions[slot.PlayerId] = state;
            return GuardResult.Ok();
        }

        public void Step(float deltaSeconds)
        {
            if (deltaSeconds <= 0f)
            {
                return;
            }

            var keys = new List<PlayerId>(_positions.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                PlayerId key = keys[i];
                PlayerTransformState state = _positions[key];
                state.PosX = Math.Clamp(state.PosX + (state.MoveX * DefaultMoveSpeed * deltaSeconds), -_halfWidth, _halfWidth);
                state.PosZ = Math.Clamp(state.PosZ + (state.MoveZ * DefaultMoveSpeed * deltaSeconds), -_halfHeight, _halfHeight);
                _positions[key] = state;
            }
        }

        public bool TryGetPosition(PlayerId playerId, out float posX, out float posZ)
        {
            if (_positions.TryGetValue(playerId, out PlayerTransformState state))
            {
                posX = state.PosX;
                posZ = state.PosZ;
                return true;
            }

            posX = 0f;
            posZ = 0f;
            return false;
        }

        public RoomSnapshotMessage BuildSnapshot(RoomSession session)
        {
            var synced = new List<SyncedSlotState>(session.Slots.Count);
            for (int i = 0; i < session.Slots.Count; i++)
            {
                PlayerSlot slot = session.Slots[i];
                EnsureAvatar(slot.PlayerId, slot.SlotIndex);
                TryGetPosition(slot.PlayerId, out float px, out float pz);
                synced.Add(new SyncedSlotState(
                    slot.SlotIndex,
                    slot.PlayerId,
                    slot.DisplayName,
                    slot.ConnectionState,
                    slot.IsHost,
                    slot.IsBot,
                    px,
                    pz
                ));
            }

            return new RoomSnapshotMessage(
                session.RoomId,
                session.RoomName,
                session.State,
                session.MaxPlayers,
                session.ProtocolVersion,
                synced
            );
        }
    }
}
