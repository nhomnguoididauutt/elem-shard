using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Gameplay;
using Arena.Session;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class RevivalBossAndFinalDuelTests
    {
        private GameConfig _config;
        private GameClock _clock;
        private GameRandom _random;
        private InMemoryGameLogger _logger;
        private ArenaMap _map;
        private CombatSystem _combat;

        [SetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault();
            _logger = new InMemoryGameLogger();
            _clock = new GameClock(_logger);
            _random = new GameRandom(5050L);
            _map = ArenaMap.CreateDefault(_config);
            _combat = new CombatSystem(_config, _map, _clock, _random, _logger);
        }

        [Test]
        public void HappyPath_AltarCumulative5s_And10Hearts_EachWorkOnce_With2sInvulnRevokedOnAttack()
        {
            var p1 = PlayerId.NewId();
            var p2 = PlayerId.NewId();
            var p3 = PlayerId.NewId();
            CombatantState c1 = _combat.AddOrUpdateCombatant(p1, 0, "P1", "NV01", RoomState.Playing);
            _combat.AddOrUpdateCombatant(p2, 1, "P2", "NV02", RoomState.Playing);
            _combat.AddOrUpdateCombatant(p3, 2, "P3", "NV03", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 3);

            c1.CurrentHp = 1f;
            _combat.KillForTest(p1, p2);
            _combat.Step(0.05f);
            Assert.AreEqual(LifeState.Ghost, c1.LifeState);

            AltarRecord altar = _combat.Revival.Altars[0];
            c1.SetPosition(altar.PosX, altar.PosZ);
            _combat.Step(2.5f);
            Assert.AreEqual(LifeState.Ghost, c1.LifeState);
            Assert.AreEqual(2.5f, c1.AltarProgressSeconds, 0.1f);

            // Step away from altar and confirm cumulative progress is preserved.
            c1.SetPosition(0f, 0f);
            _combat.Step(1.0f);
            Assert.AreEqual(2.5f, c1.AltarProgressSeconds, 0.1f);

            c1.SetPosition(altar.PosX, altar.PosZ);
            _combat.Step(2.6f);
            Assert.AreEqual(LifeState.Alive, c1.LifeState);
            Assert.IsTrue(c1.UsedAltarRevive);
            Assert.IsTrue(c1.IsInvulnerable(_clock.ElapsedSeconds));

            // Attacking immediately revokes post-revive invulnerability.
            _combat.ApplyCommand(p1, 0f, 0f, 1f, 0f, aimTap: false, RoomState.Playing);
            Assert.IsFalse(c1.IsInvulnerable(_clock.ElapsedSeconds));

            // Second death: collect 10 hearts to revive once.
            _combat.KillForTest(p1, p2);
            _combat.Step(0.05f);
            Assert.AreEqual(LifeState.Ghost, c1.LifeState);

            // Attempt altar again -> rejected (method exhausted).
            string exhaustedErr = _combat.Revival.TryCompleteAltarRevive(c1, _clock.ElapsedSeconds, _combat.Cards);
            Assert.AreEqual(GameplayErrorCode.ReviveMethodExhausted.ToCodeString(), exhaustedErr);

            for (int i = 0; i < _config.HeartsRequired; i++)
            {
                HeartPickupRecord h = _combat.Revival.Hearts.First(x => !x.IsCollected && x.OwnerPlayerId == p1);
                c1.SetPosition(h.PosX, h.PosZ);
                _combat.Step(0.05f);
            }

            Assert.AreEqual(LifeState.Alive, c1.LifeState);
            Assert.IsTrue(c1.UsedHeartRevive);
            Assert.IsTrue(c1.IsInvulnerable(_clock.ElapsedSeconds));

            // Same life cannot revive twice.
            string twiceErr = _combat.Revival.TryCompleteHeartRevive(c1, _clock.ElapsedSeconds, _combat.Cards);
            Assert.AreEqual(GameplayErrorCode.ActionForbiddenInState.ToCodeString(), twiceErr);

            // Third death -> permanently Eliminated (both methods exhausted).
            _combat.KillForTest(p1, p2);
            _combat.Step(0.05f);
            Assert.AreEqual(LifeState.Eliminated, c1.LifeState);
        }

        [Test]
        public void HappyPath_BossSpawnsOnceOnTimeOrLowExp_RefillsExpOnce_AndKillGrantsPlusOneLevelKeepPercent()
        {
            var p1 = PlayerId.NewId();
            var p2 = PlayerId.NewId();
            var p3 = PlayerId.NewId();
            CombatantState c1 = _combat.AddOrUpdateCombatant(p1, 0, "Killer", "NV01", RoomState.Playing);
            _combat.AddOrUpdateCombatant(p2, 1, "P2", "NV02", RoomState.Playing);
            _combat.AddOrUpdateCombatant(p3, 2, "P3", "NV03", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 3);

            int expCap = _combat.ExpOrbs.ExpCap;
            Assert.AreEqual(250 + (550 * 3), expCap);
            Assert.IsFalse(_combat.Boss.HasSpawned);

            // Drain ground EXP below 20% to trigger early Boss spawn.
            int targetKeep = (int)(expCap * 0.10f);
            foreach (ExpOrbRecord orb in _combat.ExpOrbs.GetUncollectedOrbs())
            {
                if (_combat.ExpOrbs.RemainingGroundExp <= targetKeep)
                {
                    break;
                }

                orb.IsCollected = true;
            }

            _combat.Step(0.05f);
            Assert.IsTrue(_combat.Boss.HasSpawned);
            Assert.IsTrue(_combat.Boss.IsAlive);
            Assert.AreEqual(expCap, _combat.ExpOrbs.RemainingGroundExp, "Boss spawn must refill EXP back to ExpCap once.");
            Assert.IsTrue(_combat.ExpOrbs.HasRefilledOnce);

            // Second force spawn must be rejected.
            string alreadyErr = _combat.Boss.TryForceSpawn(_combat.ExpOrbs);
            Assert.AreEqual(GameplayErrorCode.BossAlreadySpawned.ToCodeString(), alreadyErr);

            // Deplete ground EXP again and ensure RefillToCapOnce never refills twice.
            foreach (ExpOrbRecord orb in _combat.ExpOrbs.GetUncollectedOrbs())
            {
                orb.IsCollected = true;
            }

            Assert.AreEqual(0, _combat.ExpOrbs.RefillToCapOnce());
            Assert.AreEqual(0, _combat.ExpOrbs.RemainingGroundExp);

            // Prepare killer at Lv2 with 50% EXP progress.
            c1.Level = 2;
            int reqLv2 = _config.CalculateExpRequiredForNextLevel(2);
            c1.CurrentExp = reqLv2 / 2;
            c1.PendingUpgradeCount = 0;
            float dmgBeforeBossKill = c1.TotalPlayerDamageDealt;

            // Kill boss via DamageCalculator -> credited to c1, Boss excluded from player damage dealt.
            CombatantState bossState = _combat.Boss.State;
            DamageCalculator.ApplyDamage(c1, bossState, bossState.MaxHp * 10f, _config, _clock, _random.GetStream(RandomStream.Boss));
            _combat.Step(0.05f);

            Assert.IsFalse(_combat.Boss.IsAlive);
            Assert.IsTrue(c1.KilledBoss);
            Assert.AreEqual(dmgBeforeBossKill, c1.TotalPlayerDamageDealt, 0.001f);
            Assert.AreEqual(3, c1.Level);
            Assert.AreEqual(1, c1.PendingUpgradeCount);
            int reqLv3 = _config.CalculateExpRequiredForNextLevel(3);
            Assert.AreEqual(reqLv3 * 0.5f, c1.CurrentExp, 1.5f);
        }

        [Test]
        public void EndOfTick_ThreeWaySimultaneousDeath_UsesKillsThenLevelThenDamageThenSharedRank1()
        {
            var p1 = PlayerId.NewId();
            var p2 = PlayerId.NewId();
            var p3 = PlayerId.NewId();
            CombatantState c1 = _combat.AddOrUpdateCombatant(p1, 0, "A", "NV01", RoomState.Playing);
            CombatantState c2 = _combat.AddOrUpdateCombatant(p2, 1, "B", "NV02", RoomState.Playing);
            CombatantState c3 = _combat.AddOrUpdateCombatant(p3, 2, "C", "NV03", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 3);

            // Force all 3 into FinalDuel-like state (no revives left) and tie all metrics for c2 & c3.
            c1.UsedHeartRevive = c1.UsedAltarRevive = true;
            c2.UsedHeartRevive = c2.UsedAltarRevive = true;
            c3.UsedHeartRevive = c3.UsedAltarRevive = true;

            c1.Kills = 1; c1.Level = 5; c1.TotalPlayerDamageDealt = 500f;
            c2.Kills = 2; c2.Level = 3; c2.TotalPlayerDamageDealt = 200f;
            c3.Kills = 2; c3.Level = 3; c3.TotalPlayerDamageDealt = 200f;

            _combat.KillForTest(p1, PlayerId.Empty);
            _combat.KillForTest(p2, PlayerId.Empty);
            _combat.KillForTest(p3, PlayerId.Empty);

            EndOfTickOutcome outcome = _combat.EvaluateEndOfTick(RoomState.Playing);
            Assert.AreEqual(RoomState.Results, outcome.NextRoomState);
            Assert.AreEqual(3, outcome.Rankings.Count);

            MatchRankingEntry r1 = outcome.Rankings.First(r => r.PlayerId == p2);
            MatchRankingEntry r2 = outcome.Rankings.First(r => r.PlayerId == p3);
            MatchRankingEntry r3 = outcome.Rankings.First(r => r.PlayerId == p1);

            Assert.AreEqual(1, r1.Rank, "Tied top killers with equal Level & Damage must share Rank 1.");
            Assert.AreEqual(1, r2.Rank, "Tied top killers with equal Level & Damage must share Rank 1.");
            Assert.AreEqual(3, r3.Rank, "Third player after two shared Rank 1 must be Rank 3.");
            Assert.IsTrue(r1.IsSharedRank);
            Assert.IsTrue(r2.IsSharedRank);
        }

        [Test]
        public void EndOfTick_FourAliveToOneAlive_SkipsFinalDuel_AndTwoAliveEntersFinalDuelAndClearsRevives()
        {
            // Case 1: 4 -> 1 skips FinalDuel straight to Results.
            var players = new[] { PlayerId.NewId(), PlayerId.NewId(), PlayerId.NewId(), PlayerId.NewId() };
            for (int i = 0; i < players.Length; i++)
            {
                _combat.AddOrUpdateCombatant(players[i], i, $"P{i + 1}", "NV01", RoomState.Playing);
            }
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 4);

            for (int i = 1; i < 4; i++)
            {
                _combat.TryGetCombatant(players[i], out CombatantState c);
                c.UsedHeartRevive = c.UsedAltarRevive = true;
                _combat.KillForTest(players[i], players[0]);
            }

            EndOfTickOutcome outcome4to1 = _combat.EvaluateEndOfTick(RoomState.Playing);
            Assert.AreEqual(RoomState.Results, outcome4to1.NextRoomState);
            Assert.AreEqual(players[0], outcome4to1.Rankings[0].PlayerId);
            Assert.AreEqual(1, outcome4to1.Rankings[0].Rank);

            // Case 2: 3 players, 1 ghost + 2 alive -> enters FinalDuel, clears hearts/altars, locks revives, converts ghost to Eliminated.
            _combat.Clear();
            var a = PlayerId.NewId();
            var b = PlayerId.NewId();
            var g = PlayerId.NewId();
            _combat.AddOrUpdateCombatant(a, 0, "A", "NV01", RoomState.Playing);
            _combat.AddOrUpdateCombatant(b, 1, "B", "NV02", RoomState.Playing);
            CombatantState ghost = _combat.AddOrUpdateCombatant(g, 2, "G", "NV03", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 3);

            _combat.KillForTest(g, a);
            EndOfTickOutcome outcomeDuel = _combat.EvaluateEndOfTick(RoomState.Playing);
            Assert.AreEqual(RoomState.FinalDuel, outcomeDuel.NextRoomState);
            Assert.AreEqual(LifeState.Eliminated, ghost.LifeState);
            Assert.IsTrue(_combat.Revival.RevivesLocked);
            Assert.AreEqual(0, _combat.Revival.Hearts.Count(h => !h.IsCollected));
            Assert.AreEqual(0, _combat.Revival.Altars.Count(al => al.IsActive));

            // Attempting revive during FinalDuel must fail with ERR_REVIVE_LOCKED_IN_FINAL_DUEL.
            string lockedErr = _combat.Revival.TryCompleteHeartRevive(ghost, _clock.ElapsedSeconds, _combat.Cards);
            Assert.AreEqual(GameplayErrorCode.ReviveLockedInFinalDuel.ToCodeString(), lockedErr);

            // Case 3: Match starting with 2 players enters FinalDuel immediately on first tick.
            _combat.Clear();
            var d1 = PlayerId.NewId();
            var d2 = PlayerId.NewId();
            _combat.AddOrUpdateCombatant(d1, 0, "D1", "NV01", RoomState.Playing);
            _combat.AddOrUpdateCombatant(d2, 1, "D2", "NV02", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);
            EndOfTickOutcome outcome2p = _combat.EvaluateEndOfTick(RoomState.Playing);
            Assert.AreEqual(RoomState.FinalDuel, outcome2p.NextRoomState);
            Assert.IsTrue(_combat.Revival.RevivesLocked);

            // Case 4: Rematch resets everything cleanly (hearts spawn lazily on first Ghost transition per UX-007).
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);
            Assert.IsFalse(_combat.Revival.RevivesLocked);
            Assert.IsFalse(_combat.Boss.HasSpawned);
            Assert.AreEqual(0, _combat.Revival.Hearts.Count);
            Assert.Greater(_combat.Revival.Altars.Count, 0);
        }

        [Test]
        public void Ux007_PrivateHearts_FivePerGhost_IsolatedByOwner_NeverRespawnOnReconnect()
        {
            var p1 = PlayerId.NewId();
            var p2 = PlayerId.NewId();
            var p3 = PlayerId.NewId();
            CombatantState c1 = _combat.AddOrUpdateCombatant(p1, 0, "G1", "NV01", RoomState.Playing);
            CombatantState c2 = _combat.AddOrUpdateCombatant(p2, 1, "G2", "NV02", RoomState.Playing);
            CombatantState c3 = _combat.AddOrUpdateCombatant(p3, 2, "Alive", "NV03", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 3);

            Assert.AreEqual(5, _config.HeartsRequired);
            Assert.AreEqual(0, _combat.Revival.Hearts.Count, "No shared hearts should exist before a player becomes Ghost.");

            _combat.KillForTest(p1, p3);
            _combat.KillForTest(p2, p3);
            _combat.Step(0.05f);

            Assert.AreEqual(LifeState.Ghost, c1.LifeState);
            Assert.AreEqual(LifeState.Ghost, c2.LifeState);
            Assert.AreEqual(LifeState.Alive, c3.LifeState);

            var p1Hearts = new List<HeartPickupRecord>();
            var p2Hearts = new List<HeartPickupRecord>();
            _combat.Revival.CopyPrivateHeartsForOwner(p1, p1Hearts);
            _combat.Revival.CopyPrivateHeartsForOwner(p2, p2Hearts);
            Assert.AreEqual(5, p1Hearts.Count);
            Assert.AreEqual(5, p2Hearts.Count);
            Assert.IsFalse(p1Hearts.Select(h => h.HeartId).Intersect(p2Hearts.Select(h => h.HeartId)).Any());

            // Non-owner Ghost cannot collect another player's heart.
            string stealErr = _combat.Revival.TryCollectSpecificHeart(c1, p2Hearts[0].HeartId, _clock.ElapsedSeconds, _combat.Cards);
            Assert.AreEqual(GameplayErrorCode.HeartNotOwned.ToCodeString(), stealErr);

            // Alive player cannot collect hearts.
            string aliveErr = _combat.Revival.TryCollectSpecificHeart(c3, p1Hearts[0].HeartId, _clock.ElapsedSeconds, _combat.Cards);
            Assert.AreEqual(GameplayErrorCode.ActionForbiddenInState.ToCodeString(), aliveErr);

            // Owner collects 1 heart; simulated reconnect / EnsurePrivateHeartsSpawned must NOT respawn or reset.
            Assert.AreEqual(string.Empty, _combat.Revival.TryCollectSpecificHeart(c1, p1Hearts[0].HeartId, _clock.ElapsedSeconds, _combat.Cards));
            Assert.AreEqual(1, c1.HeartsCollected);
            _combat.Revival.EnsurePrivateHeartsSpawned(p1);
            _combat.Revival.CopyPrivateHeartsForOwner(p1, p1Hearts);
            Assert.AreEqual(5, p1Hearts.Count);
            Assert.AreEqual(1, c1.HeartsCollected);
            Assert.AreEqual(4, p1Hearts.Count(h => !h.IsCollected));
        }
    }
}
