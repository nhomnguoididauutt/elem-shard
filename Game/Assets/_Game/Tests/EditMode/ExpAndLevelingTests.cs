using System.Linq;
using Arena.Core;
using Arena.Gameplay;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class ExpAndLevelingTests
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
            _random = new GameRandom(101L);
        }

        [Test]
        public void HappyPath_ExpTable_SpawnsExactExpCapOutsideWalls()
        {
            var table = new ExpOrbTable(_config, _map, _random);
            table.InitializeForMatch(5);

            Assert.AreEqual(3000, table.ExpCap);
            Assert.AreEqual(3000, table.RemainingGroundExp);

            var orbs = table.GetUncollectedOrbs();
            Assert.AreEqual(3000, orbs.Sum(o => o.Value));
            for (int i = 0; i < orbs.Count; i++)
            {
                Assert.IsFalse(_map.OverlapsAnyWall(orbs[i].PosX, orbs[i].PosZ, 0.2f), $"Orb {orbs[i].OrbId} overlaps wall.");
            }
        }

        [Test]
        public void Boundary_ContestedPickup_CloserWinsThenSmallerEntityId_DoublePickupRejected()
        {
            var table = new ExpOrbTable(_config, _map, _random);
            table.InitializeEmptyForTesting(100);
            uint orbId = table.AddOrbForTesting(0f, 0f, 20);

            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var closer = new CombatantState(new EntityId(2), PlayerId.NewId(), 0, "Closer", def, 0.5f, 0f);
            var farther = new CombatantState(new EntityId(1), PlayerId.NewId(), 1, "Farther", def, 1.2f, 0f);

            var pickups = table.CollectInTick(new[] { farther, closer });
            Assert.AreEqual(1, pickups.Count);
            Assert.AreEqual(closer.PlayerId, pickups[0].PlayerId);
            Assert.AreEqual(20, closer.CurrentExp);
            Assert.AreEqual(0, farther.CurrentExp);

            var dup = table.TryCollectOrb(farther, orbId);
            Assert.IsFalse(dup.Collected);
            Assert.AreEqual(GameplayErrorCode.OrbAlreadyCollected.ToCodeString(), dup.ErrorCode);

            // Tie distance -> smaller EntityId wins.
            uint tieOrb = table.AddOrbForTesting(5f, 0f, 15);
            var highId = new CombatantState(new EntityId(10), PlayerId.NewId(), 2, "High", def, 5.5f, 0f);
            var lowId = new CombatantState(new EntityId(5), PlayerId.NewId(), 3, "Low", def, 5.5f, 0f);
            var tiePickups = table.CollectInTick(new[] { highId, lowId });
            Assert.AreEqual(1, tiePickups.Count);
            Assert.AreEqual(lowId.PlayerId, tiePickups[0].PlayerId);
            Assert.AreEqual(tieOrb, tiePickups[0].OrbId);
        }

        [Test]
        public void Security_GhostCannotCollectExpOrb()
        {
            var table = new ExpOrbTable(_config, _map, _random);
            table.InitializeEmptyForTesting(100);
            uint orbId = table.AddOrbForTesting(0f, 0f, 25);

            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var ghost = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Ghost", def, 0f, 0f)
            {
                LifeState = LifeState.Ghost
            };

            var res = table.TryCollectOrb(ghost, orbId);
            Assert.IsFalse(res.Collected);
            Assert.AreEqual(GameplayErrorCode.ActionForbiddenInState.ToCodeString(), res.ErrorCode);
            Assert.AreEqual(25, table.RemainingGroundExp);
        }

        [Test]
        public void HappyPath_1075Exp_GrantsLevel11And10PendingUpgrades_AndRefillOnlyOnce()
        {
            var table = new ExpOrbTable(_config, _map, _random);
            table.InitializeEmptyForTesting(2000);
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var hero = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Hero", def, 0f, 0f);

            int gainedLevels = ExpOrbTable.GrantExp(hero, 1075, _config);
            Assert.AreEqual(10, gainedLevels);
            Assert.AreEqual(11, hero.Level);
            Assert.AreEqual(10, hero.PendingUpgradeCount);
            Assert.AreEqual(0, hero.CurrentExp);

            table.AddOrbForTesting(1f, 1f, 400);
            Assert.AreEqual(1600, table.RefillToCapOnce());
            Assert.AreEqual(2000, table.RemainingGroundExp);
            Assert.AreEqual(0, table.RefillToCapOnce(), "Second refill must add 0 EXP.");
        }

        [Test]
        public void HappyPath_DirectBossLevelUp_KeepsExactProgressPercentage()
        {
            CharacterDefinition def = CharacterCatalog.GetOrDefault("NV01", _logger, out _);
            var hero = new CombatantState(new EntityId(1), PlayerId.NewId(), 0, "Hero", def, 0f, 0f);
            // Level 1 needs 40 EXP -> 20 EXP = 50% progress. Level 2 needs 55 EXP -> 50% = 28 (rounded).
            ExpOrbTable.GrantExp(hero, 20, _config);
            Assert.AreEqual(1, hero.Level);
            Assert.AreEqual(20, hero.CurrentExp);

            ExpOrbTable.GrantDirectLevelKeepPercent(hero, _config);
            Assert.AreEqual(2, hero.Level);
            Assert.AreEqual(1, hero.PendingUpgradeCount);
            Assert.AreEqual(28, hero.CurrentExp);
        }
    }
}
