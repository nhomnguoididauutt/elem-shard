namespace Arena.Gameplay
{
    public enum GameplayErrorCode
    {
        None = 0,
        CmdOutOfOrder = 1,
        ActionForbiddenInState = 2,
        InvalidCharacterId = 3,
        DamageNegative = 4
    }

    public static class GameplayErrorCodeExtensions
    {
        public static string ToCodeString(this GameplayErrorCode code)
        {
            return code switch
            {
                GameplayErrorCode.CmdOutOfOrder => "ERR_CMD_OUT_OF_ORDER",
                GameplayErrorCode.ActionForbiddenInState => "ERR_ACTION_FORBIDDEN_IN_STATE",
                GameplayErrorCode.InvalidCharacterId => "ERR_INVALID_CHARACTER_ID",
                GameplayErrorCode.DamageNegative => "ERR_DAMAGE_NEGATIVE",
                _ => string.Empty
            };
        }
    }
}
