namespace Arena.Gameplay
{
    public enum GameplayErrorCode
    {
        None = 0,
        CmdOutOfOrder = 1,
        ActionForbiddenInState = 2,
        InvalidCharacterId = 3,
        DamageNegative = 4,
        OrbAlreadyCollected = 5,
        NoPendingUpgrade = 6,
        InvalidCardSelection = 7,
        K2ChainEmpty = 8,
        K2OnCooldown = 9,
        K2DuplicateCast = 10,
        K1OnCooldown = 11,
        ReviveMethodExhausted = 12,
        ReviveLockedInFinalDuel = 13,
        BossAlreadySpawned = 14,
        DevCmdUnauthorized = 15,
        DevInvalidCardId = 16,
        HeartNotOwned = 17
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
                GameplayErrorCode.OrbAlreadyCollected => "ERR_ORB_ALREADY_COLLECTED",
                GameplayErrorCode.NoPendingUpgrade => "ERR_NO_PENDING_UPGRADE",
                GameplayErrorCode.InvalidCardSelection => "ERR_INVALID_CARD_SELECTION",
                GameplayErrorCode.K2ChainEmpty => "ERR_K2_CHAIN_EMPTY",
                GameplayErrorCode.K2OnCooldown => "ERR_K2_ON_COOLDOWN",
                GameplayErrorCode.K2DuplicateCast => "ERR_K2_DUPLICATE_CAST",
                GameplayErrorCode.K1OnCooldown => "ERR_K1_ON_COOLDOWN",
                GameplayErrorCode.ReviveMethodExhausted => "ERR_REVIVE_METHOD_EXHAUSTED",
                GameplayErrorCode.ReviveLockedInFinalDuel => "ERR_REVIVE_LOCKED_IN_FINAL_DUEL",
                GameplayErrorCode.BossAlreadySpawned => "ERR_BOSS_ALREADY_SPAWNED",
                GameplayErrorCode.DevCmdUnauthorized => "ERR_DEV_CMD_UNAUTHORIZED",
                GameplayErrorCode.DevInvalidCardId => "ERR_DEV_INVALID_CARD_ID",
                GameplayErrorCode.HeartNotOwned => "ERR_HEART_NOT_OWNED",
                _ => string.Empty
            };
        }
    }
}
