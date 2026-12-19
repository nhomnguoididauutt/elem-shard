using System;
using Arena.Core;
using Arena.Session;

namespace Arena.Networking
{
    public sealed class LanClientReconnectController
    {
        private readonly GameClock _clock;
        private readonly double _holdWindowSeconds;
        private double _disconnectStartedAt;
        private double _nextRetryAt;
        private int _attemptIndex;

        public bool IsReconnecting { get; private set; }
        public int AttemptCount => _attemptIndex;
        public string SavedReconnectToken { get; private set; } = string.Empty;
        public double RemainingWindowSeconds => IsReconnecting
            ? Math.Max(0.0, (_disconnectStartedAt + _holdWindowSeconds) - _clock.ElapsedSeconds)
            : 0.0;

        public LanClientReconnectController(GameClock clock, GameConfig config)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            _holdWindowSeconds = config.ReconnectHoldSeconds;
        }

        public void SetReconnectToken(string token)
        {
            SavedReconnectToken = token ?? string.Empty;
        }

        public void BeginReconnect()
        {
            if (string.IsNullOrEmpty(SavedReconnectToken) || IsReconnecting)
            {
                return;
            }

            IsReconnecting = true;
            _disconnectStartedAt = _clock.ElapsedSeconds;
            _attemptIndex = 0;
            _nextRetryAt = _clock.ElapsedSeconds + ReconnectPolicy.RetryBackoffSeconds[0];
        }

        public void MarkConnected()
        {
            IsReconnecting = false;
            _attemptIndex = 0;
        }

        public void Cancel()
        {
            IsReconnecting = false;
            _attemptIndex = 0;
        }

        public bool ShouldRetryNow(out bool expired)
        {
            expired = false;
            if (!IsReconnecting)
            {
                return false;
            }

            if (_clock.ElapsedSeconds >= _disconnectStartedAt + _holdWindowSeconds)
            {
                IsReconnecting = false;
                expired = true;
                return false;
            }

            if (_clock.ElapsedSeconds < _nextRetryAt)
            {
                return false;
            }

            _attemptIndex += 1;
            int backoffIdx = Math.Min(_attemptIndex, ReconnectPolicy.RetryBackoffSeconds.Length - 1);
            _nextRetryAt = _clock.ElapsedSeconds + ReconnectPolicy.RetryBackoffSeconds[backoffIdx];
            return true;
        }

        public static bool IsTerminalReason(string reason)
        {
            if (string.IsNullOrEmpty(reason))
            {
                return false;
            }

            return reason == SessionErrorCode.PasswordInvalid.ToCodeString()
                || reason == SessionErrorCode.VersionMismatch.ToCodeString()
                || reason == SessionErrorCode.RoomFull.ToCodeString()
                || reason == SessionErrorCode.MatchInProgress.ToCodeString()
                || reason == SessionErrorCode.DuplicateConnection.ToCodeString()
                || reason == SessionErrorCode.SessionExpired.ToCodeString()
                || reason == SessionErrorCode.ReconnectTokenInvalid.ToCodeString()
                || reason == SessionErrorCode.HostDisconnected.ToCodeString()
                || reason.IndexOf("shutting down", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
