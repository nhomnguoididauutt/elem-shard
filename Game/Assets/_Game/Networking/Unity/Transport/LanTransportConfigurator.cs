using Arena.Core;
using Unity.Netcode.Transports.UTP;

namespace Arena.Networking.Unity
{
    public static class LanTransportConfigurator
    {
        public const ushort DefaultGamePort = 7777;
        public const string AnyListenAddress = "0.0.0.0";
        public const string LoopbackAddress = "127.0.0.1";

        public static void ConfigureHost(UnityTransport transport, ushort port = DefaultGamePort)
        {
            if (transport == null)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "UnityTransport cannot be null.");
            }

            transport.SetConnectionData(LoopbackAddress, port, AnyListenAddress);
        }

        public static void ConfigureClient(UnityTransport transport, LanConnectionEndpoint endpoint)
        {
            if (transport == null)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "UnityTransport cannot be null.");
            }

            transport.SetConnectionData(endpoint.IpAddress, endpoint.Port);
        }
    }
}
