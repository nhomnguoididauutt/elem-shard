using System;
using System.Net;
using System.Net.Sockets;

namespace Arena.Networking.Unity
{
    public sealed class UdpLanDiscoveryService : IDisposable
    {
        public const int DefaultBroadcastPort = 47777;

        private readonly int _broadcastPort;
        private UdpClient _client;
        private bool _disposed;

        public bool IsListening => _client != null && !_disposed;

        public UdpLanDiscoveryService(int broadcastPort = DefaultBroadcastPort)
        {
            _broadcastPort = broadcastPort;
        }

        public void StartListening()
        {
            ThrowIfDisposed();
            Stop();

            _client = new UdpClient();
            _client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _client.EnableBroadcast = true;
            _client.Client.Bind(new IPEndPoint(IPAddress.Any, _broadcastPort));
        }

        public void Broadcast(RoomBroadcastDto dto)
        {
            ThrowIfDisposed();
            if (_client == null)
            {
                _client = new UdpClient();
                _client.EnableBroadcast = true;
            }

            byte[] payload = LanBroadcastCodec.Encode(dto);
            _client.Send(payload, payload.Length, new IPEndPoint(IPAddress.Broadcast, _broadcastPort));
        }

        public int PollIncoming(LanRoomRegistry registry)
        {
            if (_client == null || _disposed || registry == null)
            {
                return 0;
            }

            int receivedCount = 0;
            while (_client.Available > 0)
            {
                IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                byte[] buffer = _client.Receive(ref remote);
                if (LanBroadcastCodec.TryDecode(buffer, out RoomBroadcastDto dto))
                {
                    registry.Upsert(dto, remote.Address.ToString());
                    receivedCount += 1;
                }
            }

            registry.PruneExpired();
            return receivedCount;
        }

        public void Stop()
        {
            if (_client == null)
            {
                return;
            }

            try
            {
                _client.Close();
            }
            finally
            {
                _client.Dispose();
                _client = null;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Stop();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UdpLanDiscoveryService));
            }
        }
    }
}
