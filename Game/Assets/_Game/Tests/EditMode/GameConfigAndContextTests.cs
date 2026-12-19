using System.Reflection;
using Arena.Core;
using Arena.Core.Unity;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class GameConfigAndContextTests
    {
        [Test]
        public void HappyPath_DefaultConfig_ComputesExpCapAndTenLevelTotal()
        {
            GameConfig config = GameConfig.CreateDefault();

            Assert.AreEqual(3000, config.CalculateExpCap(5));

            int tenLevelsTotal = 0;
            for (int level = 1; level <= 10; level++)
            {
                tenLevelsTotal += config.CalculateExpRequiredForNextLevel(level);
            }

            Assert.AreEqual(1075, tenLevelsTotal);
        }

        [Test]
        public void HappyPath_GameConfigAsset_ReflectsEditedExpBaseWithoutCodeChanges()
        {
            var asset = ScriptableObject.CreateInstance<GameConfigAsset>();
            try
            {
                FieldInfo expBaseField = typeof(GameConfigAsset).GetField("_expBase", BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.IsNotNull(expBaseField);
                expBaseField.SetValue(asset, 400);

                GameConfig config = asset.ToConfig();

                Assert.AreEqual(400, config.ExpBase);
                Assert.AreEqual(3150, config.CalculateExpCap(5));
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void HappyPath_CoreContextCreate_InitializesAllSubsystems()
        {
            var logger = new InMemoryGameLogger();
            GameConfig config = GameConfig.CreateDefault();

            CoreContext context = CoreContext.Create(42L, config, logger);

            Assert.IsFalse(context.MatchId.IsEmpty);
            Assert.AreSame(config, context.Config);
            Assert.AreSame(logger, context.Logger);
            Assert.AreEqual(42L, context.Random.SessionSeed);
            Assert.AreEqual(0.0, context.Clock.ElapsedSeconds);
        }

        [Test]
        public void Boundary_RoomPlayerLimitsAndEqualBossSpawnTimes_AreValid()
        {
            GameConfig defaultConfig = GameConfig.CreateDefault();
            Assert.AreEqual(2, defaultConfig.MinRoomPlayers);
            Assert.AreEqual(7, defaultConfig.MaxRoomPlayers);
            Assert.AreEqual(1350, defaultConfig.CalculateExpCap(defaultConfig.MinRoomPlayers));
            Assert.AreEqual(4100, defaultConfig.CalculateExpCap(defaultConfig.MaxRoomPlayers));

            var equalBossConfig = new GameConfig(
                expBase: 250,
                expPerPlayer: 550,
                levelExpBase: 40,
                levelExpStep: 15,
                maxArmorCap: 0.75f,
                heartsRequired: 10,
                altarDurationSeconds: 5.0f,
                reviveInvulnerableSeconds: 2.0f,
                bossMinSpawnSeconds: 90.0f,
                bossMaxSpawnSeconds: 90.0f,
                bossEarlyExpRatio: 0.20f,
                arenaWidth: 80.0f,
                arenaHeight: 80.0f,
                minRoomPlayers: 2,
                maxRoomPlayers: 7,
                countdownSeconds: 3.0f,
                loadingTimeoutSeconds: 15.0f,
                reconnectHoldSeconds: 30.0f,
                k2PityTriggerDraws: 6,
                k2PityGuaranteedDraws: 4,
                rarityWeights: new[] { 45f, 30f, 15f, 8f, 2f },
                luckLegendaryBonusPerStack: 0.5f
            );

            Assert.DoesNotThrow(() => GameConfigValidator.Validate(equalBossConfig));
        }

        [Test]
        public void Security_InvalidConfigFields_ThrowErrCoreInvalidConfigWithFieldName()
        {
            GameConfig badExp = CloneWith(expPerPlayer: 0);
            CoreException expEx = Assert.Throws<CoreException>(() => GameConfigValidator.Validate(badExp));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", expEx.Code);
            StringAssert.Contains(nameof(GameConfig.ExpPerPlayer), expEx.Message);

            GameConfig badArmor = CloneWith(maxArmorCap: 1.2f);
            CoreException armorEx = Assert.Throws<CoreException>(() => GameConfigValidator.Validate(badArmor));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", armorEx.Code);
            StringAssert.Contains(nameof(GameConfig.MaxArmorCap), armorEx.Message);

            GameConfig badWeights = CloneWith(rarityWeights: new[] { 40f, 30f, 15f, 8f, 2f });
            CoreException weightsEx = Assert.Throws<CoreException>(() => GameConfigValidator.Validate(badWeights));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", weightsEx.Code);
            StringAssert.Contains(nameof(GameConfig.RarityWeights), weightsEx.Message);

            GameConfig badBoss = CloneWith(bossMinSpawnSeconds: 150f, bossMaxSpawnSeconds: 60f);
            CoreException bossEx = Assert.Throws<CoreException>(() => GameConfigValidator.Validate(badBoss));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", bossEx.Code);
            StringAssert.Contains(nameof(GameConfig.BossMinSpawnSeconds), bossEx.Message);
        }

        [Test]
        public void Security_RoomPlayerCountOutsideTwoToSeven_ThrowsErrCoreInvalidConfig()
        {
            GameConfig onePlayer = CloneWith(minRoomPlayers: 1, maxRoomPlayers: 7);
            CoreException minEx = Assert.Throws<CoreException>(() => GameConfigValidator.Validate(onePlayer));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", minEx.Code);
            StringAssert.Contains(nameof(GameConfig.MinRoomPlayers), minEx.Message);

            GameConfig eightPlayers = CloneWith(minRoomPlayers: 2, maxRoomPlayers: 8);
            CoreException maxEx = Assert.Throws<CoreException>(() => GameConfigValidator.Validate(eightPlayers));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", maxEx.Code);
            StringAssert.Contains(nameof(GameConfig.MaxRoomPlayers), maxEx.Message);

            GameConfig inverted = CloneWith(minRoomPlayers: 5, maxRoomPlayers: 4);
            CoreException invertedEx = Assert.Throws<CoreException>(() => GameConfigValidator.Validate(inverted));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", invertedEx.Code);
            StringAssert.Contains(nameof(GameConfig.MaxRoomPlayers), invertedEx.Message);
        }

        [Test]
        public void DataIntegrity_GameConfigAssetDefault_MatchesGameConfigCreateDefault()
        {
            GameConfig expected = GameConfig.CreateDefault();
            var asset = ScriptableObject.CreateInstance<GameConfigAsset>();
            try
            {
                GameConfig actual = asset.ToConfig();

                Assert.AreEqual(expected.ExpBase, actual.ExpBase);
                Assert.AreEqual(expected.ExpPerPlayer, actual.ExpPerPlayer);
                Assert.AreEqual(expected.LevelExpBase, actual.LevelExpBase);
                Assert.AreEqual(expected.LevelExpStep, actual.LevelExpStep);
                Assert.AreEqual(expected.MaxArmorCap, actual.MaxArmorCap);
                Assert.AreEqual(expected.HeartsRequired, actual.HeartsRequired);
                Assert.AreEqual(expected.AltarDurationSeconds, actual.AltarDurationSeconds);
                Assert.AreEqual(expected.ReviveInvulnerableSeconds, actual.ReviveInvulnerableSeconds);
                Assert.AreEqual(expected.BossMinSpawnSeconds, actual.BossMinSpawnSeconds);
                Assert.AreEqual(expected.BossMaxSpawnSeconds, actual.BossMaxSpawnSeconds);
                Assert.AreEqual(expected.BossEarlyExpRatio, actual.BossEarlyExpRatio);
                Assert.AreEqual(expected.ArenaWidth, actual.ArenaWidth);
                Assert.AreEqual(expected.ArenaHeight, actual.ArenaHeight);
                Assert.AreEqual(expected.MinRoomPlayers, actual.MinRoomPlayers);
                Assert.AreEqual(expected.MaxRoomPlayers, actual.MaxRoomPlayers);
                Assert.AreEqual(expected.CountdownSeconds, actual.CountdownSeconds);
                Assert.AreEqual(expected.LoadingTimeoutSeconds, actual.LoadingTimeoutSeconds);
                Assert.AreEqual(expected.ReconnectHoldSeconds, actual.ReconnectHoldSeconds);
                Assert.AreEqual(expected.K2PityTriggerDraws, actual.K2PityTriggerDraws);
                Assert.AreEqual(expected.K2PityGuaranteedDraws, actual.K2PityGuaranteedDraws);
                Assert.AreEqual(expected.LuckLegendaryBonusPerStack, actual.LuckLegendaryBonusPerStack);
                CollectionAssert.AreEqual(expected.RarityWeights, actual.RarityWeights);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void CoreContext_ExplicitEmptyMatchId_IsRejected()
        {
            var error = Assert.Throws<CoreException>(() =>
                CoreContext.Create(42, GameConfig.CreateDefault(), new InMemoryGameLogger(), MatchId.Empty));
            Assert.AreEqual("ERR_CORE_INVALID_IDENTIFIER", error.Code);
        }

        [Test]
        public void Experience_OverflowCannotWrapIntoNegativeValues()
        {
            var config = CloneWith(expPerPlayer: int.MaxValue);
            var error = Assert.Throws<CoreException>(() => GameConfigValidator.Validate(config));
            StringAssert.Contains(nameof(config.ExpPerPlayer), error.Message);
            Assert.Throws<CoreException>(() => GameConfig.CreateDefault().CalculateExpRequiredForNextLevel(int.MaxValue));
        }

        [Test]
        public void DataIntegrity_MutatingSourceRarityArray_DoesNotAffectGameConfig()
        {
            float[] externalWeights = { 45f, 30f, 15f, 8f, 2f };
            GameConfig config = CloneWith(rarityWeights: externalWeights);

            externalWeights[0] = 99f;
            externalWeights[4] = 0f;

            Assert.AreEqual(45f, config.RarityWeights[0]);
            Assert.AreEqual(2f, config.RarityWeights[4]);
        }

        private static GameConfig CloneWith(
            int expPerPlayer = GameConfigDefaults.ExpPerPlayer,
            float maxArmorCap = GameConfigDefaults.MaxArmorCap,
            float bossMinSpawnSeconds = GameConfigDefaults.BossMinSpawnSeconds,
            float bossMaxSpawnSeconds = GameConfigDefaults.BossMaxSpawnSeconds,
            int minRoomPlayers = GameConfigDefaults.MinRoomPlayers,
            int maxRoomPlayers = GameConfigDefaults.MaxRoomPlayers,
            float[] rarityWeights = null)
        {
            return new GameConfig(
                expBase: GameConfigDefaults.ExpBase,
                expPerPlayer: expPerPlayer,
                levelExpBase: GameConfigDefaults.LevelExpBase,
                levelExpStep: GameConfigDefaults.LevelExpStep,
                maxArmorCap: maxArmorCap,
                heartsRequired: GameConfigDefaults.HeartsRequired,
                altarDurationSeconds: GameConfigDefaults.AltarDurationSeconds,
                reviveInvulnerableSeconds: GameConfigDefaults.ReviveInvulnerableSeconds,
                bossMinSpawnSeconds: bossMinSpawnSeconds,
                bossMaxSpawnSeconds: bossMaxSpawnSeconds,
                bossEarlyExpRatio: GameConfigDefaults.BossEarlyExpRatio,
                arenaWidth: GameConfigDefaults.ArenaWidth,
                arenaHeight: GameConfigDefaults.ArenaHeight,
                minRoomPlayers: minRoomPlayers,
                maxRoomPlayers: maxRoomPlayers,
                countdownSeconds: GameConfigDefaults.CountdownSeconds,
                loadingTimeoutSeconds: GameConfigDefaults.LoadingTimeoutSeconds,
                reconnectHoldSeconds: GameConfigDefaults.ReconnectHoldSeconds,
                k2PityTriggerDraws: GameConfigDefaults.K2PityTriggerDraws,
                k2PityGuaranteedDraws: GameConfigDefaults.K2PityGuaranteedDraws,
                rarityWeights: rarityWeights ?? GameConfigDefaults.CreateDefaultRarityWeights(),
                luckLegendaryBonusPerStack: GameConfigDefaults.LuckLegendaryBonusPerStack
            );
        }
    }
}
