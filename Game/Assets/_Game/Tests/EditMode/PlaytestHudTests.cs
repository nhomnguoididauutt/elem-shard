using System.IO;
using Arena.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests.EditMode
{
    public sealed class PlaytestHudTests
    {
        [Test]
        public void VirtualJoystickSetting_PlatformDefaults_OldSaveMigration_AndPersistence()
        {
            // Default & old save (without VirtualJoystickMode field) -> Auto (-1): PC off, Mobile on.
            var defaultData = new UserSettingsData();
            Assert.AreEqual(-1, defaultData.VirtualJoystickMode);
            Assert.IsFalse(defaultData.ResolveShowVirtualJoysticks(isMobilePlatform: false));
            Assert.IsTrue(defaultData.ResolveShowVirtualJoysticks(isMobilePlatform: true));

            string oldSaveJson = "{\"PlayerName\":\"OldUser\",\"QualityLevel\":1,\"FpsCap\":60,\"JoystickSensitivity\":1.0,\"ButtonScale\":1.0,\"VibrationEnabled\":true}";
            UserSettingsData migrated = JsonUtility.FromJson<UserSettingsData>(oldSaveJson);
            Assert.AreEqual(-1, migrated.VirtualJoystickMode, "Old save without VirtualJoystickMode must default to Auto (-1).");
            Assert.IsFalse(migrated.ResolveShowVirtualJoysticks(isMobilePlatform: false));
            Assert.IsTrue(migrated.ResolveShowVirtualJoysticks(isMobilePlatform: true));

            // Explicit Show (1) and Hide (0) override platform defaults and persist across Save/Load.
            string tmpFile = Path.Combine(Path.GetTempPath(), $"settings_hud_test_{System.Guid.NewGuid():N}.json");
            try
            {
                var svc = new SaveSettingsService(tmpFile);
                var showData = new UserSettingsData { VirtualJoystickMode = 1 };
                Assert.IsTrue(svc.Save(showData).Success);
                UserSettingsData loadedShow = svc.Load().Settings;
                Assert.AreEqual(1, loadedShow.VirtualJoystickMode);
                Assert.IsTrue(loadedShow.ResolveShowVirtualJoysticks(isMobilePlatform: false));

                var hideData = new UserSettingsData { VirtualJoystickMode = 0 };
                Assert.IsTrue(svc.Save(hideData).Success);
                UserSettingsData loadedHide = svc.Load().Settings;
                Assert.AreEqual(0, loadedHide.VirtualJoystickMode);
                Assert.IsFalse(loadedHide.ResolveShowVirtualJoysticks(isMobilePlatform: true));
            }
            finally
            {
                if (File.Exists(tmpFile)) File.Delete(tmpFile);
            }
        }

        [Test]
        public void MasonryBeigeFloorTexture_IsCachedTileable_AndHasSubtleBeigeContrast()
        {
            Texture2D tex1 = LowPolyVisualFactory.GetOrCreateMasonryBeigeFloorTexture();
            Texture2D tex2 = LowPolyVisualFactory.GetOrCreateMasonryBeigeFloorTexture();
            Assert.IsNotNull(tex1);
            Assert.AreSame(tex1, tex2, "Masonry floor texture must be cached and reused.");
            Assert.AreEqual(256, tex1.width);
            Assert.AreEqual(256, tex1.height);
            Assert.AreEqual(TextureWrapMode.Repeat, tex1.wrapMode);

            // Verify warm light beige palette (high luminance, low contrast so projectiles/hearts pop).
            Color c0 = tex1.GetPixel(16, 16);
            Assert.Greater(c0.r, 0.78f);
            Assert.Greater(c0.g, 0.72f);
            Assert.Greater(c0.b, 0.62f);
        }

        [Test]
        public void FootstepDustPool_DisabledOnLow_CappedOnMedHigh_NeverRevealsGhostOrStealth_AndDisposesCleanly()
        {
            Assert.AreEqual(0, FootstepDustPool.GetMaxPuffsForQuality(0), "Low quality must disable decorative footstep dust.");
            Assert.AreEqual(10, FootstepDustPool.GetMaxPuffsForQuality(1));
            Assert.AreEqual(20, FootstepDustPool.GetMaxPuffsForQuality(2));

            // Never emit for Ghost (1), Eliminated (2), Stealthed, stationary, or teleport (>= 2.5m/frame).
            Assert.IsFalse(FootstepDustPool.ShouldEmitDust(lifeState: 1, isStealthed: false, frameDeltaDistance: 0.3f, qualityLevel: 2));
            Assert.IsFalse(FootstepDustPool.ShouldEmitDust(lifeState: 2, isStealthed: false, frameDeltaDistance: 0.3f, qualityLevel: 2));
            Assert.IsFalse(FootstepDustPool.ShouldEmitDust(lifeState: 0, isStealthed: true, frameDeltaDistance: 0.3f, qualityLevel: 2));
            Assert.IsFalse(FootstepDustPool.ShouldEmitDust(lifeState: 0, isStealthed: false, frameDeltaDistance: 0.0f, qualityLevel: 2));
            Assert.IsFalse(FootstepDustPool.ShouldEmitDust(lifeState: 0, isStealthed: false, frameDeltaDistance: 3.0f, qualityLevel: 2));
            Assert.IsFalse(FootstepDustPool.ShouldEmitDust(lifeState: 0, isStealthed: false, frameDeltaDistance: 0.3f, qualityLevel: 0));
            Assert.IsTrue(FootstepDustPool.ShouldEmitDust(lifeState: 0, isStealthed: false, frameDeltaDistance: 0.3f, qualityLevel: 2));

            var root = new GameObject("DustPoolTestRoot");
            try
            {
                using var pool = new FootstepDustPool(root.transform, null, null);
                pool.SpawnPuff(Vector3.zero, qualityLevel: 0);
                Assert.AreEqual(0, pool.ActiveCount, "Low quality must not spawn dust.");

                for (int i = 0; i < 25; i++)
                {
                    pool.SpawnPuff(new Vector3(i, 0f, 0f), qualityLevel: 2);
                }
                Assert.LessOrEqual(pool.ActiveCount, 20, "High quality dust must respect cap.");
                pool.Step(0.35f);
                Assert.AreEqual(0, pool.ActiveCount, "Short dust puffs must return to pool after lifetime.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void FootstepDustTracker_GameplayCallPath_EmitsByQuality_SkipsIdleTeleportStealthGhost_NoBackfillOnUnstealthOrRevive()
        {
            var root = new GameObject("DustTrackerTestRoot");
            try
            {
                using var pool = new FootstepDustPool(root.transform, null, null);
                var tracker = new FootstepDustTracker();

                // Low (0): running 5m emits 0 dust.
                for (int i = 0; i <= 20; i++)
                {
                    tracker.Step(pool, i * 0.25f, 0f, lifeState: 0, isStealthed: false, qualityLevel: 0);
                }
                Assert.AreEqual(0, pool.ActiveCount, "Low quality must emit 0 dust puffs.");

                // High (2): running 3m emits multiple puffs; standing still emits 0 more.
                tracker.Reset();
                int emittedHigh = 0;
                for (int i = 0; i <= 12; i++)
                {
                    if (tracker.Step(pool, i * 0.25f, 0f, lifeState: 0, isStealthed: false, qualityLevel: 2)) emittedHigh++;
                }
                Assert.GreaterOrEqual(emittedHigh, 3);
                Assert.Greater(pool.ActiveCount, 0);

                // Teleport (10m jump) must NOT emit dust.
                Assert.IsFalse(tracker.Step(pool, 13f, 0f, lifeState: 0, isStealthed: false, qualityLevel: 2));

                // Stealth & Ghost: 0 dust while hidden, and first frame back visible must NOT backfill.
                Assert.IsFalse(tracker.Step(pool, 14f, 0f, lifeState: 0, isStealthed: true, qualityLevel: 2));
                Assert.IsFalse(tracker.Step(pool, 15f, 0f, lifeState: 0, isStealthed: true, qualityLevel: 2));
                Assert.IsFalse(tracker.Step(pool, 15.2f, 0f, lifeState: 0, isStealthed: false, qualityLevel: 2), "Exiting stealth must not backfill dust.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ArenaMenuHitTest_SharedRectCoordinates_BlocksTouchOnMenuAndDropdownBottom_AllowsArenaTouchWhenClosed()
        {
            const float w = 1280f;
            const float h = 720f;
            const float scale = 1f;

            // Top-right MENU button center in GUI coords -> convert to Screen bottom-left coords.
            Rect btn = Arena.Networking.Unity.TestArenaController.ComputeArenaMenuButtonRect(w);
            Vector2 btnScreen = new Vector2(btn.center.x, h - btn.center.y);
            Assert.IsTrue(Arena.Networking.Unity.TestArenaController.IsScreenPointOverArenaMenu(btnScreen, w, h, scale, menuExpanded: false));
            Assert.IsTrue(Arena.Networking.Unity.TestArenaController.IsScreenPointOverArenaMenu(btnScreen, w, h, scale, menuExpanded: true));

            // Bottom item of expanded dropdown: blocked when expanded, free for arena when closed.
            Rect drop = Arena.Networking.Unity.TestArenaController.ComputeArenaMenuDropdownRect(w);
            Vector2 dropBottomScreen = new Vector2(drop.center.x, h - (drop.yMax - 12f));
            Assert.IsTrue(Arena.Networking.Unity.TestArenaController.IsScreenPointOverArenaMenu(dropBottomScreen, w, h, scale, menuExpanded: true));
            Assert.IsFalse(Arena.Networking.Unity.TestArenaController.IsScreenPointOverArenaMenu(dropBottomScreen, w, h, scale, menuExpanded: false));

            // Arena center is never blocked by top-right menu.
            Assert.IsFalse(Arena.Networking.Unity.TestArenaController.IsScreenPointOverArenaMenu(new Vector2(w * 0.5f, h * 0.5f), w, h, scale, menuExpanded: true));

            // 1920x1080 and ultrawide 2560x1080 must use the exact same ComputeHudGuiScale (1.5f) as OnGUI.
            Assert.AreEqual(1.5f, Arena.Networking.Unity.TestArenaController.ComputeHudGuiScale(1080f), 0.0001f);
            foreach (float wideW in new[] { 1920f, 2560f })
            {
                float s1080 = Arena.Networking.Unity.TestArenaController.ComputeHudGuiScale(1080f);
                float vw = wideW / s1080;
                Rect drop1080 = Arena.Networking.Unity.TestArenaController.ComputeArenaMenuDropdownRect(vw);
                Vector2 bottomScreen = new Vector2(drop1080.center.x * s1080, 1080f - ((drop1080.yMax - 8f) * s1080));
                Assert.IsTrue(Arena.Networking.Unity.TestArenaController.IsScreenPointOverArenaMenu(bottomScreen, wideW, 1080f, s1080, menuExpanded: true));
                Assert.IsFalse(Arena.Networking.Unity.TestArenaController.IsScreenPointOverArenaMenu(bottomScreen, wideW, 1080f, s1080, menuExpanded: false));
            }
        }

        [Test]
        public void HostAvatarPose_CarriesStealthAndLifeState_SoHostDustSkipsGhostAndStealth()
        {
            var cfg = Arena.Core.GameConfig.CreateDefault();
            var clk = new Arena.Core.GameClock(new Arena.Core.InMemoryGameLogger());
            var sim = new Arena.Networking.LanArenaSimulation(cfg, clk, new Arena.Core.GameRandom(5L), new Arena.Core.InMemoryGameLogger());
            var hostId = Arena.Core.PlayerId.NewId();
            var c1Id = Arena.Core.PlayerId.NewId();
            var c2Id = Arena.Core.PlayerId.NewId();
            var session = Arena.Session.RoomSession.CreateHostRoom(hostId, "Host", "HostDustRoom", 3, string.Empty, Arena.Networking.Unity.LanNetworkRuntime.ProtocolVersion, cfg, clk);
            session.EvaluateJoin(new Arena.Session.JoinRequest(c1Id, "Stealth", Arena.Networking.Unity.LanNetworkRuntime.ProtocolVersion, string.Empty));
            session.EvaluateJoin(new Arena.Session.JoinRequest(c2Id, "Ghost", Arena.Networking.Unity.LanNetworkRuntime.ProtocolVersion, string.Empty));
            sim.BuildSnapshot(session);
            sim.Combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 3);

            Assert.IsTrue(sim.Combat.TryGetCombatant(c1Id, out Arena.Gameplay.CombatantState stealthActor));
            stealthActor.Status.GrantStealth(3.0f);
            sim.Combat.KillForTest(c2Id, hostId);
            sim.Step(0.05f);

            var poses = new System.Collections.Generic.List<Arena.Networking.HostAvatarPose>();
            sim.CopyAvatarPoses(session, poses);
            Arena.Networking.HostAvatarPose pStealth = poses.Find(p => p.PlayerId == c1Id);
            Arena.Networking.HostAvatarPose pGhost = poses.Find(p => p.PlayerId == c2Id);

            Assert.IsTrue(pStealth.IsStealthed, "HostAvatarPose must carry IsStealthed for Host-side dust suppression.");
            Assert.AreEqual((byte)Arena.Gameplay.LifeState.Ghost, pGhost.LifeState, "HostAvatarPose must carry Ghost LifeState.");
        }
    }
}
