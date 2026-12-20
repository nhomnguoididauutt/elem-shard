using System;

namespace Arena.Networking
{
    public enum LanLaunchMode
    {
        None = 0,
        Host = 1,
        Client = 2
    }

    public sealed class LanLaunchArgs
    {
        public const string DefaultIp = "127.0.0.1";
        public const int DefaultGamePort = 7777;
        public const int DefaultBroadcastPort = 47777;
        public const int DefaultMaxPlayers = 7;

        public LanLaunchMode Mode { get; }
        public string DisplayName { get; }
        public string RoomName { get; }
        public string IpAddress { get; }
        public int GamePort { get; }
        public int BroadcastPort { get; }
        public int MaxPlayers { get; }
        public string CharacterId { get; }
        public bool DisableDiscovery { get; }
        public bool LoopbackOnly { get; }
        public bool AutoReady { get; }
        public bool AutoStart { get; }
        public string StateFilePath { get; }

        private LanLaunchArgs(
            LanLaunchMode mode,
            string displayName,
            string roomName,
            string ipAddress,
            int gamePort,
            int broadcastPort,
            int maxPlayers,
            string characterId,
            bool disableDiscovery,
            bool loopbackOnly,
            bool autoReady,
            bool autoStart,
            string stateFilePath)
        {
            Mode = mode;
            DisplayName = displayName ?? string.Empty;
            RoomName = roomName ?? string.Empty;
            LoopbackOnly = loopbackOnly;
            IpAddress = loopbackOnly || string.IsNullOrWhiteSpace(ipAddress) ? DefaultIp : ipAddress.Trim();
            GamePort = gamePort;
            BroadcastPort = broadcastPort;
            MaxPlayers = maxPlayers;
            CharacterId = characterId ?? string.Empty;
            DisableDiscovery = disableDiscovery || loopbackOnly;
            AutoReady = autoReady;
            AutoStart = autoStart;
            StateFilePath = stateFilePath ?? string.Empty;
        }

        public static LanLaunchArgs Parse(string[] args)
        {
            if (args == null || args.Length == 0)
            {
                return new LanLaunchArgs(LanLaunchMode.None, string.Empty, string.Empty, DefaultIp, DefaultGamePort, DefaultBroadcastPort, DefaultMaxPlayers, string.Empty, false, false, false, false, string.Empty);
            }

            string rawMode = ReadValue(args, "-lanMode");
            LanLaunchMode mode = LanLaunchMode.None;
            if (string.Equals(rawMode, "host", StringComparison.OrdinalIgnoreCase))
            {
                mode = LanLaunchMode.Host;
            }
            else if (string.Equals(rawMode, "client", StringComparison.OrdinalIgnoreCase))
            {
                mode = LanLaunchMode.Client;
            }

            int gamePort = ParsePort(ReadValue(args, "-lanPort"), DefaultGamePort);
            int broadcastPort = ParsePort(ReadValue(args, "-lanBroadcastPort"), DefaultBroadcastPort);
            int maxPlayers = int.TryParse(ReadValue(args, "-lanMaxPlayers"), out int mp) && mp >= 2 && mp <= 7
                ? mp
                : DefaultMaxPlayers;

            return new LanLaunchArgs(
                mode: mode,
                displayName: ReadValue(args, "-lanName"),
                roomName: ReadValue(args, "-lanRoom"),
                ipAddress: ReadValue(args, "-lanIp"),
                gamePort: gamePort,
                broadcastPort: broadcastPort,
                maxPlayers: maxPlayers,
                characterId: ReadValue(args, "-lanChar"),
                disableDiscovery: HasFlag(args, "-lanNoDiscovery"),
                loopbackOnly: HasFlag(args, "-lanLoopbackOnly"),
                autoReady: HasFlag(args, "-lanAutoReady"),
                autoStart: HasFlag(args, "-lanAutoStart"),
                stateFilePath: ReadValue(args, "-lanStateFile")
            );
        }

        private static int ParsePort(string raw, int fallback)
        {
            return int.TryParse(raw, out int parsed) && parsed >= 1024 && parsed <= 65535
                ? parsed
                : fallback;
        }

        private static string ReadValue(string[] args, string flag)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return string.Empty;
        }

        private static bool HasFlag(string[] args, string flag)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
