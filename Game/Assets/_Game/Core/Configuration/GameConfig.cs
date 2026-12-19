using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Arena.Core
{
    public sealed class GameConfig
    {
        public const int RarityTierCount = 5;

        private readonly ReadOnlyCollection<float> _rarityWeights;

        public int ExpBase { get; }
        public int ExpPerPlayer { get; }
        public int LevelExpBase { get; }
        public int LevelExpStep { get; }
        public float MaxArmorCap { get; }
        public int HeartsRequired { get; }
        public float AltarDurationSeconds { get; }
        public float ReviveInvulnerableSeconds { get; }
        public float BossMinSpawnSeconds { get; }
        public float BossMaxSpawnSeconds { get; }
        public float BossEarlyExpRatio { get; }
        public float ArenaWidth { get; }
        public float ArenaHeight { get; }
        public int MinRoomPlayers { get; }
        public int MaxRoomPlayers { get; }
        public float CountdownSeconds { get; }
        public float LoadingTimeoutSeconds { get; }
        public float ReconnectHoldSeconds { get; }
        public int K2PityTriggerDraws { get; }
        public int K2PityGuaranteedDraws { get; }
        public IReadOnlyList<float> RarityWeights => _rarityWeights;
        public float LuckLegendaryBonusPerStack { get; }
        public float CameraOrthoHeight { get; }
        public float AimDeadzone { get; }
        public float AimTapMaxSeconds { get; }
        public float DefaultCharacterRadius { get; }
        public float MeleeBaseSweepAngleDeg { get; }
        public float MeleeExtraProjectileAngleDeg { get; }
        public float MeleePierceAngleBonusDeg { get; }
        public float SecondarySlashDamageRatio { get; }
        public float DotTickIntervalSeconds { get; }
        public float HardCcMaxContinuousSeconds { get; }
        public float HardCcImmunitySeconds { get; }
        public int DefaultExpOrbValue { get; }
        public float BossMaxHpBase { get; }
        public float BossHpPerPlayer { get; }
        public float BossArmor { get; }
        public float BossAttackDamage { get; }
        public float BossMoveSpeed { get; }
        public float BossAttackRange { get; }
        public float BossAttackInterval { get; }
        public float BotMinDecisionInterval { get; }
        public float BotMaxDecisionInterval { get; }
        public float BotAimSpreadDeg { get; }
        public float BotAttackChance { get; }
        public float SpawnRingRatio { get; }

        public GameConfig(
            int expBase,
            int expPerPlayer,
            int levelExpBase,
            int levelExpStep,
            float maxArmorCap,
            int heartsRequired,
            float altarDurationSeconds,
            float reviveInvulnerableSeconds,
            float bossMinSpawnSeconds,
            float bossMaxSpawnSeconds,
            float bossEarlyExpRatio,
            float arenaWidth,
            float arenaHeight,
            int minRoomPlayers,
            int maxRoomPlayers,
            float countdownSeconds,
            float loadingTimeoutSeconds,
            float reconnectHoldSeconds,
            int k2PityTriggerDraws,
            int k2PityGuaranteedDraws,
            IReadOnlyList<float> rarityWeights,
            float luckLegendaryBonusPerStack,
            float cameraOrthoHeight = GameConfigDefaults.CameraOrthoHeight,
            float aimDeadzone = GameConfigDefaults.AimDeadzone,
            float aimTapMaxSeconds = GameConfigDefaults.AimTapMaxSeconds,
            float defaultCharacterRadius = GameConfigDefaults.DefaultCharacterRadius,
            float meleeBaseSweepAngleDeg = GameConfigDefaults.MeleeBaseSweepAngleDeg,
            float meleeExtraProjectileAngleDeg = GameConfigDefaults.MeleeExtraProjectileAngleDeg,
            float meleePierceAngleBonusDeg = GameConfigDefaults.MeleePierceAngleBonusDeg,
            float secondarySlashDamageRatio = GameConfigDefaults.SecondarySlashDamageRatio,
            float dotTickIntervalSeconds = GameConfigDefaults.DotTickIntervalSeconds,
            float hardCcMaxContinuousSeconds = GameConfigDefaults.HardCcMaxContinuousSeconds,
            float hardCcImmunitySeconds = GameConfigDefaults.HardCcImmunitySeconds,
            int defaultExpOrbValue = GameConfigDefaults.DefaultExpOrbValue,
            float bossMaxHpBase = GameConfigDefaults.BossMaxHpBase,
            float bossHpPerPlayer = GameConfigDefaults.BossHpPerPlayer,
            float bossArmor = GameConfigDefaults.BossArmor,
            float bossAttackDamage = GameConfigDefaults.BossAttackDamage,
            float bossMoveSpeed = GameConfigDefaults.BossMoveSpeed,
            float bossAttackRange = GameConfigDefaults.BossAttackRange,
            float bossAttackInterval = GameConfigDefaults.BossAttackInterval,
            float botMinDecisionInterval = GameConfigDefaults.BotMinDecisionInterval,
            float botMaxDecisionInterval = GameConfigDefaults.BotMaxDecisionInterval,
            float botAimSpreadDeg = GameConfigDefaults.BotAimSpreadDeg,
            float botAttackChance = GameConfigDefaults.BotAttackChance,
            float spawnRingRatio = GameConfigDefaults.SpawnRingRatio)
        {
            ExpBase = expBase;
            ExpPerPlayer = expPerPlayer;
            LevelExpBase = levelExpBase;
            LevelExpStep = levelExpStep;
            MaxArmorCap = maxArmorCap;
            HeartsRequired = heartsRequired;
            AltarDurationSeconds = altarDurationSeconds;
            ReviveInvulnerableSeconds = reviveInvulnerableSeconds;
            BossMinSpawnSeconds = bossMinSpawnSeconds;
            BossMaxSpawnSeconds = bossMaxSpawnSeconds;
            BossEarlyExpRatio = bossEarlyExpRatio;
            ArenaWidth = arenaWidth;
            ArenaHeight = arenaHeight;
            MinRoomPlayers = minRoomPlayers;
            MaxRoomPlayers = maxRoomPlayers;
            CountdownSeconds = countdownSeconds;
            LoadingTimeoutSeconds = loadingTimeoutSeconds;
            ReconnectHoldSeconds = reconnectHoldSeconds;
            K2PityTriggerDraws = k2PityTriggerDraws;
            K2PityGuaranteedDraws = k2PityGuaranteedDraws;
            LuckLegendaryBonusPerStack = luckLegendaryBonusPerStack;
            CameraOrthoHeight = cameraOrthoHeight;
            AimDeadzone = aimDeadzone;
            AimTapMaxSeconds = aimTapMaxSeconds;
            DefaultCharacterRadius = defaultCharacterRadius;
            MeleeBaseSweepAngleDeg = meleeBaseSweepAngleDeg;
            MeleeExtraProjectileAngleDeg = meleeExtraProjectileAngleDeg;
            MeleePierceAngleBonusDeg = meleePierceAngleBonusDeg;
            SecondarySlashDamageRatio = secondarySlashDamageRatio;
            DotTickIntervalSeconds = dotTickIntervalSeconds;
            HardCcMaxContinuousSeconds = hardCcMaxContinuousSeconds;
            HardCcImmunitySeconds = hardCcImmunitySeconds;
            DefaultExpOrbValue = defaultExpOrbValue;
            BossMaxHpBase = bossMaxHpBase;
            BossHpPerPlayer = bossHpPerPlayer;
            BossArmor = bossArmor;
            BossAttackDamage = bossAttackDamage;
            BossMoveSpeed = bossMoveSpeed;
            BossAttackRange = bossAttackRange;
            BossAttackInterval = bossAttackInterval;
            BotMinDecisionInterval = botMinDecisionInterval;
            BotMaxDecisionInterval = botMaxDecisionInterval;
            BotAimSpreadDeg = botAimSpreadDeg;
            BotAttackChance = botAttackChance;
            SpawnRingRatio = spawnRingRatio;

            if (rarityWeights == null)
            {
                _rarityWeights = new ReadOnlyCollection<float>(Array.Empty<float>());
            }
            else
            {
                float[] copy = new float[rarityWeights.Count];
                for (int i = 0; i < rarityWeights.Count; i++)
                {
                    copy[i] = rarityWeights[i];
                }

                _rarityWeights = new ReadOnlyCollection<float>(copy);
            }
        }

        public static GameConfig CreateDefault()
        {
            var config = new GameConfig(
                expBase: GameConfigDefaults.ExpBase,
                expPerPlayer: GameConfigDefaults.ExpPerPlayer,
                levelExpBase: GameConfigDefaults.LevelExpBase,
                levelExpStep: GameConfigDefaults.LevelExpStep,
                maxArmorCap: GameConfigDefaults.MaxArmorCap,
                heartsRequired: GameConfigDefaults.HeartsRequired,
                altarDurationSeconds: GameConfigDefaults.AltarDurationSeconds,
                reviveInvulnerableSeconds: GameConfigDefaults.ReviveInvulnerableSeconds,
                bossMinSpawnSeconds: GameConfigDefaults.BossMinSpawnSeconds,
                bossMaxSpawnSeconds: GameConfigDefaults.BossMaxSpawnSeconds,
                bossEarlyExpRatio: GameConfigDefaults.BossEarlyExpRatio,
                arenaWidth: GameConfigDefaults.ArenaWidth,
                arenaHeight: GameConfigDefaults.ArenaHeight,
                minRoomPlayers: GameConfigDefaults.MinRoomPlayers,
                maxRoomPlayers: GameConfigDefaults.MaxRoomPlayers,
                countdownSeconds: GameConfigDefaults.CountdownSeconds,
                loadingTimeoutSeconds: GameConfigDefaults.LoadingTimeoutSeconds,
                reconnectHoldSeconds: GameConfigDefaults.ReconnectHoldSeconds,
                k2PityTriggerDraws: GameConfigDefaults.K2PityTriggerDraws,
                k2PityGuaranteedDraws: GameConfigDefaults.K2PityGuaranteedDraws,
                rarityWeights: GameConfigDefaults.CreateDefaultRarityWeights(),
                luckLegendaryBonusPerStack: GameConfigDefaults.LuckLegendaryBonusPerStack,
                cameraOrthoHeight: GameConfigDefaults.CameraOrthoHeight,
                aimDeadzone: GameConfigDefaults.AimDeadzone,
                aimTapMaxSeconds: GameConfigDefaults.AimTapMaxSeconds,
                defaultCharacterRadius: GameConfigDefaults.DefaultCharacterRadius,
                meleeBaseSweepAngleDeg: GameConfigDefaults.MeleeBaseSweepAngleDeg,
                meleeExtraProjectileAngleDeg: GameConfigDefaults.MeleeExtraProjectileAngleDeg,
                meleePierceAngleBonusDeg: GameConfigDefaults.MeleePierceAngleBonusDeg,
                secondarySlashDamageRatio: GameConfigDefaults.SecondarySlashDamageRatio,
                dotTickIntervalSeconds: GameConfigDefaults.DotTickIntervalSeconds,
                hardCcMaxContinuousSeconds: GameConfigDefaults.HardCcMaxContinuousSeconds,
                hardCcImmunitySeconds: GameConfigDefaults.HardCcImmunitySeconds,
                defaultExpOrbValue: GameConfigDefaults.DefaultExpOrbValue,
                bossMaxHpBase: GameConfigDefaults.BossMaxHpBase,
                bossHpPerPlayer: GameConfigDefaults.BossHpPerPlayer,
                bossArmor: GameConfigDefaults.BossArmor,
                bossAttackDamage: GameConfigDefaults.BossAttackDamage,
                bossMoveSpeed: GameConfigDefaults.BossMoveSpeed,
                bossAttackRange: GameConfigDefaults.BossAttackRange,
                bossAttackInterval: GameConfigDefaults.BossAttackInterval,
                botMinDecisionInterval: GameConfigDefaults.BotMinDecisionInterval,
                botMaxDecisionInterval: GameConfigDefaults.BotMaxDecisionInterval,
                botAimSpreadDeg: GameConfigDefaults.BotAimSpreadDeg,
                botAttackChance: GameConfigDefaults.BotAttackChance,
                spawnRingRatio: GameConfigDefaults.SpawnRingRatio
            );

            GameConfigValidator.Validate(config);
            return config;
        }

        public int CalculateExpCap(int participantCount)
        {
            if (participantCount < MinRoomPlayers || participantCount > MaxRoomPlayers)
            {
                throw new CoreException(
                    CoreErrorCode.InvalidConfig,
                    $"participantCount ({participantCount}) must be within [{MinRoomPlayers}, {MaxRoomPlayers}]."
                );
            }

            return ExpTotal(ExpBase, ExpPerPlayer, participantCount, nameof(ExpPerPlayer));
        }

        public int CalculateExpRequiredForNextLevel(int currentLevel)
        {
            if (currentLevel < 1)
            {
                throw new CoreException(
                    CoreErrorCode.InvalidConfig,
                    $"currentLevel ({currentLevel}) must be >= 1."
                );
            }

            return ExpTotal(LevelExpBase, LevelExpStep, currentLevel - 1, nameof(LevelExpStep));
        }

        private static int ExpTotal(int initial, int increment, int count, string field)
        {
            long total = initial + (long)increment * count;
            if (total > int.MaxValue)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, $"{field} produces an EXP total above Int32.MaxValue.");
            }
            return (int)total;
        }
    }

    public static class GameConfigValidator
    {
        private const float WeightSumTolerance = 0.01f;

        public static void Validate(GameConfig config)
        {
            if (config == null)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, "GameConfig cannot be null.");
            }

            RequirePositive(config.ExpBase, nameof(config.ExpBase));
            RequirePositive(config.ExpPerPlayer, nameof(config.ExpPerPlayer));
            RequirePositive(config.LevelExpBase, nameof(config.LevelExpBase));
            RequireNonNegative(config.LevelExpStep, nameof(config.LevelExpStep));
            RequireFiniteRange(config.MaxArmorCap, 0f, 1f, nameof(config.MaxArmorCap));
            RequirePositive(config.HeartsRequired, nameof(config.HeartsRequired));
            RequireFinitePositive(config.AltarDurationSeconds, nameof(config.AltarDurationSeconds));
            RequireFiniteNonNegative(config.ReviveInvulnerableSeconds, nameof(config.ReviveInvulnerableSeconds));
            RequireFiniteNonNegative(config.BossMinSpawnSeconds, nameof(config.BossMinSpawnSeconds));
            RequireFiniteNonNegative(config.BossMaxSpawnSeconds, nameof(config.BossMaxSpawnSeconds));

            if (config.BossMinSpawnSeconds > config.BossMaxSpawnSeconds)
            {
                throw new CoreException(
                    CoreErrorCode.InvalidConfig,
                    $"{nameof(config.BossMinSpawnSeconds)} ({config.BossMinSpawnSeconds}) cannot exceed {nameof(config.BossMaxSpawnSeconds)} ({config.BossMaxSpawnSeconds})."
                );
            }

            RequireFiniteRange(config.BossEarlyExpRatio, 0f, 1f, nameof(config.BossEarlyExpRatio));
            RequireFinitePositive(config.ArenaWidth, nameof(config.ArenaWidth));
            RequireFinitePositive(config.ArenaHeight, nameof(config.ArenaHeight));
            if (config.MinRoomPlayers < GameConfigDefaults.AbsoluteMinRoomPlayers)
            {
                throw new CoreException(
                    CoreErrorCode.InvalidConfig,
                    $"{nameof(config.MinRoomPlayers)} ({config.MinRoomPlayers}) must be >= {GameConfigDefaults.AbsoluteMinRoomPlayers}."
                );
            }

            if (config.MaxRoomPlayers > GameConfigDefaults.AbsoluteMaxRoomPlayers)
            {
                throw new CoreException(
                    CoreErrorCode.InvalidConfig,
                    $"{nameof(config.MaxRoomPlayers)} ({config.MaxRoomPlayers}) must be <= {GameConfigDefaults.AbsoluteMaxRoomPlayers}."
                );
            }

            if (config.MaxRoomPlayers < config.MinRoomPlayers)
            {
                throw new CoreException(
                    CoreErrorCode.InvalidConfig,
                    $"{nameof(config.MaxRoomPlayers)} ({config.MaxRoomPlayers}) must be >= {nameof(config.MinRoomPlayers)} ({config.MinRoomPlayers})."
                );
            }

            // Reject impossible room budgets before starting the match.
            config.CalculateExpCap(config.MaxRoomPlayers);
            RequireFiniteNonNegative(config.CountdownSeconds, nameof(config.CountdownSeconds));
            RequireFinitePositive(config.LoadingTimeoutSeconds, nameof(config.LoadingTimeoutSeconds));
            RequireFinitePositive(config.ReconnectHoldSeconds, nameof(config.ReconnectHoldSeconds));
            RequirePositive(config.K2PityTriggerDraws, nameof(config.K2PityTriggerDraws));
            RequirePositive(config.K2PityGuaranteedDraws, nameof(config.K2PityGuaranteedDraws));
            RequireFiniteNonNegative(config.LuckLegendaryBonusPerStack, nameof(config.LuckLegendaryBonusPerStack));
            RequireFinitePositive(config.CameraOrthoHeight, nameof(config.CameraOrthoHeight));
            RequireFiniteRange(config.AimDeadzone, 0.01f, 0.99f, nameof(config.AimDeadzone));
            RequireFinitePositive(config.AimTapMaxSeconds, nameof(config.AimTapMaxSeconds));
            RequireFinitePositive(config.DefaultCharacterRadius, nameof(config.DefaultCharacterRadius));
            RequireFiniteRange(config.MeleeBaseSweepAngleDeg, 10f, 360f, nameof(config.MeleeBaseSweepAngleDeg));
            RequireFiniteNonNegative(config.MeleeExtraProjectileAngleDeg, nameof(config.MeleeExtraProjectileAngleDeg));
            RequireFiniteNonNegative(config.MeleePierceAngleBonusDeg, nameof(config.MeleePierceAngleBonusDeg));
            RequireFiniteRange(config.SecondarySlashDamageRatio, 0f, 2f, nameof(config.SecondarySlashDamageRatio));
            RequireFinitePositive(config.DotTickIntervalSeconds, nameof(config.DotTickIntervalSeconds));
            RequireFinitePositive(config.HardCcMaxContinuousSeconds, nameof(config.HardCcMaxContinuousSeconds));
            RequireFiniteNonNegative(config.HardCcImmunitySeconds, nameof(config.HardCcImmunitySeconds));
            RequirePositive(config.DefaultExpOrbValue, nameof(config.DefaultExpOrbValue));

            if (config.RarityWeights == null || config.RarityWeights.Count != GameConfig.RarityTierCount)
            {
                throw new CoreException(
                    CoreErrorCode.InvalidConfig,
                    $"{nameof(config.RarityWeights)} must contain exactly {GameConfig.RarityTierCount} entries."
                );
            }

            float weightSum = 0f;
            for (int i = 0; i < config.RarityWeights.Count; i++)
            {
                float weight = config.RarityWeights[i];
                if (float.IsNaN(weight) || float.IsInfinity(weight) || weight < 0f)
                {
                    throw new CoreException(
                        CoreErrorCode.InvalidConfig,
                        $"{nameof(config.RarityWeights)}[{i}] must be a finite number >= 0."
                    );
                }

                weightSum += weight;
            }

            if (Math.Abs(weightSum - 100f) > WeightSumTolerance)
            {
                throw new CoreException(
                    CoreErrorCode.InvalidConfig,
                    $"{nameof(config.RarityWeights)} sum ({weightSum}) must equal 100."
                );
            }
        }

        private static void RequirePositive(int value, string fieldName)
        {
            if (value <= 0)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, $"{fieldName} ({value}) must be > 0.");
            }
        }

        private static void RequireNonNegative(int value, string fieldName)
        {
            if (value < 0)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, $"{fieldName} ({value}) must be >= 0.");
            }
        }

        private static void RequireFinitePositive(float value, string fieldName)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, $"{fieldName} ({value}) must be a finite number > 0.");
            }
        }

        private static void RequireFiniteNonNegative(float value, string fieldName)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
            {
                throw new CoreException(CoreErrorCode.InvalidConfig, $"{fieldName} ({value}) must be a finite number >= 0.");
            }
        }

        private static void RequireFiniteRange(float value, float min, float max, string fieldName)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < min || value > max)
            {
                throw new CoreException(
                    CoreErrorCode.InvalidConfig,
                    $"{fieldName} ({value}) must be a finite number within [{min}, {max}]."
                );
            }
        }
    }
}
