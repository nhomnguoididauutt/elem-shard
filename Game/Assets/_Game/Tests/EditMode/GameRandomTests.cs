using System;
using Arena.Core;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class GameRandomTests
    {
        [Test]
        public void HappyPath_StreamIsolation_BotsCallsDoNotAffectCardsSequence()
        {
            const long seed = 42L;
            const int cardDraws = 100;

            var randomA = new GameRandom(seed);
            var randomB = new GameRandom(seed);

            DeterministicRng botsB = randomB.GetStream(RandomStream.Bots);
            for (int i = 0; i < 500; i++)
            {
                botsB.NextInt(0, 1000);
            }

            DeterministicRng cardsA = randomA.GetStream(RandomStream.Cards);
            DeterministicRng cardsB = randomB.GetStream(RandomStream.Cards);

            for (int i = 0; i < cardDraws; i++)
            {
                Assert.AreEqual(cardsA.NextInt(0, 10000), cardsB.NextInt(0, 10000), $"Mismatch at draw index {i}");
            }
        }

        [Test]
        public void Boundary_NextIntSingleValueRange_ReturnsMinInclusive()
        {
            var random = new GameRandom(12345L);
            DeterministicRng rng = random.GetStream(RandomStream.Boss);

            for (int i = 0; i < 50; i++)
            {
                Assert.AreEqual(5, rng.NextInt(5, 6));
            }
        }

        [Test]
        public void Security_ZeroSeed_ThrowsErrCoreInvalidSeed()
        {
            CoreException ex = Assert.Throws<CoreException>(() => new GameRandom(0L));
            Assert.AreEqual("ERR_CORE_INVALID_SEED", ex.Code);
        }

        [Test]
        public void Security_InvalidWeights_ThrowErrCoreInvalidConfig()
        {
            var random = new GameRandom(99L);
            DeterministicRng rng = random.GetStream(RandomStream.Cards);

            CoreException emptyEx = Assert.Throws<CoreException>(() => rng.NextWeightedIndex(Array.Empty<float>()));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", emptyEx.Code);

            CoreException negativeEx = Assert.Throws<CoreException>(() => rng.NextWeightedIndex(new[] { 10f, -1f, 5f }));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", negativeEx.Code);

            CoreException zeroSumEx = Assert.Throws<CoreException>(() => rng.NextWeightedIndex(new[] { 0f, 0f, 0f }));
            Assert.AreEqual("ERR_CORE_INVALID_CONFIG", zeroSumEx.Code);
        }

        [Test]
        public void DataIntegrity_RaritySimulation100k_WithinHalfPercentTolerance()
        {
            const int sampleCount = 100000;
            const double tolerancePercent = 0.5;
            GameConfig config = GameConfig.CreateDefault();
            var random = new GameRandom(20261219L);
            DeterministicRng cardRng = random.GetStream(RandomStream.Cards);

            int[] counts = new int[GameConfig.RarityTierCount];
            for (int i = 0; i < sampleCount; i++)
            {
                int tier = cardRng.NextWeightedIndex(config.RarityWeights);
                counts[tier] += 1;
            }

            for (int tier = 0; tier < GameConfig.RarityTierCount; tier++)
            {
                double expectedPercent = config.RarityWeights[tier];
                double actualPercent = (counts[tier] / (double)sampleCount) * 100.0;
                double delta = Math.Abs(actualPercent - expectedPercent);

                Assert.LessOrEqual(
                    delta,
                    tolerancePercent,
                    $"Rarity {(CardRarity)tier} expected {expectedPercent:F2}%, got {actualPercent:F2}% (delta {delta:F3}%)."
                );
            }
        }
    }
}
