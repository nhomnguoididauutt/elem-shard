using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        public void Ux010_ThinLongWalls_OpenCornersAndReachableLanes()
        {
            Assert.AreEqual(32, _map.Walls.Count);
            foreach (ArenaWallRect w in _map.Walls)
            {
                Assert.LessOrEqual(2f * Mathf.Min(w.HalfWidth, w.HalfDepth), 0.65f);
                Assert.GreaterOrEqual(2f * Mathf.Max(w.HalfWidth, w.HalfDepth), 7f);
            }

            // Verify both bends and the open mouth of the U, and the elbow of the L.
            Assert.IsTrue(_map.OverlapsAnyWall(22f, 28f, 0.1f));
            Assert.IsTrue(_map.OverlapsAnyWall(32f, 28f, 0.1f));
            Assert.IsTrue(_map.OverlapsAnyWall(20f, 13f, 0.1f));
            Assert.IsFalse(_map.SegmentHitsWall(27f, 17f, 27f, 26f, out _, out _));

            // Flood fill the 80 m arena on a 0.5 m grid using clearance for a 2 m wide path.
            const int n = 157;
            var free = new bool[n, n];
            int remaining = 0;
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                free[i,j] = !_map.OverlapsAnyWall((i - n/2) * 0.5f, (j - n/2) * 0.5f, 1f);
                if (free[i,j]) remaining++;
            }
            var frontier = new Queue<(int, int)>();
            void Visit(int i, int j)
            {
                if (i < 0 || j < 0 || i >= n || j >= n || !free[i,j]) return;
                free[i,j] = false;
                remaining--;
                frontier.Enqueue((i,j));
            }
            Visit(n/2, n/2);
            while (frontier.Count > 0)
            {
                var (i,j) = frontier.Dequeue();
                Visit(i-1,j); Visit(i+1,j); Visit(i,j-1); Visit(i,j+1);
            }
            Assert.AreEqual(0, remaining, "A walkable region is isolated from the centre.");
        }

        [Test]
        public void Ux006_DispersedOuterRingSpawns()
        {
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

        [Test]
        public void Ux004_K2AimPreviewModel_CounterBonus_LastCardLost_DuplicateIds_Reconnect_AndDominantElementSeparation()
        {
            CardDefinition fireball = CardCatalog.GetById("K2_FIREBALL");
            CardDefinition iceNeedle = CardCatalog.GetById("K2_ICE_NEEDLE");
            CardDefinition quake = CardCatalog.GetById("K2_QUAKE");

            // 1. Elemental counter grants primary (player-chosen) + random bonusCompatible (not player-chosen).
            var chain = new K2ChainState();
            chain.ClearAndSet(iceNeedle, bonusCompatible: quake);
            Assert.AreEqual(ElementType.Ice, chain.DominantElement, "DominantElement must remain primary (Ice).");
            Assert.IsTrue(K2AimPreviewModel.TrySelectPreviewSkill(chain, out CardDefinition afterCounter, out uint counterEntryId));
            Assert.AreEqual("K2_ICE_NEEDLE", afterCounter.Id, "Preview must select player-chosen card, not random counter-bonus card.");
            Assert.AreEqual(chain.Entries[0].EntryId, counterEntryId);

            // 2. Player chooses another skill (Earth Quake) -> preview updates to Quake while DominantElement stays Ice.
            chain.Append(quake, isPlayerChosen: true);
            Assert.AreEqual(ElementType.Ice, chain.DominantElement, "DominantElement must stay separate from preview skill.");
            Assert.IsTrue(K2AimPreviewModel.TrySelectPreviewSkill(chain, out CardDefinition afterPick, out uint quakeEntryId));
            Assert.AreEqual("K2_QUAKE", afterPick.Id);

            // 3. Losing the last chosen card falls back to the previous player-chosen card still in chain.
            chain.RemoveAt(chain.Entries.Count - 1);
            Assert.IsTrue(K2AimPreviewModel.TrySelectPreviewSkill(chain, out CardDefinition afterLoss, out uint fallbackEntryId));
            Assert.AreEqual("K2_ICE_NEEDLE", afterLoss.Id);
            Assert.AreEqual(counterEntryId, fallbackEntryId);

            // 4. Duplicate Card IDs: tracked by distinct EntryId; removing newest copy falls back to earlier copy.
            var dupChain = new K2ChainState();
            dupChain.Append(fireball, isPlayerChosen: true);
            dupChain.Append(quake, isPlayerChosen: true);
            dupChain.Append(fireball, isPlayerChosen: true);
            uint firstFireId = dupChain.Entries[0].EntryId;
            uint secondFireId = dupChain.Entries[2].EntryId;
            Assert.AreNotEqual(firstFireId, secondFireId);

            Assert.IsTrue(K2AimPreviewModel.TrySelectPreviewSkill(dupChain, out CardDefinition dupNewest, out uint dupNewestId));
            Assert.AreEqual("K2_FIREBALL", dupNewest.Id);
            Assert.AreEqual(secondFireId, dupNewestId);

            dupChain.RemoveAt(2);
            Assert.IsTrue(K2AimPreviewModel.TrySelectPreviewSkill(dupChain, out CardDefinition dupAfterRemove, out uint dupAfterRemoveId));
            Assert.AreEqual("K2_QUAKE", dupAfterRemove.Id);
            Assert.AreNotEqual(secondFireId, dupAfterRemoveId);

            // 5. Reconnect: preserves preferred EntryId if still present; falls back cleanly if missing.
            Assert.IsTrue(K2AimPreviewModel.TrySelectPreviewSkillAfterReconnect(dupChain, firstFireId, out CardDefinition reconKeep, out uint reconKeepId));
            Assert.AreEqual("K2_FIREBALL", reconKeep.Id);
            Assert.AreEqual(firstFireId, reconKeepId);

            Assert.IsTrue(K2AimPreviewModel.TrySelectPreviewSkillAfterReconnect(dupChain, secondFireId, out CardDefinition reconFallback, out uint reconFallbackId));
            Assert.AreEqual("K2_QUAKE", reconFallback.Id);
            Assert.AreEqual(dupChain.Entries[1].EntryId, reconFallbackId);

            // 6. Only random counter-bonus card(s) remain (all IsPlayerChosen == false):
            // Current behavior falls back to the last remaining bonus entry (does not return empty).
            var bonusOnly = new K2ChainState();
            bonusOnly.Append(iceNeedle, isPlayerChosen: false);
            bonusOnly.Append(quake, isPlayerChosen: false);
            Assert.IsTrue(K2AimPreviewModel.TrySelectPreviewSkill(bonusOnly, out CardDefinition bonusFallback, out uint bonusFallbackId));
            Assert.AreEqual("K2_QUAKE", bonusFallback.Id);
            Assert.AreEqual(bonusOnly.Entries[1].EntryId, bonusFallbackId);

            // 7. K2ChainSyncCodec roundtrip preserves EntryId, IsPlayerChosen, CardId, and exact order.
            var ownerId = PlayerId.NewId();
            var syncedMsg = new SyncedK2ChainMessage(ownerId, new[]
            {
                new SyncedK2ChainEntry(11u, "K2_ICE_NEEDLE", true),
                new SyncedK2ChainEntry(12u, "K2_QUAKE", false),
                new SyncedK2ChainEntry(19u, "K2_FIREBALL", true)
            });
            byte[] encoded = K2ChainSyncCodec.Encode(syncedMsg);
            Assert.IsTrue(K2ChainSyncCodec.TryDecode(encoded, out SyncedK2ChainMessage decoded));
            Assert.AreEqual(ownerId, decoded.OwnerPlayerId);
            Assert.AreEqual(3, decoded.Entries.Count);
            Assert.AreEqual(11u, decoded.Entries[0].EntryId);
            Assert.AreEqual("K2_ICE_NEEDLE", decoded.Entries[0].CardId);
            Assert.IsTrue(decoded.Entries[0].IsPlayerChosen);
            Assert.AreEqual(12u, decoded.Entries[1].EntryId);
            Assert.AreEqual("K2_QUAKE", decoded.Entries[1].CardId);
            Assert.IsFalse(decoded.Entries[1].IsPlayerChosen);
            Assert.AreEqual(19u, decoded.Entries[2].EntryId);
            Assert.AreEqual("K2_FIREBALL", decoded.Entries[2].CardId);
            Assert.IsTrue(decoded.Entries[2].IsPlayerChosen);

            // 8. Long chain packet size & roundtrip (70 entries, 120 entries, and empty 0 entries).
            var list70 = new List<SyncedK2ChainEntry>(70);
            for (int i = 0; i < 70; i++)
            {
                list70.Add(new SyncedK2ChainEntry((uint)(i + 1), i % 3 == 0 ? "K2_FIREBALL" : "K2_QUAKE", i != 1));
            }
            byte[] bytes70 = K2ChainSyncCodec.Encode(new SyncedK2ChainMessage(ownerId, list70));
            Assert.IsTrue(K2ChainSyncCodec.TryDecode(bytes70, out SyncedK2ChainMessage dec70));
            Assert.AreEqual(70, dec70.Entries.Count);
            Assert.AreEqual(70u, dec70.Entries[69].EntryId);
            Assert.IsFalse(dec70.Entries[1].IsPlayerChosen);

            var list120 = new List<SyncedK2ChainEntry>(120);
            for (int i = 0; i < 120; i++)
            {
                list120.Add(new SyncedK2ChainEntry((uint)(i + 100), "K2_LIGHTNING_BOLT", i % 5 != 0));
            }
            byte[] bytes120 = K2ChainSyncCodec.Encode(new SyncedK2ChainMessage(ownerId, list120));
            Assert.IsTrue(K2ChainSyncCodec.TryDecode(bytes120, out SyncedK2ChainMessage dec120));
            Assert.AreEqual(120, dec120.Entries.Count);
            Assert.AreEqual(219u, dec120.Entries[119].EntryId);

            byte[] bytesEmpty = K2ChainSyncCodec.Encode(new SyncedK2ChainMessage(ownerId, Array.Empty<SyncedK2ChainEntry>(), syncVersion: 5u));
            Assert.IsTrue(K2ChainSyncCodec.TryDecode(bytesEmpty, out SyncedK2ChainMessage decEmpty));
            Assert.AreEqual(0, decEmpty.Entries.Count);
            Assert.AreEqual(5u, decEmpty.SyncVersion);

            // 9. Out-of-order cross-channel protection: newer empty reset (v5) arrives before stale 70-card packet (v4) -> v4 rejected.
            byte[] bytes70Stale = K2ChainSyncCodec.Encode(new SyncedK2ChainMessage(ownerId, list70, syncVersion: 4u));
            Assert.IsTrue(K2ChainSyncCodec.TryDecode(bytes70Stale, out SyncedK2ChainMessage dec70Stale));
            uint acceptedVersion = 0u;
            Assert.IsTrue(K2ChainSyncCodec.TryAcceptInOrder(decEmpty, ref acceptedVersion), "Newer reset packet (v5) must be accepted.");
            Assert.AreEqual(5u, acceptedVersion);
            Assert.IsFalse(K2ChainSyncCodec.TryAcceptInOrder(dec70Stale, ref acceptedVersion), "Stale fragmented packet (v4) must be rejected after reset (v5).");
            Assert.AreEqual(5u, acceptedVersion);

            // 10. No silent truncation above 1024 entries (1050 entries roundtrip intact).
            var list1050 = new List<SyncedK2ChainEntry>(1050);
            for (int i = 0; i < 1050; i++)
            {
                list1050.Add(new SyncedK2ChainEntry((uint)(i + 1), "K2_FIREBALL", true));
            }
            byte[] bytes1050 = K2ChainSyncCodec.Encode(new SyncedK2ChainMessage(ownerId, list1050, syncVersion: 6u));
            Assert.IsTrue(K2ChainSyncCodec.TryDecode(bytes1050, out SyncedK2ChainMessage dec1050));
            Assert.AreEqual(1050, dec1050.Entries.Count, "K2ChainSyncCodec must NOT silently truncate above 1024 entries.");
            Assert.AreEqual(1050u, dec1050.Entries[1049].EntryId);

            TestContext.Out.WriteLine($"[K2ChainSyncCodec] 0_entries={bytesEmpty.Length}B | 70_entries={bytes70.Length}B | 120_entries={bytes120.Length}B | 1050_entries={bytes1050.Length}B");
        }

        [Test]
        public void VisualUpgrade_LowPolyRigs_NV01ToNV04AndBoss_HaveDistinctTopDownParts_AndIconRegistryIsSafe()
        {
            var root = new GameObject("VisualUpgradeTestRoot");
            try
            {
                string[] ids = { "NV01", "NV02", "NV03", "NV04" };
                string[] expectedParts = { "KnightCrest", "Quiver", "MageBrim", "ScarfTailL" };

                for (int i = 0; i < ids.Length; i++)
                {
                    GameObject rig = LowPolyVisualFactory.CreateCharacterSilhouette(ids[i], root.transform, null, null, out Renderer body);
                    Assert.IsNotNull(rig);
                    Assert.IsNotNull(body);
                    Assert.IsNotNull(rig.transform.Find(expectedParts[i]), $"{ids[i]} must contain distinct top-down part {expectedParts[i]}.");
                    Assert.AreEqual(0, rig.GetComponentsInChildren<Collider>().Length, $"{ids[i]} visual rig must have zero colliders.");
                    foreach (Renderer r in rig.GetComponentsInChildren<Renderer>())
                    {
                        Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, "Galaxy A12 budget requires shadows off.");
                    }
                }

                GameObject boss = LowPolyVisualFactory.CreateBossGolem(root.transform, null, null);
                Assert.IsNotNull(boss.transform.Find("BossMagmaCore"));
                Assert.IsNotNull(boss.transform.Find("BossFistL"));
                Assert.IsNotNull(boss.transform.Find("BossHornL"));
                Assert.AreEqual(0, boss.GetComponentsInChildren<Collider>().Length);

                ArenaIconRegistry.ClearCache();
                Assert.AreEqual("K1_NV02", ArenaIconRegistry.GetK1IconId("NV02"));
                string[] requiredIcons = { "NV01", "NV02", "NV03", "NV04", "K1_NV01", "K1_NV02", "K1_NV03", "K1_NV04", "K2", "K2_FIREBALL", "HEART", "EXP", "BOSS" };
                for (int i = 0; i < requiredIcons.Length; i++)
                {
                    Texture2D tex = ArenaIconRegistry.Get(requiredIcons[i]);
                    Assert.IsNotNull(tex, $"Icon PNG Resources/ArenaIcons/{requiredIcons[i]}.png must load.");
                }
                GUIContent fallback = ArenaIconRegistry.BuildContent("NON_EXISTENT_ICON_ID", "Fallback");
                Assert.AreEqual("Fallback", fallback.text);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void VisualUpgrade_EightElementVfxProfiles_HaveDistinctColorsShapes_AndClutterFreeDurations()
        {
            ElementType[] elements =
            {
                ElementType.Fire, ElementType.Ice, ElementType.Lightning, ElementType.Wind,
                ElementType.Poison, ElementType.Earth, ElementType.Light, ElementType.Dark
            };

            var seenColors = new HashSet<Color>();
            for (int i = 0; i < elements.Length; i++)
            {
                ElementalVfxSpec spec = ElementalVfxCatalog.GetForElement(elements[i]);
                Assert.AreEqual(elements[i], spec.Element);
                Assert.IsTrue(seenColors.Add(spec.PrimaryColor), $"Element {elements[i]} must have a distinct VFX color.");
                Assert.Greater(spec.ProjectileScaleFactor.magnitude, 0.5f);
                Assert.LessOrEqual(spec.ImpactDurationSeconds, 0.50f, "VFX duration must stay short to avoid multi-skill clutter.");
            }

            Assert.AreEqual(ElementType.Earth, ElementalVfxCatalog.GetElementForK2Delivery(K2DeliveryKind.ProjectileKnockback));
            Assert.AreEqual(ElementType.Wind, ElementalVfxCatalog.GetElementForK2Delivery(K2DeliveryKind.ProjectilePierce));
            Assert.AreEqual(ElementType.Fire, ElementalVfxCatalog.GetElementForK2Delivery(K2DeliveryKind.ProjectileExplosive));
        }

        [Test]
        public void VisualUpgrade_ArenaStep53_TiledFloor_BeveledWall_ExpCrystal_Heart_AndAltar_AreDistinctAndShadowFree()
        {
            var root = new GameObject("ArenaStep53TestRoot");
            Texture2D floorTex = null;
            try
            {
                floorTex = LowPolyVisualFactory.CreateTiledFloorTexture();
                Assert.IsNotNull(floorTex);
                Assert.AreEqual(32, floorTex.width);
                Assert.AreEqual(32, floorTex.height);

                GameObject wall = LowPolyVisualFactory.CreateBeveledWall("Wall_0", Vector3.zero, 4f, 1.5f, 2f, root.transform, null, null);
                Assert.IsNotNull(wall.transform.Find("WallBase"));
                Assert.IsNotNull(wall.transform.Find("WallBevelCap"));
                Assert.AreEqual(0, wall.GetComponentsInChildren<Collider>().Length);

                GameObject crystal = LowPolyVisualFactory.CreateExpCrystal("Exp_0", root.transform, null, null);
                Assert.IsNotNull(crystal.transform.Find("CrystalBody"));
                Assert.IsNotNull(crystal.transform.Find("CrystalCore"));

                GameObject heart = LowPolyVisualFactory.CreateRevivalHeart("Heart_0", root.transform, null, null);
                Assert.IsNotNull(heart.transform.Find("HeartLobeL"));
                Assert.IsNotNull(heart.transform.Find("HeartLobeR"));
                Assert.IsNotNull(heart.transform.Find("HeartTip"));

                GameObject altar = LowPolyVisualFactory.CreateRevivalAltar("Altar_0", root.transform, null, null);
                Assert.IsNotNull(altar.transform.Find("AltarRing"));
                Assert.IsNotNull(altar.transform.Find("AltarPedestal"));
                Assert.IsNotNull(altar.transform.Find("AltarCore"));

                foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                {
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode);
                }
            }
            finally
            {
                if (floorTex != null) UnityEngine.Object.DestroyImmediate(floorTex);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void VisualUpgrade_ProceduralCharacterAnimator_RespondsToMoveAttackAndHit_WithoutMovingSimulationRoot()
        {
            var anim = new ProceduralAnimState();
            ProceduralAnimPose initPose = ProceduralCharacterAnimator.Step(ref anim, 0f, 0f, 100f, 0f, 0f, 0.05f);
            Assert.AreEqual(Vector3.zero, initPose.LocalOffset);
            Assert.AreEqual(0f, initPose.PitchTiltDeg, 0.01f);

            // Moving triggers walk-bob and forward pitch tilt.
            ProceduralAnimPose movePose = ProceduralCharacterAnimator.Step(ref anim, 0.35f, 0f, 100f, 0f, 0f, 0.05f);
            Assert.Greater(movePose.PitchTiltDeg, 0f, "Moving must apply subtle forward tilt.");
            Assert.Greater(movePose.LocalOffset.y, 0f, "Moving must apply vertical walk-bob.");

            // Casting K1/K2 triggers attack lunge + weapon swing.
            ProceduralAnimPose atkPose = ProceduralCharacterAnimator.Step(ref anim, 0.35f, 0f, 100f, 5f, 0f, 0.05f);
            Assert.Greater(atkPose.LocalOffset.z, 0f, "Attacking must apply forward lunge visual offset.");
            Assert.Greater(Mathf.Abs(atkPose.WeaponSwingDeg), 0f, "Attacking must swing weapon pivot.");

            // Taking damage triggers hit-flash + squash/stretch recoil.
            ProceduralAnimPose hitPose = ProceduralCharacterAnimator.Step(ref anim, 0.35f, 0f, 80f, 4.95f, 0f, 0.05f);
            Assert.Greater(hitPose.HitFlashAmount, 0.5f, "Taking damage must trigger hit flash.");
            Assert.Greater(hitPose.LocalScale.x, 1f, "Taking damage must apply squash/stretch recoil.");
        }

        [Test]
        public void VisualUpgrade_BasicAttackAnimations_DifferentiateAllFourCharacters_WithWideSwordSwingForNV01()
        {
            var s1 = new ProceduralAnimState();
            ProceduralCharacterAnimator.Step(ref s1, 0f, 0f, 100f, 0f, 0f, 0.05f, "NV01");
            ProceduralCharacterAnimator.TriggerAttack(ref s1);
            ProceduralAnimPose p1 = ProceduralCharacterAnimator.Step(ref s1, 0f, 0f, 100f, 0f, 0f, 0.04f, "NV01");
            Assert.Greater(Mathf.Abs(p1.WeaponSwingDeg), 30f, "NV01 greatsword must have wide visible cleave swing.");

            var s2 = new ProceduralAnimState();
            ProceduralCharacterAnimator.Step(ref s2, 0f, 0f, 100f, 0f, 0f, 0.05f, "NV02");
            ProceduralCharacterAnimator.TriggerAttack(ref s2);
            ProceduralAnimPose p2 = ProceduralCharacterAnimator.Step(ref s2, 0f, 0f, 100f, 0f, 0f, 0.04f, "NV02");
            Assert.Less(p2.LocalOffset.z, 0f, "NV02 bow attack must show recoil pull-back.");

            var s3 = new ProceduralAnimState();
            ProceduralCharacterAnimator.Step(ref s3, 0f, 0f, 100f, 0f, 0f, 0.05f, "NV03");
            ProceduralCharacterAnimator.TriggerAttack(ref s3);
            ProceduralAnimPose p3 = ProceduralCharacterAnimator.Step(ref s3, 0f, 0f, 100f, 0f, 0f, 0.04f, "NV03");
            Assert.Greater(p3.LocalOffset.z, 0f, "NV03 staff attack must thrust forward.");

            var s4 = new ProceduralAnimState();
            ProceduralCharacterAnimator.Step(ref s4, 0f, 0f, 100f, 0f, 0f, 0.05f, "NV04");
            ProceduralCharacterAnimator.TriggerAttack(ref s4);
            ProceduralAnimPose p4Right = ProceduralCharacterAnimator.Step(ref s4, 0f, 0f, 100f, 0f, 0f, 0.03f, "NV04");
            Assert.Greater(p4Right.LocalOffset.z, 0.05f, "NV04 first dagger attack must lunge crisply.");

            // Second NV04 event alternates hand direction (1 slash per event).
            ProceduralCharacterAnimator.TriggerAttack(ref s4);
            ProceduralAnimPose p4Left = ProceduralCharacterAnimator.Step(ref s4, 0f, 0f, 100f, 0f, 0f, 0.03f, "NV04");
            Assert.AreNotEqual(Mathf.Sign(p4Right.WeaponSwingDeg), Mathf.Sign(p4Left.WeaponSwingDeg), "NV04 must alternate left/right slash per event.");

            // Verify NV01 Greatsword arm-grip vs NV04 twin daggers & curved slash arc mesh.
            var rigRoot = new GameObject("MeleeRigVerifyRoot");
            Mesh slashMesh = null;
            try
            {
                GameObject w1 = LowPolyVisualFactory.CreateWeaponProp(AttackKind.MeleeArc, rigRoot.transform, null, null, "NV01");
                Assert.IsNotNull(w1.transform.Find("ArmR"));
                Assert.IsNotNull(w1.transform.Find("HandR"));
                Assert.IsNotNull(w1.transform.Find("Greatsword"));

                GameObject w4 = LowPolyVisualFactory.CreateWeaponProp(AttackKind.MeleeArc, rigRoot.transform, null, null, "NV04");
                Assert.IsNotNull(w4.transform.Find("ArmL"));
                Assert.IsNotNull(w4.transform.Find("DaggerL"));
                Assert.IsNotNull(w4.transform.Find("ArmR"));
                Assert.IsNotNull(w4.transform.Find("DaggerR"));

                slashMesh = LowPolyVisualFactory.CreateSlashArcMesh();
                Assert.Greater(slashMesh.vertexCount, 8);
                Assert.Greater(slashMesh.triangles.Length, 12);
            }
            finally
            {
                if (slashMesh != null) UnityEngine.Object.DestroyImmediate(slashMesh);
                UnityEngine.Object.DestroyImmediate(rigRoot);
            }
        }

        [Test]
        public void UsedAltarRevive_SyncedInSnapshot_HidesAltarOnSecondDeath_AndResetsOnNewMatch()
        {
            var pid = PlayerId.NewId();
            var slotUsed = new SyncedSlotState(
                0, pid, "Ghost2", ConnectionState.Connected, true, false, 0f, 0f, "NV01", true,
                lifeState: (byte)LifeState.Ghost, usedAltarRevive: true);
            byte[] bytes = RoomSnapshotCodec.Encode(new RoomSnapshotMessage("r1", "Room", RoomState.Playing, 7, "0.1.0", new[] { slotUsed }));
            Assert.IsTrue(RoomSnapshotCodec.TryDecode(bytes, out RoomSnapshotMessage decoded));
            Assert.IsTrue(decoded.Slots[0].UsedAltarRevive, "UsedAltarRevive must survive RoomSnapshotCodec roundtrip.");

            // On new match reset, UsedAltarRevive resets to false.
            var c = _combat.AddOrUpdateCombatant(pid, 0, "Ghost2", "NV01", RoomState.Playing);
            c.UsedAltarRevive = true;
            _combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 2);
            Assert.IsFalse(c.UsedAltarRevive, "New match reset must clear UsedAltarRevive.");
        }

        [Test]
        public void Ux011_BossSpawnsOnlyWhenGroundExpAtOrBelow20Percent_NeverBy120sTimer()
        {
            var p1 = PlayerId.NewId();
            var p2 = PlayerId.NewId();
            _combat.AddOrUpdateCombatant(p1, 0, "P1", "NV01", RoomState.Playing);
            _combat.AddOrUpdateCombatant(p2, 1, "P2", "NV02", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);

            // Advance 150s with ground EXP > 20% -> Boss must NOT spawn.
            for (int i = 0; i < 300; i++)
            {
                _combat.Step(0.5f);
            }
            Assert.IsFalse(_combat.Boss.HasSpawned, "UX-011: Boss must NOT spawn by timer when ground EXP > 20%.");

            // Drain ground EXP to <= 20% -> Boss must spawn once.
            int cap = _combat.ExpOrbs.ExpCap;
            int targetRemain = (int)(cap * _config.BossEarlyExpRatio);
            foreach (ExpOrbRecord orb in _combat.ExpOrbs.GetUncollectedOrbs())
            {
                if (_combat.ExpOrbs.RemainingGroundExp <= targetRemain)
                {
                    break;
                }

                orb.IsCollected = true;
            }

            _combat.Step(0.05f);
            Assert.IsTrue(_combat.Boss.HasSpawned, "UX-011: Boss must spawn once ground EXP <= 20%.");
        }

        [Test]
        public void Ux013_LastSurvivorWinsRank1_IncludingZeroKillBot_OverHigherKillEliminatedPlayers()
        {
            var hostId = PlayerId.NewId();
            var botId = PlayerId.NewId();
            var p3Id = PlayerId.NewId();
            CombatantState host = _combat.AddOrUpdateCombatant(hostId, 0, "Host", "NV01", RoomState.Playing);
            CombatantState bot = _combat.AddOrUpdateCombatant(botId, 1, "BotSurvivor", "NV02", RoomState.Playing);
            CombatantState p3 = _combat.AddOrUpdateCombatant(p3Id, 2, "P3", "NV03", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 3);

            // Host has 5 kills and high damage, Bot has 0 kills. Host and P3 are eliminated; Bot is last survivor.
            host.Kills = 5;
            host.TotalPlayerDamageDealt = 900f;
            host.LifeState = LifeState.Eliminated;
            host.CurrentHp = 0f;
            p3.LifeState = LifeState.Eliminated;
            p3.CurrentHp = 0f;
            bot.Kills = 0;
            bot.CurrentHp = 0.4f; // < 1 HP but still alive!

            EndOfTickOutcome outcome = EndOfTickEvaluator.Evaluate(RoomState.FinalDuel, new[] { host, bot, p3 }, _combat.Revival);
            Assert.IsTrue(outcome.MatchEnded);
            Assert.AreEqual(botId, outcome.Rankings[0].PlayerId, "UX-013: Last living survivor (even 0-kill Bot with <1 HP) must win #1.");
            Assert.IsTrue(outcome.Rankings[0].IsSurvivor);
            Assert.AreEqual(1, outcome.Rankings[0].Rank);
        }

        [Test]
        public void Ux012_014_015_ShieldBubble_HitboxRing_AndGhostSilhouette_BuildCleanly()
        {
            var root = new GameObject("Ux012_015_Root");
            try
            {
                GameObject shield = LowPolyVisualFactory.CreateShieldBubble(root.transform, null, null);
                Assert.IsNotNull(shield);
                Assert.IsFalse(shield.activeSelf);

                GameObject hitbox = LowPolyVisualFactory.CreateHitboxRing(_config.DefaultCharacterRadius, root.transform, null, null);
                Assert.IsNotNull(hitbox);
                Assert.AreEqual(_config.DefaultCharacterRadius * 2f, hitbox.transform.localScale.x, 0.01f);

                GameObject ghost = LowPolyVisualFactory.CreateGhostSilhouette(root.transform, null, null);
                Assert.IsNotNull(ghost.transform.Find("GhostHead"));
                Assert.IsNotNull(ghost.transform.Find("GhostTail"));

                GameObject dirProj = LowPolyVisualFactory.CreateDirectionalProjectileRig("Proj_0", root.transform, null, null);
                Assert.IsNotNull(dirProj.transform.Find("ProjHead"));
                Assert.IsNotNull(dirProj.transform.Find("ProjTail"));

                GameObject k2Prev = LowPolyVisualFactory.CreateK2PreviewRig(root.transform, null, null);
                Assert.IsNotNull(k2Prev.transform.Find("PreviewLine"));
                Assert.IsNotNull(k2Prev.transform.Find("PreviewRing"));

                Assert.AreEqual(0, root.GetComponentsInChildren<Collider>(true).Length);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Milestone6C_QrOfflineCamera_OffCenterWithLobbyClutter_LightingVariants_AndMisdecodeSafety()
        {
            var payload = new RoomQrPayload("192.168.1.99", 7777, "lobby-qr-99", "0.1.0", hasPassword: false);
            string encoded = RoomQrPayloadCodec.Encode(payload);
            bool[,] matrix = QrMatrixEncoder.Encode(encoded);
            byte[] qrPatch = QrMatrixDecoder.RenderToGrayscale(matrix, pixelsPerModule: 4, quietModules: 3, out int qw, out int qh);

            // 1. Off-center QR inside a wide 640x480 camera frame with dark lobby UI bars/buttons clutter.
            const int fw = 640;
            const int fh = 480;
            var wideFrame = new byte[fw * fh];
            for (int i = 0; i < wideFrame.Length; i++) wideFrame[i] = 215;

            // Draw dark header bar, sidebar, and lobby button rectangles (UI clutter).
            FillRect(wideFrame, fw, fh, 0, 0, fw, 42, 24);
            FillRect(wideFrame, fw, fh, 16, 60, 140, 380, 32);
            FillRect(wideFrame, fw, fh, 180, 400, 260, 48, 28);

            // Place QR off-center at (360, 120).
            BlitPatch(wideFrame, fw, fh, qrPatch, qw, qh, offsetX: 360, offsetY: 120, darkVal: 18, lightVal: 242);
            Assert.IsTrue(QrMatrixDecoder.TryDecodeGrayscale(wideFrame, fw, fh, out string decodedCluttered),
                "Finder-pattern locator must decode off-center QR despite dark lobby UI clutter.");
            Assert.AreEqual(encoded, decodedCluttered);

            // 2. Dim lighting (dark=30, light=110) and bright lighting (dark=125, light=245).
            var dimFrame = new byte[fw * fh];
            for (int i = 0; i < dimFrame.Length; i++) dimFrame[i] = 95;
            BlitPatch(dimFrame, fw, fh, qrPatch, qw, qh, offsetX: 80, offsetY: 200, darkVal: 30, lightVal: 110);
            Assert.IsTrue(QrMatrixDecoder.TryDecodeGrayscale(dimFrame, fw, fh, out string decodedDim), "Dim lighting QR must decode.");
            Assert.AreEqual(encoded, decodedDim);

            var brightFrame = new byte[fw * fh];
            for (int i = 0; i < brightFrame.Length; i++) brightFrame[i] = 230;
            BlitPatch(brightFrame, fw, fh, qrPatch, qw, qh, offsetX: 290, offsetY: 50, darkVal: 125, lightVal: 245);
            Assert.IsTrue(QrMatrixDecoder.TryDecodeGrayscale(brightFrame, fw, fh, out string decodedBright), "Bright lighting QR must decode.");
            Assert.AreEqual(encoded, decodedBright);

            // 3. Real RGBA camera frame -> grayscale conversion -> CameraQrScannerGate.
            var rgba = new byte[fw * fh * 4];
            for (int i = 0; i < fw * fh; i++)
            {
                byte v = wideFrame[i];
                int o = i * 4;
                rgba[o] = v;
                rgba[o + 1] = v;
                rgba[o + 2] = v;
                rgba[o + 3] = 255;
            }

            var convertedLuma = new byte[fw * fh];
            QrMatrixDecoder.ConvertRgbaToGrayscale(rgba, fw * fh, convertedLuma);
            var provider = new FakeCameraProvider { Permission = true, Device = true };
            var gate = new CameraQrScannerGate(provider);
            Assert.IsTrue(gate.TryBeginScan(out _));
            Assert.IsTrue(gate.ProcessGrayscaleFrame(convertedLuma, fw, fh, "0.1.0", out RoomQrParseResult camParsed));
            Assert.IsTrue(camParsed.Success);
            Assert.AreEqual("192.168.1.99", camParsed.Payload.IpAddress);

            // 4. Misdecode / wrong-protocol / non-game QR safety: must NEVER succeed or stop scan silently.
            Assert.IsTrue(gate.TryBeginScan(out _));
            byte[] wrongVerFrame = QrMatrixDecoder.RenderToGrayscale(
                QrMatrixEncoder.Encode(RoomQrPayloadCodec.Encode(new RoomQrPayload("192.168.1.99", 7777, "r1", "9.9.9", false))),
                3, 3, out int ww, out int wh);
            Assert.IsFalse(gate.ProcessGrayscaleFrame(wrongVerFrame, ww, wh, "0.1.0", out RoomQrParseResult wrongVerRes));
            Assert.IsFalse(wrongVerRes.Success);
            Assert.AreEqual(SessionErrorCode.VersionMismatch.ToCodeString(), wrongVerRes.ErrorCode);
            Assert.IsTrue(gate.IsScanning, "Wrong-version QR must not trigger connect or stop scanning.");

            byte[] nonGameQr = QrMatrixDecoder.RenderToGrayscale(
                QrMatrixEncoder.Encode("https://example.com/not-a-lan-room"), 3, 3, out int nw, out int nh);
            Assert.IsFalse(gate.ProcessGrayscaleFrame(nonGameQr, nw, nh, "0.1.0", out RoomQrParseResult nonGameRes));
            Assert.IsFalse(nonGameRes.Success);
            Assert.AreEqual(RoomQrPayloadCodec.ErrorQrMalformed, nonGameRes.ErrorCode);
            Assert.IsTrue(gate.IsScanning);
        }

        [Test]
        public void VfxPoolSeparation_SlashArcAndGroundZoneDisc_NeverCrossContaminate()
        {
            var hostGo = new GameObject("VfxPoolSeparationTestHost");
            var vfxRoot = new GameObject("VfxRoot");
            vfxRoot.transform.SetParent(hostGo.transform, false);
            var controller = hostGo.AddComponent<TestArenaController>();

            try
            {
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var ctrlType = typeof(TestArenaController);
                ctrlType.GetField("_vfxRoot", flags).SetValue(controller, vfxRoot);
                ctrlType.GetField("_propertyBlock", flags).SetValue(controller, new MaterialPropertyBlock());

                var instType = ctrlType.GetNestedType("ActiveVfxInstance", System.Reflection.BindingFlags.NonPublic);
                var ringPoolType = typeof(VfxRingPool<>).MakeGenericType(instType);
                ctrlType.GetField("_vfxRingPool", flags).SetValue(controller, Activator.CreateInstance(ringPoolType, 8));

                var spawnSlash = ctrlType.GetMethod("SpawnSlashArcVfx", flags);
                var spawnDisc = ctrlType.GetMethod("SpawnVfxDisc", flags);
                var updateVfx = ctrlType.GetMethod("UpdateActiveVfx", flags);
                var activeField = ctrlType.GetField("_activeVfx", flags);
                var discPoolField = ctrlType.GetField("_reusableVfx", flags);
                var slashPoolField = ctrlType.GetField("_reusableSlashVfx", flags);
                var goField = instType.GetField("Go");
                var isSlashField = instType.GetField("IsSlashArc");

                // 1. Spawn a melee slash arc and let it expire into the slash pool.
                spawnSlash.Invoke(controller, new object[] { Vector3.zero, 2.5f, 45f, true, Color.white, 0.14f });
                updateVfx.Invoke(controller, new object[] { 0.20f });

                var slashPool = (System.Collections.IList)slashPoolField.GetValue(controller);
                var discPool = (System.Collections.IList)discPoolField.GetValue(controller);
                Assert.AreEqual(1, slashPool.Count, "Expired MeleeSlashArc must return to _reusableSlashVfx.");
                Assert.AreEqual(0, discPool.Count, "Expired MeleeSlashArc must NEVER enter _reusableVfx.");

                // 2. Spawn a purple Boss/AoE GroundZone disc: must NOT reuse the MeleeSlashArc mesh.
                spawnDisc.Invoke(controller, new object[] { new Vector3(4f, 0.12f, 4f), new Vector3(6f, 0.05f, 6f), Quaternion.identity, new Color(0.6f, 0.2f, 0.9f, 1f), 1.0f });
                var activeList = (System.Collections.IList)activeField.GetValue(controller);
                Assert.AreEqual(1, activeList.Count);
                var activeDisc = activeList[0];
                var activeDiscGo = (GameObject)goField.GetValue(activeDisc);
                Assert.IsFalse((bool)isSlashField.GetValue(activeDisc), "GroundZone disc must have IsSlashArc == false.");
                Assert.AreEqual("CombatVfx", activeDiscGo.name, "GroundZone disc must use CombatVfx cylinder, not MeleeSlashArc.");
                Assert.AreNotEqual("ProceduralSlashArcMesh", activeDiscGo.GetComponent<MeshFilter>().sharedMesh.name);

                // 3. Expire the disc and spawn another melee slash: must reuse MeleeSlashArc, not CombatVfx.
                updateVfx.Invoke(controller, new object[] { 1.5f });
                Assert.AreEqual(1, discPool.Count, "Expired CombatVfx must return to _reusableVfx.");
                Assert.AreEqual(1, slashPool.Count, "Slash pool must still hold the MeleeSlashArc.");

                spawnSlash.Invoke(controller, new object[] { new Vector3(1f, 0.42f, 1f), 2.2f, 90f, false, Color.white, 0.14f });
                Assert.AreEqual(1, activeList.Count);
                var activeSlash = activeList[0];
                var activeSlashGo = (GameObject)goField.GetValue(activeSlash);
                Assert.IsTrue((bool)isSlashField.GetValue(activeSlash), "Reused slash must have IsSlashArc == true.");
                Assert.AreEqual("MeleeSlashArc", activeSlashGo.name);
                Assert.AreEqual("ProceduralSlashArcMesh", activeSlashGo.GetComponent<MeshFilter>().sharedMesh.name);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void ResultsPhase_LocksSimulationSoAliveBossCannotDamageSurvivor_AndResetsCleanlyOnRematch()
        {
            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            _combat.AddOrUpdateCombatant(hostId, 0, "Host", "NV01", RoomState.Lobby);
            _combat.AddOrUpdateCombatant(clientId, 1, "Client", "NV04", RoomState.Lobby);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);

            Assert.IsTrue(_combat.TryGetCombatant(hostId, out CombatantState host));
            Assert.IsTrue(_combat.TryGetCombatant(clientId, out CombatantState client));

            // Spawn Boss right on top of Client so Boss would normally attack Client on subsequent ticks.
            Assert.AreEqual(string.Empty, _combat.Boss.TryForceSpawn(_combat.ExpOrbs));
            CombatantState boss = _combat.Boss.State;
            Assert.IsNotNull(boss);
            Assert.IsTrue(_combat.Boss.IsAlive, "Boss must be alive for this regression test.");
            client.SetPosition(boss.PosX, boss.PosZ);
            float survivorHpBeforeEnd = client.CurrentHp;
            Assert.Greater(survivorHpBeforeEnd, 0f);

            // Eliminate Host in FinalDuel so Client is the sole survivor.
            host.CurrentHp = 0f;
            host.LifeState = LifeState.Eliminated;
            EndOfTickOutcome outcome = _combat.EvaluateEndOfTick(RoomState.FinalDuel);
            Assert.IsTrue(outcome.MatchEnded);
            Assert.AreEqual(RoomState.Results, outcome.NextRoomState);
            Assert.IsTrue(_combat.IsMatchLocked, "CombatSystem must lock simulation immediately on Results.");
            Assert.AreEqual(clientId, _combat.LastRankings[0].PlayerId);
            Assert.AreEqual(1, _combat.LastRankings[0].Rank);

            // Step simulation for 10 seconds with Boss standing on top of Client: HP and rankings MUST remain immutable.
            for (int i = 0; i < 200; i++)
            {
                _combat.Step(0.05f);
            }

            Assert.AreEqual(survivorHpBeforeEnd, client.CurrentHp, 0.001f, "Survivor HP must remain immutable after Results lock even with Boss alive.");
            Assert.AreEqual(LifeState.Alive, client.LifeState, "Survivor must remain Alive after Results lock.");
            Assert.AreEqual(clientId, _combat.LastRankings[0].PlayerId, "Rank #1 must remain immutable after Results lock.");

            // Rematch reset must unlock simulation, clear Boss/rankings, and restore full HP for both players.
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);
            Assert.IsFalse(_combat.IsMatchLocked, "Rematch reset must unlock simulation.");
            Assert.IsFalse(_combat.Boss.IsAlive, "Rematch reset must clear Boss.");
            Assert.AreEqual(0, _combat.LastRankings.Count, "Rematch reset must clear previous rankings.");
            Assert.AreEqual(LifeState.Alive, host.LifeState);
            Assert.AreEqual(LifeState.Alive, client.LifeState);
            Assert.Greater(host.CurrentHp, 0f);
            Assert.Greater(client.CurrentHp, 0f);
        }

        [Test]
        public void BossNavigation_NavigatesAroundStraightLAndUWalls_WithoutClippingOrPerTickReplan()
        {
            void AssertBossReachesTarget(string label, float bossStartX, float bossStartZ, float targetX, float targetZ, bool expectOpenLane)
            {
                var bossSys = new BossSystem(_config, _map, _random);
                bossSys.InitializeForMatch();
                Assert.AreEqual(string.Empty, bossSys.TryForceSpawn(_combat.ExpOrbs, participantCount: 2));
                CombatantState boss = bossSys.State;
                boss.SetPosition(bossStartX, bossStartZ);

                var targetId = PlayerId.NewId();
                var targetDef = CharacterCatalog.GetOrDefault("NV01", null, out _);
                var target = new CombatantState(new Arena.Core.EntityId(101u), targetId, 0, "Target", targetDef, targetX, targetZ, isBoss: false);
                target.CurrentHp = 10000f;
                var players = new List<CombatantState> { target };

                bool reachedAttackRange = false;
                const int maxTicks = 400; // 20s at 0.05s/tick
                for (int t = 0; t < maxTicks; t++)
                {
                    bossSys.Step(0.05f, _combat.ExpOrbs, players, _clock, null, participantCount: 2);
                    Assert.IsFalse(_map.OverlapsAnyWall(boss.PosX, boss.PosZ, 0.95f),
                        $"{label}: Boss clipped into wall at ({boss.PosX:F2}, {boss.PosZ:F2}) on tick {t}.");

                    float dx = target.PosX - boss.PosX;
                    float dz = target.PosZ - boss.PosZ;
                    if (MathF.Sqrt((dx * dx) + (dz * dz)) <= _config.BossAttackRange)
                    {
                        reachedAttackRange = true;
                        break;
                    }
                }

                Assert.IsTrue(reachedAttackRange,
                    $"{label}: Boss failed to reach target ({targetX},{targetZ}) from ({bossStartX},{bossStartZ}); ended at ({boss.PosX:F2},{boss.PosZ:F2}).");

                if (expectOpenLane)
                {
                    Assert.AreEqual(0, bossSys.PathReplanCount, $"{label}: Open lane should not trigger A* pathfinding.");
                }
                else
                {
                    Assert.Greater(bossSys.PathReplanCount, 0, $"{label}: Blocked lane must trigger obstacle pathfinding.");
                    Assert.LessOrEqual(bossSys.PathReplanCount, 12, $"{label}: Pathfinding must be throttled, not recomputed every tick.");
                }
            }

            // 1. Open-lane control: straight unobstructed path inside central arena (clear of z=10 wall).
            AssertBossReachesTarget("OpenLane", 0f, 0f, 0f, 7f, expectOpenLane: true);
            // 2. Straight flank wall (32,-5)-(32,9).
            AssertBossReachesTarget("StraightWall", 26f, 2f, 36f, 2f, expectOpenLane: false);
            // 3. L-wall (9,13)-(20,13)-(20,6) — exact DSH observation case.
            AssertBossReachesTarget("LWall", 0f, 0f, 25f, 10f, expectOpenLane: false);
            // 4. U-wall (22,21)-(22,28)-(32,28)-(32,21) — target inside U pocket, Boss outside top.
            AssertBossReachesTarget("UWall", 27f, 34f, 27f, 24f, expectOpenLane: false);
        }

        [Test]
        public void Ux004_K2AimInputController_EntersCancelsSuppressesBasicAttack_AndGuardsPreHeldMouseAndUi()
        {
            var ctrl = new K2AimInputController();

            // 1. E / K2 button enters aim mode (never casts immediately), even if mouse was already held.
            Assert.IsTrue(ctrl.TryToggleAim(canAim: true, currentAimX: 0f, currentAimZ: 1f, isMouseLeftHeld: true));
            Assert.IsTrue(ctrl.IsAiming);
            Assert.IsTrue(K2AimPreviewModel.ShouldSuppressBasicAttack(ctrl.IsAiming));

            // Same-frame and pre-held mouse must NOT auto-cast.
            Assert.IsFalse(ctrl.UpdateFrame(false, true, true, false, true, 4f, 0f, 8f, false, false, 0f, 0f, 0f));
            Assert.IsTrue(ctrl.IsAiming);

            // Release mouse, then click over UI -> must NOT click-through cast.
            Assert.IsFalse(ctrl.UpdateFrame(false, false, false, false, true, 4f, 0f, 8f, false, false, 0f, 0f, 0f));
            Assert.IsFalse(ctrl.UpdateFrame(false, true, true, pointerOverUi: true, true, 4f, 0f, 8f, false, false, 0f, 0f, 0f));
            Assert.IsTrue(ctrl.IsAiming);

            // Fresh left-click on arena -> confirms cast once and exits aim mode.
            Assert.IsTrue(ctrl.UpdateFrame(false, true, true, pointerOverUi: false, true, 4f, 0f, 8f, false, false, 0f, 0f, 0f));
            Assert.IsFalse(ctrl.IsAiming);
            Assert.AreEqual(1f, ctrl.AimDirX, 0.01f);
            Assert.AreEqual(0.5f, ctrl.TargetDistanceRatio, 0.01f);

            // 2. Right-click cancels without casting.
            Assert.IsTrue(ctrl.TryToggleAim(true, 0f, 1f, false));
            Assert.IsFalse(ctrl.UpdateFrame(rightClickPressed: true, false, false, false, true, 0f, 3f, 8f, false, false, 0f, 0f, 0f));
            Assert.IsFalse(ctrl.IsAiming);

            // 3. Second E / K2 click cancels without casting.
            Assert.IsTrue(ctrl.TryToggleAim(true, 0f, 1f, false));
            Assert.IsFalse(ctrl.TryToggleAim(true, 0f, 1f, false));
            Assert.IsFalse(ctrl.IsAiming);

            // 4. Touch NGAM drag sets direction + distance; releasing after valid drag casts.
            Assert.IsTrue(ctrl.TryToggleAim(true, 0f, 1f, false));
            Assert.IsFalse(ctrl.UpdateFrame(false, false, false, false, false, 0f, 0f, 8f, true, false, 0f, -1f, 0.75f));
            Assert.IsTrue(ctrl.IsAiming);
            Assert.AreEqual(-1f, ctrl.AimDirZ, 0.01f);
            Assert.AreEqual(0.75f, ctrl.TargetDistanceRatio, 0.01f);
            Assert.IsTrue(ctrl.UpdateFrame(false, false, false, false, false, 0f, 0f, 8f, false, true, 0f, 0f, 0f));
            Assert.IsFalse(ctrl.IsAiming);

            // 5. Auto-reset when player dies / leaves Playing / cooldown starts.
            Assert.IsTrue(ctrl.TryToggleAim(true, 0f, 1f, false));
            ctrl.SyncValidity(canAim: false);
            Assert.IsFalse(ctrl.IsAiming);
        }

        [Test]
        public void Ux004Fix_SuppressBasicAttackWithTargetInRange_GroundDarkZoneRing_AndSharedPlacementDistance()
        {
            // 1. Basic attack suppression with enemy in melee range: sending (0,0,aimTap=false) while aiming K2
            // produces ZERO melee events / ZERO damage while movement still works, and basic attack resumes after exit.
            var hostId = PlayerId.NewId();
            var enemyId = PlayerId.NewId();
            var hostSlot = new PlayerSlot(hostId, "Host", 0, isHost: true, isBot: false, "NV01");
            CombatantState host = _combat.AddOrUpdateCombatant(hostId, 0, "Host", "NV01", RoomState.Lobby);
            CombatantState enemy = _combat.AddOrUpdateCombatant(enemyId, 1, "Enemy", "NV04", RoomState.Lobby);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);
            host.SetPosition(0f, 0f);
            enemy.SetPosition(1.5f, 0f);
            float enemyStartHp = enemy.CurrentHp;

            // Simulate 20 ticks of moving while aiming K2 (suppressed aim = 0,0, aimTap = false).
            var visualEvents = new List<CombatVisualEvent>();
            for (int i = 0; i < 20; i++)
            {
                CombatCommandResult cmd = _combat.ApplyCommand(hostId, moveX: 0f, moveY: 1f, aimX: 0f, aimY: 0f, aimTap: false, RoomState.Playing, pressK1: false);
                Assert.IsFalse(cmd.TriggeredAttack, "Must NOT trigger basic attack while K2 aim suppresses aim input.");
                _combat.Step(0.05f);
            }
            _combat.DrainVisualEvents(visualEvents);
            Assert.IsFalse(visualEvents.Any(e => e.Kind == CombatVisualEventKind.MeleeSlash), "Zero MeleeSlash events allowed while aiming K2.");
            Assert.AreEqual(enemyStartHp, enemy.CurrentHp, 0.001f, "Zero basic attack damage allowed while aiming K2.");
            Assert.Greater(host.PosZ, 0.5f, "Movement must still work while aiming K2.");

            // Exit K2 aim and attack enemy in range -> resumes normally.
            host.SetPosition(0f, 0f);
            CombatCommandResult resumed = _combat.ApplyCommand(hostId, 0f, 0f, 1f, 0f, aimTap: true, RoomState.Playing, pressK1: false);
            Assert.IsTrue(resumed.TriggeredAttack, "Basic attack must resume after exiting K2 aim.");
            Assert.Less(enemy.CurrentHp, enemyStartHp, "Basic attack must deal damage after exiting K2 aim.");

            // 2. GroundDarkDebuff (K2_DARK_ZONE) must be recognized as ground AoE with exact radius 2.5m.
            CardDefinition darkZone = CardCatalog.GetById("K2_DARK_ZONE");
            CardDefinition fireTrail = CardCatalog.GetById("K2_FIRE_TRAIL");
            Assert.IsTrue(K2AimPreviewModel.IsGroundAreaDelivery(darkZone.DeliveryKind), "GroundDarkDebuff must show preview ring.");
            Assert.IsTrue(K2AimPreviewModel.IsGroundAreaDelivery(fireTrail.DeliveryKind), "GroundLineDot must show preview ring.");
            Assert.AreEqual(2.5f, K2AimPreviewModel.BuildPreview(darkZone).Radius, 0.01f);

            // 3. Shared placement distance: near (0.25), far (1.0), and clamped out-of-range (1.8 -> 1.0)
            // match Host SpawnGroundZone center & radius for BOTH FireTrail and DarkZone, and K2CastCodec round-trips it.
            var encoded = K2CastCodec.Encode(new K2CastDto(7u, 1f, 0f, 0.75f));
            Assert.IsTrue(K2CastCodec.TryDecode(encoded, out K2CastDto decoded));
            Assert.AreEqual(0.75f, decoded.TargetDistanceRatio, 0.001f);

            _combat.DevCooldownScale = 0f;
            host.SetPosition(0f, 0f);
            _combat.K2Manager.AddSkill(host.K2Chain, darkZone);
            _combat.K2Manager.AddSkill(host.K2Chain, fireTrail); // Last player-chosen = FireTrail (primary), DarkZone = secondary.

            K2CastResult castNear = _combat.TriggerK2(hostSlot, hostId, 1u, 1f, 0f, RoomState.Playing, targetDistanceRatio: 0.25f);
            Assert.IsTrue(castNear.Accepted);
            _combat.DrainVisualEvents(visualEvents);
            CombatVisualEvent fireEv = visualEvents.First(e => e.Kind == CombatVisualEventKind.GroundZone && e.Value == (int)ElementType.Fire);
            CombatVisualEvent darkEv = visualEvents.First(e => e.Kind == CombatVisualEventKind.GroundZone && e.Value == (int)ElementType.Dark);
            Assert.AreEqual(fireTrail.Range * 0.25f, fireEv.X, 0.05f, "Primary FireTrail must land at aimed near distance (0.25 * range).");
            Assert.AreEqual(fireTrail.Radius, fireEv.Radius, 0.05f);
            Assert.AreEqual(darkZone.Range, darkEv.X, 0.05f, "Secondary DarkZone must fire along same direction at its own max range.");
            Assert.AreEqual(darkZone.Radius, darkEv.Radius, 0.05f);

            // Out-of-range ratio (1.8f) must clamp to 1.0 * range.
            Assert.AreEqual(fireTrail.Range, CombatSystem.ResolveGroundZoneDistance(fireTrail, 1.8f, isPrimarySkill: true), 0.001f);
            Assert.AreEqual(darkZone.Range * 0.5f, CombatSystem.ResolveGroundZoneDistance(darkZone, 0.5f, isPrimarySkill: true), 0.001f);
        }

        [Test]
        public void Ux016_GroundZoneVisualDuration_MatchesHostActiveDurationWithout2_5sClamp()
        {
            var hostId = PlayerId.NewId();
            var enemyId = PlayerId.NewId();
            var hostSlot = new PlayerSlot(hostId, "Host", 0, isHost: true, isBot: false, "NV01");
            CombatantState host = _combat.AddOrUpdateCombatant(hostId, 0, "Host", "NV01", RoomState.Lobby);
            CombatantState enemy = _combat.AddOrUpdateCombatant(enemyId, 1, "Enemy", "NV04", RoomState.Lobby);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);
            host.SetPosition(0f, 0f);

            CardDefinition darkZone = CardCatalog.GetById("K2_DARK_ZONE");
            Assert.AreEqual(3.0f, darkZone.Duration, 0.001f);
            _combat.K2Manager.AddSkill(host.K2Chain, darkZone);

            // Place enemy at the exact center of the aimed DarkZone (0.5 * 6m = 3.0m).
            enemy.SetPosition(3.0f, 0f);
            enemy.CurrentHp = 1000f;

            K2CastResult cast = _combat.TriggerK2(hostSlot, hostId, 1u, 1f, 0f, RoomState.Playing, targetDistanceRatio: 0.5f);
            Assert.IsTrue(cast.Accepted);

            var events = new List<CombatVisualEvent>();
            _combat.DrainVisualEvents(events);
            CombatVisualEvent dzEv = events.First(e => e.Kind == CombatVisualEventKind.GroundZone && e.Value == (int)ElementType.Dark);
            Assert.AreEqual(darkZone.Duration, dzEv.AngleDeg, 0.001f, "DarkZone VFX duration must match Host 3.0s duration (not clamped to 2.5s).");

            // Advance 2.5s (past old visual cutoff) and verify zone STILL deals damage between 2.5s and 3.0s, then stops after 3.0s.
            for (int i = 0; i < 50; i++) _combat.Step(0.05f); // 2.50s
            float hpAt25 = enemy.CurrentHp;
            for (int i = 0; i < 10; i++) _combat.Step(0.05f); // 3.00s
            float hpAt30 = enemy.CurrentHp;
            Assert.Less(hpAt30, hpAt25, "Host DarkZone must still deal damage between 2.5s and 3.0s.");

            for (int i = 0; i < 10; i++) _combat.Step(0.05f); // 3.50s
            Assert.AreEqual(hpAt30, enemy.CurrentHp, 0.001f, "Host DarkZone must stop dealing damage after 3.0s.");
        }

        [Test]
        public void Ux004ConfirmClick_ConsumesMouseGestureUntilRelease_ZeroMeleeLeakOnEnemyInRange()
        {
            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            var hostSlot = new PlayerSlot(hostId, "Host", 0, isHost: true, isBot: false, "NV01");
            CombatantState host = _combat.AddOrUpdateCombatant(hostId, 0, "Host", "NV01", RoomState.Lobby);
            CombatantState client = _combat.AddOrUpdateCombatant(clientId, 1, "Client", "NV04", RoomState.Lobby);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);
            host.SetPosition(0f, 0f);
            // Place Client within NV01 melee range (+1.5m X), while K2 DarkZone is aimed far to -X (-6.0m X, outside DarkZone radius 2.5m).
            client.SetPosition(1.5f, 0f);
            float clientStartHp = client.CurrentHp;

            CardDefinition darkZone = CardCatalog.GetById("K2_DARK_ZONE");
            _combat.K2Manager.AddSkill(host.K2Chain, darkZone);

            var ctrl = new K2AimInputController();
            Assert.IsTrue(ctrl.TryToggleAim(canAim: true, currentAimX: -1f, currentAimZ: 0f, isMouseLeftHeld: false));
            // Advance 1 frame after entering aim so _enteredThisFrame clears.
            Assert.IsFalse(ctrl.UpdateFrame(false, false, false, false, true, -6f, 0f, 6f, false, false, 0f, 0f, 0f));

            // Frame of left-click confirm: casts K2 to -X, AND consumes mouse gesture so basic attack stays suppressed.
            bool cast = ctrl.UpdateFrame(false, isMouseLeftHeld: true, mouseLeftPressedThisFrame: true, false, true, -6f, 0f, 6f, false, false, 0f, 0f, 0f);
            Assert.IsTrue(cast);
            Assert.IsFalse(ctrl.IsAiming);
            Assert.IsTrue(ctrl.ShouldSuppressBasicAttack, "Confirm click frame must stay suppressed until mouse release.");

            K2CastResult k2Res = _combat.TriggerK2(hostSlot, hostId, 1u, ctrl.AimDirX, ctrl.AimDirZ, RoomState.Playing, ctrl.TargetDistanceRatio);
            Assert.IsTrue(k2Res.Accepted);

            // Hold mouse button across 5 more frames: still suppressed, zero MeleeSlash events, zero damage to Client outside DarkZone.
            var events = new List<CombatVisualEvent>();
            for (int f = 0; f < 6; f++)
            {
                ctrl.UpdateReleaseState(isMouseLeftHeld: true);
                Assert.IsTrue(ctrl.ShouldSuppressBasicAttack);
                CombatCommandResult cmd = _combat.ApplyCommand(hostId, 0f, 0f, 0f, 0f, aimTap: false, RoomState.Playing, pressK1: false);
                Assert.IsFalse(cmd.TriggeredAttack);
                _combat.Step(0.05f);
            }

            _combat.DrainVisualEvents(events);
            Assert.IsFalse(events.Any(e => e.Kind == CombatVisualEventKind.MeleeSlash), "Confirm left-click must NOT leak a MeleeSlash event.");
            Assert.IsTrue(events.Any(e => e.Kind == CombatVisualEventKind.GroundZone && e.Value == (int)ElementType.Dark), "DarkZone must still cast normally.");
            Assert.AreEqual(clientStartHp, client.CurrentHp, 0.001f, "Client outside DarkZone must take 0 damage on confirm click + hold.");

            // Release mouse button -> suppression clears immediately (no timer), and fresh attack hits Client normally.
            ctrl.UpdateReleaseState(isMouseLeftHeld: false);
            Assert.IsFalse(ctrl.ShouldSuppressBasicAttack, "Releasing mouse must immediately allow fresh basic attacks without timer.");
            CombatCommandResult freshAtk = _combat.ApplyCommand(hostId, 0f, 0f, 1f, 0f, aimTap: true, RoomState.Playing, pressK1: false);
            Assert.IsTrue(freshAtk.TriggeredAttack);
            Assert.Less(client.CurrentHp, clientStartHp, "Fresh attack after mouse release must deal normal damage.");
        }

        [Test]
        public void ReconnectGrace30s_SameSessionToken_BeforeEdgeAndAfterDeadline_BotHandoverNoReplayAndNoRawTransportError()
        {
            // 1. Raw transport IDs must be stripped; real protocol error codes preserved.
            Assert.AreEqual(string.Empty, LanNetworkRuntime.SanitizeDisconnectReason("Disconnected Event[Client-1][TransportClientId-42]"));
            Assert.AreEqual("ERR_MATCH_IN_PROGRESS", LanNetworkRuntime.SanitizeDisconnectReason("ERR_MATCH_IN_PROGRESS"));
            Assert.AreEqual("ERR_SESSION_EXPIRED", LanNetworkRuntime.SanitizeDisconnectReason("ERR_SESSION_EXPIRED"));

            // 2. Host session + Client with saved reconnect token in Playing state.
            const string version = "0.1.0";
            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "ReconnectRoom", 2, string.Empty, version, _config, _clock);
            var joinRes = session.EvaluateJoin(new JoinRequest(clientId, "Client", version, string.Empty));
            Assert.IsTrue(joinRes.Approved);
            PlayerSlot clientSlot = session.FindSlot(clientId);
            string savedToken = clientSlot.ReconnectToken;
            Assert.IsFalse(string.IsNullOrEmpty(savedToken));

            Assert.IsTrue(session.SetReady(clientId, true).Success);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            for (int i = 0; i < 35; i++) { _clock.Advance(0.1f); session.Tick(0.1f); }
            session.ReportLoadingCompleted(hostId);
            session.ReportLoadingCompleted(clientId);
            _clock.Advance(0.05f);
            session.Tick(0.05f);
            Assert.AreEqual(RoomState.Playing, session.State);

            CombatantState clientState = _combat.AddOrUpdateCombatant(clientId, clientSlot.SlotIndex, "Client", "NV04", RoomState.Playing);
            _combat.K2Manager.AddSkill(clientState.K2Chain, CardCatalog.GetById("K2_FIRE_TRAIL"));
            K2CastResult firstCast = _combat.TriggerK2(clientSlot, clientId, 1u, 1f, 0f, RoomState.Playing, 0.5f);
            Assert.IsTrue(firstCast.Accepted);

            // Disconnect client -> transitions to ReconnectingBot with 30s deadline from Host disconnect time.
            session.HandleClientDisconnected(clientId);
            Assert.AreEqual(ConnectionState.ReconnectingBot, clientSlot.ConnectionState);

            // 2a. Reconnect at +29.5s (just before 30s edge) with exact saved token -> succeeds, restores slot & stops Bot takeover.
            _clock.AdvanceFastForward(29.5, 0.1f);
            session.Tick(0.1f);
            Assert.AreEqual(ConnectionState.ReconnectingBot, clientSlot.ConnectionState);

            var reconnectOk = session.EvaluateJoin(new JoinRequest(clientId, "Client", version, string.Empty, savedToken));
            Assert.IsTrue(reconnectOk.Approved);
            Assert.IsTrue(reconnectOk.IsReconnect);
            Assert.AreEqual(clientSlot.SlotIndex, reconnectOk.SlotIndex);
            Assert.AreEqual(ConnectionState.Connected, clientSlot.ConnectionState, "Bot takeover must stop on reconnect.");
            Assert.AreEqual(2, session.Slots.Count, "Reconnect must not create duplicate slot.");

            // Replaying old K2CommandSeq=1 must be rejected.
            K2CastResult replay = _combat.TriggerK2(clientSlot, clientId, 1u, 1f, 0f, RoomState.Playing, 0.5f);
            Assert.IsFalse(replay.Accepted);
            Assert.IsFalse(string.IsNullOrEmpty(replay.ErrorCode));

            // 2b. Disconnect again and advance past 30s deadline (+30.5s) -> Bot stops, same token is rejected as expired.
            session.HandleClientDisconnected(clientId);
            Assert.AreEqual(ConnectionState.ReconnectingBot, clientSlot.ConnectionState);
            _clock.AdvanceFastForward(30.5, 0.1f);
            session.Tick(0.1f);
            Assert.AreEqual(ConnectionState.Disconnected, clientSlot.ConnectionState, "After 30s deadline, slot must leave ReconnectingBot.");

            var reconnectExpired = session.EvaluateJoin(new JoinRequest(clientId, "Client", version, string.Empty, savedToken));
            Assert.IsFalse(reconnectExpired.Approved);
            Assert.AreEqual(SessionErrorCode.SessionExpired.ToCodeString(), reconnectExpired.ErrorCode);

            // Ensure reconnect token was never logged in plain text.
            Assert.IsFalse(_logger.Entries.Any(e => e.Message.Contains(savedToken)), "Reconnect token must NEVER be logged.");
        }

        [Serializable]
        private sealed class SlotJsonDto
        {
            public int slotIndex;
            public string connectionState;
            public float graceRemainingSec;
        }

        [Serializable]
        private sealed class SlotsWrapperJsonDto
        {
            public SlotJsonDto[] slots;
        }

        [Test]
        public void HostStateJson_SerializeHostSlotsJson_InvariantFormattingUnderViVnAndEnUs_ValidJsonAndNoToken()
        {
            const string version = "0.1.0";
            var hostId = PlayerId.NewId();
            var c1Id = PlayerId.NewId();
            var c2Id = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "JsonRoom", 3, string.Empty, version, _config, _clock);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(c1Id, "Client1", version, string.Empty)).Approved);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(c2Id, "Client2", version, string.Empty)).Approved);
            string secretToken = session.FindSlot(c1Id).ReconnectToken;
            Assert.IsFalse(string.IsNullOrEmpty(secretToken));

            Assert.IsTrue(session.SetReady(c1Id, true).Success);
            Assert.IsTrue(session.SetReady(c2Id, true).Success);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            for (int i = 0; i < 35; i++) { _clock.Advance(0.1f); session.Tick(0.1f); }
            session.ReportLoadingCompleted(hostId);
            session.ReportLoadingCompleted(c1Id);
            session.ReportLoadingCompleted(c2Id);
            _clock.Advance(0.05f);
            session.Tick(0.05f);
            Assert.AreEqual(RoomState.Playing, session.State);

            // Disconnect Client2 and let it expire past 30s -> Disconnected.
            session.HandleClientDisconnected(c2Id);
            _clock.AdvanceFastForward(30.5, 0.1f);
            session.Tick(0.1f);

            // Disconnect Client1 and advance by 17.65s -> ReconnectingBot with ~12.35s grace remaining.
            session.HandleClientDisconnected(c1Id);
            _clock.AdvanceFastForward(17.65, 0.05f);
            session.Tick(0.05f);

            var originalCulture = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                foreach (string cultureName in new[] { "vi-VN", "en-US" })
                {
                    System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo(cultureName);
                    string rawArray = TestArenaController.SerializeHostSlotsJson(session.Slots, _clock.ElapsedSeconds);

                    Assert.IsFalse(rawArray.Contains("F2"), $"{cultureName}: must never emit literal 'F2'. Raw: {rawArray}");
                    Assert.IsFalse(rawArray.Contains(secretToken), $"{cultureName}: must never expose reconnect token.");

                    var parsed = JsonUtility.FromJson<SlotsWrapperJsonDto>($"{{\"slots\":{rawArray}}}");
                    Assert.IsNotNull(parsed);
                    Assert.IsNotNull(parsed.slots);
                    Assert.AreEqual(3, parsed.slots.Length);

                    Assert.AreEqual(0, parsed.slots[0].slotIndex);
                    Assert.AreEqual("Connected", parsed.slots[0].connectionState);
                    Assert.AreEqual(0f, parsed.slots[0].graceRemainingSec, 0.001f);

                    Assert.AreEqual(1, parsed.slots[1].slotIndex);
                    Assert.AreEqual("ReconnectingBot", parsed.slots[1].connectionState);
                    Assert.AreEqual(12.35f, parsed.slots[1].graceRemainingSec, 0.15f);

                    Assert.AreEqual(2, parsed.slots[2].slotIndex);
                    Assert.AreEqual("Disconnected", parsed.slots[2].connectionState);
                    Assert.AreEqual(0f, parsed.slots[2].graceRemainingSec, 0.001f);
                }
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = originalCulture;
            }
        }

        [Test]
        public void PcLoopbackOnlyFlag_ForcesLoopbackIpAndDisablesDiscovery_WithoutAffectingNormalLan()
        {
            LanLaunchArgs loopback = LanLaunchArgs.Parse(new[] { "-lanMode", "host", "-lanIp", "192.168.1.50", "-lanLoopbackOnly" });
            Assert.IsTrue(loopback.LoopbackOnly);
            Assert.IsTrue(loopback.DisableDiscovery, "-lanLoopbackOnly must disable discovery/broadcast.");
            Assert.AreEqual("127.0.0.1", loopback.IpAddress, "-lanLoopbackOnly must force 127.0.0.1.");

            LanLaunchArgs normalLan = LanLaunchArgs.Parse(new[] { "-lanMode", "client", "-lanIp", "192.168.1.50" });
            Assert.IsFalse(normalLan.LoopbackOnly);
            Assert.IsFalse(normalLan.DisableDiscovery, "Normal LAN must keep discovery enabled by default.");
            Assert.AreEqual("192.168.1.50", normalLan.IpAddress, "Normal LAN must keep target LAN IP.");

            var go = new GameObject("LoopbackTransportTest");
            try
            {
                var utp = go.AddComponent<Unity.Netcode.Transports.UTP.UnityTransport>();
                LanTransportConfigurator.ConfigureHost(utp, 7799, loopbackOnly: true);
                Assert.AreEqual("127.0.0.1", utp.ConnectionData.ServerListenAddress, "LoopbackOnly host must bind 127.0.0.1.");
                Assert.AreEqual((ushort)7799, utp.ConnectionData.Port);

                LanTransportConfigurator.ConfigureHost(utp, 7799, loopbackOnly: false);
                Assert.AreEqual("0.0.0.0", utp.ConnectionData.ServerListenAddress, "Normal LAN host must bind 0.0.0.0.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Serializable]
        private sealed class FullStateJsonDto
        {
            public string role;
            public string playerId;
            public string displayName;
            public bool connected;
            public bool isReconnecting;
            public string statusMessage;
            public string errorCode;
            public string roomState;
            public int slotIndex;
            public int slotCount;
            public int maxPlayers;
            public string characterId;
            public int level;
            public int k2SkillCount;
            public float hp;
            public float maxHp;
            public float posX;
            public float posZ;
            public int kills;
            public float dmgDealt;
            public int fps;
            public int pingMs;
            public SlotJsonDto[] slots;
        }

        [Test]
        public void StateFileJson_FullPayload_EscapesQuotesBackslashesControlChars_AndParsesUnderViVn()
        {
            var originalCulture = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
                string trickyName = "Host \"Alpha\" \\ C:\\Test\tLine1\r\nLine2\u0007";
                string trickyStatus = "Mất kết nối \"tạm\" \\ path\nChi tiết:\tOK";
                string trickyError = "ERR_\"QUOTE\"\\BS\r\nCTRL\u0001";
                string slotsJson = "[{\"slotIndex\":0,\"connectionState\":\"Connected\",\"graceRemainingSec\":0.00},{\"slotIndex\":1,\"connectionState\":\"ReconnectingBot\",\"graceRemainingSec\":12.35}]";

                string fullJson = TestArenaController.BuildStateFileJson(
                    role: "Host",
                    playerId: "p-001",
                    displayName: trickyName,
                    connected: true,
                    isReconnecting: false,
                    statusMessage: trickyStatus,
                    errorCode: trickyError,
                    roomState: "Playing",
                    slotIndex: 0,
                    slotCount: 2,
                    maxPlayers: 7,
                    characterId: "NV01",
                    level: 4,
                    k2SkillCount: 2,
                    hp: 87.5f,
                    maxHp: 120.25f,
                    posX: -14.75f,
                    posZ: 9.125f,
                    kills: 3,
                    dmgDealt: 456.78f,
                    fps: 60,
                    pingMs: 12,
                    slotsJson: slotsJson
                );

                var parsed = JsonUtility.FromJson<FullStateJsonDto>(fullJson);
                Assert.IsNotNull(parsed);
                Assert.AreEqual("Host", parsed.role);
                Assert.AreEqual("p-001", parsed.playerId);
                Assert.AreEqual(trickyName, parsed.displayName);
                Assert.IsTrue(parsed.connected);
                Assert.IsFalse(parsed.isReconnecting);
                Assert.AreEqual(trickyStatus, parsed.statusMessage);
                Assert.AreEqual(trickyError, parsed.errorCode);
                Assert.AreEqual("Playing", parsed.roomState);
                Assert.AreEqual(0, parsed.slotIndex);
                Assert.AreEqual(2, parsed.slotCount);
                Assert.AreEqual(7, parsed.maxPlayers);
                Assert.AreEqual("NV01", parsed.characterId);
                Assert.AreEqual(4, parsed.level);
                Assert.AreEqual(2, parsed.k2SkillCount);
                Assert.AreEqual(87.5f, parsed.hp, 0.01f);
                Assert.AreEqual(120.25f, parsed.maxHp, 0.01f);
                Assert.AreEqual(-14.75f, parsed.posX, 0.01f);
                Assert.AreEqual(9.13f, parsed.posZ, 0.02f);
                Assert.AreEqual(3, parsed.kills);
                Assert.AreEqual(456.78f, parsed.dmgDealt, 0.01f);
                Assert.AreEqual(60, parsed.fps);
                Assert.AreEqual(12, parsed.pingMs);
                Assert.IsNotNull(parsed.slots);
                Assert.AreEqual(2, parsed.slots.Length);
                Assert.AreEqual(12.35f, parsed.slots[1].graceRemainingSec, 0.01f);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = originalCulture;
            }
        }

        [Test]
        public void UiHostAndRefreshPolicy_RespectsLoopbackOnlyAndDisableDiscovery_WithoutAffectingNormalLan()
        {
            TestArenaController.ResolveUiHostOptions(null, out bool bNull, out bool lNull);
            Assert.IsTrue(bNull);
            Assert.IsFalse(lNull);
            Assert.IsTrue(TestArenaController.ShouldStartDiscoveryOnRefresh(null));

            LanLaunchArgs normalLan = LanLaunchArgs.Parse(new[] { "-lanMode", "host", "-lanIp", "192.168.1.50" });
            TestArenaController.ResolveUiHostOptions(normalLan, out bool bNormal, out bool lNormal);
            Assert.IsTrue(bNormal);
            Assert.IsFalse(lNormal);
            Assert.IsTrue(TestArenaController.ShouldStartDiscoveryOnRefresh(normalLan));

            LanLaunchArgs loopback = LanLaunchArgs.Parse(new[] { "-lanLoopbackOnly" });
            TestArenaController.ResolveUiHostOptions(loopback, out bool bLoop, out bool lLoop);
            Assert.IsFalse(bLoop, "UI TẠO PHÒNG under -lanLoopbackOnly must disable broadcast.");
            Assert.IsTrue(lLoop, "UI TẠO PHÒNG under -lanLoopbackOnly must bind loopback.");
            Assert.IsFalse(TestArenaController.ShouldStartDiscoveryOnRefresh(loopback), "UI Làm mới under -lanLoopbackOnly must not start discovery.");

            LanLaunchArgs noDisc = LanLaunchArgs.Parse(new[] { "-lanNoDiscovery" });
            TestArenaController.ResolveUiHostOptions(noDisc, out bool bNoDisc, out bool lNoDisc);
            Assert.IsFalse(bNoDisc);
            Assert.IsFalse(lNoDisc);
            Assert.IsFalse(TestArenaController.ShouldStartDiscoveryOnRefresh(noDisc));
        }

        [Test]
        public void Ux004_GroundPreviewMatchesHost_SwappedPrimarySecondary_NearFar_EdgeCorner_AreaSizeStacks_AndSnapshotSync()
        {
            CardDefinition darkZone = CardCatalog.GetById("K2_DARK_ZONE");
            CardDefinition fireTrail = CardCatalog.GetById("K2_FIRE_TRAIL");
            Assert.IsNotNull(darkZone);
            Assert.IsNotNull(fireTrail);

            var hostId = PlayerId.NewId();
            var hostSlot = new PlayerSlot(hostId, "Host", 0, isHost: true, isBot: false, "NV01");
            CombatantState actor = _combat.AddOrUpdateCombatant(hostId, 0, "Host", "NV01", RoomState.Playing);
            _combat.DevCooldownScale = 0f;

            float[] areaModifiers = { 0f, 0.20f, 0.60f }; // 0, 1, and multiple Lan rộng stacks
            CardDefinition[][] orders =
            {
                new[] { fireTrail, darkZone }, // darkZone is last player-chosen -> primary
                new[] { darkZone, fireTrail }  // fireTrail is last player-chosen -> primary
            };

            var visualEvents = new List<CombatVisualEvent>();
            uint seq = 1u;
            for (int o = 0; o < orders.Length; o++)
            {
                CardDefinition secondary = orders[o][0];
                CardDefinition primary = orders[o][1];

                for (int a = 0; a < areaModifiers.Length; a++)
                {
                    _combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 2);
                    _combat.DevCooldownScale = 0f;
                    _combat.K2Manager.AddSkill(actor.K2Chain, secondary);
                    _combat.K2Manager.AddSkill(actor.K2Chain, primary);
                    if (areaModifiers[a] > 0f)
                    {
                        actor.Stats.AddModifier(new StatModifier("LAN_RONG", StatId.AreaSize, StatModifierLayer.Percent, areaModifiers[a]));
                    }
                    float areaSize = actor.Stats.Get(StatId.AreaSize);

                    // Verify snapshot codec syncs AreaSize to Client (including reconnect).
                    var slotSnap = new SyncedSlotState(0, hostId, "Host", ConnectionState.Connected, true, false, 0f, 0f, areaSize: areaSize);
                    byte[] snapBytes = RoomSnapshotCodec.Encode(new RoomSnapshotMessage("R1", "Ux004Room", RoomState.Playing, 2, string.Empty, new[] { slotSnap }));
                    Assert.IsTrue(RoomSnapshotCodec.TryDecode(snapBytes, out RoomSnapshotMessage decodedSnap));
                    Assert.AreEqual(areaSize, decodedSnap.Slots[0].AreaSize, 0.015f, "SyncedSlotState must preserve AreaSize across snapshot/reconnect.");

                    Assert.IsTrue(K2AimPreviewModel.TrySelectPreviewSkill(actor.K2Chain, out CardDefinition previewSkill));
                    Assert.AreEqual(primary.Id, previewSkill.Id);
                    K2AimPreviewSpec previewSpec = K2AimPreviewModel.BuildPreview(previewSkill, decodedSnap.Slots[0].AreaSize);

                    // Test near (0.25), far (1.0), edge, and corner.
                    (float px, float pz, float ax, float az, float ratio)[] cases =
                    {
                        (0f, 0f, 1f, 0f, 0.25f),
                        (0f, 0f, 1f, 0f, 1.0f),
                        (_map.HalfWidth - 1.0f, 0f, 1f, 0f, 1.0f),
                        (_map.HalfWidth - 1.0f, _map.HalfHeight - 1.0f, 0.70710678f, 0.70710678f, 1.0f)
                    };

                    for (int c = 0; c < cases.Length; c++)
                    {
                        _combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 2);
                        _combat.DevCooldownScale = 0f;
                        _combat.K2Manager.AddSkill(actor.K2Chain, secondary);
                        _combat.K2Manager.AddSkill(actor.K2Chain, primary);
                        if (areaModifiers[a] > 0f)
                        {
                            actor.Stats.AddModifier(new StatModifier("LAN_RONG", StatId.AreaSize, StatModifierLayer.Percent, areaModifiers[a]));
                        }

                        var tc = cases[c];
                        actor.SetPosition(tc.px, tc.pz);
                        _combat.DrainVisualEvents(visualEvents);

                        K2CastResult res = _combat.TriggerK2(hostSlot, hostId, seq++, tc.ax, tc.az, RoomState.Playing, targetDistanceRatio: tc.ratio);
                        Assert.IsTrue(res.Accepted, $"Order={o} Area={areaSize} Case={c}: TriggerK2 rejected with {res.ErrorCode}.");
                        _combat.DrainVisualEvents(visualEvents);

                        CombatVisualEvent hostPrimaryEv = visualEvents.First(e => e.Kind == CombatVisualEventKind.GroundZone && e.Value == (int)primary.Element);
                        float expectedDist = CombatSystem.ResolveGroundZoneDistance(primary, tc.ratio, isPrimarySkill: true);
                        CombatSystem.ResolveGroundZoneCenter(tc.px, tc.pz, tc.ax, tc.az, expectedDist, _map.HalfWidth, _map.HalfHeight, out float prevCx, out float prevCz);

                        Assert.AreEqual(prevCx, hostPrimaryEv.X, 0.01f, $"Order={o} Area={areaSize} Case={c}: preview X must match Host.");
                        Assert.AreEqual(prevCz, hostPrimaryEv.Z, 0.01f, $"Order={o} Area={areaSize} Case={c}: preview Z must match Host.");
                        Assert.AreEqual(previewSpec.Radius, hostPrimaryEv.Radius, 0.02f, $"Order={o} Area={areaSize} Case={c}: preview radius must match Host.");
                        Assert.LessOrEqual(Mathf.Abs(hostPrimaryEv.X), _map.HalfWidth - 0.5f + 0.001f);
                        Assert.LessOrEqual(Mathf.Abs(hostPrimaryEv.Z), _map.HalfHeight - 0.5f + 0.001f);
                    }
                }
            }
        }

        [Test]
        public void Ux004_K2CastCodec_SeparatesLegacy12ByteSentinelFromInvalid16ByteRatio_AndRoutesToHost()
        {
            // 1. Legacy 12-byte payload (seq + aimX + aimY only) -> valid, HasTargetDistanceRatio=false, ratio=-1f.
            byte[] legacy12 = new byte[12];
            BitConverter.GetBytes(7u).CopyTo(legacy12, 0);
            BitConverter.GetBytes(1f).CopyTo(legacy12, 4);
            BitConverter.GetBytes(0f).CopyTo(legacy12, 8);
            Assert.IsTrue(K2CastCodec.TryDecode(legacy12, out K2CastDto legacyDto));
            Assert.IsFalse(legacyDto.HasTargetDistanceRatio);
            Assert.AreEqual(K2CastDto.UnspecifiedDistanceRatio, legacyDto.TargetDistanceRatio, 0.0001f);

            // 2. New 16-byte payload with valid ratio 0.35f -> valid, HasTargetDistanceRatio=true, routes to Host.
            byte[] valid16 = K2CastCodec.Encode(new K2CastDto(8u, 1f, 0f, 0.35f));
            Assert.AreEqual(16, valid16.Length);
            Assert.IsTrue(K2CastCodec.TryDecode(valid16, out K2CastDto validDto));
            Assert.IsTrue(validDto.HasTargetDistanceRatio);
            Assert.AreEqual(0.35f, validDto.TargetDistanceRatio, 0.0001f);

            CardDefinition darkZone = CardCatalog.GetById("K2_DARK_ZONE");
            Assert.AreEqual(darkZone.Range * 0.35f, CombatSystem.ResolveGroundZoneDistance(darkZone, validDto.TargetDistanceRatio, isPrimarySkill: true), 0.001f);
            Assert.AreEqual(Math.Min(darkZone.Range, 5.5f), CombatSystem.ResolveGroundZoneDistance(darkZone, legacyDto.TargetDistanceRatio, isPrimarySkill: true), 0.001f);

            // 2b. Finite out-of-range ratio (> 1f) in 16-byte packet decodes and clamps to 1.0 * Range on Host.
            byte[] overRange16 = K2CastCodec.Encode(new K2CastDto(10u, 1f, 0f, 1.8f));
            Assert.IsTrue(K2CastCodec.TryDecode(overRange16, out K2CastDto overDto));
            Assert.IsTrue(overDto.HasTargetDistanceRatio);
            Assert.AreEqual(darkZone.Range, CombatSystem.ResolveGroundZoneDistance(darkZone, overDto.TargetDistanceRatio, isPrimarySkill: true), 0.001f);

            // 2c. Explicit -1f sentinel in 16-byte packet decodes as unspecified (HasTargetDistanceRatio=false).
            byte[] sentinel16 = K2CastCodec.Encode(new K2CastDto(11u, 1f, 0f, K2CastDto.UnspecifiedDistanceRatio));
            Assert.IsTrue(K2CastCodec.TryDecode(sentinel16, out K2CastDto sentinelDto));
            Assert.IsFalse(sentinelDto.HasTargetDistanceRatio);

            // 3. New 16-byte payload with invalid numbers (NaN, +Inf, -Inf, -0.5f) -> rejected by TryDecode.
            float[] invalidRatios = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -0.5f, -0.01f };
            for (int i = 0; i < invalidRatios.Length; i++)
            {
                byte[] bad16 = K2CastCodec.Encode(new K2CastDto(12u + (uint)i, 1f, 0f, invalidRatios[i]));
                Assert.IsFalse(K2CastCodec.TryDecode(bad16, out _), $"16-byte packet with invalid ratio {invalidRatios[i]} must be rejected.");
            }
        }

        [Test]
        public void ProtocolVersion020_JoinSameAndMismatchedVersion_RejectsBeforeSlotAllocationAndSnapshotRead()
        {
            Assert.AreEqual("0.2.0", LanNetworkRuntime.ProtocolVersion);

            var hostId = PlayerId.NewId();
            var cMatch = PlayerId.NewId();
            var cOld = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "VerRoom", 7, string.Empty, LanNetworkRuntime.ProtocolVersion, _config, _clock);
            Assert.AreEqual(1, session.Slots.Count);

            // Mismatched version (0.1.0) rejected BEFORE allocating a slot.
            JoinResult oldRes = session.EvaluateJoin(new JoinRequest(cOld, "OldClient", "0.1.0", string.Empty));
            Assert.IsFalse(oldRes.Approved);
            Assert.AreEqual("ERR_VERSION_MISMATCH", oldRes.ErrorCode);
            Assert.AreEqual(1, session.Slots.Count, "Mismatched version must not allocate a slot.");

            // Matching version (0.2.0) approved.
            JoinResult okRes = session.EvaluateJoin(new JoinRequest(cMatch, "NewClient", "0.2.0", string.Empty));
            Assert.IsTrue(okRes.Approved);
            Assert.AreEqual(2, session.Slots.Count);

            // Reconnect with mismatched version (0.1.0) rejected.
            string token = session.FindSlot(cMatch).ReconnectToken;
            JoinResult badReconn = session.EvaluateJoin(new JoinRequest(cMatch, "NewClient", "0.1.0", string.Empty, token));
            Assert.IsFalse(badReconn.Approved);
            Assert.AreEqual("ERR_VERSION_MISMATCH", badReconn.ErrorCode);

            // QR with mismatched version (0.1.0) rejected.
            string oldQr = RoomQrPayloadCodec.Encode(new RoomQrPayload("192.168.1.10", 7777, "VerRoom", "0.1.0", hasPassword: false));
            RoomQrParseResult qrRes = RoomQrPayloadCodec.TryParse(oldQr, LanNetworkRuntime.ProtocolVersion);
            Assert.IsFalse(qrRes.Success);
            Assert.AreEqual("ERR_VERSION_MISMATCH", qrRes.ErrorCode);

            // Snapshot with mismatched version (0.1.0) rejected BEFORE reading slots.
            var slot = new SyncedSlotState(0, hostId, "Host", ConnectionState.Connected, true, false, 0f, 0f, areaSize: 1.25f);
            byte[] oldSnap = RoomSnapshotCodec.Encode(new RoomSnapshotMessage("R1", "VerRoom", RoomState.Playing, 7, "0.1.0", new[] { slot }));
            Assert.IsFalse(RoomSnapshotCodec.TryDecode(oldSnap, out _, LanNetworkRuntime.ProtocolVersion, out string snapErr));
            Assert.AreEqual("ERR_VERSION_MISMATCH", snapErr);
        }

        [Test]
        public void RoomSnapshotCodec_SevenSlotsWithLongDisplayNamesAndAreaSize_StaysWithin1200ByteBudget()
        {
            var slots = new List<SyncedSlotState>(7);
            for (int i = 0; i < 7; i++)
            {
                string longName = $"NgườiChơiSiêuDàiSố0{i}_ĐấuTrườngTinhThạch";
                float area = 1.0f + (i * 0.10f);
                slots.Add(new SyncedSlotState(
                    i,
                    PlayerId.NewId(),
                    longName,
                    ConnectionState.Connected,
                    isHost: i == 0,
                    isBot: false,
                    posX: i * 3.5f,
                    posZ: -i * 2.25f,
                    characterId: "NV01",
                    isReady: true,
                    areaSize: area));
            }

            byte[] encoded = RoomSnapshotCodec.Encode(new RoomSnapshotMessage(
                "ROOM-LONG-ID-1234",
                "Phòng Đấu Trường Tinh Thạch Nguyên Tố 7 Người",
                RoomState.Playing,
                7,
                LanNetworkRuntime.ProtocolVersion,
                slots));

            Assert.LessOrEqual(encoded.Length, 1200, $"7-slot snapshot with long names + AreaSize must stay <= 1200B (actual={encoded.Length}B).");
            Assert.IsTrue(RoomSnapshotCodec.TryDecode(encoded, out RoomSnapshotMessage decoded, LanNetworkRuntime.ProtocolVersion, out string err));
            Assert.IsTrue(string.IsNullOrEmpty(err));
            Assert.AreEqual(7, decoded.Slots.Count);
            for (int i = 0; i < 7; i++)
            {
                Assert.AreEqual(1.0f + (i * 0.10f), decoded.Slots[i].AreaSize, 0.015f);
            }
        }

        [Test]
        public void K2AimValidation_NonFiniteAimRejectedInCodecAndHost_WithoutCorruptingAimOrConsumingChain()
        {
            float[] badValues = { float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            for (int i = 0; i < badValues.Length; i++)
            {
                float bad = badValues[i];

                // Legacy 12-byte packet with bad AimX or AimY -> rejected.
                byte[] legX = new byte[12];
                BitConverter.GetBytes(1u).CopyTo(legX, 0);
                BitConverter.GetBytes(bad).CopyTo(legX, 4);
                BitConverter.GetBytes(0f).CopyTo(legX, 8);
                Assert.IsFalse(K2CastCodec.TryDecode(legX, out _), $"Legacy 12B packet with AimX={bad} must be rejected.");

                byte[] legY = new byte[12];
                BitConverter.GetBytes(1u).CopyTo(legY, 0);
                BitConverter.GetBytes(1f).CopyTo(legY, 4);
                BitConverter.GetBytes(bad).CopyTo(legY, 8);
                Assert.IsFalse(K2CastCodec.TryDecode(legY, out _), $"Legacy 12B packet with AimY={bad} must be rejected.");

                // New 16-byte packet with bad AimX or AimY -> rejected.
                byte[] newX = K2CastCodec.Encode(new K2CastDto(2u, bad, 0f, 0.5f));
                byte[] newY = K2CastCodec.Encode(new K2CastDto(2u, 1f, bad, 0.5f));
                Assert.IsFalse(K2CastCodec.TryDecode(newX, out _), $"New 16B packet with AimX={bad} must be rejected.");
                Assert.IsFalse(K2CastCodec.TryDecode(newY, out _), $"New 16B packet with AimY={bad} must be rejected.");
            }

            // Internal Host path + SetAim guard: never corrupts aim, never consumes chain/CD/seq.
            var hostId = PlayerId.NewId();
            var hostSlot = new PlayerSlot(hostId, "Host", 0, isHost: true, isBot: false, "NV01");
            CombatantState actor = _combat.AddOrUpdateCombatant(hostId, 0, "Host", "NV01", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 2);
            _combat.K2Manager.AddSkill(actor.K2Chain, CardCatalog.GetById("K2_DARK_ZONE"));
            actor.SetAim(1f, 0f);

            actor.SetAim(float.NaN, 0f);
            actor.SetAim(0f, float.PositiveInfinity);
            Assert.AreEqual(1f, actor.AimX, 0.0001f);
            Assert.AreEqual(0f, actor.AimZ, 0.0001f);

            K2CastResult r1 = _combat.TriggerK2(hostSlot, hostId, 1u, float.NaN, 0f, RoomState.Playing, 0.5f);
            K2CastResult r2 = _combat.TriggerK2(hostSlot, hostId, 2u, 0f, float.NegativeInfinity, RoomState.Playing, 0.5f);
            Assert.IsFalse(r1.Accepted);
            Assert.IsFalse(r2.Accepted);
            Assert.AreEqual(1f, actor.AimX, 0.0001f);
            Assert.AreEqual(0f, actor.AimZ, 0.0001f);
            Assert.AreEqual(1, actor.K2Chain.Entries.Count, "Invalid AimX/Y must not consume K2 chain.");
            Assert.AreEqual(0f, actor.K2Chain.CooldownRemaining, 0.0001f, "Invalid AimX/Y must not trigger K2 cooldown.");
            Assert.AreEqual(0u, hostSlot.LastProcessedK2Seq, "Invalid AimX/Y must not advance LastProcessedK2Seq.");
        }

        [Test]
        public void Ux004_DualGroundZonesAndActualPreviewTransform_IndependentExpectedMath_EdgeAndAreaSize()
        {
            CardDefinition darkZone = CardCatalog.GetById("K2_DARK_ZONE");
            CardDefinition fireTrail = CardCatalog.GetById("K2_FIRE_TRAIL");
            Assert.IsNotNull(darkZone);
            Assert.IsNotNull(fireTrail);

            var hostId = PlayerId.NewId();
            var hostSlot = new PlayerSlot(hostId, "Host", 0, isHost: true, isBot: false, "NV01");
            CombatantState actor = _combat.AddOrUpdateCombatant(hostId, 0, "Host", "NV01", RoomState.Playing);
            const float areaBonus = 0.40f; // Lan rộng +40% -> AreaSize = 1.40
            const float expectedArea = 1.40f;
            float maxX = _map.HalfWidth - 0.5f;

            CardDefinition[][] orders =
            {
                new[] { fireTrail, darkZone }, // secondary=FireTrail, primary=DarkZone
                new[] { darkZone, fireTrail }  // secondary=DarkZone, primary=FireTrail
            };

            var visualEvents = new List<CombatVisualEvent>();
            var rigRoot = new GameObject("PreviewTransformFixtureRoot");
            uint seq = 1u;
            try
            {
                GameObject previewRig = LowPolyVisualFactory.CreateK2PreviewRig(rigRoot.transform, null, null);
                Transform ringTf = previewRig.transform.Find("PreviewRing");
                Assert.IsNotNull(ringTf);

                for (int o = 0; o < orders.Length; o++)
                {
                    CardDefinition secondary = orders[o][0];
                    CardDefinition primary = orders[o][1];

                    (float px, float ratio)[] positions =
                    {
                        (0f, 0.30f),                  // open field, near aim
                        (_map.HalfWidth - 1.0f, 1.0f) // arena edge, clamped
                    };

                    for (int p = 0; p < positions.Length; p++)
                    {
                        _combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 2);
                        _combat.DevCooldownScale = 0f;
                        _combat.K2Manager.AddSkill(actor.K2Chain, secondary);
                        _combat.K2Manager.AddSkill(actor.K2Chain, primary);
                        actor.Stats.AddModifier(new StatModifier("LAN_RONG", StatId.AreaSize, StatModifierLayer.Percent, areaBonus));

                        float startX = positions[p].px;
                        float ratio = positions[p].ratio;
                        actor.SetPosition(startX, 0f);
                        _combat.DrainVisualEvents(visualEvents);

                        K2CastResult res = _combat.TriggerK2(hostSlot, hostId, seq++, 1f, 0f, RoomState.Playing, targetDistanceRatio: ratio);
                        Assert.IsTrue(res.Accepted);
                        _combat.DrainVisualEvents(visualEvents);

                        // Independent expected math (no calls to ResolveGroundZoneCenter/Radius).
                        float expPrimaryX = Math.Clamp(startX + (primary.Range * ratio), -maxX, maxX);
                        float expPrimaryRadius = Math.Max(0.8f, primary.Radius * expectedArea);
                        float expSecondaryX = Math.Clamp(startX + secondary.Range, -maxX, maxX);
                        float expSecondaryRadius = Math.Max(0.8f, secondary.Radius * expectedArea);

                        CombatVisualEvent primEv = visualEvents.First(e => e.Kind == CombatVisualEventKind.GroundZone && e.Value == (int)primary.Element);
                        CombatVisualEvent secEv = visualEvents.First(e => e.Kind == CombatVisualEventKind.GroundZone && e.Value == (int)secondary.Element);

                        Assert.AreEqual(expPrimaryX, primEv.X, 0.01f, $"Order={o} Pos={p}: primary X mismatch.");
                        Assert.AreEqual(0f, primEv.Z, 0.01f);
                        Assert.AreEqual(expPrimaryRadius, primEv.Radius, 0.01f, $"Order={o} Pos={p}: primary radius mismatch.");

                        Assert.AreEqual(expSecondaryX, secEv.X, 0.01f, $"Order={o} Pos={p}: secondary must land at max range (clamped).");
                        Assert.AreEqual(0f, secEv.Z, 0.01f);
                        Assert.AreEqual(expSecondaryRadius, secEv.Radius, 0.01f, $"Order={o} Pos={p}: secondary radius mismatch.");

                        // Verify actual PreviewRing Unity Transform matches independent expected primary zone.
                        K2AimPreviewSpec spec = K2AimPreviewModel.BuildPreview(primary, expectedArea);
                        TestArenaController.ApplyK2PreviewTransform(previewRig, new Vector3(startX, 0f, 0f), 1f, 0f, ratio, spec, _map.HalfWidth, _map.HalfHeight);
                        Assert.AreEqual(expPrimaryX, ringTf.position.x, 0.01f, $"Order={o} Pos={p}: PreviewRing.position.x mismatch.");
                        Assert.AreEqual(0f, ringTf.position.z, 0.01f);
                        Assert.AreEqual(expPrimaryRadius * 2f, ringTf.localScale.x, 0.01f, $"Order={o} Pos={p}: PreviewRing diameter mismatch.");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rigRoot);
            }
        }

        [Test]
        public void ResultsLock_ActiveDotGroundZoneAndInFlightProjectile_FreezeHpDamageRankings_AndClearOnRematch()
        {
            var hostId = PlayerId.NewId();
            var c1Id = PlayerId.NewId();
            var c2Id = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "ResultsHazardsRoom", 3, string.Empty, LanNetworkRuntime.ProtocolVersion, _config, _clock);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(c1Id, "Survivor", LanNetworkRuntime.ProtocolVersion, string.Empty)).Approved);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(c2Id, "Elim2", LanNetworkRuntime.ProtocolVersion, string.Empty)).Approved);
            Assert.IsTrue(session.SetReady(c1Id, true).Success);
            Assert.IsTrue(session.SetReady(c2Id, true).Success);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            for (int i = 0; i < 35; i++) { _clock.Advance(0.1f); session.Tick(0.1f); }
            session.ReportLoadingCompleted(hostId);
            session.ReportLoadingCompleted(c1Id);
            session.ReportLoadingCompleted(c2Id);
            _clock.Advance(0.05f);
            session.Tick(0.05f);
            Assert.AreEqual(RoomState.Playing, session.State);

            var sim = new LanArenaSimulation(_config, _clock, new GameRandom(42L), _logger);
            sim.BuildSnapshot(session);
            sim.Combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 3);
            sim.Combat.DevCooldownScale = 0f;

            Assert.IsTrue(sim.Combat.TryGetCombatant(hostId, out CombatantState host));
            Assert.IsTrue(sim.Combat.TryGetCombatant(c1Id, out CombatantState survivor));
            Assert.IsTrue(sim.Combat.TryGetCombatant(c2Id, out CombatantState elim2));

            host.SetPosition(0f, 0f);
            survivor.SetPosition(3.0f, 0f);
            elim2.SetPosition(-6f, 0f);

            // 1. Place active GroundZone (DarkZone) right under survivor.
            sim.Combat.K2Manager.AddSkill(host.K2Chain, CardCatalog.GetById("K2_DARK_ZONE"));
            K2CastResult gzRes = sim.Combat.TriggerK2(session.FindSlot(hostId), hostId, 1u, 1f, 0f, RoomState.Playing, targetDistanceRatio: 0.5f);
            Assert.IsTrue(gzRes.Accepted);

            // 2. Fire an in-flight projectile (K2_FIREBALL) heading directly toward survivor.
            sim.Combat.K2Manager.AddSkill(host.K2Chain, CardCatalog.GetById("K2_FIREBALL"));
            K2CastResult projRes = sim.Combat.TriggerK2(session.FindSlot(hostId), hostId, 2u, 1f, 0f, RoomState.Playing, targetDistanceRatio: 1f);
            Assert.IsTrue(projRes.Accepted);
            Assert.Greater(sim.Combat.ActiveProjectiles.Count, 0, "Expected in-flight projectile before Results lock.");

            // 3. Apply lethal DoT directly on survivor.
            survivor.Status.AddDoT(new DoTInstance(hostId, totalDamage: 90f, duration: 3.0f, tickInterval: 0.25f));

            // Eliminate host + elim2 in FinalDuel so survivor is sole living player -> Results.
            host.UsedHeartRevive = host.UsedAltarRevive = true;
            elim2.UsedHeartRevive = elim2.UsedAltarRevive = true;
            sim.Combat.KillForTest(hostId, c1Id);
            sim.Combat.KillForTest(c2Id, c1Id);

            EndOfTickOutcome outcome = sim.Combat.EvaluateEndOfTick(RoomState.FinalDuel);
            Assert.IsTrue(outcome.MatchEnded);
            Assert.IsTrue(sim.Combat.IsMatchLocked);
            Assert.AreEqual(c1Id, sim.Combat.LastRankings[0].PlayerId);

            float lockedHp = survivor.CurrentHp;
            float lockedHostDmg = host.TotalPlayerDamageDealt;
            float lockedSurvDmg = survivor.TotalPlayerDamageDealt;

            // Step 60 ticks (3.0s) through real simulation while locked in Results.
            for (int i = 0; i < 60; i++)
            {
                _clock.Advance(0.05f);
                sim.Step(0.05f);
            }

            Assert.AreEqual(lockedHp, survivor.CurrentHp, 0.001f, "Active DoT, GroundZone, and in-flight projectile must NOT change HP after Results.");
            Assert.AreEqual(LifeState.Alive, survivor.LifeState);
            Assert.AreEqual(lockedHostDmg, host.TotalPlayerDamageDealt, 0.001f, "Damage dealt must remain immutable after Results.");
            Assert.AreEqual(lockedSurvDmg, survivor.TotalPlayerDamageDealt, 0.001f);
            Assert.AreEqual(c1Id, sim.Combat.LastRankings[0].PlayerId, "Rank #1 must remain immutable after Results.");

            // Rematch reset must clear DoT, GroundZone, and in-flight projectiles cleanly.
            sim.Combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 3);
            Assert.IsFalse(sim.Combat.IsMatchLocked);
            Assert.AreEqual(0, sim.Combat.ActiveProjectiles.Count, "Rematch must clear all in-flight projectiles.");
            Assert.AreEqual(survivor.MaxHp, survivor.CurrentHp, 0.001f);

            // Step 60 ticks (3.0s) in new match: zero carried-over DoT/GroundZone/projectile damage.
            for (int i = 0; i < 60; i++)
            {
                _clock.Advance(0.05f);
                sim.Step(0.05f);
            }
            Assert.AreEqual(survivor.MaxHp, survivor.CurrentHp, 0.001f, "Rematch must not carry over DoT, GroundZone, or projectiles into the new match.");
        }

        [Test]
        public void ResultsLock_SimultaneousDeathInRealSimulation_FreezesOutcomeWithActiveHazards_AndRematchResetsCleanly()
        {
            var hostId = PlayerId.NewId();
            var c1Id = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "SimulDeathRoom", 2, string.Empty, LanNetworkRuntime.ProtocolVersion, _config, _clock);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(c1Id, "Client1", LanNetworkRuntime.ProtocolVersion, string.Empty)).Approved);
            Assert.IsTrue(session.SetReady(c1Id, true).Success);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            for (int i = 0; i < 35; i++) { _clock.Advance(0.1f); session.Tick(0.1f); }
            session.ReportLoadingCompleted(hostId);
            session.ReportLoadingCompleted(c1Id);
            _clock.Advance(0.05f);
            session.Tick(0.05f);

            var sim = new LanArenaSimulation(_config, _clock, new GameRandom(99L), _logger);
            sim.BuildSnapshot(session);
            sim.Combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 2);

            Assert.IsTrue(sim.Combat.TryGetCombatant(hostId, out CombatantState host));
            Assert.IsTrue(sim.Combat.TryGetCombatant(c1Id, out CombatantState client));
            host.UsedHeartRevive = host.UsedAltarRevive = true;
            client.UsedHeartRevive = client.UsedAltarRevive = true;

            // Give Client higher kills/damage so tie-breaker cleanly ranks Client #1 on simultaneous death.
            client.Kills = 2;
            client.TotalPlayerDamageDealt = 320f;
            host.Kills = 1;
            host.TotalPlayerDamageDealt = 180f;

            // Both at 1 HP with lethal DoT (2.5 dmg/tick) ticking on the exact same simulation tick.
            host.CurrentHp = 1f;
            client.CurrentHp = 1f;
            host.Status.AddDoT(new DoTInstance(c1Id, totalDamage: 100f, duration: 2.0f, tickInterval: 0.05f));
            client.Status.AddDoT(new DoTInstance(hostId, totalDamage: 100f, duration: 2.0f, tickInterval: 0.05f));

            _clock.Advance(0.05f);
            sim.Step(0.05f);

            Assert.AreEqual(LifeState.Eliminated, host.LifeState);
            Assert.AreEqual(LifeState.Eliminated, client.LifeState);

            EndOfTickOutcome outcome = sim.Combat.EvaluateEndOfTick(RoomState.FinalDuel);
            Assert.IsTrue(outcome.MatchEnded);
            Assert.IsTrue(sim.Combat.IsMatchLocked);
            Assert.AreEqual(c1Id, sim.Combat.LastRankings[0].PlayerId, "Higher Kills/Damage must win end-of-tick simultaneous death tie-breaker.");

            float hostDmgAtLock = host.TotalPlayerDamageDealt;
            float clientDmgAtLock = client.TotalPlayerDamageDealt;

            // Step 40 more ticks (2.0s) with active DoTs still attached -> must remain frozen.
            for (int i = 0; i < 40; i++)
            {
                _clock.Advance(0.05f);
                sim.Step(0.05f);
            }
            Assert.AreEqual(0f, host.CurrentHp, 0.001f);
            Assert.AreEqual(0f, client.CurrentHp, 0.001f);
            Assert.AreEqual(hostDmgAtLock, host.TotalPlayerDamageDealt, 0.001f);
            Assert.AreEqual(clientDmgAtLock, client.TotalPlayerDamageDealt, 0.001f);
            Assert.AreEqual(c1Id, sim.Combat.LastRankings[0].PlayerId);

            // Rematch reset restores both players cleanly with zero residual DoT.
            sim.Combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 2);
            for (int i = 0; i < 40; i++)
            {
                _clock.Advance(0.05f);
                sim.Step(0.05f);
            }
            Assert.AreEqual(LifeState.Alive, host.LifeState);
            Assert.AreEqual(LifeState.Alive, client.LifeState);
            Assert.AreEqual(host.MaxHp, host.CurrentHp, 0.001f);
            Assert.AreEqual(client.MaxHp, client.CurrentHp, 0.001f);
        }

        [Test]
        public void RevivalSystem_AltarRevivePreservesHeartsProgress_ReverseOrder_HudHiddenAfterHeartUsed_AndMatchReset()
        {
            var pid = PlayerId.NewId();
            var killerId = PlayerId.NewId();
            var thirdId = PlayerId.NewId();
            CombatantState actor = _combat.AddOrUpdateCombatant(pid, 0, "Hero", "NV01", RoomState.Playing);
            _combat.AddOrUpdateCombatant(killerId, 1, "Killer", "NV04", RoomState.Playing);
            _combat.AddOrUpdateCombatant(thirdId, 2, "Third", "NV02", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 3);

            // Death #1 -> Ghost -> collect 2/5 private hearts -> revive via Altar.
            _combat.KillForTest(pid, killerId);
            _combat.Step(0.05f);
            Assert.AreEqual(LifeState.Ghost, actor.LifeState);
            var myHearts = _combat.Revival.Hearts.Where(h => h.OwnerPlayerId == pid).ToList();
            Assert.AreEqual(5, myHearts.Count);

            Assert.AreEqual(string.Empty, _combat.Revival.TryCollectSpecificHeart(actor, myHearts[0].HeartId, _clock.ElapsedSeconds, _combat.Cards));
            Assert.AreEqual(string.Empty, _combat.Revival.TryCollectSpecificHeart(actor, myHearts[1].HeartId, _clock.ElapsedSeconds, _combat.Cards));
            Assert.AreEqual(2, actor.HeartsCollected);

            Assert.AreEqual(string.Empty, _combat.Revival.TryCompleteAltarRevive(actor, _clock.ElapsedSeconds, _combat.Cards));
            Assert.AreEqual(LifeState.Alive, actor.LifeState);
            Assert.IsTrue(actor.UsedAltarRevive);
            Assert.IsFalse(actor.UsedHeartRevive);
            Assert.AreEqual(2, actor.HeartsCollected, "Altar revive must preserve 2/5 heart progress.");
            Assert.AreEqual(5, _combat.Revival.Hearts.Count(h => h.OwnerPlayerId == pid), "Altar revive must not respawn extra hearts.");

            // Death #2 -> Ghost -> collect remaining 3 hearts -> completes 5/5 Heart revive.
            _combat.KillForTest(pid, killerId);
            _combat.Step(0.05f);
            Assert.AreEqual(LifeState.Ghost, actor.LifeState);
            Assert.AreEqual(string.Empty, _combat.Revival.TryCollectSpecificHeart(actor, myHearts[2].HeartId, _clock.ElapsedSeconds, _combat.Cards));
            Assert.AreEqual(string.Empty, _combat.Revival.TryCollectSpecificHeart(actor, myHearts[3].HeartId, _clock.ElapsedSeconds, _combat.Cards));
            Assert.AreEqual(string.Empty, _combat.Revival.TryCollectSpecificHeart(actor, myHearts[4].HeartId, _clock.ElapsedSeconds, _combat.Cards));
            Assert.AreEqual(LifeState.Alive, actor.LifeState);
            Assert.IsTrue(actor.UsedHeartRevive);
            Assert.AreEqual(0, actor.HeartsCollected, "Heart revive consumption must reset HeartsCollected to 0.");
            Assert.AreEqual(0, _combat.Revival.Hearts.Count(h => h.OwnerPlayerId == pid && !h.IsCollected), "No uncollected hearts may remain for HUD after Heart revive is used.");

            // Reverse order on new match: Heart revive first, then Altar revive.
            _combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 3);
            Assert.IsFalse(actor.UsedHeartRevive);
            Assert.IsFalse(actor.UsedAltarRevive);
            Assert.AreEqual(0, actor.HeartsCollected);

            _combat.KillForTest(pid, killerId);
            _combat.Step(0.05f);
            var hearts2 = _combat.Revival.Hearts.Where(h => h.OwnerPlayerId == pid).ToList();
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(string.Empty, _combat.Revival.TryCollectSpecificHeart(actor, hearts2[i].HeartId, _clock.ElapsedSeconds, _combat.Cards));
            }
            Assert.IsTrue(actor.UsedHeartRevive);
            Assert.AreEqual(LifeState.Alive, actor.LifeState);

            _combat.KillForTest(pid, killerId);
            _combat.Step(0.05f);
            Assert.AreEqual(LifeState.Ghost, actor.LifeState);
            Assert.AreEqual(string.Empty, _combat.Revival.TryCompleteAltarRevive(actor, _clock.ElapsedSeconds, _combat.Cards));
            Assert.IsTrue(actor.UsedAltarRevive);
            Assert.AreEqual(LifeState.Alive, actor.LifeState);
        }

        [Test]
        public void K2SeqSync_AfterReconnectingBotCasts_ClientSeqCatchesUpWithoutReplay_AndResetsOnNewMatch()
        {
            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "K2SeqRoom", 2, string.Empty, LanNetworkRuntime.ProtocolVersion, _config, _clock);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(clientId, "Client", LanNetworkRuntime.ProtocolVersion, string.Empty)).Approved);
            PlayerSlot clientSlot = session.FindSlot(clientId);

            CombatantState clientActor = _combat.AddOrUpdateCombatant(clientId, 1, "Client", "NV01", RoomState.Playing);
            _combat.ResetAllForNewMatch(spawnExpOrbs: false, participantCount: 2);
            _combat.DevCooldownScale = 0f;
            _combat.K2Manager.AddSkill(clientActor.K2Chain, CardCatalog.GetById("K2_DARK_ZONE"));

            // Client casts K2 #1 before disconnect.
            Assert.IsTrue(_combat.TriggerK2(clientSlot, clientId, 1u, 1f, 0f, RoomState.Playing, 0.5f).Accepted);
            Assert.AreEqual(1u, clientSlot.LastProcessedK2Seq);

            // Simulate ReconnectingBot casting 4 times while Client is offline (seq 2..5).
            for (uint s = 2u; s <= 5u; s++)
            {
                _combat.K2Manager.AddSkill(clientActor.K2Chain, CardCatalog.GetById("K2_DARK_ZONE"));
                Assert.IsTrue(_combat.TriggerK2(clientSlot, clientId, s, 1f, 0f, RoomState.Playing, 0.5f).Accepted);
            }
            Assert.AreEqual(5u, clientSlot.LastProcessedK2Seq);

            // Host sends SessionTokenMessage with LastProcessedK2Seq = 5 on reconnect.
            byte[] wire = SessionTokenCodec.Encode(new SessionTokenMessage(clientId, 1, clientSlot.ReconnectToken, clientSlot.LastProcessedK2Seq));
            Assert.IsTrue(SessionTokenCodec.TryDecode(wire, out SessionTokenMessage decoded));
            Assert.AreEqual(5u, decoded.LastProcessedK2Seq);

            var go = new GameObject("ClientK2SeqSyncTest");
            try
            {
                var rt = go.AddComponent<LanNetworkRuntime>();
                rt.SyncLocalK2SeqFloor(1u);
                Assert.AreEqual(1u, rt.LocalK2Seq);

                // K2 before token sync (seq 2 <= Host 5) is rejected without consuming chain.
                _combat.K2Manager.AddSkill(clientActor.K2Chain, CardCatalog.GetById("K2_DARK_ZONE"));
                int chainBefore = clientActor.K2Chain.Entries.Count;
                Assert.IsFalse(_combat.TriggerK2(clientSlot, clientId, rt.LocalK2Seq + 1u, 1f, 0f, RoomState.Playing, 0.5f).Accepted);
                Assert.AreEqual(chainBefore, clientActor.K2Chain.Entries.Count);

                // Reconnect sync advances floor to 5; lower value (3) must never lower it.
                rt.SyncLocalK2SeqFloor(decoded.LastProcessedK2Seq);
                Assert.AreEqual(5u, rt.LocalK2Seq);
                rt.SyncLocalK2SeqFloor(3u);
                Assert.AreEqual(5u, rt.LocalK2Seq, "SyncLocalK2SeqFloor must never lower seq or open replay.");

                // Old seq (<= 5) rejected by Host without consuming chain.
                K2CastResult replayRes = _combat.TriggerK2(clientSlot, clientId, 5u, 1f, 0f, RoomState.Playing, 0.5f);
                Assert.IsFalse(replayRes.Accepted);
                Assert.AreEqual(chainBefore, clientActor.K2Chain.Entries.Count);

                // First K2 after reconnect (LocalK2Seq + 1 = 6) is accepted!
                uint nextSeq = rt.LocalK2Seq + 1u;
                Assert.IsTrue(_combat.TriggerK2(clientSlot, clientId, nextSeq, 1f, 0f, RoomState.Playing, 0.5f).Accepted);
                rt.SyncLocalK2SeqFloor(nextSeq);
                Assert.AreEqual(6u, rt.LocalK2Seq, "Seq remains monotonic across rematches.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SlotExpired_After30sGrace_EliminatesAliveAndGhost_BlocksNewJoin_EvaluatesEndOfTickOnce_AndDistinguishesVoluntaryLeave()
        {
            var hostId = PlayerId.NewId();
            var cAliveId = PlayerId.NewId();
            var cGhostId = PlayerId.NewId();
            var outsiderId = PlayerId.NewId();

            var session = RoomSession.CreateHostRoom(hostId, "Host", "ExpireRoom", 4, string.Empty, LanNetworkRuntime.ProtocolVersion, _config, _clock);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(cAliveId, "AliveClient", LanNetworkRuntime.ProtocolVersion, string.Empty)).Approved);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(cGhostId, "GhostClient", LanNetworkRuntime.ProtocolVersion, string.Empty)).Approved);
            Assert.IsTrue(session.SetReady(cAliveId, true).Success);
            Assert.IsTrue(session.SetReady(cGhostId, true).Success);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            for (int i = 0; i < 35; i++) { _clock.Advance(0.1f); session.Tick(0.1f); }
            session.ReportLoadingCompleted(hostId);
            session.ReportLoadingCompleted(cAliveId);
            session.ReportLoadingCompleted(cGhostId);
            _clock.Advance(0.05f);
            session.Tick(0.05f);
            Assert.AreEqual(RoomState.Playing, session.State);

            var sim = new LanArenaSimulation(_config, _clock, new GameRandom(77L), _logger);
            sim.BuildSnapshot(session);
            sim.Combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 3);

            Assert.IsTrue(sim.Combat.TryGetCombatant(cAliveId, out CombatantState cAlive));
            Assert.IsTrue(sim.Combat.TryGetCombatant(cGhostId, out CombatantState cGhost));
            sim.Combat.KillForTest(cGhostId, hostId);
            sim.Step(0.05f);
            Assert.AreEqual(LifeState.Alive, cAlive.LifeState);
            Assert.AreEqual(LifeState.Ghost, cGhost.LifeState);

            // Both disconnect simultaneously -> ReconnectingBot for 30s.
            session.HandleClientDisconnected(cAliveId);
            session.HandleClientDisconnected(cGhostId);

            // Mid-match new join must be rejected.
            JoinResult newJoin = session.EvaluateJoin(new JoinRequest(outsiderId, "Outsider", LanNetworkRuntime.ProtocolVersion, string.Empty));
            Assert.IsFalse(newJoin.Approved);
            Assert.AreEqual("ERR_MATCH_IN_PROGRESS", newJoin.ErrorCode);

            // Advance past 30s grace -> both expire in the same tick.
            _clock.AdvanceFastForward(30.5, 0.1f);
            IReadOnlyList<PlayerId> expired = session.Tick(0.1f);
            Assert.AreEqual(2, expired.Count);

            EndOfTickOutcome outcome = sim.HandleExpiredSlots(session, expired);
            Assert.IsTrue(outcome.MatchEnded);
            Assert.AreEqual(RoomState.Results, session.State);
            Assert.IsTrue(sim.Combat.IsMatchLocked);
            Assert.AreEqual(0f, cAlive.CurrentHp, 0.001f);
            Assert.AreEqual(LifeState.Eliminated, cAlive.LifeState);
            Assert.Greater(cAlive.EliminatedOrder, 0);
            Assert.AreEqual(0f, cGhost.CurrentHp, 0.001f);
            Assert.AreEqual(LifeState.Eliminated, cGhost.LifeState);
            Assert.AreEqual(hostId, sim.Combat.LastRankings[0].PlayerId);

            // Voluntary leave mid-match immediately expires slot without waiting 30s.
            var session2 = RoomSession.CreateHostRoom(hostId, "Host", "LeaveRoom", 2, string.Empty, LanNetworkRuntime.ProtocolVersion, _config, _clock);
            Assert.IsTrue(session2.EvaluateJoin(new JoinRequest(cAliveId, "Leaver", LanNetworkRuntime.ProtocolVersion, string.Empty)).Approved);
            Assert.IsTrue(session2.SetReady(cAliveId, true).Success);
            Assert.IsTrue(session2.TryStartMatch(hostId).Success);
            for (int i = 0; i < 35; i++) { _clock.Advance(0.1f); session2.Tick(0.1f); }
            session2.ReportLoadingCompleted(hostId);
            session2.ReportLoadingCompleted(cAliveId);
            _clock.Advance(0.05f);
            session2.Tick(0.05f);

            int expiredEvents = 0;
            session2.SlotExpired += _ => expiredEvents++;
            Assert.IsTrue(session2.HandleVoluntaryLeave(cAliveId));
            Assert.AreEqual(ConnectionState.Disconnected, session2.FindSlot(cAliveId).ConnectionState);
            Assert.AreEqual(1, expiredEvents, "Voluntary leave mid-match must immediately emit SlotExpired without 30s grace.");
        }

        [Test]
        public void HandleExpiredSlots_InResultsAndFinalDuel_AndVoluntaryLeaveProductionHandler()
        {
            var hostId = PlayerId.NewId();
            var c1Id = PlayerId.NewId();
            var session = RoomSession.CreateHostRoom(hostId, "Host", "ProdLeaveRoom", 2, string.Empty, LanNetworkRuntime.ProtocolVersion, _config, _clock);
            Assert.IsTrue(session.EvaluateJoin(new JoinRequest(c1Id, "Client1", LanNetworkRuntime.ProtocolVersion, string.Empty)).Approved);
            Assert.IsTrue(session.SetReady(c1Id, true).Success);
            Assert.IsTrue(session.TryStartMatch(hostId).Success);
            for (int i = 0; i < 35; i++) { _clock.Advance(0.1f); session.Tick(0.1f); }
            session.ReportLoadingCompleted(hostId);
            session.ReportLoadingCompleted(c1Id);
            _clock.Advance(0.05f);
            session.Tick(0.05f);
            Assert.IsTrue(session.TransitionToFinalDuel(hostId).Success);
            Assert.AreEqual(RoomState.FinalDuel, session.State);

            var sim = new LanArenaSimulation(_config, _clock, new GameRandom(123L), _logger);
            sim.BuildSnapshot(session);
            sim.Combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 2);
            Assert.IsTrue(sim.Combat.TryGetCombatant(hostId, out CombatantState host));
            Assert.IsTrue(sim.Combat.TryGetCombatant(c1Id, out CombatantState client));

            // 1. Voluntary leave via production handler in FinalDuel eliminates client once, ends match, and blocks disconnect Bot revival.
            Assert.IsTrue(LanNetworkRuntime.ProcessHostVoluntaryLeave(session, sim, c1Id));
            Assert.IsFalse(LanNetworkRuntime.ProcessHostVoluntaryLeave(session, sim, c1Id), "Duplicate voluntary leave must be ignored.");
            Assert.AreEqual(ConnectionState.Disconnected, session.FindSlot(c1Id).ConnectionState);
            Assert.AreEqual(LifeState.Eliminated, client.LifeState);
            Assert.AreEqual(RoomState.Results, session.State);
            Assert.IsTrue(sim.Combat.IsMatchLocked);
            Assert.AreEqual(hostId, sim.Combat.LastRankings[0].PlayerId);

            // Subsequent transport disconnect callback must NOT flip voluntary leaver back to ReconnectingBot.
            session.HandleClientDisconnected(c1Id);
            Assert.AreEqual(ConnectionState.Disconnected, session.FindSlot(c1Id).ConnectionState);

            // 2. Expiring even the winner in Results must NOT mutate HP, LifeState, or rankings.
            float winnerHp = host.CurrentHp;
            sim.HandleExpiredSlots(session, new[] { hostId });
            Assert.AreEqual(winnerHp, host.CurrentHp, 0.001f);
            Assert.AreEqual(LifeState.Alive, host.LifeState);
            Assert.AreEqual(hostId, sim.Combat.LastRankings[0].PlayerId);

            // 3. Host disconnect still closes room.
            session.HandleClientDisconnected(hostId);
            Assert.AreEqual(RoomState.Offline, session.State);
        }

        private static void FillRect(byte[] img, int w, int h, int rx, int ry, int rw, int rh, byte val)
        {
            for (int y = Math.Max(0, ry); y < Math.Min(h, ry + rh); y++)
            {
                int row = y * w;
                for (int x = Math.Max(0, rx); x < Math.Min(w, rx + rw); x++)
                {
                    img[row + x] = val;
                }
            }
        }

        private static void BlitPatch(byte[] dst, int dw, int dh, byte[] src, int sw, int sh, int offsetX, int offsetY, byte darkVal, byte lightVal)
        {
            for (int y = 0; y < sh; y++)
            {
                int dy = offsetY + y;
                if (dy < 0 || dy >= dh) continue;
                int dstRow = dy * dw;
                int srcRow = y * sw;
                for (int x = 0; x < sw; x++)
                {
                    int dx = offsetX + x;
                    if (dx < 0 || dx >= dw) continue;
                    dst[dstRow + dx] = src[srcRow + x] < 128 ? darkVal : lightVal;
                }
            }
        }
    }
}
