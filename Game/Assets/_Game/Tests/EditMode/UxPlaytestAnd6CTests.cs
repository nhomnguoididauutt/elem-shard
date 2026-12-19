using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Arena.Core;
using Arena.Gameplay;
using Arena.Networking;
using Arena.Presentation;
using Arena.Session;
using NUnit.Framework;
using UnityEngine;

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class UxPlaytestAnd6CTests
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
            _random = new GameRandom(20261220L);
            _map = ArenaMap.CreateDefault(_config);
            _combat = new CombatSystem(_config, _map, _clock, _random, _logger);
        }

        [Test]
        public void Ux005_SingleEntryFireball_RepeatedCasts_AndAllDeliveryKindsDamageBoss()
        {
            var hostId = PlayerId.NewId();
            var p2Id = PlayerId.NewId();
            var slot = new PlayerSlot(hostId, "Caster", 0, isHost: true, isBot: false, "NV02");
            CombatantState caster = _combat.AddOrUpdateCombatant(hostId, 0, "Caster", "NV02", RoomState.Playing);
            _combat.AddOrUpdateCombatant(p2Id, 1, "P2", "NV01", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);

            Assert.AreEqual(string.Empty, _combat.Boss.TryForceSpawn(_combat.ExpOrbs));
            CombatantState boss = _combat.Boss.State;
            Assert.IsNotNull(boss);
            float initialBossHp = boss.MaxHp;
            Assert.AreEqual(_config.BossMaxHpBase + (_config.BossHpPerPlayer * 2f), initialBossHp, 0.01f);

            // Grant 1 K2_FIREBALL entry and cast 7 times with cooldown=0 while keeping out of Boss melee range.
            _combat.K2Manager.AddSkill(caster.K2Chain, CardCatalog.GetById("K2_FIREBALL"));
            _combat.DevCooldownScale = 0f;

            for (int cast = 1; cast <= 7; cast++)
            {
                boss.SetPosition(0f, 0f);
                caster.SetPosition(-6.5f, 0f);
                caster.SetAim(1f, 0f);
                K2CastResult res = _combat.TriggerK2(slot, hostId, (uint)cast, 1f, 0f, RoomState.Playing);
                Assert.IsTrue(res.Accepted, $"Fireball cast #{cast} must be accepted (err={res.ErrorCode}).");
                for (int step = 0; step < 10; step++)
                {
                    _combat.Step(0.05f);
                }
            }

            TestContext.Out.WriteLine(
                $"[UX-005 SINGLE-ENTRY FIREBALL x7 CASTS] BossInitialHp={initialBossHp:F1} BossRemainingHp={(boss.IsAlive ? boss.CurrentHp : 0f):F1} " +
                $"BossHitsAccepted={_combat.BossHitsAccepted} BossTotalDamageAccepted={_combat.BossTotalDamageAccepted:F1}");

            Assert.AreEqual(7, _combat.BossHitsAccepted, "All 7 Fireball explosions must hit Boss (previously 0.00 due to missing Boss in DealRadialDamage).");
            Assert.AreEqual(189f, _combat.BossTotalDamageAccepted, 0.05f, "7 Fireball casts must deal 7 x 27.0 = 189.0 post-armor radial damage against BossArmor=20.");

            // Verify MeleeArc (NV01), LightningBolt (LineInstant), Quake (ConeSlow), and FireTrail (GroundLineDot) all hit Boss.
            AssertDeliveryHitsBoss("NV01", skillId: null, dist: 2.0f, label: "MeleeArc");
            AssertDeliveryHitsBoss("NV02", skillId: "K2_LIGHTNING_BOLT", dist: 5.0f, label: "LineInstant");
            AssertDeliveryHitsBoss("NV02", skillId: "K2_QUAKE", dist: 3.5f, label: "ConeSlow");
            AssertDeliveryHitsBoss("NV02", skillId: "K2_FIRE_TRAIL", dist: 4.0f, label: "GroundLineDot");
        }

        [Test]
        public void Ux005_FireballChain70Entries_ConsumesEntry_Spawns70Projectiles_KillsBoss_AndGrantsSingleReward()
        {
            // HUD displays "K2 (E)\nHỏa x70" from K2SkillCount (70 entries in K2Chain).
            var hostId = PlayerId.NewId();
            var p2Id = PlayerId.NewId();
            var slot = new PlayerSlot(hostId, "Caster70", 0, isHost: true, isBot: false, "NV02");
            CombatantState caster = _combat.AddOrUpdateCombatant(hostId, 0, "Caster70", "NV02", RoomState.Playing);
            _combat.AddOrUpdateCombatant(p2Id, 1, "P2", "NV01", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);

            Assert.AreEqual(string.Empty, _combat.Boss.TryForceSpawn(_combat.ExpOrbs));
            CombatantState boss = _combat.Boss.State;
            Assert.IsNotNull(boss);
            float initialBossHp = boss.MaxHp;
            int initialLevel = caster.Level;

            CardDefinition fireball = CardCatalog.GetById("K2_FIREBALL");
            for (int i = 0; i < 70; i++)
            {
                _combat.K2Manager.AddSkill(caster.K2Chain, fireball);
            }

            Assert.AreEqual(70, caster.K2Chain.Entries.Count);
            caster.SetPosition(boss.PosX - 6.0f, boss.PosZ);
            caster.SetAim(1f, 0f);

            K2CastResult res = _combat.TriggerK2(slot, hostId, 1u, 1f, 0f, RoomState.Playing);
            Assert.IsTrue(res.Accepted, $"70-entry K2 cast must be accepted (err={res.ErrorCode}).");
            Assert.AreEqual(70, res.CastSkills.Count, "All 70 entries in chain must cast.");
            int spawnedProjectiles = _combat.ActiveProjectileCount;
            Assert.AreEqual(70, spawnedProjectiles, "70 Fireball entries must spawn 70 live projectiles.");
            int expectedRemainingEntries = res.ConsumedSkill != null ? 69 : 70;
            Assert.AreEqual(expectedRemainingEntries, caster.K2Chain.Entries.Count, "Cast must consume at most 1 entry (or 0 on 10% skip-consume).");

            for (int step = 0; step < 40; step++)
            {
                _combat.Step(0.05f);
            }

            Assert.IsFalse(_combat.Boss.IsAlive, "70-entry Fireball chain must kill Boss.");
            Assert.Greater(_combat.BossHitsAccepted, 0);
            Assert.GreaterOrEqual(_combat.BossTotalDamageAccepted, initialBossHp, "Total accepted Boss damage must meet or exceed Boss MaxHp.");
            Assert.IsTrue(caster.KilledBoss, "Caster must be credited with Boss kill.");
            Assert.AreEqual(initialLevel + 1, caster.Level, "Boss kill must grant +1 level.");
            Assert.AreEqual(1, caster.PendingUpgradeCount, "Boss kill must grant 1 pending upgrade.");

            // Additional ticks must never double-grant Boss kill reward.
            for (int step = 0; step < 20; step++)
            {
                _combat.Step(0.05f);
            }

            Assert.AreEqual(initialLevel + 1, caster.Level);
            Assert.AreEqual(1, caster.PendingUpgradeCount);

            TestContext.Out.WriteLine(
                $"[UX-005 FIREBALL CHAIN x70] CastSkills={res.CastSkills.Count} SpawnedProj={spawnedProjectiles} " +
                $"RemainingEntries={caster.K2Chain.Entries.Count} BossInitialHp={initialBossHp:F1} " +
                $"BossHitsAccepted={_combat.BossHitsAccepted} BossTotalDamageAccepted={_combat.BossTotalDamageAccepted:F1} " +
                $"BossAlive={_combat.Boss.IsAlive} CasterLevel={caster.Level}");
        }

        private void AssertDeliveryHitsBoss(string charId, string skillId, float dist, string label)
        {
            var localMap = ArenaMap.CreateDefault(_config);
            var localClock = new GameClock(new InMemoryGameLogger());
            var localCombat = new CombatSystem(_config, localMap, localClock, new GameRandom(99L), new InMemoryGameLogger());
            var p1 = PlayerId.NewId();
            var p2 = PlayerId.NewId();
            var slot = new PlayerSlot(p1, "Attacker", 0, isHost: true, isBot: false, charId);
            CombatantState attacker = localCombat.AddOrUpdateCombatant(p1, 0, "Attacker", charId, RoomState.Playing);
            localCombat.AddOrUpdateCombatant(p2, 1, "P2", "NV02", RoomState.Playing);
            localCombat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);
            Assert.AreEqual(string.Empty, localCombat.Boss.TryForceSpawn(localCombat.ExpOrbs));

            CombatantState boss = localCombat.Boss.State;
            attacker.SetPosition(boss.PosX - dist, boss.PosZ);
            attacker.SetAim(1f, 0f);

            if (skillId == null)
            {
                localCombat.ApplyCommand(p1, 0f, 0f, 1f, 0f, aimTap: true, RoomState.Playing);
            }
            else
            {
                localCombat.K2Manager.AddSkill(attacker.K2Chain, CardCatalog.GetById(skillId));
                K2CastResult castRes = localCombat.TriggerK2(slot, p1, 1u, 1f, 0f, RoomState.Playing);
                Assert.IsTrue(castRes.Accepted, $"{label} ({skillId}) must cast.");
            }

            for (int i = 0; i < 30; i++)
            {
                localCombat.Step(0.05f);
            }

            TestContext.Out.WriteLine($"[UX-005 {label}] Hits={localCombat.BossHitsAccepted} Dmg={localCombat.BossTotalDamageAccepted:F1}");
            Assert.Greater(localCombat.BossHitsAccepted, 0, $"{label} must hit Boss.");
            Assert.Greater(localCombat.BossTotalDamageAccepted, 0f, $"{label} must deal > 0 damage to Boss.");
        }

        [Test]
        public void Ux005_BotsWithExperimentalReducedConfig_CompleteFullSevenSlotMatch()
        {
            var sim = new LanArenaSimulation(_config, new GameClock(new InMemoryGameLogger()), new GameRandom(777L), new InMemoryGameLogger());
            var hostId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "BotMatch", 7, string.Empty, "0.1.0", _config, new GameClock(new InMemoryGameLogger()));
            Assert.IsTrue(session.ConfigureBots(hostId, 6, autoFillEmptySlots: false).Success);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            for (int i = 0; i < 100 && session.State != RoomState.Playing; i++)
            {
                session.Tick(0.1f);
                if (session.State == RoomState.Loading)
                {
                    foreach (PlayerSlot s in session.Slots) session.ReportLoadingCompleted(s.PlayerId);
                }
            }

            sim.ResetForMatch(spawnExpOrbs: true, participantCount: session.Slots.Count);
            RoomState state = RoomState.Playing;
            for (int tick = 0; tick < 6000 && state != RoomState.Results; tick++)
            {
                sim.TickBots(session, 0.05f);
                sim.Step(0.05f);
                EndOfTickOutcome o = sim.Combat.EvaluateEndOfTick(state);
                if (o.NextRoomState == RoomState.FinalDuel) state = RoomState.FinalDuel;
                else if (o.NextRoomState == RoomState.Results) state = RoomState.Results;
            }

            Assert.AreEqual(RoomState.Results, state, "1+6 match with reduced Bot difficulty config must still resolve cleanly to Results.");
        }

        [Test]
        public void Ux006AndUx008_ArenaHas18SmallerWalls_AndDispersedOuterRingSpawns()
        {
            Assert.AreEqual(18, _map.Walls.Count);
            foreach (ArenaWallRect w in _map.Walls)
            {
                Assert.LessOrEqual(w.HalfWidth * 2f, 4.01f, "Wall width should stay compact.");
                Assert.LessOrEqual(w.HalfDepth * 2f, 4.01f, "Wall depth should stay compact.");
            }

            var spawns = new List<Vector2>();
            for (int slot = 0; slot < 7; slot++)
            {
                (float x, float z) = _map.GetSpawnPoint(slot, 7);
                var pt = new Vector2(x, z);
                Assert.GreaterOrEqual(pt.magnitude, 24f, $"Slot {slot} must spawn on outer ring, never clustered near center.");
                Assert.IsFalse(_map.OverlapsAnyWall(x, z, _config.DefaultCharacterRadius), $"Slot {slot} must not overlap any wall.");
                spawns.Add(pt);
            }

            for (int i = 0; i < spawns.Count; i++)
            {
                for (int j = i + 1; j < spawns.Count; j++)
                {
                    float dist = Vector2.Distance(spawns[i], spawns[j]);
                    Assert.Greater(dist, 18f, $"7-player spawns {i} and {j} must be well separated.");
                }
            }
        }

        [Test]
        public void Ux007_PrivateHeartsCodecRoundtrip_AndWorldPropsContainsZeroSharedHearts()
        {
            var owner = PlayerId.NewId();
            var hearts = new List<SyncedHeartState>
            {
                new SyncedHeartState(11, -10f, 5f, false),
                new SyncedHeartState(12, 8f, -3f, true),
                new SyncedHeartState(13, 15f, 12f, false)
            };

            byte[] encoded = PrivateHeartsSyncCodec.Encode(new SyncedPrivateHeartsMessage(owner, 1, 5, hearts));
            Assert.IsTrue(PrivateHeartsSyncCodec.TryDecode(encoded, out SyncedPrivateHeartsMessage decoded));
            Assert.AreEqual(owner, decoded.OwnerPlayerId);
            Assert.AreEqual(1, decoded.HeartsCollected);
            Assert.AreEqual(5, decoded.HeartsRequired);
            Assert.AreEqual(3, decoded.Hearts.Count);
            Assert.AreEqual(12u, decoded.Hearts[1].HeartId);
            Assert.IsTrue(decoded.Hearts[1].IsCollected);

            var sim = new LanArenaSimulation(_config, new GameClock(new InMemoryGameLogger()), new GameRandom(55L), new InMemoryGameLogger());
            var p1 = PlayerId.NewId();
            var p2 = PlayerId.NewId();
            var p3 = PlayerId.NewId();
            sim.EnsureAvatar(p1, 0, "A", "NV01", RoomState.Playing);
            sim.EnsureAvatar(p2, 1, "B", "NV02", RoomState.Playing);
            sim.EnsureAvatar(p3, 2, "C", "NV03", RoomState.Playing);
            sim.ResetForMatch(spawnExpOrbs: true, participantCount: 3);
            sim.Combat.KillForTest(p1, p3);
            sim.Step(0.05f);

            Assert.AreEqual(0, sim.BuildWorldPropsSnapshot().Hearts.Count, "Broadcast WorldProps must NEVER leak private hearts.");
            SyncedPrivateHeartsMessage p1Private = sim.BuildPrivateHeartsForPlayer(p1);
            SyncedPrivateHeartsMessage p2Private = sim.BuildPrivateHeartsForPlayer(p2);
            Assert.AreEqual(5, p1Private.Hearts.Count);
            Assert.AreEqual(0, p2Private.Hearts.Count);
        }

        [Test]
        public void Ux003_DistinctProjectileVisualKinds_AreEncoded()
        {
            var seen = new HashSet<byte>();
            seen.Add(CombatSystem.EncodeProjectileVisualKind(new ActiveProjectile { IsBasicAttack = true, Kind = AttackKind.RangedProjectile }));
            seen.Add(CombatSystem.EncodeProjectileVisualKind(new ActiveProjectile { IsBasicAttack = true, Kind = AttackKind.RangedExplosiveOrb }));
            seen.Add(CombatSystem.EncodeProjectileVisualKind(new ActiveProjectile { IsBasicAttack = false, K2Kind = K2DeliveryKind.ProjectileExplosive }));
            seen.Add(CombatSystem.EncodeProjectileVisualKind(new ActiveProjectile { IsBasicAttack = false, K2Kind = K2DeliveryKind.ProjectileSlow }));
            seen.Add(CombatSystem.EncodeProjectileVisualKind(new ActiveProjectile { IsBasicAttack = false, K2Kind = K2DeliveryKind.ProjectileKnockback }));
            seen.Add(CombatSystem.EncodeProjectileVisualKind(new ActiveProjectile { IsBasicAttack = false, K2Kind = K2DeliveryKind.ProjectilePierce }));
            seen.Add(CombatSystem.EncodeProjectileVisualKind(new ActiveProjectile { IsBasicAttack = false, K2Kind = K2DeliveryKind.ProjectilePoison }));
            seen.Add(CombatSystem.EncodeProjectileVisualKind(new ActiveProjectile { IsBasicAttack = false, K2Kind = K2DeliveryKind.ProjectileLifeSteal }));
            Assert.AreEqual(8, seen.Count, "All 8 projectile/skill archetypes must encode to distinct visual kinds.");
        }

        [Test]
        public void Milestone6C_VfxRingPool_ClientPredictor_SaveSettings_AndQrMatrix()
        {
            var pool = new VfxRingPool<int>(2);
            Assert.IsTrue(pool.Acquire(10, out int evicted, out string err));
            Assert.AreEqual(string.Empty, err);
            Assert.IsTrue(pool.Acquire(20, out evicted, out err));
            Assert.IsTrue(pool.Acquire(30, out evicted, out err));
            Assert.AreEqual(10, evicted);
            Assert.AreEqual(VfxRingPool<int>.ErrorPoolExhausted, err);
            pool.Clear();
            Assert.AreEqual(0, pool.Count);

            var predictor = new ClientMotionPredictor(_map, _config);
            predictor.Reset(0f, 0f);
            predictor.PredictStep(1f, 0f, 5f, 0.2f, ignoreWalls: false);
            Assert.Greater(predictor.PosX, 0.5f);
            predictor.Reconcile(predictor.PosX + 0.5f, predictor.PosZ, 0.05f);
            Assert.Less(predictor.PosX, 1.5f, "Errors < 2.5m must blend smoothly.");
            predictor.Reconcile(10f, -8f, 0.05f);
            Assert.AreEqual(10f, predictor.PosX, 0.001f, "Errors >= 2.5m must snap immediately.");
            Assert.AreEqual(-8f, predictor.PosZ, 0.001f);

            string tempPath = Path.Combine(Path.GetTempPath(), $"arena_settings_test_{Guid.NewGuid():N}.json");
            try
            {
                var svc = new SaveSettingsService(tempPath);
                SaveSettingsResult saved = svc.Save(new UserSettingsData
                {
                    PlayerName = "Tester",
                    SfxVolume = 0.6f,
                    QualityLevel = 2,
                    FpsCap = 30,
                    JoystickSensitivity = 1.45f,
                    ButtonScale = 1.25f,
                    VibrationEnabled = false
                });
                Assert.IsTrue(saved.Success);
                SaveSettingsResult loaded = new SaveSettingsService(tempPath).Load();
                Assert.IsTrue(loaded.Success);
                Assert.AreEqual(1.45f, loaded.Settings.JoystickSensitivity, 0.001f);
                Assert.AreEqual(1.25f, loaded.Settings.ButtonScale, 0.001f);
                Assert.IsFalse(loaded.Settings.VibrationEnabled);
                Assert.AreEqual(2, loaded.Settings.QualityLevel);
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }

            string qr = RoomQrPayloadCodec.Encode(new RoomQrPayload("192.168.1.25", 7777, "room-1", "0.1.0", hasPassword: false));
            bool[,] mat = QrMatrixEncoder.Encode(qr);
            Assert.GreaterOrEqual(mat.GetLength(0), 21);
            Assert.AreEqual(mat.GetLength(0), mat.GetLength(1));
        }

        [Test]
        public void Milestone6C_QrMatrixDecoder_DecodesGameGeneratedQrImage_AcrossVersionsAndRotations()
        {
            var payload = new RoomQrPayload("192.168.1.42", 7777, "room-lan-42", "0.1.0", hasPassword: true);
            string encoded = RoomQrPayloadCodec.Encode(payload);
            bool[,] matrix = QrMatrixEncoder.Encode(encoded);

            // Render to a realistic grayscale image with quiet zone and 4x pixel scale.
            byte[] luma = QrMatrixDecoder.RenderToGrayscale(matrix, pixelsPerModule: 4, quietModules: 4, out int w, out int h);
            Assert.IsTrue(QrMatrixDecoder.TryDecodeGrayscale(luma, w, h, out string decoded), "Decoder must decode game-generated QR image.");
            Assert.AreEqual(encoded, decoded);

            RoomQrParseResult parsed = RoomQrPayloadCodec.TryParse(decoded, "0.1.0");
            Assert.IsTrue(parsed.Success);
            Assert.AreEqual("192.168.1.42", parsed.Payload.IpAddress);
            Assert.AreEqual(7777, parsed.Payload.Port);
            Assert.AreEqual("room-lan-42", parsed.Payload.RoomId);
            Assert.IsTrue(parsed.Payload.HasPassword);

            // Verify 90-degree rotated matrix also decodes cleanly.
            int n = matrix.GetLength(0);
            var rotated = new bool[n, n];
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    rotated[c, n - 1 - r] = matrix[r, c];
                }
            }

            Assert.IsTrue(QrMatrixDecoder.TryDecodeMatrix(rotated, out string decodedRot));
            Assert.AreEqual(encoded, decodedRot);

            // Blank frame must fail cleanly without throwing.
            var blank = new byte[64 * 64];
            Assert.IsFalse(QrMatrixDecoder.TryDecodeGrayscale(blank, 64, 64, out _));
        }

        private sealed class FakeCameraProvider : ICameraPermissionProvider
        {
            public bool Permission;
            public bool Device;
            public int RequestCount;
            public bool HasCameraPermission() => Permission;
            public bool HasCameraDevice() => Device;
            public void RequestCameraPermission() => RequestCount++;
        }

        [Test]
        public void Milestone6C_CameraPermissionGate_DenialReturnsErrorAndEnablesPasteFallback()
        {
            var provider = new FakeCameraProvider { Permission = false, Device = true };
            var gate = new CameraQrScannerGate(provider);

            Assert.IsFalse(gate.TryBeginScan(out string err));
            Assert.AreEqual(RoomQrPayloadCodec.ErrorCameraPermissionDenied, err);
            Assert.IsTrue(gate.FallbackToManualOrPaste);
            Assert.AreEqual(1, provider.RequestCount);

            // Grant permission and feed a live rendered QR frame.
            provider.Permission = true;
            Assert.IsTrue(gate.TryBeginScan(out string err2));
            Assert.AreEqual(string.Empty, err2);
            Assert.IsTrue(gate.IsScanning);

            string rawQr = RoomQrPayloadCodec.Encode(new RoomQrPayload("10.0.0.15", 7777, "cam-room", "0.1.0", hasPassword: false));
            byte[] frame = QrMatrixDecoder.RenderToGrayscale(QrMatrixEncoder.Encode(rawQr), 3, 3, out int fw, out int fh);
            Assert.IsTrue(gate.ProcessGrayscaleFrame(frame, fw, fh, "0.1.0", out RoomQrParseResult parsed));
            Assert.IsTrue(parsed.Success);
            Assert.AreEqual("10.0.0.15", parsed.Payload.IpAddress);
            Assert.IsFalse(gate.IsScanning, "Successful decode must stop active camera scan.");
        }

        [Test]
        public void Ux004_K2AimPreviewModel_SelectsLastAddedSkill_UsesOwnRange_AndSuppressesBasicAttack()
        {
            var chain = new K2ChainState();
            Assert.IsFalse(K2AimPreviewModel.TrySelectPreviewSkill(chain, out _));

            CardDefinition fireball = CardCatalog.GetById("K2_FIREBALL");
            CardDefinition quake = CardCatalog.GetById("K2_QUAKE");
            _combat.K2Manager.AddSkill(chain, fireball);
            _combat.K2Manager.AddSkill(chain, quake);

            Assert.IsTrue(K2AimPreviewModel.TrySelectPreviewSkill(chain, out CardDefinition selected));
            Assert.AreEqual("K2_QUAKE", selected.Id, "Preview must select the most recently added K2 skill.");

            K2AimPreviewSpec quakeSpec = K2AimPreviewModel.BuildPreview(quake);
            K2AimPreviewSpec fireSpec = K2AimPreviewModel.BuildPreview(fireball);
            Assert.AreEqual(K2DeliveryKind.ConeSlow, quakeSpec.DeliveryKind);
            Assert.AreNotEqual(fireSpec.Range, quakeSpec.Range, "Secondary/short-range skills must use their own configured range.");
            Assert.Greater(quakeSpec.ConeAngleDeg, 0f);
            Assert.IsTrue(K2AimPreviewModel.ShouldSuppressBasicAttack(true));
            Assert.IsFalse(K2AimPreviewModel.ShouldSuppressBasicAttack(false));
        }
    }
}
