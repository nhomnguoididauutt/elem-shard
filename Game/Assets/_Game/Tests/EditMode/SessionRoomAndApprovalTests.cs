using System.Linq;
using Arena.Core;
using Arena.Session;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class SessionRoomAndApprovalTests
    {
        private const string Version = "0.1.0";

        [Test]
        public void HappyPath_CreateRoom_JoinWithCorrectPassword_DuplicateCharactersAllowed()
        {
            var clock = new GameClock(new InMemoryGameLogger());
            var config = GameConfig.CreateDefault();
            var hostId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "Phong Lan", 7, "1234", Version, config, clock);

            Assert.IsTrue(session.HasPassword);
            Assert.AreEqual(RoomState.Lobby, session.State);
            Assert.AreEqual(1, session.Slots.Count);

            for (int i = 0; i < 6; i++)
            {
                var pid = PlayerId.NewId();
                string hash = PasswordHasher.ComputeHash(session.RoomId, "1234");
                JoinResult res = session.EvaluateJoin(new JoinRequest(pid, $"P{i + 2}", Version, hash));
                Assert.IsTrue(res.Approved);
                Assert.AreEqual(i + 1, res.SlotIndex);
                Assert.IsTrue(session.SetCharacter(pid, "NV01").Success);
                Assert.IsTrue(session.SetReady(pid, true).Success);
            }

            Assert.AreEqual(7, session.Slots.Count);
            Assert.IsTrue(session.Slots.All(s => s.CharacterId == "NV01"));
            SessionResult start = session.TryStartMatch(hostId);
            Assert.IsTrue(start.Success);
            Assert.AreEqual(RoomState.Countdown, session.State);
        }

        [Test]
        public void Boundary_RoomCapacityFourAndSeven_RejectsFifthAndEighthPlayer()
        {
            var config = GameConfig.CreateDefault();
            var clock4 = new GameClock(new InMemoryGameLogger());
            var room4 = RoomSession.CreateHostRoom(PlayerId.NewId(), "H", "Room4", 4, string.Empty, Version, config, clock4);
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(room4.EvaluateJoin(new JoinRequest(PlayerId.NewId(), $"C{i}", Version, string.Empty)).Approved);
            }
            JoinResult fifth = room4.EvaluateJoin(new JoinRequest(PlayerId.NewId(), "C5", Version, string.Empty));
            Assert.IsFalse(fifth.Approved);
            Assert.AreEqual("ERR_ROOM_FULL", fifth.ErrorCode);

            var clock7 = new GameClock(new InMemoryGameLogger());
            var room7 = RoomSession.CreateHostRoom(PlayerId.NewId(), "H", "Room7", 7, string.Empty, Version, config, clock7);
            for (int i = 0; i < 6; i++)
            {
                Assert.IsTrue(room7.EvaluateJoin(new JoinRequest(PlayerId.NewId(), $"C{i}", Version, string.Empty)).Approved);
            }
            JoinResult eighth = room7.EvaluateJoin(new JoinRequest(PlayerId.NewId(), "C8", Version, string.Empty));
            Assert.IsFalse(eighth.Approved);
            Assert.AreEqual("ERR_ROOM_FULL", eighth.ErrorCode);
        }

        [Test]
        public void Boundary_HostAloneCannotStart_HostWithOneBotCanStart()
        {
            var hostId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "Solo", 7, string.Empty, Version, GameConfig.CreateDefault(), new GameClock(new InMemoryGameLogger()));

            SessionResult blocked = session.TryStartMatch(hostId);
            Assert.IsFalse(blocked.Success);
            Assert.AreEqual("ERR_NOT_ENOUGH_PLAYERS", blocked.ErrorCode);

            SessionResult botRes = session.ConfigureBots(hostId, manualBotCount: 1, autoFillEmptySlots: false);
            Assert.IsTrue(botRes.Success);
            Assert.AreEqual(2, session.Slots.Count);

            SessionResult allowed = session.TryStartMatch(hostId);
            Assert.IsTrue(allowed.Success);
            Assert.AreEqual(RoomState.Countdown, session.State);
        }

        [Test]
        public void Security_WrongPassword_VersionMismatch_AndBotOverflow_Rejected()
        {
            var hostId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "Secure", 4, "secret", Version, GameConfig.CreateDefault(), new GameClock(new InMemoryGameLogger()));

            JoinResult badPass = session.EvaluateJoin(new JoinRequest(PlayerId.NewId(), "A", Version, PasswordHasher.ComputeHash(session.RoomId, "wrong")));
            Assert.IsFalse(badPass.Approved);
            Assert.AreEqual("ERR_PASSWORD_INVALID", badPass.ErrorCode);

            JoinResult badVer = session.EvaluateJoin(new JoinRequest(PlayerId.NewId(), "B", "9.9.9", PasswordHasher.ComputeHash(session.RoomId, "secret")));
            Assert.IsFalse(badVer.Approved);
            Assert.AreEqual("ERR_VERSION_MISMATCH", badVer.ErrorCode);

            SessionResult overflow = session.ConfigureBots(hostId, manualBotCount: 4, autoFillEmptySlots: false);
            Assert.IsFalse(overflow.Success);
            Assert.AreEqual("ERR_BOT_SLOT_OVERFLOW", overflow.ErrorCode);
        }

        [Test]
        public void Security_DuplicateConnectedPlayerAndHostSpoofing_Rejected()
        {
            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "DupGuard", 4, string.Empty, Version, GameConfig.CreateDefault(), new GameClock(new InMemoryGameLogger()));

            JoinResult first = session.EvaluateJoin(new JoinRequest(clientId, "P2", Version, string.Empty));
            Assert.IsTrue(first.Approved);
            Assert.IsNotEmpty(first.SessionToken);

            JoinResult dupClient = session.EvaluateJoin(new JoinRequest(clientId, "P2Clone", Version, string.Empty, first.SessionToken));
            Assert.IsFalse(dupClient.Approved);
            Assert.AreEqual("ERR_DUPLICATE_CONNECTION", dupClient.ErrorCode);

            JoinResult spoofHost = session.EvaluateJoin(new JoinRequest(hostId, "FakeHost", Version, string.Empty));
            Assert.IsFalse(spoofHost.Approved);
            Assert.AreEqual("ERR_DUPLICATE_CONNECTION", spoofHost.ErrorCode);

            Assert.AreEqual(2, session.Slots.Count);
        }

        [Test]
        public void DataIntegrity_AutoFillEmptySlots_DoesNotDoubleCountExistingBots()
        {
            var hostId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "AutoFill", 7, string.Empty, Version, GameConfig.CreateDefault(), new GameClock(new InMemoryGameLogger()));
            var client = PlayerId.NewId();
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(client, "P2", Version, string.Empty)).Approved);
            Assert.IsTrue(session.SetReady(client, true).Success);
            Assert.IsTrue(session.ConfigureBots(hostId, manualBotCount: 2, autoFillEmptySlots: true).Success);
            Assert.AreEqual(4, session.Slots.Count);

            SessionResult start = session.TryStartMatch(hostId);
            Assert.IsTrue(start.Success);
            Assert.AreEqual(7, session.Slots.Count);
            Assert.AreEqual(5, session.Slots.Count(s => s.IsBot));
        }
    }
}
