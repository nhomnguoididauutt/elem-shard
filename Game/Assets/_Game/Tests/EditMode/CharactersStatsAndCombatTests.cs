using Arena.Core;
using Arena.Gameplay;
using Arena.Session;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class CharactersStatsAndCombatTests
    {
        private GameConfig _config;
        private InMemoryGameLogger _logger;
        private GameClock _clock;
        private GameRandom _random;
        private ArenaMap _map;

        [SetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault();
            _logger = new InMemoryGameLogger();
            _clock = new GameClock(_logger);
            _random = new GameRandom(42L);
            _map = ArenaMap.CreateDefault(_config);
        }

        [TestCase("NV01")]
        [TestCase("NV02")]
        [TestCase("NV03")]
        [TestCase("NV04")]
        public void BasicAttack_BlockedByThinWall_ButHitsInOpenLane(string character)
        {
            var map = new ArenaMap(80f, 80f, new[] { new ArenaWallRect(0f, 0f, 0.6f, 8f) });
            var combat = new CombatSystem(_config, map, _clock, _random, _logger);
            var actor = combat.AddOrUpdateCombatant(PlayerId.NewId(), 0, "A", character, RoomState.Playing);
            var target = combat.AddOrUpdateCombatant(PlayerId.NewId(), 1, "B", "NV01", RoomState.Playing);
            foreach (float lane in new[] { 0f, 6f })
            {
                actor.SetPosition(-0.86f, lane);
                target.SetPosition(0.86f, lane);
                Assert.IsTrue(combat.ApplyCommand(actor.PlayerId, moveX: 0f, moveY: 0f,
                    aimX: 1f, aimY: 0f, aimTap: false, roomState: RoomState.Playing).TriggeredAttack);
                for (int i = 0; i < 100; i++)
                {
                    _clock.Advance(0.02f);
                    combat.Step(0.02f);
                }
                if (lane == 0f) Assert.AreEqual(target.MaxHp, target.CurrentHp);
                else Assert.Less(target.CurrentHp, target.MaxHp);
            }
        }

        [Test]
        public void HappyPath_CharacterCatalog_HasFourMvpCharacters_AndInvalidIdFallsBackToNV01()
        {
            Assert.AreEqual(4, CharacterCatalog.All.Count);

            CharacterDefinition swordsman = CharacterCatalog.GetOrDefault("NV01", _logger, out bool fb1);
            Assert.IsFalse(fb1);
            Assert.AreEqual("NV01", swordsman.Id);
            Assert.AreEqual(AttackKind.MeleeArc, swordsman.AttackKind);

            CharacterDefinition archer = CharacterCatalog.GetOrDefault("NV02", _logger, out bool fb2);
            Assert.IsFalse(fb2);
            Assert.AreEqual(AttackKind.RangedProjectile, archer.AttackKind);

            CharacterDefinition mage = CharacterCatalog.GetOrDefault("NV03", _logger, out bool fb3);
            Assert.IsFalse(fb3);
            Assert.AreEqual(AttackKind.RangedExplosiveOrb, mage.AttackKind);

            CharacterDefinition assassin = CharacterCatalog.GetOrDefault("NV04", _logger, out bool fb4);
            Assert.IsFalse(fb4);
            Assert.AreEqual(AttackKind.MeleeArc, assassin.AttackKind);

            CharacterDefinition fallback = CharacterCatalog.GetOrDefault("INVALID_CHAR", _logger, out bool fbInvalid);
            Assert.IsTrue(fbInvalid);
            Assert.AreEqual("NV01", fallback.Id);
            Assert.IsTrue(_logger.Entries.Count > 0);
            Assert.AreEqual(GameplayErrorCode.InvalidCharacterId.ToCodeString(), _logger.Entries[0].Code);
        }

        [Test]
        public void HappyPath_RuntimeStats_ComputesAll19StatsInStrictOrderWithDirtyFlag()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var stats = new RuntimeStats(def.BaseStats);

            Assert.AreEqual(19, System.Enum.GetValues(typeof(StatId)).Length);

            int initialCalcs = stats.RecalculationCount;
            Assert.AreEqual(20f, stats.Get(StatId.AttackDamage), 0.001f);
            Assert.AreEqual(initialCalcs, stats.RecalculationCount, "Reading clean stats must not recalculate.");

            stats.AddModifier(new StatModifier("flat_1", StatId.AttackDamage, StatModifierLayer.Flat, 10f));
            stats.AddModifier(new StatModifier("pct_1", StatId.AttackDamage, StatModifierLayer.Percent, 0.25f));
            stats.AddModifier(new StatModifier("special_1", StatId.AttackDamage, StatModifierLayer.Special, 5f));
            stats.AddModifier(new StatModifier("legend_1", StatId.AttackDamage, StatModifierLayer.Legendary, 1.10f));

            // Base(20) + Flat(10) = 30 -> *(1 + 0.25) = 37.5 -> Special(+5) = 42.5 -> Legendary(*1.10) = 46.75
            float computed = stats.Get(StatId.AttackDamage);
            Assert.AreEqual(46.75f, computed, 0.001f);
            Assert.AreEqual(initialCalcs + 1, stats.RecalculationCount);

            Assert.AreEqual(46.75f, stats.Get(StatId.AttackDamage), 0.001f);
            Assert.AreEqual(initialCalcs + 1, stats.RecalculationCount, "Repeated read must use cached value.");
        }

        [Test]
        public void DataIntegrity_DuplicateSwordsmen_HaveIndependentStatsAndMeleeConversion()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var combat = new CombatSystem(_config, _map, _clock, _random, _logger);

            CombatantState playerA = combat.AddOrUpdateCombatant(PlayerId.NewId(), 0, "A", def.Id, RoomState.Playing);
            CombatantState playerB = combat.AddOrUpdateCombatant(PlayerId.NewId(), 1, "B", def.Id, RoomState.Playing);

            playerA.Stats.AddModifier(new StatModifier("proj_up", StatId.ProjectileCount, StatModifierLayer.Flat, 1f));
            playerA.Stats.AddModifier(new StatModifier("dmg_up", StatId.AttackDamage, StatModifierLayer.Percent, 0.20f));
            playerA.Stats.AddModifier(new StatModifier("range_up", StatId.AttackRange, StatModifierLayer.Flat, 1.5f));
            playerA.Stats.AddModifier(new StatModifier("pierce_up", StatId.ProjectilePierce, StatModifierLayer.Flat, 1f));

            MeleeAttackParams meleeA = playerA.GetEffectiveMeleeParams(_config);
            MeleeAttackParams meleeB = playerB.GetEffectiveMeleeParams(_config);

            Assert.AreEqual(2, meleeA.SlashCount, "Player A gets +1 extra slash from ProjectileCount.");
            Assert.AreEqual(1, meleeB.SlashCount, "Player B must stay at base slash count.");
            Assert.AreEqual(24f, playerA.Stats.Get(StatId.AttackDamage), 0.001f);
            Assert.AreEqual(20f, playerB.Stats.Get(StatId.AttackDamage), 0.001f);
            Assert.Greater(meleeA.SlashRadius, meleeB.SlashRadius);
            Assert.Greater(meleeA.SweepAngleDeg, meleeB.SweepAngleDeg);
        }

        [Test]
        public void Boundary_ArmorCapAt75Percent_AndTracksPlayerDamageDealt()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var attacker = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Attacker", def, 0f, 0f);
            var target = new CombatantState(new EntityId(2), PlayerId.NewId(), 1, "Tank", def, 1f, 0f);
            target.Stats.AddModifier(new StatModifier("armor_stack", StatId.Armor, StatModifierLayer.Flat, 80f)); // Base 10 + 80 = 90 (> 75% cap)
            target.CurrentHp = 200f;

            DamageResult result = DamageCalculator.ApplyDamage(
                attacker,
                target,
                rawDamage: 100f,
                _config,
                _clock,
                _random.GetStream(RandomStream.Boss),
                forceCrit: false
            );

            Assert.IsTrue(result.Applied);
            Assert.AreEqual(25, result.FinalDamage);
            Assert.AreEqual(175f, target.CurrentHp, 0.001f);
            Assert.AreEqual(25f, attacker.TotalPlayerDamageDealt, 0.001f);
        }

        [Test]
        public void Security_NegativeDamageRejected_AndBossDamageExcludedFromPlayerDamageDealt()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var attacker = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Attacker", def, 0f, 0f);
            var boss = new CombatantState(new EntityId(2), PlayerId.NewId(), -1, "Boss", def, 1f, 0f, isBoss: true);

            DamageResult negative = DamageCalculator.ApplyDamage(attacker, boss, -10f, _config, _clock, _random.GetStream(RandomStream.Boss), forceCrit: false);
            Assert.IsFalse(negative.Applied);
            Assert.AreEqual(GameplayErrorCode.DamageNegative.ToCodeString(), negative.ErrorCode);

            DamageResult valid = DamageCalculator.ApplyDamage(attacker, boss, 50f, _config, _clock, _random.GetStream(RandomStream.Boss), forceCrit: false);
            Assert.IsTrue(valid.Applied);
            Assert.AreEqual(0f, attacker.TotalPlayerDamageDealt, 0.001f, "Damage against Boss must not count in TotalPlayerDamageDealt.");
        }

        [Test]
        public void Boundary_InvulnerabilityBlocksDamage_AndAttackingRevokesInvulnerability()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var combat = new CombatSystem(_config, _map, _clock, _random, _logger);

            CombatantState attacker = combat.AddOrUpdateCombatant(PlayerId.NewId(), 0, "A", def.Id, RoomState.Playing);
            CombatantState victim = combat.AddOrUpdateCombatant(PlayerId.NewId(), 1, "B", def.Id, RoomState.Playing);
            attacker.SetPosition(0f, 0f);
            victim.SetPosition(1.5f, 0f);

            victim.GrantInvulnerability(_clock.ElapsedSeconds + _config.ReviveInvulnerableSeconds);
            Assert.IsTrue(victim.IsInvulnerable(_clock.ElapsedSeconds));

            DamageResult blocked = DamageCalculator.ApplyDamage(attacker, victim, 50f, _config, _clock, _random.GetStream(RandomStream.Boss), forceCrit: false);
            Assert.IsFalse(blocked.Applied);
            Assert.AreEqual(victim.MaxHp, victim.CurrentHp, 0.001f);

            victim.RevokeInvulnerability();
            Assert.IsFalse(victim.IsInvulnerable(_clock.ElapsedSeconds));

            DamageResult hit = DamageCalculator.ApplyDamage(attacker, victim, 50f, _config, _clock, _random.GetStream(RandomStream.Boss), forceCrit: false);
            Assert.IsTrue(hit.Applied);
            Assert.Less(victim.CurrentHp, victim.MaxHp);
        }

        [Test]
        public void HappyPath_AimTap_AutoAimsNearestLivingEnemyAndExecutesSingleAttack()
        {
            var combat = new CombatSystem(_config, _map, _clock, _random, _logger);
            CombatantState shooter = combat.AddOrUpdateCombatant(PlayerId.NewId(), 0, "Archer", "NV02", RoomState.Playing);
            CombatantState farEnemy = combat.AddOrUpdateCombatant(PlayerId.NewId(), 1, "Far", "NV01", RoomState.Playing);
            CombatantState nearEnemy = combat.AddOrUpdateCombatant(PlayerId.NewId(), 2, "Near", "NV01", RoomState.Playing);

            shooter.SetPosition(0f, 0f);
            farEnemy.SetPosition(0f, 9f);
            nearEnemy.SetPosition(4f, 0f);

            CombatCommandResult result = combat.ApplyCommand(
                shooter.PlayerId,
                moveX: 0f,
                moveY: 0f,
                aimX: 0f,
                aimY: 0f,
                aimTap: true,
                roomState: RoomState.Playing
            );

            Assert.IsTrue(result.Accepted);
            Assert.IsTrue(result.TriggeredAttack);
            Assert.Greater(shooter.AimX, 0.95f, "Auto-aim tap must rotate toward nearer enemy at (4, 0).");
            Assert.AreEqual(1, combat.ActiveProjectileCount);

            for (int i = 0; i < 20; i++)
            {
                _clock.Advance(0.05f);
                combat.Step(0.05f);
            }

            Assert.Less(nearEnemy.CurrentHp, nearEnemy.MaxHp, "Nearest enemy must take damage from auto-aimed projectile.");
            Assert.AreEqual(farEnemy.MaxHp, farEnemy.CurrentHp, 0.001f);
        }

        [Test]
        public void Security_GhostEliminatedOrLoading_RejectsCombatActions()
        {
            var combat = new CombatSystem(_config, _map, _clock, _random, _logger);
            CombatantState hero = combat.AddOrUpdateCombatant(PlayerId.NewId(), 0, "Hero", "NV02", RoomState.Playing);

            CombatCommandResult loadingRes = combat.ApplyCommand(hero.PlayerId, 1f, 0f, 1f, 0f, true, RoomState.Loading);
            Assert.IsFalse(loadingRes.Accepted);
            Assert.AreEqual(GameplayErrorCode.ActionForbiddenInState.ToCodeString(), loadingRes.ErrorCode);

            hero.LifeState = LifeState.Ghost;
            CombatCommandResult ghostAttack = combat.ApplyCommand(hero.PlayerId, 0f, 0f, 1f, 0f, true, RoomState.Playing);
            Assert.IsFalse(ghostAttack.Accepted);
            Assert.AreEqual(GameplayErrorCode.ActionForbiddenInState.ToCodeString(), ghostAttack.ErrorCode);

            hero.LifeState = LifeState.Eliminated;
            CombatCommandResult deadAttack = combat.ApplyCommand(hero.PlayerId, 0f, 0f, 1f, 0f, true, RoomState.Playing);
            Assert.IsFalse(deadAttack.Accepted);
            Assert.AreEqual(GameplayErrorCode.ActionForbiddenInState.ToCodeString(), deadAttack.ErrorCode);
        }
    }
}
