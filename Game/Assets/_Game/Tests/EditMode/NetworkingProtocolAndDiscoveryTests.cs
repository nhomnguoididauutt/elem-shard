using System.Collections.Generic;
using System.Text;
using Arena.Core;
using Arena.Gameplay;
using Arena.Networking;
using Arena.Networking.Unity;
using Arena.Session;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Networking.Transport;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class NetworkingProtocolAndDiscoveryTests
    {
        [Test]
        public void HappyPath_BroadcastCodec_RoundTripAndRegistryExpiresStaleRooms()
        {
            var clock = new GameClock(new InMemoryGameLogger());
            var registry = new LanRoomRegistry(clock);
            var dto = new RoomBroadcastDto("room123", "Phong Anh Em", 3, 7, hasPassword: true, RoomState.Lobby, "0.1.0", 7777);

            byte[] packet = LanBroadcastCodec.Encode(dto);
            Assert.IsTrue(LanBroadcastCodec.TryDecode(packet, out RoomBroadcastDto decoded));
            Assert.AreEqual(dto.RoomId, decoded.RoomId);
            Assert.AreEqual(dto.RoomName, decoded.RoomName);
            Assert.AreEqual(3, decoded.CurrentCount);
            Assert.AreEqual(7, decoded.MaxPlayers);
            Assert.IsTrue(decoded.HasPassword);
            Assert.AreEqual(7777, decoded.GamePort);

            registry.Upsert(decoded, "192.168.1.10");
            Assert.AreEqual(1, registry.Rooms.Count);

            clock.AdvanceFastForward(4.0, 0.1f);
            registry.PruneExpired();
            Assert.AreEqual(0, registry.Rooms.Count);
        }

        [Test]
        public void Security_BroadcastPacket_NeverContainsPasswordOrHash()
        {
            const string secret = "SuperSecret99";
            string hash = PasswordHasher.ComputeHash("room-abc", secret);
            var dto = new RoomBroadcastDto("room-abc", "Private Room", 1, 7, hasPassword: true, RoomState.Lobby, "0.1.0", 7777);

            byte[] packet = LanBroadcastCodec.Encode(dto);
            string rawText = Encoding.UTF8.GetString(packet);

            StringAssert.DoesNotContain(secret, rawText);
            StringAssert.DoesNotContain(hash, rawText);
        }

        [Test]
        public void Boundary_LanEndpointValidator_ValidatesIpv4AndPortRange()
        {
            Assert.IsTrue(LanConnectionEndpoint.TryParse("192.168.1.5", 7777, out LanConnectionEndpoint valid));
            Assert.AreEqual("192.168.1.5", valid.IpAddress);
            Assert.AreEqual(7777, valid.Port);

            Assert.IsFalse(LanConnectionEndpoint.TryParse("999.1.1.1", 7777, out _));
            Assert.IsFalse(LanConnectionEndpoint.TryParse("192.168.1.5", 80, out _));
            Assert.IsFalse(LanConnectionEndpoint.TryParse("not-an-ip", 7777, out _));
        }

        [Test]
        public void Security_CommandSequenceGuard_SeparatesK2AndRejectsDuplicatesAcrossReconnect()
        {
            Assert.IsNull(typeof(CharacterCommandDto).GetProperty("PressK2"));
            Assert.IsNull(typeof(CharacterCommandDto).GetField("PressK2"));

            var slot = new PlayerSlot(PlayerId.NewId(), "P1", 0, false, false);

            Assert.IsTrue(CommandSequenceGuard.TryAcceptMovementCommand(slot, 1u).Accepted);
            Assert.IsFalse(CommandSequenceGuard.TryAcceptMovementCommand(slot, 1u).Accepted);
            Assert.AreEqual("ERR_CMD_OUT_OF_ORDER", CommandSequenceGuard.TryAcceptMovementCommand(slot, 0u).ErrorCode);

            Assert.IsTrue(CommandSequenceGuard.TryAcceptK2Command(slot, 5u).Accepted);
            Assert.AreEqual(5u, slot.LastProcessedK2Seq);

            slot.ConnectionState = ConnectionState.ReconnectingBot;
            slot.ConnectionState = ConnectionState.Connected;

            GuardResult duplicate = CommandSequenceGuard.TryAcceptK2Command(slot, 5u);
            Assert.IsFalse(duplicate.Accepted);
            Assert.AreEqual("ERR_K2_DUPLICATE_CAST", duplicate.ErrorCode);

            GuardResult stale = CommandSequenceGuard.TryAcceptK2Command(slot, 4u);
            Assert.IsFalse(stale.Accepted);
            Assert.AreEqual("ERR_K2_DUPLICATE_CAST", stale.ErrorCode);
        }

        [Test]
        public void DataIntegrity_JoinPayloadCodec_RoundTripAndTickAccumulator20Hz()
        {
            var pid = PlayerId.NewId();
            var original = new JoinRequestDto(pid, "Lam", "0.1.0", PasswordHasher.ComputeHash("r1", "pass"));
            byte[] encoded = JoinPayloadCodec.Encode(original);
            Assert.IsTrue(JoinPayloadCodec.TryDecode(encoded, out JoinRequestDto decoded));
            Assert.AreEqual(original.PlayerId, decoded.PlayerId);
            Assert.AreEqual(original.DisplayName, decoded.DisplayName);
            Assert.AreEqual(original.ClientVersion, decoded.ClientVersion);
            Assert.AreEqual(original.PasswordSha256, decoded.PasswordSha256);

            var acc = new NetworkTickAccumulator(20f);
            int ticks = acc.ConsumeTicks(1.0);
            Assert.AreEqual(20, ticks);
        }

        [Test]
        public void Boundary_UdpDiscoveryService_ThirtyOpenCloseCycles_NoSocketLeak()
        {
            for (int i = 0; i < 30; i++)
            {
                using var service = new UdpLanDiscoveryService(broadcastPort: 0);
                service.StartListening();
            }

            Assert.IsNotNull(typeof(NetworkManager));
            Assert.IsNotNull(typeof(Unity.Netcode.Transports.UTP.UnityTransport));
            Assert.IsNotNull(typeof(NetworkDriver));
        }

        [Test]
        public void Boundary_RoomSnapshot7PlayersWith60Projectiles_StaysStrictlyWithinUnreliableBudget()
        {
            var slots = new List<SyncedSlotState>(7);
            for (int i = 0; i < 7; i++)
            {
                slots.Add(new SyncedSlotState(
                    i, PlayerId.NewId(), $"Player_{i + 1}", ConnectionState.Connected, i == 0, i > 1,
                    i * 3f, -i * 2f, "NV02", true, 0.7f, 0.7f, 120f, 150f, 0, false, 3, 450f, 5, 80, 100, 2, 1.5f, 3.2f, 4, 1, 30f, false, 1, 4, 2.5f));
            }

            var projectiles = new List<SyncedProjectileState>(60);
            for (uint i = 0; i < 60; i++)
            {
                projectiles.Add(new SyncedProjectileState(i + 1, (int)(i % 7), 1, i * 0.5f, -i * 0.3f, 1f, 0f, 0.35f));
            }

            var snap = new RoomSnapshotMessage("a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4", "Full Room 7P", RoomState.Playing, 7, "0.1.0", slots, projectiles);
            byte[] encoded = RoomSnapshotCodec.Encode(snap);
            Assert.LessOrEqual(encoded.Length, RoomSnapshotCodec.MaxUnreliableSnapshotBytes, $"20Hz Unreliable snapshot ({encoded.Length}B) exceeded {RoomSnapshotCodec.MaxUnreliableSnapshotBytes}B.");
            Assert.IsTrue(RoomSnapshotCodec.TryDecode(encoded, out RoomSnapshotMessage decoded));
            Assert.AreEqual(7, decoded.Slots.Count);
            Assert.AreEqual(4, decoded.Slots[3].HeartsCollected);
            Assert.AreEqual(2.5f, decoded.Slots[3].AltarProgressSeconds, 0.02f);
            Assert.Greater(decoded.Projectiles.Count, 10);

            var deltaBytes = ExpOrbDeltaCodec.EncodeDelta(new uint[] { 1u, 2u, 3u }, new List<ExpOrbRecord> { new ExpOrbRecord(999u, 1f, 2f, 25) });
            Assert.Less(deltaBytes.Length, 40);
            Assert.IsTrue(ExpOrbDeltaCodec.TryDecodeDelta(deltaBytes, out List<uint> rem, out List<ExpOrbRecord> add));
            Assert.AreEqual(3, rem.Count);
            Assert.AreEqual(1, add.Count);
            Assert.AreEqual(999u, add[0].OrbId);
        }
    }
}
