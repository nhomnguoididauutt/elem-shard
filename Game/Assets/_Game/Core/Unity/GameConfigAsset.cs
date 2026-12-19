using UnityEngine;

namespace Arena.Core.Unity
{
    [CreateAssetMenu(fileName = "DefaultGameConfig", menuName = "Arena/Config/GameConfig")]
    public sealed class GameConfigAsset : ScriptableObject
    {
        [Header("Experience & Leveling")]
        [SerializeField] private int _expBase = GameConfigDefaults.ExpBase;
        [SerializeField] private int _expPerPlayer = GameConfigDefaults.ExpPerPlayer;
        [SerializeField] private int _levelExpBase = GameConfigDefaults.LevelExpBase;
        [SerializeField] private int _levelExpStep = GameConfigDefaults.LevelExpStep;

        [Header("Combat & Revival")]
        [SerializeField] [Range(0f, 1f)] private float _maxArmorCap = GameConfigDefaults.MaxArmorCap;
        [SerializeField] private int _heartsRequired = GameConfigDefaults.HeartsRequired;
        [SerializeField] private float _altarDurationSeconds = GameConfigDefaults.AltarDurationSeconds;
        [SerializeField] private float _reviveInvulnerableSeconds = GameConfigDefaults.ReviveInvulnerableSeconds;

        [Header("Boss Event")]
        [SerializeField] private float _bossMinSpawnSeconds = GameConfigDefaults.BossMinSpawnSeconds;
        [SerializeField] private float _bossMaxSpawnSeconds = GameConfigDefaults.BossMaxSpawnSeconds;
        [SerializeField] [Range(0f, 1f)] private float _bossEarlyExpRatio = GameConfigDefaults.BossEarlyExpRatio;

        [Header("Arena & Room")]
        [SerializeField] private float _arenaWidth = GameConfigDefaults.ArenaWidth;
        [SerializeField] private float _arenaHeight = GameConfigDefaults.ArenaHeight;
        [SerializeField] private int _minRoomPlayers = GameConfigDefaults.MinRoomPlayers;
        [SerializeField] private int _maxRoomPlayers = GameConfigDefaults.MaxRoomPlayers;
        [SerializeField] private float _countdownSeconds = GameConfigDefaults.CountdownSeconds;
        [SerializeField] private float _loadingTimeoutSeconds = GameConfigDefaults.LoadingTimeoutSeconds;
        [SerializeField] private float _reconnectHoldSeconds = GameConfigDefaults.ReconnectHoldSeconds;

        [Header("Cards & K2 Pity")]
        [SerializeField] private int _k2PityTriggerDraws = GameConfigDefaults.K2PityTriggerDraws;
        [SerializeField] private int _k2PityGuaranteedDraws = GameConfigDefaults.K2PityGuaranteedDraws;
        [SerializeField] private float[] _rarityWeights = GameConfigDefaults.CreateDefaultRarityWeights();
        [SerializeField] private float _luckLegendaryBonusPerStack = GameConfigDefaults.LuckLegendaryBonusPerStack;

        [Header("Camera, Input & Combat (Module 3)")]
        [SerializeField] private float _cameraOrthoHeight = GameConfigDefaults.CameraOrthoHeight;
        [SerializeField] [Range(0.01f, 0.99f)] private float _aimDeadzone = GameConfigDefaults.AimDeadzone;
        [SerializeField] private float _aimTapMaxSeconds = GameConfigDefaults.AimTapMaxSeconds;
        [SerializeField] private float _defaultCharacterRadius = GameConfigDefaults.DefaultCharacterRadius;
        [SerializeField] [Range(10f, 360f)] private float _meleeBaseSweepAngleDeg = GameConfigDefaults.MeleeBaseSweepAngleDeg;
        [SerializeField] private float _meleeExtraProjectileAngleDeg = GameConfigDefaults.MeleeExtraProjectileAngleDeg;
        [SerializeField] private float _meleePierceAngleBonusDeg = GameConfigDefaults.MeleePierceAngleBonusDeg;
        [SerializeField] [Range(0f, 2f)] private float _secondarySlashDamageRatio = GameConfigDefaults.SecondarySlashDamageRatio;

        [Header("Status, CC & EXP (Module 4)")]
        [SerializeField] private float _dotTickIntervalSeconds = GameConfigDefaults.DotTickIntervalSeconds;
        [SerializeField] private float _hardCcMaxContinuousSeconds = GameConfigDefaults.HardCcMaxContinuousSeconds;
        [SerializeField] private float _hardCcImmunitySeconds = GameConfigDefaults.HardCcImmunitySeconds;
        [SerializeField] private int _defaultExpOrbValue = GameConfigDefaults.DefaultExpOrbValue;

        [Header("Experimental UX-005/006 Tuning (Pending Review)")]
        [SerializeField] private float _bossMaxHpBase = GameConfigDefaults.BossMaxHpBase;
        [SerializeField] private float _bossHpPerPlayer = GameConfigDefaults.BossHpPerPlayer;
        [SerializeField] private float _bossArmor = GameConfigDefaults.BossArmor;
        [SerializeField] private float _bossAttackDamage = GameConfigDefaults.BossAttackDamage;
        [SerializeField] private float _bossMoveSpeed = GameConfigDefaults.BossMoveSpeed;
        [SerializeField] private float _bossAttackRange = GameConfigDefaults.BossAttackRange;
        [SerializeField] private float _bossAttackInterval = GameConfigDefaults.BossAttackInterval;
        [SerializeField] private float _botMinDecisionInterval = GameConfigDefaults.BotMinDecisionInterval;
        [SerializeField] private float _botMaxDecisionInterval = GameConfigDefaults.BotMaxDecisionInterval;
        [SerializeField] private float _botAimSpreadDeg = GameConfigDefaults.BotAimSpreadDeg;
        [SerializeField] [Range(0f, 1f)] private float _botAttackChance = GameConfigDefaults.BotAttackChance;
        [SerializeField] [Range(0.2f, 0.9f)] private float _spawnRingRatio = GameConfigDefaults.SpawnRingRatio;

        public GameConfig ToConfig()
        {
            var config = new GameConfig(
                expBase: _expBase,
                expPerPlayer: _expPerPlayer,
                levelExpBase: _levelExpBase,
                levelExpStep: _levelExpStep,
                maxArmorCap: _maxArmorCap,
                heartsRequired: _heartsRequired,
                altarDurationSeconds: _altarDurationSeconds,
                reviveInvulnerableSeconds: _reviveInvulnerableSeconds,
                bossMinSpawnSeconds: _bossMinSpawnSeconds,
                bossMaxSpawnSeconds: _bossMaxSpawnSeconds,
                bossEarlyExpRatio: _bossEarlyExpRatio,
                arenaWidth: _arenaWidth,
                arenaHeight: _arenaHeight,
                minRoomPlayers: _minRoomPlayers,
                maxRoomPlayers: _maxRoomPlayers,
                countdownSeconds: _countdownSeconds,
                loadingTimeoutSeconds: _loadingTimeoutSeconds,
                reconnectHoldSeconds: _reconnectHoldSeconds,
                k2PityTriggerDraws: _k2PityTriggerDraws,
                k2PityGuaranteedDraws: _k2PityGuaranteedDraws,
                rarityWeights: _rarityWeights,
                luckLegendaryBonusPerStack: _luckLegendaryBonusPerStack,
                cameraOrthoHeight: _cameraOrthoHeight,
                aimDeadzone: _aimDeadzone,
                aimTapMaxSeconds: _aimTapMaxSeconds,
                defaultCharacterRadius: _defaultCharacterRadius,
                meleeBaseSweepAngleDeg: _meleeBaseSweepAngleDeg,
                meleeExtraProjectileAngleDeg: _meleeExtraProjectileAngleDeg,
                meleePierceAngleBonusDeg: _meleePierceAngleBonusDeg,
                secondarySlashDamageRatio: _secondarySlashDamageRatio,
                dotTickIntervalSeconds: _dotTickIntervalSeconds,
                hardCcMaxContinuousSeconds: _hardCcMaxContinuousSeconds,
                hardCcImmunitySeconds: _hardCcImmunitySeconds,
                defaultExpOrbValue: _defaultExpOrbValue,
                bossMaxHpBase: _bossMaxHpBase,
                bossHpPerPlayer: _bossHpPerPlayer,
                bossArmor: _bossArmor,
                bossAttackDamage: _bossAttackDamage,
                bossMoveSpeed: _bossMoveSpeed,
                bossAttackRange: _bossAttackRange,
                bossAttackInterval: _bossAttackInterval,
                botMinDecisionInterval: _botMinDecisionInterval,
                botMaxDecisionInterval: _botMaxDecisionInterval,
                botAimSpreadDeg: _botAimSpreadDeg,
                botAttackChance: _botAttackChance,
                spawnRingRatio: _spawnRingRatio
            );

            GameConfigValidator.Validate(config);
            return config;
        }
    }
}
