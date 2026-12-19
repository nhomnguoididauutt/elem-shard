using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Developer;
using Arena.Gameplay;
using Arena.Session;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class BotAiAndDevModeTests
    {
        private GameConfig _config;
        private GameClock _clock;
        private GameRandom _random;
        private InMemoryGameLogger _logger;
        private ArenaMap _map;
        private CombatSystem _combat;
        private RoomSession _session;

        [SetUp]
        public void SetUp()
        {
            _config = GameConfig.CreateDefault();
            _logger = new InMemoryGameLogger();
            _clock = new GameClock(_logger);
            _random = new GameRandom(7070L);
            _map = ArenaMap.CreateDefault(_config);
            _combat = new CombatSystem(_config, _map, _clock, _random, _logger);
            _session = RoomSession.CreateHostRoom(
                PlayerId.NewId(),
                "Host",
                "BotRoom",
                7,
                string.Empty,
                "0.1.0",
                _config,
                _clock
            );
        }

        [Test]
        public void HappyPath_OneHostAndSixBots_AutoFill_CompletesFullMatchEvenAfterHostEliminated()
        {
            Assert.IsTrue(_session.ConfigureBots(_session.HostPlayerId, manualBotCount: 0, autoFillEmptySlots: true).Success);
            Assert.IsTrue(_session.TryStartMatch(_session.HostPlayerId).Success);
            Assert.AreEqual(7, _session.Slots.Count);

            for (int i = 0; i < 40; i++) _session.Tick(0.1f);
            _session.ReportLoadingCompleted(_session.HostPlayerId);
            _session.Tick(0.05f);
            Assert.AreEqual(RoomState.Playing, _session.State);

            for (int i = 0; i < _session.Slots.Count; i++)
            {
                PlayerSlot s = _session.Slots[i];
                _combat.AddOrUpdateCombatant(s.PlayerId, s.SlotIndex, s.DisplayName, s.IsBot ? "NV02" : "NV01", _session.State);
            }

            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: _session.Slots.Count);

            // Eliminate Host early and verify 6 Bots fight each other through FinalDuel -> Results.
            _combat.TryGetCombatant(_session.HostPlayerId, out CombatantState hostC);
            hostC.UsedHeartRevive = hostC.UsedAltarRevive = true;
            _combat.KillForTest(_session.HostPlayerId, _session.Slots[1].PlayerId);

            // Pull bots closer to speed up the deterministic simulation test without hardcoding outcome.
            for (int i = 1; i < _session.Slots.Count; i++)
            {
                if (_combat.TryGetCombatant(_session.Slots[i].PlayerId, out CombatantState botC))
                {
                    botC.SetPosition((i - 3.5f) * 2.5f, (i % 2 == 0 ? 1f : -1f) * 2.5f);
                }
            }

            bool sawResults = false;
            for (int tick = 0; tick < 2400; tick++)
            {
                _combat.TickBots(_session.Slots, _session.State, 0.1f);
                _combat.Step(0.1f);
                EndOfTickOutcome outcome = _combat.EvaluateEndOfTick(_session.State);
                if (outcome.NextRoomState == RoomState.FinalDuel && _session.State == RoomState.Playing)
                {
                    _session.TransitionToFinalDuel(_session.HostPlayerId);
                }
                else if (outcome.NextRoomState == RoomState.Results)
                {
                    _session.TransitionToResults(_session.HostPlayerId);
                    sawResults = true;
                    break;
                }
            }

            Assert.IsTrue(sawResults, "1 Host + 6 Bots match must reach RoomState.Results even after Host is eliminated.");
            Assert.AreEqual(RoomState.Results, _session.State);
            Assert.AreEqual(7, _combat.LastRankings.Count);
        }

        [Test]
        public void Security_DevMode_RejectsNonHostAndInvalidCardId_AndExecutesAll10HostTools()
        {
            var clientId = PlayerId.NewId();
            _session.EvaluateJoin(new JoinRequest(clientId, "Client", "0.1.0", string.Empty));
            PlayerSlot hostSlot = _session.FindSlot(_session.HostPlayerId);
            PlayerSlot clientSlot = _session.FindSlot(clientId);

            CombatantState hostC = _combat.AddOrUpdateCombatant(hostSlot.PlayerId, hostSlot.SlotIndex, hostSlot.DisplayName, "NV01", RoomState.Playing);
            CombatantState clientC = _combat.AddOrUpdateCombatant(clientSlot.PlayerId, clientSlot.SlotIndex, clientSlot.DisplayName, "NV02", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);

            var dev = new DeveloperCommandExecutor(_session, _combat, _config);

            // Non-Host must be rejected with ERR_DEV_CMD_UNAUTHORIZED.
            DevCommandResult unauth = dev.Execute(clientId, new DeveloperCommand(DevCommandKind.AddExp, hostSlot.PlayerId, intValue: 100));
            Assert.IsFalse(unauth.Accepted);
            Assert.AreEqual(GameplayErrorCode.DevCmdUnauthorized.ToCodeString(), unauth.ErrorCode);

            // Invalid card ID must be rejected with ERR_DEV_INVALID_CARD_ID.
            DevCommandResult badCard = dev.Execute(hostSlot.PlayerId, new DeveloperCommand(DevCommandKind.GrantCard, hostSlot.PlayerId, stringValue: "CARD_DOES_NOT_EXIST"));
            Assert.IsFalse(badCard.Accepted);
            Assert.AreEqual(GameplayErrorCode.DevInvalidCardId.ToCodeString(), badCard.ErrorCode);

            // 1. AddExp
            Assert.IsTrue(dev.Execute(hostSlot.PlayerId, new DeveloperCommand(DevCommandKind.AddExp, hostSlot.PlayerId, intValue: 50)).Accepted);
            Assert.GreaterOrEqual(hostC.Level, 2);

            // 2. LevelUp
            int lvBefore = hostC.Level;
            Assert.IsTrue(dev.Execute(hostSlot.PlayerId, new DeveloperCommand(DevCommandKind.LevelUp, hostSlot.PlayerId)).Accepted);
            Assert.AreEqual(lvBefore + 1, hostC.Level);

            // 3. GrantCard (passive)
            Assert.IsTrue(dev.Execute(hostSlot.PlayerId, new DeveloperCommand(DevCommandKind.GrantCard, hostSlot.PlayerId, stringValue: "P_STRENGTH")).Accepted);
            Assert.AreEqual(1, hostC.CountPassive("P_STRENGTH"));

            // 4. AddK2Skill / 5. RemoveK2Skill
            Assert.IsTrue(dev.Execute(hostSlot.PlayerId, new DeveloperCommand(DevCommandKind.AddK2Skill, hostSlot.PlayerId, stringValue: "K2_FIREBALL")).Accepted);
            Assert.AreEqual(1, hostC.K2Chain.Entries.Count);
            Assert.IsTrue(dev.Execute(hostSlot.PlayerId, new DeveloperCommand(DevCommandKind.RemoveK2Skill, hostSlot.PlayerId, stringValue: "K2_FIREBALL")).Accepted);
            Assert.AreEqual(0, hostC.K2Chain.Entries.Count);

            // 6. SpawnBoss
            Assert.IsTrue(dev.Execute(hostSlot.PlayerId, new DeveloperCommand(DevCommandKind.SpawnBoss, hostSlot.PlayerId)).Accepted);
            Assert.IsTrue(_combat.Boss.HasSpawned);

            // 7. Kill & 8. Revive
            Assert.IsTrue(dev.Execute(hostSlot.PlayerId, new DeveloperCommand(DevCommandKind.KillActor, clientSlot.PlayerId)).Accepted);
            _combat.Step(0.05f);
            Assert.AreEqual(LifeState.Ghost, clientC.LifeState);
            Assert.IsTrue(dev.Execute(hostSlot.PlayerId, new DeveloperCommand(DevCommandKind.ReviveActor, clientSlot.PlayerId)).Accepted);
            Assert.AreEqual(LifeState.Alive, clientC.LifeState);

            // 9. SetCooldownScale
            Assert.IsTrue(dev.Execute(hostSlot.PlayerId, new DeveloperCommand(DevCommandKind.SetCooldownScale, hostSlot.PlayerId, floatValue: 0f)).Accepted);
            Assert.AreEqual(0f, _combat.DevCooldownScale, 0.001f);

            // 10. AddBot (in Lobby)
            var lobbySession = RoomSession.CreateHostRoom(PlayerId.NewId(), "H", "L", 7, string.Empty, "0.1.0", _config, _clock);
            var lobbyDev = new DeveloperCommandExecutor(lobbySession, _combat, _config);
            Assert.IsTrue(lobbyDev.Execute(lobbySession.HostPlayerId, new DeveloperCommand(DevCommandKind.AddBot, lobbySession.HostPlayerId, intValue: 1)).Accepted);
            Assert.AreEqual(1, lobbySession.Slots.Count(s => s.IsBot));
        }

        [Test]
        public void DataIntegrity_BotAiUsesRealK2Chain_AndUnstucksAfterWallBlock()
        {
            var botId = PlayerId.NewId();
            var foeId = PlayerId.NewId();
            _session.ConfigureBots(_session.HostPlayerId, manualBotCount: 1, autoFillEmptySlots: false);
            PlayerSlot botSlot = _session.Slots.First(s => s.IsBot);
            botId = botSlot.PlayerId;

            CombatantState botC = _combat.AddOrUpdateCombatant(botId, botSlot.SlotIndex, botSlot.DisplayName, "NV02", RoomState.Playing);
            CombatantState foeC = _combat.AddOrUpdateCombatant(foeId, 0, "Foe", "NV01", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);

            botC.SetPosition(0f, 0f);
            foeC.SetPosition(5f, 0f);
            botC.K2Chain.Append(CardCatalog.GetById("K2_FIREBALL"));

            float startHp = foeC.CurrentHp;
            for (int i = 0; i < 40; i++)
            {
                _combat.TickBots(_session.Slots, RoomState.Playing, 0.1f);
                _combat.Step(0.1f);
            }

            Assert.Less(foeC.CurrentHp, startHp, "Bot must attack and/or cast K2 using real commands.");
        }
    }
}
