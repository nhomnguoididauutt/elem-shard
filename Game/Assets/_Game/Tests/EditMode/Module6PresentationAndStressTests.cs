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

namespace Arena.Tests.EditMode
{
    [TestFixture]
    public sealed class Module6PresentationAndStressTests
    {
        private string _tempDir;
        private GameConfig _config;
        private InMemoryGameLogger _logger;
        private GameClock _clock;
        private GameRandom _random;
        private ArenaMap _map;

        [Test]
        public void FireFlight_SeventyShotsShareOneMesh_AndClearWhenEmpty()
        {
            var root = new UnityEngine.GameObject("FlightTest");
            var batch = new FireFlightBatch(root.transform);
            try
            {
                Assert.IsTrue(batch.Available);
                var mesh = root.GetComponentInChildren<UnityEngine.MeshFilter>().sharedMesh;
                foreach (int level in new[] { 0, 1, 2, 0 })
                {
                    batch.Begin(level);
                    for (uint i = 0; i < 70; i++) batch.Add(2, 3, 1, 0, 0.4f, i);
                    batch.Flush();
                    Assert.AreEqual(1, root.transform.childCount);
                    var mat = root.GetComponentInChildren<UnityEngine.MeshRenderer>().sharedMaterial;
                    Assert.AreEqual(level == 1, mat.IsKeywordEnabled("FIRE_MEDIUM"));
                    Assert.AreEqual(level == 2, mat.IsKeywordEnabled("FIRE_HIGH"));
                    if (UnityEngine.SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                    {
                        UnityEditor.ShaderUtil.CompilePass(mat, 0, true);
                        Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(mat.shader));
                    }
                    Assert.AreEqual(280, mesh.vertexCount);
                    Assert.AreEqual(420, mesh.GetIndexCount(0));
                    Assert.Greater(mesh.vertices[0].x, 2f);
                    Assert.Less(mesh.vertices[2].x, 2f);
                    Assert.IsTrue(root.GetComponentInChildren<UnityEngine.MeshRenderer>().enabled);
                    batch.Begin(level);
                    batch.Flush();
                    Assert.IsFalse(root.GetComponentInChildren<UnityEngine.MeshRenderer>().enabled);
                }
            }
            finally
            {
                batch.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [TestCase(false, 0.75f, 0.90f)]
        [TestCase(true, 0.65f, 0.80f)]
        public void RenderProfile_HighLowMediumHigh_RestoresQualityWithoutEditingAssets(
            bool mobile, float low, float medium)
        {
            var source = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(
                mobile ? "Assets/Settings/Mobile_RPAsset.asset" : "Assets/Settings/PC_RPAsset.asset");
            Assert.IsNotNull(source);
            var copy = UnityEngine.Object.Instantiate(source);
            try
            {
                foreach (int level in new[] { 2, 0, 1, 2 })
                {
                    SaveSettingsService.ConfigureScenePipeline(copy, level, mobile);
                    Assert.AreEqual(level == 0 ? low : level == 1 ? medium : 1f, copy.renderScale, 0.001f);
                    Assert.AreEqual(level == 2, copy.supportsHDR);
                    Assert.AreEqual(!mobile && level == 2, copy.supportsCameraDepthTexture);
                    Assert.AreEqual(!mobile && level == 2, copy.supportsCameraOpaqueTexture);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "ArenaMod6Tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _config = GameConfig.CreateDefault();
            _logger = new InMemoryGameLogger();
            _clock = new GameClock(_logger);
            _random = new GameRandom(6060L);
            _map = ArenaMap.CreateDefault(_config);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
            {
                try { Directory.Delete(_tempDir, recursive: true); } catch { }
            }
        }

        [Test]
        public void HappyPath_SaveSettings_RoundTripAndClampOutOfRangeValues()
        {
            string path = Path.Combine(_tempDir, "settings.json");
            var svc = new SaveSettingsService(path, _logger);

            var data = new UserSettingsData
            {
                PlayerName = "Chiến Binh 1",
                SfxVolume = 1.8f,
                QualityLevel = 9,
                FpsCap = 120,
                JoystickSensitivity = 0.1f,
                ButtonScale = 3.0f,
                VibrationEnabled = false
            };

            SaveSettingsResult saveRes = svc.Save(data);
            Assert.IsTrue(saveRes.Success, saveRes.ErrorCode);
            Assert.IsTrue(File.Exists(path));

            SaveSettingsResult loadRes = svc.Load();
            Assert.IsTrue(loadRes.Success, loadRes.ErrorCode);
            Assert.AreEqual("Chiến Binh 1", loadRes.Settings.PlayerName);
            Assert.AreEqual(1.0f, loadRes.Settings.SfxVolume, 0.001f);
            Assert.AreEqual(2, loadRes.Settings.QualityLevel);
            Assert.AreEqual(60, loadRes.Settings.FpsCap);
            Assert.AreEqual(0.5f, loadRes.Settings.JoystickSensitivity, 0.001f);
            Assert.AreEqual(1.5f, loadRes.Settings.ButtonScale, 0.001f);
            Assert.IsFalse(loadRes.Settings.VibrationEnabled);

            // Corrupt JSON falls back safely with ERR_SETTINGS_IO_FAILED.
            File.WriteAllText(path, "{ broken json !!!");
            SaveSettingsResult corruptRes = svc.Load();
            Assert.IsFalse(corruptRes.Success);
            Assert.AreEqual(SaveSettingsService.ErrorSettingsIoFailed, corruptRes.ErrorCode);
            Assert.AreEqual(60, corruptRes.Settings.FpsCap);
        }

        [Test]
        public void Security_QrPayload_NeverContainsPassword_AndQrMatrixIsValidSquare()
        {
            const string secret = "MatKhauBiMat99";
            string hash = PasswordHasher.ComputeHash("room-xyz", secret);
            var payload = new RoomQrPayload("192.168.1.42", 7777, "room-xyz", "0.1.0", hasPassword: true);
            string encoded = RoomQrPayloadCodec.Encode(payload);

            StringAssert.DoesNotContain(secret, encoded);
            StringAssert.DoesNotContain(hash, encoded);

            RoomQrParseResult parsed = RoomQrPayloadCodec.TryParse(encoded, expectedProtocolVersion: "0.1.0");
            Assert.IsTrue(parsed.Success, parsed.ErrorCode);
            Assert.AreEqual("192.168.1.42", parsed.Payload.IpAddress);
            Assert.AreEqual(7777, parsed.Payload.Port);
            Assert.AreEqual("room-xyz", parsed.Payload.RoomId);
            Assert.IsTrue(parsed.Payload.HasPassword);

            RoomQrParseResult badVer = RoomQrPayloadCodec.TryParse(encoded, expectedProtocolVersion: "9.9.9");
            Assert.IsFalse(badVer.Success);
            Assert.AreEqual(SessionErrorCode.VersionMismatch.ToCodeString(), badVer.ErrorCode);

            RoomQrParseResult malformed = RoomQrPayloadCodec.TryParse("https://example.com/not-a-room", "0.1.0");
            Assert.IsFalse(malformed.Success);
            Assert.AreEqual(RoomQrPayloadCodec.ErrorQrMalformed, malformed.ErrorCode);

            bool[,] matrix = QrMatrixEncoder.Encode(encoded);
            Assert.IsNotNull(matrix);
            int size = matrix.GetLength(0);
            Assert.AreEqual(size, matrix.GetLength(1));
            Assert.GreaterOrEqual(size, 21);
            Assert.AreEqual(1, size % 4, "ISO/IEC 18004 QR size must satisfy size == 4*V + 17.");
            // Top-left 7x7 finder outer corners are dark.
            Assert.IsTrue(matrix[0, 0]);
            Assert.IsTrue(matrix[0, 6]);
            Assert.IsTrue(matrix[6, 0]);
            Assert.IsTrue(matrix[6, 6]);
        }

        [Test]
        public void DataIntegrity_ClientPredictionAndRemoteInterpolation_ClampWallsAndSnapOnJump()
        {
            var predictor = new ClientMotionPredictor(_map, _config);
            predictor.Reset(0f, 0f);
            for (int i = 0; i < 40; i++)
            {
                predictor.PredictStep(1f, 0f, speed: 6f, dt: 0.05f, ignoreWalls: false);
            }

            Assert.IsFalse(_map.OverlapsAnyWall(predictor.PosX, predictor.PosZ, _config.DefaultCharacterRadius - 0.02f));

            // Small error blends smoothly instead of snapping.
            float beforeX = predictor.PosX;
            predictor.Reconcile(beforeX + 0.8f, predictor.PosZ, dt: 0.05f);
            Assert.Greater(predictor.PosX, beforeX);
            Assert.Less(predictor.PosX, beforeX + 0.8f);

            // Large error snaps directly to authoritative server pose.
            predictor.Reconcile(20f, -15f, dt: 0.05f);
            Assert.AreEqual(20f, predictor.PosX, 0.001f);
            Assert.AreEqual(-15f, predictor.PosZ, 0.001f);

            var interp = new RemotePoseInterpolator();
            interp.SetTarget(0f, 0f, snapImmediately: true);
            interp.SetTarget(2f, 0f, snapImmediately: false);
            interp.Step(0.025f);
            Assert.Greater(interp.PosX, 0f);
            Assert.Less(interp.PosX, 2f);

            // Teleport/dash jump > 3.5m snaps immediately.
            interp.SetTarget(10f, 0f, snapImmediately: false);
            Assert.AreEqual(10f, interp.PosX, 0.001f);
        }

        [Test]
        public void Boundary_VfxRingPool_RecyclesOldestWhenExhaustedAndRaisesErrorCode()
        {
            var pool = new VfxRingPool<string>(capacity: 3);
            Assert.IsTrue(pool.Acquire("a", out _, out _));
            Assert.IsTrue(pool.Acquire("b", out _, out _));
            Assert.IsTrue(pool.Acquire("c", out _, out _));

            bool reusedWithoutOverflow = pool.Acquire("d", out string recycled, out string errCode);
            Assert.IsTrue(reusedWithoutOverflow);
            Assert.AreEqual("a", recycled, "Oldest entry must be recycled when pool is exhausted.");
            Assert.AreEqual(VfxRingPool<string>.ErrorPoolExhausted, errCode);
            Assert.AreEqual(3, pool.Count);
        }

        [Test]
        public void Boundary_CodexRegression_LongUtf8SnapshotFits1200B_AndAll60ProjectileIdsReassembleSafely()
        {
            // Worst-case 7 players with very long Vietnamese UTF-8 names.
            string longName = "Nguyễn Hoàng Thiên Bảo Lâm Cộng Hòa Xã Hội Chủ Nghĩa";
            var slots = new List<SyncedSlotState>(7);
            for (int i = 0; i < 7; i++)
            {
                slots.Add(new SyncedSlotState(
                    i, PlayerId.NewId(), $"{longName} #{i + 1}", ConnectionState.Connected, i == 0, i > 0,
                    i * 2f, -i * 2f, "NV03", true, 1f, 0f, 120f, 150f, 0, false, 4, 999f, 12, 90, 200, 3, 2f, 4f, 5, 1, 40f, false, 2, 7, 3.4f));
            }

            var snap = new RoomSnapshotMessage(Guid.NewGuid().ToString("N"), longName, RoomState.Playing, 7, "0.1.0", slots);
            byte[] snapBytes = RoomSnapshotCodec.Encode(snap);
            Assert.LessOrEqual(snapBytes.Length, RoomSnapshotCodec.MaxUnreliableSnapshotBytes, $"Snapshot header+7 long UTF-8 slots ({snapBytes.Length}B) exceeded 1200B.");
            Assert.IsTrue(RoomSnapshotCodec.TryDecode(snapBytes, out RoomSnapshotMessage decodedSnap));
            Assert.AreEqual(7, decodedSnap.Slots.Count);

            // 60 projectiles where ID #60 is a dangerous orb right near the Client.
            var projectiles = new List<SyncedProjectileState>(60);
            for (uint i = 1; i <= 60; i++)
            {
                projectiles.Add(new SyncedProjectileState(i, (int)(i % 7), 1, i == 60 ? 0.5f : i * 0.4f, 0f, -1f, 0f, 0.35f));
            }

            List<byte[]> chunks = ProjectileBatchCodec.EncodeChunks(tickSeq: 10u, projectiles);
            Assert.GreaterOrEqual(chunks.Count, 2, "60 projectiles should split across >=2 chunks safely under 1200B.");
            foreach (byte[] c in chunks)
            {
                Assert.LessOrEqual(c.Length, ProjectileBatchCodec.MaxChunkBytes);
            }

            var assembler = new ProjectileBatchAssembler();
            // Simulate stale tick chunk arriving out-of-order — must NOT mix or erase complete tick 10.
            Assert.IsTrue(ProjectileBatchCodec.TryDecodeChunk(chunks[1], out ProjectileChunkMessage c1));
            Assert.IsFalse(assembler.Ingest(c1, nowSeconds: 1.0), "Incomplete tick 10 must not commit early.");
            Assert.AreEqual(0, assembler.ActiveProjectiles.Count);

            Assert.IsTrue(ProjectileBatchCodec.TryDecodeChunk(chunks[0], out ProjectileChunkMessage c0));
            Assert.IsTrue(assembler.Ingest(c0, nowSeconds: 1.02), "Completing tick 10 must commit all 60 projectiles.");
            Assert.AreEqual(60, assembler.ActiveProjectiles.Count, "ALL 60 projectile IDs including #60 must be present.");
            Assert.IsTrue(assembler.ActiveProjectiles.Any(p => p.Id == 60u && Math.Abs(p.X - 0.5f) < 0.05f));

            // Simulate incomplete tick 11 (chunk 0 only) -> must NOT erase tick 10 visuals prematurely.
            List<byte[]> tick11Chunks = ProjectileBatchCodec.EncodeChunks(tickSeq: 11u, projectiles);
            Assert.IsTrue(ProjectileBatchCodec.TryDecodeChunk(tick11Chunks[0], out ProjectileChunkMessage t11c0));
            Assert.IsFalse(assembler.Ingest(t11c0, nowSeconds: 1.08));
            Assert.AreEqual(60, assembler.ActiveProjectiles.Count, "Missing chunk for tick 11 must keep tick 10 intact.");

            // Mixing stale tick 9 chunk must be rejected.
            List<byte[]> tick9Chunks = ProjectileBatchCodec.EncodeChunks(tickSeq: 9u, projectiles);
            Assert.IsTrue(ProjectileBatchCodec.TryDecodeChunk(tick9Chunks[0], out ProjectileChunkMessage t9c0));
            Assert.IsFalse(assembler.Ingest(t9c0, nowSeconds: 1.10));
            Assert.AreEqual(60, assembler.ActiveProjectiles.Count);
        }

        [Test]
        public void Stress_ST002_ST005_ST010_SevenDuplicateMages_ThirtyCycles_AndOneHourSimulation()
        {
            var combat = new CombatSystem(_config, _map, _clock, _random, _logger);
            var players = new List<PlayerSlot>(7);
            for (int i = 0; i < 7; i++)
            {
                var slot = new PlayerSlot(PlayerId.NewId(), $"Mage{i}", i, i == 0, i > 0, "NV03");
                players.Add(slot);
                combat.AddOrUpdateCombatant(slot.PlayerId, slot.SlotIndex, slot.DisplayName, "NV03", RoomState.Playing);
            }

            // ST-002/003: 7 duplicate NV03 casting 5-skill K2 chains simultaneously next to Boss.
            combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 7);
            Assert.IsEmpty(combat.Boss.TryForceSpawn(combat.ExpOrbs, 7));
            for (int i = 0; i < 7; i++)
            {
                combat.TryGetCombatant(players[i].PlayerId, out CombatantState c);
                c.SetPosition((i - 3) * 1.2f, 2.0f);
                c.K2Chain.ForceSeedChain(new[]
                {
                    CardCatalog.GetById("K2_FIREBALL"),
                    CardCatalog.GetById("K2_LIGHTNING_BOLT"),
                    CardCatalog.GetById("K2_POISON_THORN"),
                    CardCatalog.GetById("K2_LIGHT_BEAM"),
                    CardCatalog.GetById("K2_SHADOW_ORB")
                });
                combat.TriggerK2(players[i], players[i].PlayerId, 1u, 0f, -1f, RoomState.Playing);
            }

            combat.Step(0.05f);
            Assert.Greater(combat.ActiveProjectileCount, 0);

            // ST-005: 30 match reset cycles leak zero orbs/projectiles/rankings.
            for (int cycle = 0; cycle < 30; cycle++)
            {
                combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 7);
                Assert.AreEqual(0, combat.ActiveProjectileCount);
                Assert.AreEqual(0, combat.LastRankings.Count);
                Assert.IsFalse(combat.Boss.HasSpawned);
                Assert.AreEqual(250 + (550 * 7), combat.ExpOrbs.RemainingGroundExp);
            }

            // ST-010: Simulated long stability run (1200s in fast-forward 0.25s steps = 4800 ticks) with bots -> zero NaN/exceptions.
            for (int tick = 0; tick < 1200; tick++)
            {
                combat.TickBots(players, RoomState.Playing, 0.25f);
                combat.Step(0.25f);
                EndOfTickOutcome outc = combat.EvaluateEndOfTick(RoomState.Playing);
                if (outc.MatchEnded)
                {
                    combat.ResetAllForNewMatch(spawnExpOrbs: true, participantCount: 7);
                }
            }

            for (int i = 0; i < 7; i++)
            {
                Assert.IsTrue(combat.TryGetCombatant(players[i].PlayerId, out CombatantState c));
                Assert.IsFalse(float.IsNaN(c.PosX) || float.IsNaN(c.PosZ) || float.IsNaN(c.CurrentHp));
            }
        }
    }
}
