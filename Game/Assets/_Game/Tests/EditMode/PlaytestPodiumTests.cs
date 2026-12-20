using System.Collections.Generic;
using Arena.Core;
using Arena.Gameplay;
using Arena.Networking;
using Arena.Networking.Unity;
using Arena.Presentation;
using Arena.Session;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests.EditMode
{
    public sealed class PlaytestPodiumTests
    {
        [Test]
        public void UpgradeNotice_ShowsExactMessage_ExtendsSingleLine_FadesIn750ms_ClearsOnOpenOrStateChange_AndPreservesNetworkErrors()
        {
            var notice = new UpgradeNoticeState();
            Assert.IsFalse(notice.IsVisible);

            notice.Show();
            Assert.IsTrue(notice.IsVisible);
            Assert.AreEqual("Chưa đủ kinh nghiệm", notice.Message);
            Assert.AreEqual(0.75f, UpgradeNoticeState.DefaultDurationSeconds, 0.001f);
            Assert.AreEqual(1.0f, notice.Alpha, 0.001f);

            // Step 0.60s -> inside fade-out window (alpha < 1, still visible).
            notice.Step(0.60f);
            Assert.IsTrue(notice.IsVisible);
            Assert.Less(notice.Alpha, 1.0f);
            Assert.Greater(notice.Alpha, 0.0f);

            // Repeated press extends the single line back to full 0.75s & alpha 1.
            notice.Show();
            Assert.AreEqual(UpgradeNoticeState.DefaultDurationSeconds, notice.RemainingSeconds, 0.001f);
            Assert.AreEqual(1.0f, notice.Alpha, 0.001f);

            // Network error is never hidden by upgrade notice, while ERR_NO_PENDING_UPGRADE never shows raw error code.
            CenterNoticeDisplay netErr = CenterHudNoticeResolver.Resolve(false, string.Empty, "ERR_CONNECT_TIMEOUT", notice);
            Assert.AreEqual(CenterNoticeKind.NetworkOrError, netErr.Kind);
            Assert.AreEqual("Lỗi: ERR_CONNECT_TIMEOUT", netErr.Text);

            CenterNoticeDisplay suppressedRaw = CenterHudNoticeResolver.Resolve(false, string.Empty, "ERR_NO_PENDING_UPGRADE", notice);
            Assert.AreEqual(CenterNoticeKind.UpgradeNotice, suppressedRaw.Kind);
            Assert.AreEqual("Chưa đủ kinh nghiệm", suppressedRaw.Text);
            Assert.IsFalse(CenterHudNoticeResolver.ShouldShowRawErrorCode("ERR_NO_PENDING_UPGRADE"));

            // Step full 0.75s -> completely hidden.
            notice.Step(0.75f);
            Assert.IsFalse(notice.IsVisible);
            Assert.AreEqual(0f, notice.Alpha, 0.001f);

            // Immediate clear when card offer opens or match state changes.
            notice.Show();
            notice.Clear();
            Assert.IsFalse(notice.IsVisible);

            // Upgrade notice rect sits at x=50%, y=30% (below Boss HUD/upgrade button, above center avatar) on 1280x720 and ultrawide 2560x1080.
            foreach (float vw in new[] { 1280f, 2560f / TestArenaController.ComputeHudGuiScale(1080f) })
            {
                Rect r = CenterHudNoticeResolver.ComputeUpgradeNoticeRect(vw, 720f);
                Assert.GreaterOrEqual(r.height, 44f, "Notice line must be tall enough for Vietnamese diacritics.");
                Assert.AreEqual(vw * 0.5f, r.center.x, 0.5f, "Upgrade notice must be horizontally centered.");
                Assert.AreEqual(720f * 0.30f, r.center.y, 0.5f, "Upgrade notice center must sit at 30% screen height.");
                Assert.Greater(r.y, 100f, "Must stay below Boss bar / Upgrade button.");
                Assert.Less(r.yMax, 300f, "Must stay above center avatar and world HP bar.");
            }
        }

        [Test]
        public void ResultsPodium_TwoPlayersOmitThird_SevenPlayersTopThreeOnly_VietnameseTruncation_SharedRank_AndLayoutGeometry()
        {
            var p1 = PlayerId.NewId();
            var p2 = PlayerId.NewId();
            var p3 = PlayerId.NewId();
            var p4 = PlayerId.NewId();

            // 1. Two-player match omits 3rd podium slot.
            var twoRanks = new List<MatchRankingEntry>
            {
                new MatchRankingEntry(1, false, p1, "Nguyễn Hoàng Minh Khôi Đại Hiệp", 0, 5, 8, 900f, true, true),
                new MatchRankingEntry(2, false, p2, "Trần Thảo Vy", 1, 2, 6, 400f, false, false)
            };
            List<PodiumSlotEntry> twoSlots = ResultsPodiumModel.BuildSlots(twoRanks);
            Assert.AreEqual(2, twoSlots.Count);
            Assert.IsTrue(twoSlots[0].ShowGoldTrophy);
            Assert.AreEqual("HẠNG 1", twoSlots[0].RankLabel);
            Assert.IsTrue(twoSlots[0].DisplayName.EndsWith("…"), "Long Vietnamese name must truncate cleanly with ellipsis.");
            Assert.LessOrEqual(twoSlots[0].DisplayName.Length, ResultsPodiumModel.MaxDisplayNameChars);
            Assert.AreEqual("HẠNG 2", twoSlots[1].RankLabel);
            Assert.AreEqual("Trần Thảo Vy", twoSlots[1].DisplayName);

            PodiumLayoutRects twoLayout = ResultsPodiumModel.ComputeLayout(new Rect(24f, 56f, 600f, 280f), twoSlots.Count);
            Assert.IsTrue(twoLayout.HasFirst);
            Assert.IsTrue(twoLayout.HasSecond);
            Assert.IsFalse(twoLayout.HasThird, "Two-player match must omit 3rd podium slot.");

            // 2. Simultaneous death (shared rank 1) + 4th player outside top 3 omitted.
            var tieRanks = new List<MatchRankingEntry>
            {
                new MatchRankingEntry(1, true, p1, "An", 0, 3, 5, 500f, false, false),
                new MatchRankingEntry(1, true, p2, "Bình", 1, 3, 5, 500f, false, false),
                new MatchRankingEntry(3, false, p3, "Cường", 2, 1, 4, 200f, false, false),
                new MatchRankingEntry(4, false, p4, "Dũng Ngoài Top 3", 3, 0, 2, 50f, false, false)
            };
            List<PodiumSlotEntry> tieSlots = ResultsPodiumModel.BuildSlots(tieRanks);
            Assert.AreEqual(3, tieSlots.Count, "Players outside top 3 must be omitted from podium.");
            Assert.AreEqual("HẠNG 1=", tieSlots[0].RankLabel);
            Assert.AreEqual("HẠNG 1=", tieSlots[1].RankLabel);
            Assert.AreEqual("HẠNG 3", tieSlots[2].RankLabel);

            // 3. Layout geometry at 1280x720 and ultrawide 2560x1080: Rank 1 largest center top, Rank 2 bottom left, Rank 3 bottom right, zero overlap.
            foreach (float vw in new[] { 1280f, 2560f / TestArenaController.ComputeHudGuiScale(1080f) })
            {
                float panelW = Mathf.Clamp(vw * 0.64f, 500f, 700f);
                Rect area = new Rect(24f, 56f, panelW - 48f, 300f);
                PodiumLayoutRects layout = ResultsPodiumModel.ComputeLayout(area, 3);
                Assert.Greater(layout.FirstRect.width, layout.SecondRect.width);
                Assert.Greater(layout.FirstRect.height, layout.SecondRect.height);
                Assert.Less(layout.FirstRect.yMax, layout.SecondRect.y);
                Assert.Less(layout.SecondRect.xMax, layout.ThirdRect.x);
                Assert.AreEqual(area.center.x, layout.FirstRect.center.x, 0.5f);
                Assert.IsFalse(layout.FirstRect.Overlaps(layout.SecondRect));
                Assert.IsFalse(layout.FirstRect.Overlaps(layout.ThirdRect));
                Assert.IsFalse(layout.SecondRect.Overlaps(layout.ThirdRect));
            }

            // 4. Gold trophy texture is cached and has opaque gold pixels.
            Texture2D t1 = PlaytestHudVisuals.GetOrCreateGoldTrophyTexture();
            Texture2D t2 = PlaytestHudVisuals.GetOrCreateGoldTrophyTexture();
            Assert.IsNotNull(t1);
            Assert.AreSame(t1, t2);
            Color cupCenter = t1.GetPixel(32, 42);
            Assert.Greater(cupCenter.a, 0.9f);
            Assert.Greater(cupCenter.r, 0.65f);
            Assert.Greater(cupCenter.g, 0.45f);
        }

        [Test]
        public void OceanBlueShieldHud_InlineHorizontalExtension_FullAndPartialHp_Depletion_WideScreenCap_AndUnchangedSimulationMath()
        {
            const float barX = 86f;
            const float baseBarW = 252f;
            Rect baseHpRect = new Rect(barX, 24f, baseBarW, 24f);
            float maxTotal1280 = ((1280f - 300f) * 0.5f) - 24f - barX; // 380px

            // Full HP 150 + 45 shield -> green keeps exact baseBarW, blue extends +30% inline to the right, text "195".
            HudHealthDisplayModel fullWithShield = HudHealthDisplayModel.Evaluate(150f, 150f, 45f);
            Assert.IsTrue(fullWithShield.HasShield);
            Assert.AreEqual("195", fullWithShield.HpDisplayText);
            Assert.AreEqual(1.0f, fullWithShield.HpFillRatio, 0.001f);
            Assert.AreEqual(45f / 150f, fullWithShield.ShieldFillRatio, 0.001f);
            InlineHealthBarRects fullBars = fullWithShield.ComputeInlineBarRects(baseHpRect, maxTotal1280);
            Assert.AreEqual(baseBarW, fullBars.HpFillRect.width, 0.01f);
            Assert.AreEqual(fullBars.HpFillRect.xMax, fullBars.ShieldFillRect.x, 0.01f);
            Assert.AreEqual(fullBars.HpFillRect.y, fullBars.ShieldFillRect.y, 0.01f);
            Assert.AreEqual(fullBars.HpFillRect.height, fullBars.ShieldFillRect.height, 0.01f);
            Assert.AreEqual(baseBarW * 0.30f, fullBars.ShieldFillRect.width, 0.01f);
            Assert.AreEqual(baseBarW * 1.30f, fullBars.TrackRect.width, 0.01f);

            // Lose 20 shield -> green stays unchanged, ONLY blue shrinks, text "175".
            HudHealthDisplayModel afterHit = HudHealthDisplayModel.Evaluate(150f, 150f, 25f);
            Assert.IsTrue(afterHit.HasShield);
            Assert.AreEqual("175", afterHit.HpDisplayText);
            InlineHealthBarRects hitBars = afterHit.ComputeInlineBarRects(baseHpRect, maxTotal1280);
            Assert.AreEqual(baseBarW, hitBars.HpFillRect.width, 0.01f);
            Assert.AreEqual(baseBarW * (25f / 150f), hitBars.ShieldFillRect.width, 0.01f);

            // Shield depleted -> blue width 0, track back to baseBarW, text "150/150".
            HudHealthDisplayModel noShield = HudHealthDisplayModel.Evaluate(150f, 150f, 0f);
            Assert.IsFalse(noShield.HasShield);
            Assert.AreEqual(0f, noShield.ShieldFillRatio, 0.001f);
            Assert.AreEqual("150/150", noShield.HpDisplayText);
            InlineHealthBarRects noShieldBars = noShield.ComputeInlineBarRects(baseHpRect, maxTotal1280);
            Assert.AreEqual(0f, noShieldBars.ShieldFillRect.width, 0.01f);
            Assert.AreEqual(baseBarW, noShieldBars.TrackRect.width, 0.01f);

            // Partial HP 90/150 + 45 shield -> 60% green + 30% blue contiguous inline, text "135"; depleted -> "90/150".
            HudHealthDisplayModel partialWithShield = HudHealthDisplayModel.Evaluate(90f, 150f, 45f);
            Assert.IsTrue(partialWithShield.HasShield);
            Assert.AreEqual("135", partialWithShield.HpDisplayText);
            InlineHealthBarRects partialBars = partialWithShield.ComputeInlineBarRects(baseHpRect, maxTotal1280);
            Assert.AreEqual(baseBarW * 0.60f, partialBars.HpFillRect.width, 0.01f);
            Assert.AreEqual(partialBars.HpFillRect.xMax, partialBars.ShieldFillRect.x, 0.01f);
            Assert.AreEqual(baseBarW * 0.30f, partialBars.ShieldFillRect.width, 0.01f);
            Assert.AreEqual(baseBarW, partialBars.TrackRect.width, 0.01f);

            HudHealthDisplayModel partialNoShield = HudHealthDisplayModel.Evaluate(90f, 150f, 0f);
            Assert.IsFalse(partialNoShield.HasShield);
            Assert.AreEqual("90/150", partialNoShield.HpDisplayText);

            // Huge shield on 1280x720 and ultrawide 2560x1080 never overlaps center Boss HUD.
            HudHealthDisplayModel overShield = HudHealthDisplayModel.Evaluate(150f, 150f, 320f);
            Assert.AreEqual("470", overShield.HpDisplayText);
            foreach (float vw in new[] { 1280f, 2560f / TestArenaController.ComputeHudGuiScale(1080f) })
            {
                float centerBossLeft = (vw - 300f) * 0.5f;
                float maxAllowed = Mathf.Max(baseBarW, centerBossLeft - 24f - barX);
                InlineHealthBarRects capped = overShield.ComputeInlineBarRects(baseHpRect, maxAllowed);
                Assert.LessOrEqual(capped.TrackRect.xMax, centerBossLeft - 24f + 0.01f, "Extended shield bar must leave clear space before center HUD.");
            }

            // Simulation integrity: shield does not inflate CombatantState.CurrentHp or MaxHp.
            var cfg = GameConfig.CreateDefault();
            var clk = new GameClock(new InMemoryGameLogger());
            var sim = new LanArenaSimulation(cfg, clk, new GameRandom(11L), new InMemoryGameLogger());
            var pid = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(pid, "Host", "ShieldSim", 2, string.Empty, LanNetworkRuntime.ProtocolVersion, cfg, clk);
            sim.BuildSnapshot(session);
            Assert.IsTrue(sim.Combat.TryGetCombatant(pid, out CombatantState c));
            float baseHp = c.CurrentHp;
            float baseMax = c.MaxHp;
            c.Status.GrantShield(45f, 5.0f);
            Assert.AreEqual(baseHp, c.CurrentHp, 0.001f, "Shield must not be added to simulated CurrentHp.");
            Assert.AreEqual(baseMax, c.MaxHp, 0.001f, "Shield must not alter simulated MaxHp.");
        }

        [Test]
        public void CountdownOverlay_HostClockSync_NoSnapshotRestart_OvershootCurve_ColorAlternation_CancelAndRematch_AndTextureReuse()
        {
            var cfg = GameConfig.CreateDefault();
            var clk = new GameClock(new InMemoryGameLogger());
            var sim = new LanArenaSimulation(cfg, clk, new GameRandom(7L), new InMemoryGameLogger());
            var hostId = PlayerId.NewId();
            var p2Id = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "CdRoom", 2, string.Empty, LanNetworkRuntime.ProtocolVersion, cfg, clk);
            session.EvaluateJoin(new JoinRequest(p2Id, "Client", LanNetworkRuntime.ProtocolVersion, string.Empty));
            session.SetReady(p2Id, true);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            Assert.AreEqual(RoomState.Countdown, session.State);
            Assert.AreEqual(3.0f, session.CountdownRemainingSeconds, 0.01f);

            // Snapshot codec round-trips CountdownRemainingSeconds within 1200B budget.
            RoomSnapshotMessage snap3 = sim.BuildSnapshot(session);
            byte[] encoded = RoomSnapshotCodec.Encode(snap3);
            Assert.LessOrEqual(encoded.Length, RoomSnapshotCodec.MaxUnreliableSnapshotBytes);
            Assert.IsTrue(RoomSnapshotCodec.TryDecode(encoded, out RoomSnapshotMessage decoded3, LanNetworkRuntime.ProtocolVersion, out _));
            Assert.AreEqual(3.0f, decoded3.CountdownRemainingSeconds, 0.01f);

            // Overlay model: enters step 3 once, repeated 20Hz snapshots do NOT restart animation or re-trigger SFX.
            var model = new CountdownOverlayModel();
            Assert.IsTrue(model.SyncFromHost(RoomState.Countdown, 3.0f, 0.016f));
            Assert.IsTrue(model.IsActive);
            Assert.AreEqual(3, model.CurrentStep);
            Assert.AreEqual(0f, model.CurrentScale, 0.001f);

            Assert.IsFalse(model.SyncFromHost(RoomState.Countdown, 2.95f, 0.05f));
            Assert.IsFalse(model.SyncFromHost(RoomState.Countdown, 2.90f, 0.09f));
            Assert.AreEqual(0.14f, model.StepElapsedSeconds, 0.001f);
            Assert.AreEqual(CountdownOverlayModel.OvershootPeakScale, model.CurrentScale, 0.01f, "Must reach 110% overshoot at ~0.14s.");

            Assert.IsFalse(model.SyncFromHost(RoomState.Countdown, 2.70f, 0.15f));
            Assert.AreEqual(1.0f, model.CurrentScale, 0.001f, "Must settle back to 100% after overshoot.");

            // Transition to step 2 triggers once, step 1 triggers once.
            Assert.IsTrue(model.SyncFromHost(RoomState.Countdown, 1.98f, 0.016f));
            Assert.AreEqual(2, model.CurrentStep);
            Assert.AreEqual(0f, model.StepElapsedSeconds, 0.001f);

            Assert.IsTrue(model.SyncFromHost(RoomState.Countdown, 0.99f, 0.016f));
            Assert.AreEqual(1, model.CurrentStep);

            // Immediate hide on Loading/Playing or Lobby cancel, and clean re-trigger on rematch.
            Assert.IsFalse(model.SyncFromHost(RoomState.Loading, 0f, 0.016f));
            Assert.IsFalse(model.IsActive);
            Assert.IsTrue(model.SyncFromHost(RoomState.Countdown, 2.95f, 0.016f), "Rematch must re-trigger countdown cleanly.");
            Assert.AreEqual(3, model.CurrentStep);
            Assert.IsFalse(model.SyncFromHost(RoomState.Lobby, 0f, 0.016f), "Cancel to Lobby must hide overlay immediately.");
            Assert.IsFalse(model.IsActive);

            // Style alternation: 3 & 1 black fill + double white stroke; 2 white fill + black stroke.
            Assert.IsTrue(CountdownOverlayModel.GetStyleForStep(3).HasDoubleWhiteStroke);
            Assert.IsFalse(CountdownOverlayModel.GetStyleForStep(2).HasDoubleWhiteStroke);
            Assert.IsTrue(CountdownOverlayModel.GetStyleForStep(1).HasDoubleWhiteStroke);

            // Procedural digit textures are cached/reused across Low/Med/High.
            Texture2D d3a = PlaytestHudVisuals.GetOrCreateCountdownDigitTexture(3);
            Texture2D d3b = PlaytestHudVisuals.GetOrCreateCountdownDigitTexture(3);
            Texture2D d2 = PlaytestHudVisuals.GetOrCreateCountdownDigitTexture(2);
            Texture2D d1 = PlaytestHudVisuals.GetOrCreateCountdownDigitTexture(1);
            Assert.AreSame(d3a, d3b);
            Assert.IsNotNull(d2);
            Assert.IsNotNull(d1);
        }
    }
}
