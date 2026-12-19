using System;
using System.Collections.Generic;
using Arena.Session;

namespace Arena.Networking
{
    public readonly struct RoomQrPayload
    {
        public string IpAddress { get; }
        public int Port { get; }
        public string RoomId { get; }
        public string ProtocolVersion { get; }
        public bool HasPassword { get; }

        public RoomQrPayload(string ipAddress, int port, string roomId, string protocolVersion, bool hasPassword)
        {
            IpAddress = ipAddress ?? string.Empty;
            Port = port;
            RoomId = roomId ?? string.Empty;
            ProtocolVersion = protocolVersion ?? string.Empty;
            HasPassword = hasPassword;
        }
    }

    public readonly struct RoomQrParseResult
    {
        public bool Success { get; }
        public RoomQrPayload Payload { get; }
        public string ErrorCode { get; }

        private RoomQrParseResult(bool success, RoomQrPayload payload, string errorCode)
        {
            Success = success;
            Payload = payload;
            ErrorCode = errorCode ?? string.Empty;
        }

        public static RoomQrParseResult Ok(RoomQrPayload payload) => new RoomQrParseResult(true, payload, string.Empty);
        public static RoomQrParseResult Fail(string errorCode) => new RoomQrParseResult(false, default, errorCode);
    }

    public static class RoomQrPayloadCodec
    {
        public const string SchemePrefix = "arena-lan://join?";
        public const string ErrorQrMalformed = "ERR_QR_MALFORMED";
        public const string ErrorCameraPermissionDenied = "ERR_CAMERA_PERMISSION_DENIED";

        // Intentionally excludes password and password hash per security rules.
        public static string Encode(RoomQrPayload payload)
        {
            string safeIp = Uri.EscapeDataString(payload.IpAddress ?? string.Empty);
            string safeRoom = Uri.EscapeDataString(payload.RoomId ?? string.Empty);
            string safeVer = Uri.EscapeDataString(payload.ProtocolVersion ?? string.Empty);
            string lockFlag = payload.HasPassword ? "1" : "0";
            return $"{SchemePrefix}ip={safeIp}&port={payload.Port}&roomId={safeRoom}&ver={safeVer}&lock={lockFlag}";
        }

        public static RoomQrParseResult TryParse(string rawQr, string expectedProtocolVersion)
        {
            if (string.IsNullOrWhiteSpace(rawQr))
            {
                return RoomQrParseResult.Fail(ErrorQrMalformed);
            }

            string trimmed = rawQr.Trim();
            if (!trimmed.StartsWith(SchemePrefix, StringComparison.OrdinalIgnoreCase))
            {
                return RoomQrParseResult.Fail(ErrorQrMalformed);
            }

            string query = trimmed.Substring(SchemePrefix.Length);
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] pairs = query.Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                int eq = pairs[i].IndexOf('=');
                if (eq <= 0)
                {
                    return RoomQrParseResult.Fail(ErrorQrMalformed);
                }

                string key = Uri.UnescapeDataString(pairs[i].Substring(0, eq));
                string val = Uri.UnescapeDataString(pairs[i].Substring(eq + 1));
                map[key] = val;
            }

            if (!map.TryGetValue("ip", out string ip) ||
                !map.TryGetValue("port", out string rawPort) ||
                !map.TryGetValue("roomId", out string roomId) ||
                !map.TryGetValue("ver", out string version))
            {
                return RoomQrParseResult.Fail(ErrorQrMalformed);
            }

            if (!int.TryParse(rawPort, out int port) || !LanConnectionEndpoint.TryParse(ip, port, out _))
            {
                return RoomQrParseResult.Fail(ErrorQrMalformed);
            }

            if (string.IsNullOrWhiteSpace(roomId))
            {
                return RoomQrParseResult.Fail(ErrorQrMalformed);
            }

            if (!string.IsNullOrEmpty(expectedProtocolVersion) &&
                !string.Equals(version, expectedProtocolVersion, StringComparison.Ordinal))
            {
                return RoomQrParseResult.Fail(SessionErrorCode.VersionMismatch.ToCodeString());
            }

            bool hasPassword = map.TryGetValue("lock", out string lockVal) && lockVal == "1";
            return RoomQrParseResult.Ok(new RoomQrPayload(ip, port, roomId, version, hasPassword));
        }
    }
}
