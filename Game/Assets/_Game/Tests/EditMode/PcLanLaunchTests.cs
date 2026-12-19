using Arena.Core;
using Arena.Networking;
using Arena.Session;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class PcLanLaunchTests
    {
        [Test]
        public void LanLaunchArgs_ParsesHostAndClientFlags_WithDefaults()
        {
            string[] hostArgs =
            {
                "-lanMode", "host",
                "-lanName", "HostPC",
                "-lanRoom", "PC Arena",
                "-lanPort", "18888",
                "-lanBroadcastPort", "48888",
                "-lanMaxPlayers", "7",
                "-lanChar", "NV02",
                "-lanNoDiscovery",
                "-lanAutoStart",
                "-lanStateFile", @"D:\tmp\host.json"
            };

            LanLaunchArgs host = LanLaunchArgs.Parse(hostArgs);
            Assert.AreEqual(LanLaunchMode.Host, host.Mode);
            Assert.AreEqual("HostPC", host.DisplayName);
            Assert.AreEqual("PC Arena", host.RoomName);
            Assert.AreEqual(18888, host.GamePort);
            Assert.AreEqual(48888, host.BroadcastPort);
            Assert.AreEqual(7, host.MaxPlayers);
            Assert.AreEqual("NV02", host.CharacterId);
            Assert.IsTrue(host.DisableDiscovery);
            Assert.IsFalse(host.AutoReady);
            Assert.IsTrue(host.AutoStart);
            Assert.AreEqual(@"D:\tmp\host.json", host.StateFilePath);

            LanLaunchArgs client = LanLaunchArgs.Parse(new[] { "-lanMode", "client", "-lanAutoReady" });
            Assert.AreEqual(LanLaunchMode.Client, client.Mode);
            Assert.AreEqual("127.0.0.1", client.IpAddress);
            Assert.AreEqual(7777, client.GamePort);
            Assert.AreEqual(47777, client.BroadcastPort);
            Assert.AreEqual(7, client.MaxPlayers);
            Assert.IsTrue(client.AutoReady);
            Assert.IsFalse(client.DisableDiscovery);
        }

        [Test]
        public void LanLaunchArgs_InvalidPortAndMaxPlayers_FallsBackSafely()
        {
            LanLaunchArgs badLow = LanLaunchArgs.Parse(new[] { "-lanMode", "host", "-lanPort", "99", "-lanMaxPlayers", "1" });
            Assert.AreEqual(7777, badLow.GamePort);
            Assert.AreEqual(7, badLow.MaxPlayers);

            LanLaunchArgs badHigh = LanLaunchArgs.Parse(new[] { "-lanMode", "host", "-lanPort", "70000", "-lanMaxPlayers", "9" });
            Assert.AreEqual(7777, badHigh.GamePort);
            Assert.AreEqual(7, badHigh.MaxPlayers);
        }

        [Test]
        public void RoomSession_TwoPlayersWithSevenCapacity_ReservesFiveSlotsForFutureBots()
        {
            GameConfig config = GameConfig.CreateDefault();
            var logger = new InMemoryGameLogger();
            var clock = new GameClock(logger);
            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();

            RoomSession room = RoomSession.CreateHostRoom(hostId, "HostPC", "PC Room", 7, string.Empty, "0.1.0", config, clock);
            JoinResult join = room.EvaluateJoin(new JoinRequest(clientId, "ClientPC", "0.1.0", string.Empty));

            Assert.IsTrue(join.Approved);
            Assert.AreEqual(2, room.Slots.Count);
            Assert.AreEqual(7, room.MaxPlayers);
            Assert.AreEqual(5, room.MaxPlayers - room.Slots.Count);
        }
    }
}
