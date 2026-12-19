using System;
using System.Linq;
using Arena.Core;
using Arena.Gameplay;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class CardsAndPityTests
    {
        private GameConfig _config;
        private InMemoryGameLogger _logger;
        private GameRandom _random;
        private CardDrawEngine _cards;

        [SetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault();
            _logger = new InMemoryGameLogger();
            _random = new GameRandom(2026L);
            _cards = new CardDrawEngine(_config, _random, _logger);
        }

        [Test]
        public void HappyPath_CardCatalog_Has24Passives16K2And4LegendariesMappedTo8BaElements()
        {
            Assert.AreEqual(24, CardCatalog.Passives.Count);
            Assert.AreEqual(16, CardCatalog.K2Skills.Count);
            Assert.AreEqual(4, CardCatalog.Legendaries.Count);
            Assert.AreEqual(44, CardCatalog.All.Count);

            var elements = CardCatalog.K2Skills.Select(k => k.Element).Distinct().ToList();
            Assert.AreEqual(8, elements.Count, "K2 skills must span exactly the 8 BA elements.");
            Assert.AreEqual(2, CardCatalog.K2Skills.Count(k => k.Element == ElementType.Poison), "Mộc mapped to Poison.");
            Assert.AreEqual(2, CardCatalog.K2Skills.Count(k => k.Element == ElementType.Light), "Quang mapped to Light.");
            Assert.AreEqual(2, CardCatalog.K2Skills.Count(k => k.Element == ElementType.Dark), "Ám mapped to Dark.");
        }

        [Test]
        public void DataIntegrity_ProphetNormalizesFirst_ThenLuckAddsLegendaryPoints()
        {
            float[] weights = CardDrawEngine.ComputeFinalRarityWeights(_config, prophetStacks: 1, luckStacks: 2);
            Assert.AreEqual(5, weights.Length);
            Assert.AreEqual(100f, weights.Sum(), 0.01f);

            // Base: 45, 30, 15, 8, 2 -> Prophet: Epic*1.2=9.6, Leg*1.1=2.2 (sum=101.8) -> normalize -> +1.0% Leg
            float normalizedLegBeforeLuck = (2.2f / 101.8f) * 100f;
            float expectedLeg = normalizedLegBeforeLuck + 1.0f;
            Assert.AreEqual(expectedLeg, weights[(int)CardRarity.Legendary], 0.05f);
            foreach (float w in weights)
            {
                Assert.GreaterOrEqual(w, 0f);
                Assert.LessOrEqual(w, 100f);
            }
        }

        [Test]
        public void Boundary_100kDraws_MatchConfiguredRarityDistributionWithin1Percent()
        {
            var counts = new int[5];
            var rng = _random.GetStream(RandomStream.Cards);
            float[] weights = CardDrawEngine.ComputeFinalRarityWeights(_config, prophetStacks: 0, luckStacks: 0);

            const int totalDraws = 100000;
            for (int i = 0; i < totalDraws; i++)
            {
                counts[rng.NextWeightedIndex(weights)] += 1;
            }

            float[] expectedPct = { 45f, 30f, 15f, 8f, 2f };
            for (int r = 0; r < 5; r++)
            {
                float actualPct = (counts[r] / (float)totalDraws) * 100f;
                Assert.AreEqual(expectedPct[r], actualPct, 1.0f, $"Rarity {r} drifted too far: {actualPct:F2}% vs {expectedPct[r]}%");
            }
        }

        [Test]
        public void HappyPath_RepeatingK2PityCycle_Triggers4GuaranteedDrawsAfter6WithoutK2_AndPersistsAcrossRevival()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var hero = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Hero", def, 0f, 0f)
            {
                PendingUpgradeCount = 12,
                DrawsWithoutK2 = 6
            };

            // Simulate crossing the 6th miss -> guaranteed window activates (4 draws).
            CardDrawEngine.AdvancePityAfterOffer(hero, offerHadK2: false, _config);
            Assert.AreEqual(4, hero.GuaranteedK2Remaining);

            // Simulate revival preserving pity state (and clearing unspent upgrade choices per BA 4.4).
            _cards.ApplyRevivalRules(hero);
            Assert.AreEqual(4, hero.GuaranteedK2Remaining);
            Assert.AreEqual(0, hero.PendingUpgradeCount);

            hero.PendingUpgradeCount = 4;

            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(_cards.TryCreateOffer(hero, out CardOffer offer, out string err), err);
                Assert.IsTrue(offer.Items.Any(item => item.Card.Type == CardType.ActiveK2), $"Guaranteed draw {i + 1} must contain a K2 card.");
                Assert.IsTrue(_cards.TrySelectCard(hero, offer.OfferId, 0, out _).Accepted);
            }

            Assert.AreEqual(0, hero.GuaranteedK2Remaining);
        }

        [Test]
        public void Security_OfferGuard_RejectsNoPendingUpgradeAndDoubleSelection_AndSupportsDoublePick()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var hero = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Hero", def, 0f, 0f)
            {
                PendingUpgradeCount = 0
            };

            Assert.IsFalse(_cards.TryCreateOffer(hero, out _, out string noUpgradeErr));
            Assert.AreEqual(GameplayErrorCode.NoPendingUpgrade.ToCodeString(), noUpgradeErr);

            hero.PendingUpgradeCount = 2;
            Assert.IsTrue(_cards.TryCreateOffer(hero, out CardOffer offer, out _));
            Assert.IsTrue(_cards.TrySelectCard(hero, offer.OfferId, 0, out _).Accepted);

            var dupRes = _cards.TrySelectCard(hero, offer.OfferId, 1, out _);
            Assert.IsFalse(dupRes.Accepted);
            Assert.AreEqual(GameplayErrorCode.InvalidCardSelection.ToCodeString(), dupRes.ErrorCode);

            // Song tuyen: pick 2 distinct cards for 1 upgrade level.
            hero.DoublePickOffersRemaining = 1;
            Assert.IsTrue(_cards.TryCreateOffer(hero, out CardOffer doubleOffer, out _));
            int beforePending = hero.PendingUpgradeCount;
            Assert.IsTrue(_cards.TrySelectCard(hero, doubleOffer.OfferId, 0, out _).Accepted);
            Assert.AreEqual(beforePending, hero.PendingUpgradeCount, "First pick of Song tuyen must not consume level yet.");
            Assert.IsFalse(_cards.TrySelectCard(hero, doubleOffer.OfferId, 0, out _).Accepted, "Same index cannot be picked twice.");
            Assert.IsTrue(_cards.TrySelectCard(hero, doubleOffer.OfferId, 1, out _).Accepted);
            Assert.AreEqual(beforePending - 1, hero.PendingUpgradeCount);
        }

        [Test]
        public void DataIntegrity_LegendaryRevivalOrder_RegressorThenReincarnator()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var hero = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Hero", def, 0f, 0f);
            hero.PendingUpgradeCount = 5;

            _cards.ApplyCardToCombatant(hero, CardCatalog.GetById("P_STRENGTH"));
            _cards.ApplyCardToCombatant(hero, CardCatalog.GetById("L_REGRESSOR"));
            _cards.ApplyCardToCombatant(hero, CardCatalog.GetById("L_REINCARNATOR"));
            _cards.ApplyCardToCombatant(hero, CardCatalog.GetById("K2_FIREBALL"));

            Assert.AreEqual(1, hero.K2Chain.Entries.Count);

            _cards.ApplyRevivalRules(hero);

            Assert.AreEqual(1, hero.Level);
            Assert.AreEqual(0, hero.K2Chain.Entries.Count, "K2 chain must reset on revival.");
            Assert.GreaterOrEqual(hero.OwnedPassives.Count, 1, "Người hồi quy must keep passives.");
            // Base 20 * (1 + 0.10 strength + 0.25 reincarnator) = 27.0
            Assert.AreEqual(27f, hero.Stats.Get(StatId.AttackDamage), 0.05f);
            // Base 150 * (1 + 0.30 reincarnator) = 195.0
            Assert.AreEqual(195f, hero.MaxHp, 0.05f);
        }

        [Test]
        public void Boundary_100kOffersThroughCardDrawEngine_ProducesDistinctCardsAndMatchesWeights()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var hero = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "MonteCarlo", def, 0f, 0f);
            var rarityCounts = new int[5];
            int totalCardsDrawn = 0;

            // 34,000 3-card offers = 102,000 real cards drawn through CardDrawEngine.TryCreateOffer.
            const int totalOffers = 34000;
            for (int i = 0; i < totalOffers; i++)
            {
                hero.PendingUpgradeCount = 1;
                hero.ActiveCardOffer = null;
                hero.DrawsWithoutK2 = 0;
                hero.GuaranteedK2Remaining = 0;
                Assert.IsTrue(_cards.TryCreateOffer(hero, out CardOffer offer, out string err), err);
                Assert.AreEqual(3, offer.Items.Count);
                Assert.AreEqual(3, offer.Items.Select(x => x.Card.Id).Distinct().Count(), "Offer must contain 3 distinct cards.");

                for (int s = 0; s < offer.Items.Count; s++)
                {
                    rarityCounts[(int)offer.Items[s].Card.Rarity] += 1;
                    totalCardsDrawn += 1;
                }
            }

            float[] expectedPct = { 45f, 30f, 15f, 8f, 2f };
            for (int r = 0; r < 5; r++)
            {
                float actualPct = (rarityCounts[r] / (float)totalCardsDrawn) * 100f;
                Assert.AreEqual(expectedPct[r], actualPct, 2.0f, $"Engine rarity {r} drifted: {actualPct:F2}% vs {expectedPct[r]}%");
            }
        }
    }
}
