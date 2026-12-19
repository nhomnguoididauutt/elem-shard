using Arena.Core;
using Arena.Gameplay;
using Arena.Session;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class K1K2AndStatusTests
    {
        private GameConfig _config;
        private ArenaMap _map;
        private InMemoryGameLogger _logger;
        private GameClock _clock;
        private GameRandom _random;

        [SetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault();
            _map = ArenaMap.CreateDefault(_config);
            _logger = new InMemoryGameLogger();
            _clock = new GameClock(_logger);
            _random = new GameRandom(777L);
        }

        [Test]
        public void HappyPath_ElementMatrix_Matches4BaOpposingPairs()
        {
            Assert.IsTrue(ElementMatrix.AreOpposing(ElementType.Fire, ElementType.Ice));
            Assert.IsTrue(ElementMatrix.AreOpposing(ElementType.Lightning, ElementType.Wind));
            Assert.IsTrue(ElementMatrix.AreOpposing(ElementType.Poison, ElementType.Earth));
            Assert.IsTrue(ElementMatrix.AreOpposing(ElementType.Light, ElementType.Dark));

            Assert.IsFalse(ElementMatrix.AreOpposing(ElementType.Fire, ElementType.Lightning));
            Assert.IsFalse(ElementMatrix.AreOpposing(ElementType.Ice, ElementType.Wind));
            Assert.IsFalse(ElementMatrix.AreOpposing(ElementType.Fire, ElementType.Fire));
        }

        [Test]
        public void HappyPath_K2Chain_DuplicatesAllowed_OpposingReplacesAndKeepsCd_CooldownFormulasExact()
        {
            var manager = new K2ChainManager(_random.GetStream(RandomStream.K2));
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var hero = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Hero", def, 0f, 0f);

            CardDefinition fireball = CardCatalog.GetById("K2_FIREBALL"); // Fire, 6s
            CardDefinition bolt = CardCatalog.GetById("K2_LIGHTNING_BOLT"); // Lightning, 5s
            CardDefinition ice = CardCatalog.GetById("K2_ICE_NEEDLE"); // Ice, 6s

            manager.AddSkill(hero.K2Chain, fireball);
            manager.AddSkill(hero.K2Chain, fireball); // Duplicate copy gets distinct EntryId
            Assert.AreEqual(2, hero.K2Chain.Entries.Count);
            Assert.AreNotEqual(hero.K2Chain.Entries[0].EntryId, hero.K2Chain.Entries[1].EntryId);
            Assert.AreEqual(ElementType.Fire, hero.K2Chain.DominantElement);

            // While on cooldown, opposing replaces chain but preserves cooldown remaining.
            hero.K2Chain.CooldownRemaining = 4.2f;
            bool replaced = manager.AddSkill(hero.K2Chain, ice);
            Assert.IsTrue(replaced);
            Assert.AreEqual(ElementType.Ice, hero.K2Chain.DominantElement);
            Assert.AreEqual(2, hero.K2Chain.Entries.Count, "Opposing replace must add new skill + 1 compatible random skill.");
            Assert.AreEqual(4.2f, hero.K2Chain.CooldownRemaining, 0.001f);

            // Verify 1-skill penalty with cdr = 1.2 (>= 1.0): base 10 * 2 * 1.2 = 24s
            float cdPenalty = K2ChainManager.ComputeCastCooldown(new[] { 10f }, cdr: 1.2f);
            Assert.AreEqual(24f, cdPenalty, 0.001f);

            // Verify 1-skill penalty with cdr < 1.0: base 10 * 2 = 20s
            Assert.AreEqual(20f, K2ChainManager.ComputeCastCooldown(new[] { 10f }, cdr: 0.3f), 0.001f);

            // Verify >=2 skills avg * (1 - cdr) clamped at 0
            Assert.AreEqual(5.5f, K2ChainManager.ComputeCastCooldown(new[] { fireball.BaseCooldown, bolt.BaseCooldown }, cdr: 0f), 0.001f);
            Assert.AreEqual(0f, K2ChainManager.ComputeCastCooldown(new[] { 6f, 8f }, cdr: 1.2f), 0.001f);
        }

        [Test]
        public void Boundary_K2ConsumeIndex0_PromotesNextEntryWithoutReCheckingOpposition_AndDuplicateSeqRejectedAtZeroCd()
        {
            var manager = new K2ChainManager(_random.GetStream(RandomStream.K2));
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var hero = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Hero", def, 0f, 0f);
            var slot = new PlayerSlot(hero.PlayerId, "Hero", 0, isHost: true, isBot: false);
            hero.Stats.AddModifier(new StatModifier("cdr", StatId.CooldownReduction, StatModifierLayer.Flat, 1.2f));

            // Manually build [Fire, Lightning, Wind] where Lightning opposes Wind.
            hero.K2Chain.ForceSeedChain(new[]
            {
                CardCatalog.GetById("K2_FIREBALL"),
                CardCatalog.GetById("K2_LIGHTNING_BOLT"),
                CardCatalog.GetById("K2_WIND_BLADE")
            });

            K2CastResult cast1 = manager.TryTriggerCast(slot, hero, k2CommandSeq: 7u, forcedConsumeIndex: 0, skipConsumeOverride: false);
            Assert.IsTrue(cast1.Accepted);
            Assert.AreEqual(0f, cast1.AppliedCooldownSeconds, 0.001f);
            Assert.AreEqual(2, hero.K2Chain.Entries.Count);
            Assert.AreEqual(ElementType.Lightning, hero.K2Chain.DominantElement, "Next entry must become dominant without clearing Wind.");
            Assert.AreEqual(ElementType.Wind, hero.K2Chain.Entries[1].Card.Element);

            // Re-send exact same seq 7 even though cooldown == 0s (simulating reconnect retry).
            K2CastResult dup = manager.TryTriggerCast(slot, hero, k2CommandSeq: 7u, forcedConsumeIndex: 0, skipConsumeOverride: false);
            Assert.IsFalse(dup.Accepted);
            Assert.AreEqual(GameplayErrorCode.K2DuplicateCast.ToCodeString(), dup.ErrorCode);
            Assert.AreEqual(2, hero.K2Chain.Entries.Count, "Duplicate K2 cast must not consume another skill.");
        }

        [Test]
        public void HappyPath_ActiveK1_All4Characters_WorkAsExpected()
        {
            var combat = new CombatSystem(_config, _map, _clock, _random, _logger);

            CombatantState sword = combat.AddOrUpdateCombatant(PlayerId.NewId(), 0, "Sword", "NV01", RoomState.Playing);
            CombatantState archer = combat.AddOrUpdateCombatant(PlayerId.NewId(), 1, "Archer", "NV02", RoomState.Playing);
            CombatantState mage = combat.AddOrUpdateCombatant(PlayerId.NewId(), 2, "Mage", "NV03", RoomState.Playing);
            CombatantState assassin = combat.AddOrUpdateCombatant(PlayerId.NewId(), 3, "Sin", "NV04", RoomState.Playing);

            Assert.IsTrue(combat.ApplyCommand(sword.PlayerId, 0f, 0f, 1f, 0f, false, RoomState.Playing, pressK1: true).TriggeredK1);
            Assert.Greater(sword.Status.ShieldAmount, 0f);

            archer.SetPosition(0f, 0f);
            Assert.IsTrue(combat.ApplyCommand(archer.PlayerId, 0f, 0f, 1f, 0f, false, RoomState.Playing, pressK1: true).TriggeredK1);
            Assert.Greater(archer.PosX, 1.5f);

            mage.SetPosition(0f, 0f);
            Assert.IsTrue(combat.ApplyCommand(mage.PlayerId, 0f, 0f, 0f, 1f, false, RoomState.Playing, pressK1: true).TriggeredK1);
            Assert.Greater(mage.PosZ, 2.0f);

            Assert.IsTrue(combat.ApplyCommand(assassin.PlayerId, 0f, 0f, 1f, 0f, false, RoomState.Playing, pressK1: true).TriggeredK1);
            Assert.IsTrue(assassin.Status.IsStealthed);
            combat.ApplyCommand(assassin.PlayerId, 0f, 0f, 1f, 0f, true, RoomState.Playing, pressK1: false);
            Assert.IsFalse(assassin.Status.IsStealthed, "Attacking must break stealth immediately.");
        }

        [Test]
        public void Boundary_DotDeliversExactTotalDamage_AndHardCcCapsAt1_5sWith0_5sImmunity()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var target = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Victim", def, 0f, 0f);
            target.CurrentHp = 200f;

            // Total 60 DoT over 1.25s (fractional ticks at 0.5s interval!)
            target.Status.AddDoT(new DoTInstance(PlayerId.NewId(), 60f, 1.25f, 0.5f));
            float dealt = 0f;
            for (int i = 0; i < 40; i++)
            {
                dealt += target.Status.StepDoTs(0.05f, _config);
            }

            Assert.AreEqual(60f, dealt, 0.05f, "Fractional DoT must still deliver exact total damage.");

            // Hard CC cap 1.5s + 0.5s immunity
            target.Status.ApplyCc(CcKind.Stun, 3.0f, strength: 1f);
            Assert.IsTrue(target.Status.IsHardCcActive);
            target.Status.StepCc(1.55f);
            Assert.IsFalse(target.Status.IsHardCcActive, "Continuous hard CC must stop at 1.5s.");
            Assert.IsTrue(target.Status.IsHardCcImmune, "Must grant 0.5s hard CC immunity.");

            // Cannot re-apply stun during immunity.
            target.Status.ApplyCc(CcKind.Freeze, 1.0f, strength: 1f);
            Assert.IsFalse(target.Status.IsHardCcActive);

            // Root stops movement but allows basic attack, K1 & K2.
            target.Status.StepCc(0.6f);
            target.Status.ApplyCc(CcKind.Root, 0.7f, strength: 1f);
            Assert.IsTrue(target.Status.IsMovementBlocked);
            Assert.IsFalse(target.Status.IsHardCcActive, "Root must not disable attacks/K1/K2.");
        }

        [Test]
        public void HappyPath_K2ChainEarnedOrganicallyThroughCardOffers_FusesAndCastsWithoutForceSeed()
        {
            var combat = new CombatSystem(_config, _map, _clock, _random, _logger);
            var playerId = PlayerId.NewId();
            var slot = new PlayerSlot(playerId, "Organic", 0, isHost: true, isBot: false);
            CombatantState hero = combat.AddOrUpdateCombatant(playerId, 0, "Organic", "NV01", RoomState.Playing);

            int k2Picked = 0;
            int maxAttempts = 60;
            for (int i = 0; i < maxAttempts && k2Picked < 2; i++)
            {
                hero.PendingUpgradeCount = 1;
                hero.ActiveCardOffer = null;
                Assert.IsTrue(combat.Cards.TryCreateOffer(hero, out CardOffer offer, out string err), err);
                int pickIndex = 0;
                for (int c = 0; c < offer.Items.Count; c++)
                {
                    if (offer.Items[c].Card.Type == CardType.ActiveK2)
                    {
                        pickIndex = c;
                        k2Picked += 1;
                        break;
                    }
                }

                CardSelectionResult sel = combat.Cards.TrySelectCard(hero, offer.OfferId, pickIndex, out _);
                Assert.IsTrue(sel.Accepted, sel.ErrorCode);
            }

            Assert.GreaterOrEqual(hero.K2Chain.Entries.Count, 1, "Hero must earn at least 1 K2 skill through card offers.");
            K2CastResult cast = combat.TriggerK2(slot, playerId, 1u, 1f, 0f, RoomState.Playing);
            Assert.IsTrue(cast.Accepted, cast.ErrorCode);
            Assert.GreaterOrEqual(cast.CastSkills.Count, 1);
        }
    }
}
