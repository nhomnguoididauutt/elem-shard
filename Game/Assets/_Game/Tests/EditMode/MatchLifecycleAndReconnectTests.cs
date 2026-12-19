using System.Collections.Generic;
using System.Linq;
using Arena.Core;
using Arena.Session;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class MatchLifecycleAndReconnectTests
    {
        private const string Version = "0.1.0";

        [Test]
        public void HappyPath_FullLifecycleAndReturnToLobby()
        {
            var clock = new GameClock(new InMemoryGameLogger());
            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "Match", 2, string.Empty, Version, GameConfig.CreateDefault(), clock);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(clientId, "P2", Version, string.Empty)).Approved);
            Assert.IsTrue(session.SetReady(clientId, true).Success);

            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            Assert.AreEqual(RoomState.Countdown, session.State);

            for (int i = 0; i < 30; i++)
            {
                session.Tick(0.1f);
            }
            Assert.AreEqual(RoomState.Loading, session.State);

            session.ReportLoadingCompleted(hostId);
            session.ReportLoadingCompleted(clientId);
            session.Tick(0.05f);
            Assert.AreEqual(RoomState.Playing, session.State);

            Assert.IsTrue(session.TransitionToFinalDuel(hostId).Success);
            Assert.AreEqual(RoomState.FinalDuel, session.State);

            Assert.IsTrue(session.TransitionToResults(hostId).Success);
            Assert.AreEqual(RoomState.Results, session.State);

            Assert.IsTrue(session.ReturnToLobby(hostId).Success);
            Assert.AreEqual(RoomState.Lobby, session.State);
            Assert.IsFalse(session.Slots.First(s => s.PlayerId == clientId).IsReady);
        }

        [Test]
        public void Boundary_LoadingTimeout15s_AdvancesToPlayingWithoutHanging()
        {
            var clock = new GameClock(new InMemoryGameLogger());
            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "Timeout", 2, string.Empty, Version, GameConfig.CreateDefault(), clock);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(clientId, "P2", Version, string.Empty)).Approved);
            Assert.IsTrue(session.SetReady(clientId, true).Success);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);

            for (int i = 0; i < 30; i++)
            {
                session.Tick(0.1f);
            }
            Assert.AreEqual(RoomState.Loading, session.State);

            session.ReportLoadingCompleted(hostId);
            for (int i = 0; i < 150; i++)
            {
                session.Tick(0.1f);
            }

            Assert.AreEqual(RoomState.Playing, session.State);
        }

        [Test]
        public void Security_StrangerCannotJoinDuringPlaying_ClientReconnectsWithin30sWithoutDuplicateSlot()
        {
            var clock = new GameClock(new InMemoryGameLogger());
            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "Reconnect", 4, string.Empty, Version, GameConfig.CreateDefault(), clock);
            JoinResult initialJoin = session.EvaluateJoin(new JoinRequest(clientId, "P2", Version, string.Empty));
            Assert.IsTrue(initialJoin.Approved);
            Assert.IsNotEmpty(initialJoin.SessionToken);
            Assert.IsTrue(session.SetReady(clientId, true).Success);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            for (int i = 0; i < 30; i++)
            {
                session.Tick(0.1f);
            }
            session.ReportLoadingCompleted(hostId);
            session.ReportLoadingCompleted(clientId);
            session.Tick(0.05f);

            JoinResult stranger = session.EvaluateJoin(new JoinRequest(PlayerId.NewId(), "Intruder", Version, string.Empty));
            Assert.IsFalse(stranger.Approved);
            Assert.AreEqual("ERR_MATCH_IN_PROGRESS", stranger.ErrorCode);

            PlayerSlot slot = session.FindSlot(clientId);
            slot.LastProcessedK2Seq = 7u;

            for (int attempt = 0; attempt < 3; attempt++)
            {
                session.HandleClientDisconnected(clientId);
                Assert.AreEqual(ConnectionState.ReconnectingBot, slot.ConnectionState);

                for (int t = 0; t < 50; t++)
                {
                    session.Tick(0.1f);
                }

                Assert.IsTrue(slot.DisconnectWarningRaised);

                JoinResult missingToken = session.EvaluateJoin(new JoinRequest(clientId, "P2", Version, string.Empty));
                Assert.IsFalse(missingToken.Approved);
                Assert.AreEqual("ERR_RECONNECT_TOKEN_INVALID", missingToken.ErrorCode);
                Assert.AreEqual(ConnectionState.ReconnectingBot, slot.ConnectionState);

                JoinResult wrongToken = session.EvaluateJoin(new JoinRequest(clientId, "P2", Version, string.Empty, "wrong-token"));
                Assert.IsFalse(wrongToken.Approved);
                Assert.AreEqual("ERR_RECONNECT_TOKEN_INVALID", wrongToken.ErrorCode);
                Assert.AreEqual(ConnectionState.ReconnectingBot, slot.ConnectionState);

                JoinResult rejoin = session.EvaluateJoin(new JoinRequest(clientId, "P2", Version, string.Empty, initialJoin.SessionToken));
                Assert.IsTrue(rejoin.Approved);
                Assert.IsTrue(rejoin.IsReconnect);
                Assert.AreEqual(slot.SlotIndex, rejoin.SlotIndex);
                Assert.AreEqual(ConnectionState.Connected, slot.ConnectionState);
                Assert.AreEqual(2, session.Slots.Count);
                Assert.AreEqual(7u, slot.LastProcessedK2Seq);
            }
        }

        [Test]
        public void DataIntegrity_DisconnectExceeding30s_ExpiresSlotAndRejectsLateReconnect()
        {
            var clock = new GameClock(new InMemoryGameLogger());
            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "Expire", 4, string.Empty, Version, GameConfig.CreateDefault(), clock);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(clientId, "P2", Version, string.Empty)).Approved);
            Assert.IsTrue(session.SetReady(clientId, true).Success);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            for (int i = 0; i < 30; i++)
            {
                session.Tick(0.1f);
            }
            session.ReportLoadingCompleted(hostId);
            session.ReportLoadingCompleted(clientId);
            session.Tick(0.05f);

            session.HandleClientDisconnected(clientId);
            var expired = new List<PlayerId>();
            for (int i = 0; i < 310; i++)
            {
                expired.AddRange(session.Tick(0.1f));
            }

            Assert.Contains(clientId, expired);
            Assert.AreEqual(ConnectionState.Disconnected, session.FindSlot(clientId).ConnectionState);

            JoinResult late = session.EvaluateJoin(new JoinRequest(clientId, "P2", Version, string.Empty));
            Assert.IsFalse(late.Approved);
            Assert.AreEqual("ERR_SESSION_EXPIRED", late.ErrorCode);
        }

        [Test]
        public void DataIntegrity_ThirtyRoomOpenCloseCycles_ClearAllState()
        {
            var config = GameConfig.CreateDefault();
            for (int cycle = 0; cycle < 30; cycle++)
            {
                var clock = new GameClock(new InMemoryGameLogger());
                var hostId = PlayerId.NewId();
                var session = RoomSession.CreateHostRoom(hostId, "Host", $"Room{cycle}", 7, string.Empty, Version, config, clock);
                Assert.IsTrue(session.EvaluateJoin(new JoinRequest(PlayerId.NewId(), "P2", Version, string.Empty)).Approved);
                session.CloseRoom();

                Assert.AreEqual(RoomState.Offline, session.State);
                Assert.AreEqual(0, session.Slots.Count);
            }
        }
    }
}
