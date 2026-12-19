using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Arena.Core;
using Arena.Session;

namespace Arena.Networking
{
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

        public SyncedSlotState(
            int slotIndex,
            PlayerId playerId,
            string displayName,
            ConnectionState connectionState,
            bool isHost,
            bool isBot,
            float posX,
            float posZ)
        {
            SlotIndex = slotIndex;
            PlayerId = playerId;
            DisplayName = displayName ?? string.Empty;
            ConnectionState = connectionState;
            IsHost = isHost;
            IsBot = isBot;
            PosX = posX;
            PosZ = posZ;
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

        public RoomSnapshotMessage(
            string roomId,
            string roomName,
            RoomState state,
            int maxPlayers,
            string protocolVersion,
            IReadOnlyList<SyncedSlotState> slots)
        {
            RoomId = roomId ?? string.Empty;
            RoomName = roomName ?? string.Empty;
            State = state;
            MaxPlayers = maxPlayers;
            ProtocolVersion = protocolVersion ?? string.Empty;
            Slots = slots ?? Array.Empty<SyncedSlotState>();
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
        public static byte[] Encode(RoomSnapshotMessage message)
        {
            using var stream = new MemoryStream(256);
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
                    slots.Add(new SyncedSlotState(slotIndex, pid, displayName, (ConnectionState)rawConn, isHost, isBot, posX, posZ));
                }

                message = new RoomSnapshotMessage(roomId, roomName, (RoomState)rawState, maxPlayers, version, slots);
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
}
