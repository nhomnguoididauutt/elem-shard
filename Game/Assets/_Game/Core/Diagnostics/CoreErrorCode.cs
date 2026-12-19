namespace Arena.Core
{
    public enum CoreErrorCode
    {
        InvalidSeed = 1,
        InvalidConfig = 2,
        NegativeDeltaTime = 3,
        InvalidIdentifier = 4,
        EntityIdOverflow = 5
    }

    public static class CoreErrorCodeExtensions
    {
        public static string ToCodeString(this CoreErrorCode errorCode)
        {
            return errorCode switch
            {
                CoreErrorCode.InvalidSeed => "ERR_CORE_INVALID_SEED",
                CoreErrorCode.InvalidConfig => "ERR_CORE_INVALID_CONFIG",
                CoreErrorCode.NegativeDeltaTime => "ERR_CORE_NEGATIVE_DELTA",
                CoreErrorCode.InvalidIdentifier => "ERR_CORE_INVALID_IDENTIFIER",
                CoreErrorCode.EntityIdOverflow => "ERR_CORE_ENTITY_ID_OVERFLOW",
                _ => "ERR_CORE_UNKNOWN"
            };
        }
    }
}
