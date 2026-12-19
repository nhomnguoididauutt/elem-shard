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
        private UdpClient _client;
        private bool _disposed;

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

            byte[] payload = LanBroadcastCodec.Encode(dto);
            IReadOnlyList<IPEndPoint> targets = LanNetworkAddressHelper.GetBroadcastEndpoints(_broadcastPort);
            int sentCount = 0;
            SocketException lastException = null;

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

            if (sentCount == 0 && lastException != null)
            {
                throw lastException;
            }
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
