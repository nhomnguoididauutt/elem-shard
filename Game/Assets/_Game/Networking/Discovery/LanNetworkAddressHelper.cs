using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Arena.Networking
{
    public sealed class CachedBroadcastEndpointProvider
    {
        private readonly Func<int, IReadOnlyList<IPEndPoint>> _resolver;
        private IReadOnlyList<IPEndPoint> _cached;
        private int _cachedPort = -1;

        public CachedBroadcastEndpointProvider(Func<int, IReadOnlyList<IPEndPoint>> resolver = null)
        {
            _resolver = resolver ?? LanNetworkAddressHelper.GetBroadcastEndpoints;
        }

        public IReadOnlyList<IPEndPoint> GetEndpoints(int broadcastPort)
        {
            if (_cached == null || _cachedPort != broadcastPort)
            {
                _cachedPort = broadcastPort;
                _cached = _resolver(broadcastPort) ?? Array.Empty<IPEndPoint>();
            }

            return _cached;
        }

        public void Invalidate()
        {
            _cached = null;
            _cachedPort = -1;
        }
    }

    public static class LanNetworkAddressHelper
    {
        private static readonly IPAddress DefaultSubnetMask = new IPAddress(new byte[] { 255, 255, 255, 0 });

        public static string GetDefaultClientIp(bool isMobilePlatform)
        {
            return isMobilePlatform ? string.Empty : "127.0.0.1";
        }

        public static bool IsPrivateLanIpv4(IPAddress address)
        {
            if (address == null || address.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }

            byte[] b = address.GetAddressBytes();
            if (b[0] == 10)
            {
                return true;
            }

            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            {
                return true;
            }

            return b[0] == 192 && b[1] == 168;
        }

        public static IPAddress CalculateSubnetBroadcast(IPAddress ipv4Address, IPAddress subnetMask)
        {
            if (ipv4Address == null || ipv4Address.AddressFamily != AddressFamily.InterNetwork)
            {
                throw new ArgumentException("IPv4 address is required.", nameof(ipv4Address));
            }

            if (subnetMask == null || subnetMask.AddressFamily != AddressFamily.InterNetwork)
            {
                throw new ArgumentException("IPv4 subnet mask is required.", nameof(subnetMask));
            }

            byte[] ipBytes = ipv4Address.GetAddressBytes();
            byte[] maskBytes = subnetMask.GetAddressBytes();
            byte[] broadcastBytes = new byte[4];
            for (int i = 0; i < 4; i++)
            {
                broadcastBytes[i] = (byte)(ipBytes[i] | ~maskBytes[i]);
            }

            return new IPAddress(broadcastBytes);
        }

        public static IReadOnlyList<string> GetLocalLanIpv4Addresses()
        {
            var privateAddresses = new List<string>();
            var otherAddresses = new List<string>();

            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < interfaces.Length; i++)
                {
                    NetworkInterface ni = interfaces[i];
                    if (ni.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }

                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    {
                        continue;
                    }

                    IPInterfaceProperties props = ni.GetIPProperties();
                    for (int j = 0; j < props.UnicastAddresses.Count; j++)
                    {
                        IPAddress addr = props.UnicastAddresses[j].Address;
                        if (!IsUsableLanIpv4(addr))
                        {
                            continue;
                        }

                        string text = addr.ToString();
                        if (IsPrivateLanIpv4(addr))
                        {
                            AddUnique(privateAddresses, text);
                        }
                        else
                        {
                            AddUnique(otherAddresses, text);
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            if (privateAddresses.Count == 0 && otherAddresses.Count == 0)
            {
                TryAddRoutingTableIpv4(privateAddresses, otherAddresses);
            }

            if (privateAddresses.Count == 0 && otherAddresses.Count == 0)
            {
                TryAddDnsIpv4(privateAddresses, otherAddresses);
            }

            privateAddresses.AddRange(otherAddresses);
            return privateAddresses;
        }

        public static string GetPrimaryLanIpv4()
        {
            IReadOnlyList<string> addresses = GetLocalLanIpv4Addresses();
            return addresses.Count > 0 ? addresses[0] : "Unavailable";
        }

        public static IReadOnlyList<IPEndPoint> GetBroadcastEndpoints(int broadcastPort)
        {
            var endpoints = new List<IPEndPoint>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            bool foundFromInterfaces = false;

            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < interfaces.Length; i++)
                {
                    NetworkInterface ni = interfaces[i];
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    {
                        continue;
                    }

                    IPInterfaceProperties props = ni.GetIPProperties();
                    for (int j = 0; j < props.UnicastAddresses.Count; j++)
                    {
                        UnicastIPAddressInformation ua = props.UnicastAddresses[j];
                        if (!IsUsableLanIpv4(ua.Address))
                        {
                            continue;
                        }

                        IPAddress mask = SafeGetIpv4Mask(ua);
                        IPAddress broadcast = CalculateSubnetBroadcast(ua.Address, mask);
                        if (seen.Add(broadcast.ToString()))
                        {
                            endpoints.Add(new IPEndPoint(broadcast, broadcastPort));
                        }

                        foundFromInterfaces = true;
                    }
                }
            }
            catch (Exception)
            {
            }

            if (!foundFromInterfaces)
            {
                string primary = GetPrimaryLanIpv4();
                if (IPAddress.TryParse(primary, out IPAddress parsed) && IsUsableLanIpv4(parsed))
                {
                    IPAddress broadcast = CalculateSubnetBroadcast(parsed, DefaultSubnetMask);
                    if (seen.Add(broadcast.ToString()))
                    {
                        endpoints.Add(new IPEndPoint(broadcast, broadcastPort));
                    }
                }
            }

            if (seen.Add(IPAddress.Broadcast.ToString()))
            {
                endpoints.Add(new IPEndPoint(IPAddress.Broadcast, broadcastPort));
            }

            return endpoints;
        }

        private static bool IsUsableLanIpv4(IPAddress address)
        {
            if (address == null || address.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }

            if (IPAddress.IsLoopback(address))
            {
                return false;
            }

            byte[] b = address.GetAddressBytes();
            if (b[0] == 0)
            {
                return false;
            }

            return !(b[0] == 169 && b[1] == 254);
        }

        private static IPAddress SafeGetIpv4Mask(UnicastIPAddressInformation ua)
        {
            try
            {
                IPAddress mask = ua.IPv4Mask;
                if (mask != null && mask.AddressFamily == AddressFamily.InterNetwork && !IPAddress.Any.Equals(mask))
                {
                    return mask;
                }
            }
            catch (Exception)
            {
            }

            return DefaultSubnetMask;
        }

        private static void TryAddRoutingTableIpv4(List<string> privateAddresses, List<string> otherAddresses)
        {
            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Connect("8.8.8.8", 65530);
                if (socket.LocalEndPoint is IPEndPoint localEndPoint && IsUsableLanIpv4(localEndPoint.Address))
                {
                    CategorizeAddress(localEndPoint.Address, privateAddresses, otherAddresses);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void TryAddDnsIpv4(List<string> privateAddresses, List<string> otherAddresses)
        {
            try
            {
                IPAddress[] addresses = Dns.GetHostAddresses(Dns.GetHostName());
                for (int i = 0; i < addresses.Length; i++)
                {
                    if (IsUsableLanIpv4(addresses[i]))
                    {
                        CategorizeAddress(addresses[i], privateAddresses, otherAddresses);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static void CategorizeAddress(IPAddress addr, List<string> privateAddresses, List<string> otherAddresses)
        {
            string text = addr.ToString();
            if (IsPrivateLanIpv4(addr))
            {
                AddUnique(privateAddresses, text);
            }
            else
            {
                AddUnique(otherAddresses, text);
            }
        }

        private static void AddUnique(List<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.Ordinal))
                {
                    return;
                }
            }

            list.Add(value);
        }
    }
}
