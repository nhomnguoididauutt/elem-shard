namespace Arena.Session
{
    public enum SessionErrorCode
    {
        None = 0,
        RoomFull = 1,
        PasswordInvalid = 2,
        VersionMismatch = 3,
        MatchInProgress = 4,
        LanPermissionDenied = 5,
        NotEnoughPlayers = 6,
        ClientNotReady = 7,
        BotSlotOverflow = 8,
        HostDisconnected = 9,
        SessionExpired = 10,
        InvalidRoomConfig = 11,
        InvalidStateTransition = 12,
        SlotNotFound = 13,
        UnauthorizedAction = 14,
        DuplicateConnection = 15,
        ReconnectTokenInvalid = 16
    }

    public static class SessionErrorCodeExtensions
    {
        public static string ToCodeString(this SessionErrorCode errorCode)
        {
            return errorCode switch
            {
                SessionErrorCode.None => string.Empty,
                SessionErrorCode.RoomFull => "ERR_ROOM_FULL",
                SessionErrorCode.PasswordInvalid => "ERR_PASSWORD_INVALID",
                SessionErrorCode.VersionMismatch => "ERR_VERSION_MISMATCH",
                SessionErrorCode.MatchInProgress => "ERR_MATCH_IN_PROGRESS",
                SessionErrorCode.LanPermissionDenied => "ERR_LAN_PERMISSION_DENIED",
                SessionErrorCode.NotEnoughPlayers => "ERR_NOT_ENOUGH_PLAYERS",
                SessionErrorCode.ClientNotReady => "ERR_CLIENT_NOT_READY",
                SessionErrorCode.BotSlotOverflow => "ERR_BOT_SLOT_OVERFLOW",
                SessionErrorCode.HostDisconnected => "ERR_HOST_DISCONNECTED",
                SessionErrorCode.SessionExpired => "ERR_SESSION_EXPIRED",
                SessionErrorCode.InvalidRoomConfig => "ERR_INVALID_ROOM_CONFIG",
                SessionErrorCode.InvalidStateTransition => "ERR_INVALID_STATE_TRANSITION",
                SessionErrorCode.SlotNotFound => "ERR_SLOT_NOT_FOUND",
                SessionErrorCode.UnauthorizedAction => "ERR_UNAUTHORIZED_ACTION",
                SessionErrorCode.DuplicateConnection => "ERR_DUPLICATE_CONNECTION",
                SessionErrorCode.ReconnectTokenInvalid => "ERR_RECONNECT_TOKEN_INVALID",
                _ => "ERR_SESSION_UNKNOWN"
            };
        }
    }

    public readonly struct SessionResult
    {
        public bool Success { get; }
        public string ErrorCode { get; }
        public string Message { get; }

        private SessionResult(bool success, string errorCode, string message)
        {
            Success = success;
            ErrorCode = errorCode;
            Message = message;
        }

        public static SessionResult Ok() => new SessionResult(true, string.Empty, string.Empty);

        public static SessionResult Fail(SessionErrorCode code, string message) =>
            new SessionResult(false, code.ToCodeString(), message ?? string.Empty);
    }
}
