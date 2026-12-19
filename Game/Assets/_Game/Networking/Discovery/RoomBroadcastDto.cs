using System;
using System.IO;
using System.Text;
using Arena.Session;

namespace Arena.Networking
{
    public readonly struct RoomBroadcastDto
    {
        public string RoomId { get; }
        public string RoomName { get; }
        public int CurrentCount { get; }
        public int MaxPlayers { get; }
        public bool HasPassword { get; }
        public RoomState State { get; }
        public string ProtocolVersion { get; }
        public ushort GamePort { get; }

        public RoomBroadcastDto(
            string roomId,
            string roomName,
            int currentCount,
            int maxPlayers,
            bool hasPassword,
            RoomState state,
            string protocolVersion,
            ushort gamePort)
        {
            RoomId = roomId ?? string.Empty;
            RoomName = roomName ?? string.Empty;
            CurrentCount = currentCount;
            MaxPlayers = maxPlayers;
            HasPassword = hasPassword;
            State = state;
            ProtocolVersion = protocolVersion ?? string.Empty;
            GamePort = gamePort;
        }
    }

    public static class LanBroadcastCodec
    {
        private const string Magic = "ARENA_LAN_V1";

        public static byte[] Encode(RoomBroadcastDto dto)
        {
            using var stream = new MemoryStream(128);
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            writer.Write(Magic);
            writer.Write(dto.RoomId ?? string.Empty);
            writer.Write(dto.RoomName ?? string.Empty);
            writer.Write(dto.CurrentCount);
            writer.Write(dto.MaxPlayers);
            writer.Write(dto.HasPassword);
            writer.Write((byte)dto.State);
            writer.Write(dto.ProtocolVersion ?? string.Empty);
            writer.Write(dto.GamePort);
            writer.Flush();
            return stream.ToArray();
        }

        public static bool TryDecode(byte[] payload, out RoomBroadcastDto dto)
        {
            dto = default;
            if (payload == null || payload.Length == 0)
            {
                return false;
            }

            try
            {
                using var stream = new MemoryStream(payload, writable: false);
                using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
                string magic = reader.ReadString();
                if (!string.Equals(magic, Magic, StringComparison.Ordinal))
                {
                    return false;
                }

                string roomId = reader.ReadString();
                string roomName = reader.ReadString();
                int currentCount = reader.ReadInt32();
                int maxPlayers = reader.ReadInt32();
                bool hasPassword = reader.ReadBoolean();
                byte rawState = reader.ReadByte();
                if (!Enum.IsDefined(typeof(RoomState), (int)rawState))
                {
                    return false;
                }

                string version = reader.ReadString();
                ushort gamePort = reader.ReadUInt16();

                dto = new RoomBroadcastDto(roomId, roomName, currentCount, maxPlayers, hasPassword, (RoomState)rawState, version, gamePort);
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
