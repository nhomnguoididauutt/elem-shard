using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace Arena.Networking.Unity
{
    public sealed class UdpLanDiscoveryService : IDisposable
    {
        public const int DefaultBroadcastPort = 47777;

        private readonly int _broadcastPort;
        private readonly CachedBroadcastEndpointProvider _endpointCache = new CachedBroadcastEndpointProvider();
        private UdpClient _client;
        private bool _disposed;
        private string _lastBroadcastRoomId = string.Empty;
        private string _lastBroadcastRoomName = string.Empty;
        private int _lastBroadcastCount = -1;
        private int _lastBroadcastMaxPlayers = -1;
        private bool _lastBroadcastHasPassword;
        private Arena.Session.RoomState _lastBroadcastState;
        private string _lastBroadcastVersion = string.Empty;
        private int _lastBroadcastGamePort = -1;
        private byte[] _cachedBroadcastPayload;

#if UNITY_ANDROID && !UNITY_EDITOR
        private UnityEngine.AndroidJavaObject _multicastLock;
#endif

        public bool IsListening => _client != null && !_disposed;

        public UdpLanDiscoveryService(int broadcastPort = DefaultBroadcastPort)
        {
            _broadcastPort = broadcastPort;
        }

        public void StartListening()
        {
            ThrowIfDisposed();
            Stop();

            AcquireMulticastLock();
            _client = new UdpClient();
            _client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _client.EnableBroadcast = true;
            _client.Client.Bind(new IPEndPoint(IPAddress.Any, _broadcastPort));
        }

        public void Broadcast(RoomBroadcastDto dto)
        {
            ThrowIfDisposed();
            if (_broadcastPort <= 0)
            {
                return;
            }

            if (_client == null)
            {
                _client = new UdpClient();
                _client.EnableBroadcast = true;
            }

            byte[] payload = GetOrEncodeBroadcastPayload(dto);
            int sentCount = SendToCachedEndpoints(payload, out SocketException lastException);

            // If all sends failed (for example after Wi-Fi switched subnet), refresh endpoints once and retry.
            if (sentCount == 0 && lastException != null)
            {
                _endpointCache.Invalidate();
                sentCount = SendToCachedEndpoints(payload, out lastException);
            }

            if (sentCount == 0 && lastException != null)
            {
                throw lastException;
            }
        }

        public void InvalidateEndpointCache()
        {
            _endpointCache.Invalidate();
        }

        private int SendToCachedEndpoints(byte[] payload, out SocketException lastException)
        {
            lastException = null;
            IReadOnlyList<IPEndPoint> targets = _endpointCache.GetEndpoints(_broadcastPort);
            int sentCount = 0;

            for (int i = 0; i < targets.Count; i++)
            {
                try
                {
                    _client.Send(payload, payload.Length, targets[i]);
                    sentCount += 1;
                }
                catch (SocketException ex)
                {
                    lastException = ex;
                }
            }

            return sentCount;
        }

        private byte[] GetOrEncodeBroadcastPayload(RoomBroadcastDto dto)
        {
            if (_cachedBroadcastPayload != null &&
                _lastBroadcastCount == dto.CurrentCount &&
                _lastBroadcastMaxPlayers == dto.MaxPlayers &&
                _lastBroadcastHasPassword == dto.HasPassword &&
                _lastBroadcastState == dto.State &&
                _lastBroadcastGamePort == dto.GamePort &&
                string.Equals(_lastBroadcastRoomId, dto.RoomId, StringComparison.Ordinal) &&
                string.Equals(_lastBroadcastRoomName, dto.RoomName, StringComparison.Ordinal) &&
                string.Equals(_lastBroadcastVersion, dto.ProtocolVersion, StringComparison.Ordinal))
            {
                return _cachedBroadcastPayload;
            }

            _lastBroadcastRoomId = dto.RoomId;
            _lastBroadcastRoomName = dto.RoomName;
            _lastBroadcastCount = dto.CurrentCount;
            _lastBroadcastMaxPlayers = dto.MaxPlayers;
            _lastBroadcastHasPassword = dto.HasPassword;
            _lastBroadcastState = dto.State;
            _lastBroadcastVersion = dto.ProtocolVersion;
            _lastBroadcastGamePort = dto.GamePort;
            _cachedBroadcastPayload = LanBroadcastCodec.Encode(dto);
            return _cachedBroadcastPayload;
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
                    string hostIp = remote.Address.IsIPv4MappedToIPv6
                        ? remote.Address.MapToIPv4().ToString()
                        : remote.Address.ToString();
                    registry.Upsert(dto, hostIp);
                    receivedCount += 1;
                }
            }

            registry.PruneExpired();
            return receivedCount;
        }

        public void Stop()
        {
            ReleaseMulticastLock();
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

        private void AcquireMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_multicastLock != null)
            {
                return;
            }

            try
            {
                using var unityPlayer = new UnityEngine.AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<UnityEngine.AndroidJavaObject>("currentActivity");
                using var wifiManager = activity.Call<UnityEngine.AndroidJavaObject>("getSystemService", "wifi");
                if (wifiManager == null)
                {
                    return;
                }

                _multicastLock = wifiManager.Call<UnityEngine.AndroidJavaObject>("createMulticastLock", "ArenaLanDiscovery");
                _multicastLock.Call("setReferenceCounted", false);
                _multicastLock.Call("acquire");
            }
            catch (Exception)
            {
                ReleaseMulticastLock();
            }
#endif
        }

        private void ReleaseMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_multicastLock == null)
            {
                return;
            }

            try
            {
                if (_multicastLock.Call<bool>("isHeld"))
                {
                    _multicastLock.Call("release");
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                _multicastLock.Dispose();
                _multicastLock = null;
            }
#endif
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
