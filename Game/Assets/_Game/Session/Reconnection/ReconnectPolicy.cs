namespace Arena.Session
{
    public static class ReconnectPolicy
    {
        public const float DisconnectWarningSeconds = 3.0f;
        public static readonly float[] RetryBackoffSeconds = { 1.0f, 2.0f, 4.0f, 8.0f };
    }
}
