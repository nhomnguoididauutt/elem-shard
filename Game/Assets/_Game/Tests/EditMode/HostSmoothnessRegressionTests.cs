using System;
using System.Collections.Generic;
using System.Net;
using Arena.Core;
using Arena.Gameplay;
using Arena.Networking;
using Arena.Session;
using NUnit.Framework;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class HostSmoothnessRegressionTests
    {
        [Test]
        public void HostPose_UpdatesBetween20HzNetworkTicks_WithoutRebuildingSnapshot()
        {
            GameConfig config = GameConfig.CreateDefault();
            var logger = new InMemoryGameLogger();
            var clock = new GameClock(logger);
            var sim = new LanArenaSimulation(config, clock, new GameRandom(7L), logger);
            var hostId = PlayerId.NewId();
            var slot = new PlayerSlot(hostId, "Host", 0, isHost: true, isBot: false, characterId: "NV02");

            sim.EnsureAvatar(hostId, 0, "Host", "NV02", RoomState.Playing);
            Assert.IsTrue(sim.TryGetAvatarPose(hostId, out HostAvatarPose initialPose));

            var tickAccumulator = new NetworkTickAccumulator(20f);
            float frameDt = 0.016f; // ~60 FPS frame (< 50ms 20 Hz tick)
            int snapshotsEmitted = 0;

            sim.ApplyMovementCommand(slot, new CharacterCommandDto(1u, 1f, 0f, 0f, 1f, false, false), RoomState.Playing);
            clock.Advance(frameDt);
            sim.Step(frameDt);
            snapshotsEmitted += tickAccumulator.ConsumeTicks(frameDt);

            Assert.AreEqual(0, snapshotsEmitted, "Network tick should not have fired yet at 16ms.");
            Assert.IsTrue(sim.TryGetAvatarPose(hostId, out HostAvatarPose movedPose));
            Assert.Greater(movedPose.PosX, initialPose.PosX + 0.05f, "Host pose must advance immediately on the simulation frame.");
            Assert.Greater(movedPose.AimZ, 0.9f, "Host facing aim must update immediately without waiting for 20 Hz snapshot.");

            var buffer = new List<HostAvatarPose>(4);
            int copied = sim.CopyAvatarPoses(buffer);
            Assert.AreEqual(1, copied);
            Assert.AreEqual(movedPose.PosX, buffer[0].PosX, 0.0001f);
        }

        [Test]
        public void DrainVisualEventsIntoBuffer_HandlesEmptyAndPopulatedBatchesCleanly()
        {
            GameConfig config = GameConfig.CreateDefault();
            var logger = new InMemoryGameLogger();
            var clock = new GameClock(logger);
            var sim = new LanArenaSimulation(config, clock, new GameRandom(9L), logger);
            var attackerId = PlayerId.NewId();
            var slot = new PlayerSlot(attackerId, "Sword", 0, isHost: true, isBot: false, characterId: "NV01");
            var buffer = new List<CombatVisualEvent>(8);

            Assert.AreEqual(0, sim.DrainVisualEvents(buffer));
            Assert.AreEqual(0, buffer.Count);

            sim.EnsureAvatar(attackerId, 0, "Sword", "NV01", RoomState.Playing);
            sim.ApplyMovementCommand(slot, new CharacterCommandDto(1u, 0f, 0f, 1f, 0f, true, false), RoomState.Playing);

            int drained = sim.DrainVisualEvents(buffer);
            Assert.Greater(drained, 0);
            Assert.AreEqual(drained, buffer.Count);
            Assert.AreEqual(0, sim.DrainVisualEvents(buffer), "Second drain must return 0 events.");
        }

        [Test]
        public void FrameTimeTracker_ReportsFpsMaxMsAndSlowFramesPerWindow()
        {
            var tracker = new FrameTimeTracker(windowSeconds: 1.0f, slowFrameThresholdMs: 34.0f);

            // Feed 20 frames of 50ms (= 1.0s exact window, all 20 frames > 34ms)
            for (int i = 0; i < 20; i++)
            {
                tracker.RecordFrame(0.050f);
            }

            Assert.AreEqual(20, tracker.CurrentFps);
            Assert.AreEqual(50.0f, tracker.LastWindowMaxMs, 0.1f);
            Assert.AreEqual(20, tracker.LastWindowSlowFrames);

            // Next window: 59 fast frames (16ms) + 1 hitch frame (60ms) -> total 1.004s
            for (int i = 0; i < 59; i++)
            {
                tracker.RecordFrame(0.016f);
            }
            tracker.RecordFrame(0.060f);

            Assert.AreEqual(60, tracker.CurrentFps);
            Assert.AreEqual(60.0f, tracker.LastWindowMaxMs, 0.1f);
            Assert.AreEqual(1, tracker.LastWindowSlowFrames);
        }

        [Test]
        public void CachedBroadcastEndpoints_ReusesCachedListUntilInvalidated()
        {
            int resolveCalls = 0;
            var cache = new CachedBroadcastEndpointProvider(port =>
            {
                resolveCalls += 1;
                return new[] { new IPEndPoint(IPAddress.Broadcast, port) };
            });

            for (int i = 0; i < 10; i++)
            {
                IReadOnlyList<IPEndPoint> list = cache.GetEndpoints(47777);
                Assert.AreEqual(1, list.Count);
            }

            Assert.AreEqual(1, resolveCalls, "Broadcast endpoint scan must be cached across repeated sends.");

            cache.Invalidate();
            IReadOnlyList<IPEndPoint> refreshed = cache.GetEndpoints(47777);
            Assert.AreEqual(1, refreshed.Count);
            Assert.AreEqual(2, resolveCalls, "Explicit invalidate must trigger a single refresh.");

            // Changing port also triggers a refresh cleanly.
            cache.GetEndpoints(48888);
            Assert.AreEqual(3, resolveCalls);
        }
    }
}
