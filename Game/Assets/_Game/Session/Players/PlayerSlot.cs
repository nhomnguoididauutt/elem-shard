using System.Security.Cryptography;
using System.Text;
using Arena.Core;

namespace Arena.Session
{
    public enum ConnectionState
    {
        Connected = 0,
        ReconnectingBot = 1,
        Disconnected = 2
    }

    public sealed class PlayerSlot
    {
        public const string DefaultCharacterId = "NV01";
        private const int TokenByteLength = 32;

        public PlayerId PlayerId { get; }
        public string DisplayName { get; set; }
        public int SlotIndex { get; }
        public bool IsHost { get; }
        public bool IsBot { get; }
        public string CharacterId { get; set; }
        public bool IsReady { get; set; }
        public string ReconnectToken { get; }
        public ConnectionState ConnectionState { get; set; }
        public double DisconnectedAtSeconds { get; set; }
        public bool DisconnectWarningRaised { get; set; }
        public double ReconnectDeadlineSeconds { get; set; }
        public bool HasLoadedScene { get; set; }
        public uint LastProcessedK2Seq { get; set; }
        public uint LastProcessedCommandSeq { get; set; }

        public PlayerSlot(
            PlayerId playerId,
            string displayName,
            int slotIndex,
            bool isHost,
            bool isBot,
            string characterId = DefaultCharacterId,
            string reconnectToken = null)
        {
            PlayerId = playerId;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? (isBot ? $"Bot {slotIndex}" : $"Player {slotIndex + 1}") : displayName.Trim();
            SlotIndex = slotIndex;
            IsHost = isHost;
            IsBot = isBot;
            CharacterId = string.IsNullOrWhiteSpace(characterId) ? DefaultCharacterId : characterId.Trim();
            IsReady = isHost || isBot;
            ReconnectToken = isBot ? string.Empty : (string.IsNullOrEmpty(reconnectToken) ? GenerateReconnectToken() : reconnectToken);
            ConnectionState = ConnectionState.Connected;
        }

        public static string GenerateReconnectToken()
        {
            byte[] buffer = new byte[TokenByteLength];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(buffer);
            }

            var sb = new StringBuilder(buffer.Length * 2);
            for (int i = 0; i < buffer.Length; i++)
            {
                sb.Append(buffer[i].ToString("x2"));
            }

            return sb.ToString();
        }
    }
}
