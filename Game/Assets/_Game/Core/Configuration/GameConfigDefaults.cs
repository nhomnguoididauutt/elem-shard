namespace Arena.Core
{
    public static class GameConfigDefaults
    {
        public const int AbsoluteMinRoomPlayers = 2;
        public const int AbsoluteMaxRoomPlayers = 7;

        public const int ExpBase = 250;
        public const int ExpPerPlayer = 550;
        public const int LevelExpBase = 40;
        public const int LevelExpStep = 15;

        public const float MaxArmorCap = 0.75f;
        public const int HeartsRequired = 5;
        public const float AltarDurationSeconds = 5.0f;
        public const float ReviveInvulnerableSeconds = 2.0f;

        public const float BossMinSpawnSeconds = 60.0f;
        public const float BossMaxSpawnSeconds = 120.0f;
        public const float BossEarlyExpRatio = 0.20f;
        // Experimental Boss/Bot/Spawn values — configurable via GameConfig, pending user review.
        public const float BossMaxHpBase = 550.0f;
        public const float BossHpPerPlayer = 120.0f;
        public const float BossArmor = 20.0f;
        public const float BossAttackDamage = 28.0f;
        public const float BossMoveSpeed = 4.2f;
        public const float BossAttackRange = 2.8f;
        public const float BossAttackInterval = 1.15f;

        public const float BotMinDecisionInterval = 0.22f;
        public const float BotMaxDecisionInterval = 0.42f;
        public const float BotAimSpreadDeg = 14.0f;
        public const float BotAttackChance = 0.65f;
        public const float SpawnRingRatio = 0.72f;

        public const float ArenaWidth = 80.0f;
        public const float ArenaHeight = 80.0f;
        public const int MinRoomPlayers = AbsoluteMinRoomPlayers;
        public const int MaxRoomPlayers = AbsoluteMaxRoomPlayers;
        public const float CountdownSeconds = 3.0f;
        public const float LoadingTimeoutSeconds = 15.0f;
        public const float ReconnectHoldSeconds = 30.0f;

        public const int K2PityTriggerDraws = 6;
        public const int K2PityGuaranteedDraws = 4;
        public const float LuckLegendaryBonusPerStack = 0.5f;

        public const float CameraOrthoHeight = 13.5f;
        public const float AimDeadzone = 0.20f;
        public const float AimTapMaxSeconds = 0.15f;
        public const float DefaultCharacterRadius = 0.55f;
        public const float MeleeBaseSweepAngleDeg = 100.0f;
        public const float MeleeExtraProjectileAngleDeg = 18.0f;
        public const float MeleePierceAngleBonusDeg = 20.0f;
        public const float SecondarySlashDamageRatio = 0.40f;

        public const float DotTickIntervalSeconds = 0.50f;
        public const float HardCcMaxContinuousSeconds = 1.50f;
        public const float HardCcImmunitySeconds = 0.50f;
        public const int DefaultExpOrbValue = 25;

        public static float[] CreateDefaultRarityWeights()
        {
            return new[] { 45f, 30f, 15f, 8f, 2f };
        }
    }
}
