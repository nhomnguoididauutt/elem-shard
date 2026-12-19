using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Arena.Core;
using Arena.Gameplay;
using Arena.Session;

namespace Arena.Networking
{
    public readonly struct SyncedProjectileState
    {
        public uint Id { get; }
        public int OwnerSlot { get; }
        public byte Kind { get; }
        public float X { get; }
        public float Z { get; }
        public float DirX { get; }
        public float DirZ { get; }
        public float Radius { get; }

        public SyncedProjectileState(uint id, int ownerSlot, byte kind, float x, float z, float dirX, float dirZ, float radius)
        {
            Id = id;
            OwnerSlot = ownerSlot;
            Kind = kind;
            X = x;
            Z = z;
            DirX = dirX;
            DirZ = dirZ;
            Radius = radius;
        }
    }

    public readonly struct SyncedSlotState
    {
        public int SlotIndex { get; }
        public PlayerId PlayerId { get; }
        public string DisplayName { get; }
        public ConnectionState ConnectionState { get; }
        public bool IsHost { get; }
        public bool IsBot { get; }
        public float PosX { get; }
        public float PosZ { get; }
        public string CharacterId { get; }
        public bool IsReady { get; }
        public float AimX { get; }
        public float AimZ { get; }
        public float CurrentHp { get; }
        public float MaxHp { get; }
        public byte LifeState { get; }
        public bool IsInvulnerable { get; }
        public int Kills { get; }
        public float TotalPlayerDamageDealt { get; }

        public SyncedSlotState(
            int slotIndex,
            PlayerId playerId,
            string displayName,
            ConnectionState connectionState,
            bool isHost,
            bool isBot,
            float posX,
            float posZ,
            string characterId = CharacterCatalog.DefaultCharacterId,
            bool isReady = false,
            float aimX = 1f,
            float aimZ = 0f,
            float currentHp = 100f,
            float maxHp = 100f,
            byte lifeState = 0,
            bool isInvulnerable = false,
            int kills = 0,
            float totalPlayerDamageDealt = 0f)
        {
            SlotIndex = slotIndex;
            PlayerId = playerId;
            DisplayName = displayName ?? string.Empty;
            ConnectionState = connectionState;
            IsHost = isHost;
            IsBot = isBot;
            PosX = posX;
            PosZ = posZ;
            CharacterId = string.IsNullOrEmpty(characterId) ? CharacterCatalog.DefaultCharacterId : characterId;
            IsReady = isReady;
            AimX = aimX;
            AimZ = aimZ;
            CurrentHp = currentHp;
            MaxHp = maxHp;
            LifeState = lifeState;
            IsInvulnerable = isInvulnerable;
            Kills = kills;
            TotalPlayerDamageDealt = totalPlayerDamageDealt;
        }
    }

    public readonly struct RoomSnapshotMessage
    {
        public string RoomId { get; }
        public string RoomName { get; }
        public RoomState State { get; }
        public int MaxPlayers { get; }
        public string ProtocolVersion { get; }
        public IReadOnlyList<SyncedSlotState> Slots { get; }
        public IReadOnlyList<SyncedProjectileState> Projectiles { get; }

        public RoomSnapshotMessage(
            string roomId,
            string roomName,
            RoomState state,
            int maxPlayers,
            string protocolVersion,
            IReadOnlyList<SyncedSlotState> slots,
            IReadOnlyList<SyncedProjectileState> projectiles = null)
        {
            RoomId = roomId ?? string.Empty;
            RoomName = roomName ?? string.Empty;
            State = state;
            MaxPlayers = maxPlayers;
            ProtocolVersion = protocolVersion ?? string.Empty;
            Slots = slots ?? Array.Empty<SyncedSlotState>();
            Projectiles = projectiles ?? Array.Empty<SyncedProjectileState>();
        }
    }

    public readonly struct SessionTokenMessage
    {
        public PlayerId PlayerId { get; }
        public int SlotIndex { get; }
        public string ReconnectToken { get; }

        public SessionTokenMessage(PlayerId playerId, int slotIndex, string reconnectToken)
        {
            PlayerId = playerId;
            SlotIndex = slotIndex;
            ReconnectToken = reconnectToken ?? string.Empty;
        }
    }

    public static class RoomSnapshotCodec
    {
        private const int MaxProjectilesInSnapshot = 128;

        public static byte[] Encode(RoomSnapshotMessage message)
        {
            using var stream = new MemoryStream(512);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(message.RoomId ?? string.Empty);
            writer.Write(message.RoomName ?? string.Empty);
            writer.Write((byte)message.State);
            writer.Write(message.MaxPlayers);
            writer.Write(message.ProtocolVersion ?? string.Empty);
            writer.Write(message.Slots.Count);

            for (int i = 0; i < message.Slots.Count; i++)
            {
                SyncedSlotState slot = message.Slots[i];
                writer.Write(slot.SlotIndex);
                writer.Write(slot.PlayerId.ToString());
                writer.Write(slot.DisplayName ?? string.Empty);
                writer.Write((byte)slot.ConnectionState);
                writer.Write(slot.IsHost);
                writer.Write(slot.IsBot);
                writer.Write(slot.PosX);
                writer.Write(slot.PosZ);
                writer.Write(slot.CharacterId ?? CharacterCatalog.DefaultCharacterId);
                writer.Write(slot.IsReady);
                writer.Write(slot.AimX);
                writer.Write(slot.AimZ);
                writer.Write(slot.CurrentHp);
                writer.Write(slot.MaxHp);
                writer.Write(slot.LifeState);
                writer.Write(slot.IsInvulnerable);
                writer.Write(slot.Kills);
                writer.Write(slot.TotalPlayerDamageDealt);
            }

            int projCount = Math.Min(message.Projectiles.Count, MaxProjectilesInSnapshot);
            writer.Write(projCount);
            for (int i = 0; i < projCount; i++)
            {
                SyncedProjectileState p = message.Projectiles[i];
                writer.Write(p.Id);
                writer.Write((byte)Math.Clamp(p.OwnerSlot, 0, 255));
                writer.Write(p.Kind);
                writer.Write(p.X);
                writer.Write(p.Z);
                writer.Write(p.DirX);
                writer.Write(p.DirZ);
                writer.Write(p.Radius);
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out RoomSnapshotMessage message)
        {
            message = default;
            if (payload == null || payload.Length == 0)
            {
                return false;
            }

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                string roomId = reader.ReadString();
                string roomName = reader.ReadString();
                byte rawState = reader.ReadByte();
                if (!Enum.IsDefined(typeof(RoomState), (int)rawState))
                {
                    return false;
                }

                int maxPlayers = reader.ReadInt32();
                string version = reader.ReadString();
                int count = reader.ReadInt32();
                if (count < 0 || count > 32)
                {
                    return false;
                }

                var slots = new List<SyncedSlotState>(count);
                for (int i = 0; i < count; i++)
                {
                    int slotIndex = reader.ReadInt32();
                    if (!PlayerId.TryParse(reader.ReadString(), out PlayerId pid))
                    {
                        return false;
                    }

                    string displayName = reader.ReadString();
                    byte rawConn = reader.ReadByte();
                    if (!Enum.IsDefined(typeof(ConnectionState), (int)rawConn))
                    {
                        return false;
                    }

                    bool isHost = reader.ReadBoolean();
                    bool isBot = reader.ReadBoolean();
                    float posX = reader.ReadSingle();
                    float posZ = reader.ReadSingle();
                    string characterId = reader.ReadString();
                    bool isReady = reader.ReadBoolean();
                    float aimX = reader.ReadSingle();
                    float aimZ = reader.ReadSingle();
                    float currentHp = reader.ReadSingle();
                    float maxHp = reader.ReadSingle();
                    byte lifeState = reader.ReadByte();
                    bool isInvuln = reader.ReadBoolean();
                    int kills = reader.ReadInt32();
                    float dmgDealt = reader.ReadSingle();

                    slots.Add(new SyncedSlotState(
                        slotIndex, pid, displayName, (ConnectionState)rawConn, isHost, isBot, posX, posZ,
                        characterId, isReady, aimX, aimZ, currentHp, maxHp, lifeState, isInvuln, kills, dmgDealt));
                }

                var projectiles = new List<SyncedProjectileState>();
                if (stream.Position < stream.Length)
                {
                    int projCount = reader.ReadInt32();
                    if (projCount < 0 || projCount > MaxProjectilesInSnapshot)
                    {
                        return false;
                    }

                    for (int i = 0; i < projCount; i++)
                    {
                        uint id = reader.ReadUInt32();
                        int ownerSlot = reader.ReadByte();
                        byte kind = reader.ReadByte();
                        float px = reader.ReadSingle();
                        float pz = reader.ReadSingle();
                        float dx = reader.ReadSingle();
                        float dz = reader.ReadSingle();
                        float rad = reader.ReadSingle();
                        projectiles.Add(new SyncedProjectileState(id, ownerSlot, kind, px, pz, dx, dz, rad));
                    }
                }

                message = new RoomSnapshotMessage(roomId, roomName, (RoomState)rawState, maxPlayers, version, slots, projectiles);
                return true;
            }
            catch (EndOfStreamException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }
    }

    public static class SessionTokenCodec
    {
        public static byte[] Encode(SessionTokenMessage message)
        {
            using var stream = new MemoryStream(128);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(message.PlayerId.ToString());
            writer.Write(message.SlotIndex);
            writer.Write(message.ReconnectToken ?? string.Empty);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out SessionTokenMessage message)
        {
            message = default;
            if (payload == null || payload.Length == 0)
            {
                return false;
            }

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                if (!PlayerId.TryParse(reader.ReadString(), out PlayerId pid))
                {
                    return false;
                }

                int slotIndex = reader.ReadInt32();
                string token = reader.ReadString();
                message = new SessionTokenMessage(pid, slotIndex, token);
                return true;
            }
            catch (EndOfStreamException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }
    }

    public static class MovementInputCodec
    {
        public static byte[] Encode(CharacterCommandDto dto)
        {
            using var stream = new MemoryStream(32);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(dto.Seq);
            writer.Write(dto.MoveX);
            writer.Write(dto.MoveY);
            writer.Write(dto.AimX);
            writer.Write(dto.AimY);
            writer.Write(dto.AimTap);
            writer.Write(dto.PressK1);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out CharacterCommandDto dto)
        {
            dto = default;
            if (payload == null || payload.Length < 22)
            {
                return false;
            }

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                uint seq = reader.ReadUInt32();
                float moveX = reader.ReadSingle();
                float moveY = reader.ReadSingle();
                float aimX = reader.ReadSingle();
                float aimY = reader.ReadSingle();
                bool aimTap = reader.ReadBoolean();
                bool pressK1 = reader.ReadBoolean();
                dto = new CharacterCommandDto(seq, moveX, moveY, aimX, aimY, aimTap, pressK1);
                return true;
            }
            catch (EndOfStreamException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }
    }

    public static class CombatVisualEventCodec
    {
        public static byte[] EncodeBatch(IReadOnlyList<CombatVisualEvent> events)
        {
            int count = events != null ? Math.Min(events.Count, 64) : 0;
            using var stream = new MemoryStream(4 + (count * 32));
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(count);
            for (int i = 0; i < count; i++)
            {
                CombatVisualEvent e = events[i];
                writer.Write((byte)e.Kind);
                writer.Write((byte)Math.Clamp(e.ActorSlot, 0, 255));
                writer.Write(e.X);
                writer.Write(e.Z);
                writer.Write(e.DirX);
                writer.Write(e.DirZ);
                writer.Write(e.Radius);
                writer.Write(e.AngleDeg);
                writer.Write(e.Value);
            }

            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecodeBatch(byte[] payload, out List<CombatVisualEvent> events)
        {
            events = new List<CombatVisualEvent>();
            if (payload == null || payload.Length < 4)
            {
                return false;
            }

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                int count = reader.ReadInt32();
                if (count < 0 || count > 64)
                {
                    return false;
                }

                for (int i = 0; i < count; i++)
                {
                    byte kind = reader.ReadByte();
                    int slot = reader.ReadByte();
                    float x = reader.ReadSingle();
                    float z = reader.ReadSingle();
                    float dx = reader.ReadSingle();
                    float dz = reader.ReadSingle();
                    float radius = reader.ReadSingle();
                    float angleDeg = reader.ReadSingle();
                    int value = reader.ReadInt32();
                    events.Add(new CombatVisualEvent((CombatVisualEventKind)kind, slot, x, z, dx, dz, radius, angleDeg, value));
                }

                return true;
            }
            catch (EndOfStreamException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }
    }

    public static class LobbyActionCodec
    {
        public static byte[] EncodeCharacterId(string characterId)
        {
            using var stream = new MemoryStream(32);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(characterId ?? CharacterCatalog.DefaultCharacterId);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecodeCharacterId(byte[] payload, out string characterId)
        {
            characterId = CharacterCatalog.DefaultCharacterId;
            if (payload == null || payload.Length == 0)
            {
                return false;
            }

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                characterId = reader.ReadString();
                return !string.IsNullOrWhiteSpace(characterId);
            }
            catch (EndOfStreamException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        public static byte[] EncodeReady(bool isReady) => new[] { isReady ? (byte)1 : (byte)0 };

        public static bool TryDecodeReady(byte[] payload, out bool isReady)
        {
            isReady = false;
            if (payload == null || payload.Length < 1)
            {
                return false;
            }

            isReady = payload[0] != 0;
            return true;
        }
    }
}
