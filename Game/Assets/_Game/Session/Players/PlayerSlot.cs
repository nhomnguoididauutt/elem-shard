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

        public PlayerId PlayerId { get; }
        public string DisplayName { get; set; }
        public int SlotIndex { get; }
        public bool IsHost { get; }
        public bool IsBot { get; }
        public string CharacterId { get; set; }
        public bool IsReady { get; set; }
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
            string characterId = DefaultCharacterId)
        {
            PlayerId = playerId;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? (isBot ? $"Bot {slotIndex}" : $"Player {slotIndex + 1}") : displayName.Trim();
            SlotIndex = slotIndex;
            IsHost = isHost;
            IsBot = isBot;
            CharacterId = string.IsNullOrWhiteSpace(characterId) ? DefaultCharacterId : characterId.Trim();
            IsReady = isHost || isBot;
            ConnectionState = ConnectionState.Connected;
        }
    }
}
