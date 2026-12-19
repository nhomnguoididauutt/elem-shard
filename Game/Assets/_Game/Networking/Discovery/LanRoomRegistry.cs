using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Arena.Core;

namespace Arena.Networking
{
    public readonly struct DiscoveredRoomEntry
    {
        public RoomBroadcastDto Info { get; }
        public string HostIp { get; }
        public double LastSeenSeconds { get; }

        public DiscoveredRoomEntry(RoomBroadcastDto info, string hostIp, double lastSeenSeconds)
        {
            Info = info;
            HostIp = hostIp;
            LastSeenSeconds = lastSeenSeconds;
        }
    }

    public sealed class LanRoomRegistry
    {
        public const double DefaultTimeoutSeconds = 3.5;

        private readonly GameClock _clock;
        private readonly double _timeoutSeconds;
        private readonly List<DiscoveredRoomEntry> _rooms = new List<DiscoveredRoomEntry>();

        public IReadOnlyList<DiscoveredRoomEntry> Rooms => _rooms;

        public LanRoomRegistry(GameClock clock, double timeoutSeconds = DefaultTimeoutSeconds)
        {
            _clock = clock;
            _timeoutSeconds = timeoutSeconds;
        }

        public void Upsert(RoomBroadcastDto info, string hostIp)
        {
            var entry = new DiscoveredRoomEntry(info, hostIp, _clock.ElapsedSeconds);
            for (int i = 0; i < _rooms.Count; i++)
            {
                if (_rooms[i].Info.RoomId == info.RoomId)
                {
                    _rooms[i] = entry;
                    return;
                }
            }

            _rooms.Add(entry);
        }

        public int PruneExpired()
        {
            double now = _clock.ElapsedSeconds;
            return _rooms.RemoveAll(r => (now - r.LastSeenSeconds) > _timeoutSeconds);
        }

        public void Clear()
        {
            _rooms.Clear();
        }
    }

    public readonly struct LanConnectionEndpoint
    {
        public const int MinPort = 1024;
        public const int MaxPort = 65535;

        public string IpAddress { get; }
        public ushort Port { get; }

        private LanConnectionEndpoint(string ipAddress, ushort port)
        {
            IpAddress = ipAddress;
            Port = port;
        }

        public static bool TryParse(string ipText, int port, out LanConnectionEndpoint endpoint)
        {
            endpoint = default;
            if (string.IsNullOrWhiteSpace(ipText) || port < MinPort || port > MaxPort)
            {
                return false;
            }

            if (!IPAddress.TryParse(ipText.Trim(), out IPAddress parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }

            endpoint = new LanConnectionEndpoint(parsed.ToString(), (ushort)port);
            return true;
        }
    }
}
