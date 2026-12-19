using System.Collections;
using System.Linq;
using Arena.Core;
using Arena.Developer;
using Arena.Gameplay;
using Arena.Networking;
using Arena.Networking.Unity;
using Arena.Session;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace Arena.Tests.PlayMode
{
    [TestFixture]
    public sealed class LanRuntimeIntegrationTests
    {
        private GameObject _hostGo;
        private GameObject _clientGo;
        private GameObject _rogueGo;
        private LanNetworkRuntime _host;
        private LanNetworkRuntime _client;
        private LanNetworkRuntime _rogue;

        [TearDown]
        public void TearDown()
        {
            CleanupRuntime(ref _rogue, ref _rogueGo);
            CleanupRuntime(ref _client, ref _clientGo);
            CleanupRuntime(ref _host, ref _hostGo);
        }

        [UnityTest]
        public IEnumerator HostAndClient_RealUdpConnection_SyncRoomAndMovement()
        {
            const ushort port = 17771;
            _host = CreateRuntime("HostRuntime", out _hostGo);
            _client = CreateRuntime("ClientRuntime", out _clientGo);

            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();

            Assert.IsTrue(_host.StartHost(hostId, "Host", "IntRoom", 4, string.Empty, port, enableBroadcast: false));
            Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
            Assert.IsTrue(_client.StartClient(clientId, "ClientA", ep));

            float elapsed = 0f;
            while (elapsed < 5f && (!_client.IsConnected || string.IsNullOrEmpty(_client.SavedReconnectToken) || !_client.HasSnapshot || _client.LatestSnapshot.Slots.Count < 2))
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(_client.IsConnected, "Client failed to connect to host over UDP.");
            Assert.IsNotEmpty(_client.SavedReconnectToken, "Client did not receive reconnect session token.");
            Assert.AreEqual(2, _host.HostSession.Slots.Count);
            Assert.AreEqual(2, _client.LatestSnapshot.Slots.Count);

            _host.Simulation.TryGetPosition(clientId, out float startX, out float startZ);
            _client.SetMoveInput(1f, 0f);

            elapsed = 0f;
            float movedX = startX;
            while (elapsed < 2.5f && movedX <= startX + 0.5f)
            {
                _host.Simulation.TryGetPosition(clientId, out movedX, out _);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.Greater(movedX, startX + 0.5f, "Host did not receive client movement over UDP.");
            Assert.AreEqual(2, _host.Simulation.ActiveAvatarCount);
        }

        [UnityTest]
        public IEnumerator DuplicateConnectedPlayer_IsRejected_NoDuplicateAvatar()
        {
            const ushort port = 17772;
            _host = CreateRuntime("HostDup", out _hostGo);
            _client = CreateRuntime("ClientDupA", out _clientGo);
            _rogue = CreateRuntime("ClientDupB", out _rogueGo);

            var hostId = PlayerId.NewId();
            var sharedId = PlayerId.NewId();

            Assert.IsTrue(_host.StartHost(hostId, "Host", "DupRoom", 4, string.Empty, port, enableBroadcast: false));
            Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
            Assert.IsTrue(_client.StartClient(sharedId, "RealClient", ep));

            yield return WaitUntilConnected(_client, 5f);
            Assert.IsTrue(_client.IsConnected);

            Assert.IsTrue(_rogue.StartClient(sharedId, "CloneClient", ep, reconnectToken: _client.SavedReconnectToken));
            yield return new WaitForSecondsRealtime(1.0f);

            Assert.IsFalse(_rogue.IsConnected, "Duplicate connected client must be rejected.");
            Assert.AreEqual(2, _host.HostSession.Slots.Count);
            Assert.AreEqual(2, _host.Simulation.ActiveAvatarCount);
        }

        [UnityTest]
        public IEnumerator ClientDisconnectAndReconnect_RestoresExactSlot_WithoutDuplicateAvatar()
        {
            const ushort port = 17773;
            _host = CreateRuntime("HostRec", out _hostGo);
            _client = CreateRuntime("ClientRec", out _clientGo);
            _rogue = CreateRuntime("ClientRogue", out _rogueGo);

            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();

            Assert.IsTrue(_host.StartHost(hostId, "Host", "RecRoom", 4, string.Empty, port, enableBroadcast: false));
            Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
            Assert.IsTrue(_client.StartClient(clientId, "PlayerRec", ep));

            yield return WaitUntilConnected(_client, 5f);
            Assert.IsNotEmpty(_client.SavedReconnectToken);
            int originalSlot = _client.LocalSlotIndex;
            string validToken = _client.SavedReconnectToken;

            Assert.IsTrue(_host.HostSession.SetReady(clientId, true).Success);
            Assert.IsTrue(_host.HostSession.TryStartMatch(hostId).Success);
            for (int i = 0; i < 35; i++)
            {
                _host.HostSession.Tick(0.1f);
            }
            _host.HostSession.ReportLoadingCompleted(hostId);
            _host.HostSession.ReportLoadingCompleted(clientId);
            _host.HostSession.Tick(0.05f);
            Assert.AreEqual(RoomState.Playing, _host.HostSession.State);

            _client.StopSession();
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.AreEqual(ConnectionState.ReconnectingBot, _host.HostSession.FindSlot(clientId).ConnectionState);

            Assert.IsTrue(_rogue.StartClient(clientId, "FakeClient", ep, reconnectToken: "invalid-token"));
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.IsFalse(_rogue.IsConnected, "Reconnect with invalid token must fail.");
            Assert.AreEqual(ConnectionState.ReconnectingBot, _host.HostSession.FindSlot(clientId).ConnectionState);
            CleanupRuntime(ref _rogue, ref _rogueGo);

            _client = CreateRuntime("ClientRec2", out _clientGo);
            Assert.IsTrue(_client.StartClient(clientId, "PlayerRec", ep, reconnectToken: validToken));
            yield return WaitUntilConnected(_client, 5f);

            Assert.IsTrue(_client.IsConnected);
            Assert.AreEqual(originalSlot, _client.LocalSlotIndex);
            Assert.AreEqual(ConnectionState.Connected, _host.HostSession.FindSlot(clientId).ConnectionState);
            Assert.AreEqual(2, _host.HostSession.Slots.Count);
            Assert.AreEqual(2, _host.Simulation.ActiveAvatarCount);
        }

        [UnityTest]
        public IEnumerator HostOpenCloseThirtyCycles_RealNgoAndDiscovery_NoLeak()
        {
            const ushort basePort = 17800;
            _host = CreateRuntime("HostCycle", out _hostGo);

            for (int i = 0; i < 30; i++)
            {
                var hostId = PlayerId.NewId();
                ushort port = (ushort)(basePort + (i % 5));
                Assert.IsTrue(_host.StartHost(hostId, "Host", $"Cycle{i}", 7, string.Empty, port, broadcastPort: 0, enableBroadcast: true), $"Failed StartHost at cycle {i}");
                yield return null;
                _host.StopSession();
                yield return null;
            }

            Assert.IsFalse(_host.IsHostRunning);
            Assert.AreEqual(LanRuntimeRole.None, _host.Role);
        }

        [UnityTest]
        public IEnumerator ClientConnectToUnreachablePort_TimesOutCleanly_WithoutHanging()
        {
            const ushort unreachablePort = 17999;
            _client = CreateRuntime("ClientTimeout", out _clientGo);
            _client.ConnectTimeoutSeconds = 1.2f;

            Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", unreachablePort, out LanConnectionEndpoint ep));
            Assert.IsTrue(_client.StartClient(PlayerId.NewId(), "TimeoutTester", ep));

            float elapsed = 0f;
            while (elapsed < 3.0f && _client.Role == LanRuntimeRole.Client)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(LanRuntimeRole.None, _client.Role, "Client must exit Connecting state on timeout.");
            Assert.IsFalse(_client.IsConnected);
            Assert.AreEqual(LanNetworkRuntime.ErrorConnectTimeout, _client.LastErrorCode);
        }

        [UnityTest]
        public IEnumerator HostAndClient_DuplicateCharacter_StartMatch_AndCombatDamageSyncsOverUdp()
        {
            const ushort port = 17774;
            _host = CreateRuntime("HostCombat", out _hostGo);
            _client = CreateRuntime("ClientCombat", out _clientGo);

            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();

            _host.SelectLocalCharacter("NV02");
            Assert.IsTrue(_host.StartHost(hostId, "HostArcher", "CombatRoom", 4, string.Empty, port, enableBroadcast: false));
            Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
            Assert.IsTrue(_client.StartClient(clientId, "ClientArcher", ep));

            yield return WaitUntilConnected(_client, 5f);
            Assert.IsTrue(_client.IsConnected);

            _client.SelectLocalCharacter("NV02");
            yield return new WaitForSecondsRealtime(0.25f);
            _client.ToggleLocalReady();

            float waitReady = 0f;
            while (waitReady < 2f && !_host.HostSession.FindSlot(clientId).IsReady)
            {
                waitReady += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(_host.HostSession.FindSlot(clientId).IsReady, "Client ready state must sync to Host.");
            Assert.AreEqual("NV02", _host.HostSession.FindSlot(hostId).CharacterId);
            Assert.AreEqual("NV02", _host.HostSession.FindSlot(clientId).CharacterId);

            Assert.IsTrue(_host.StartMatch(), "Host must be able to start match when both players are ready.");

            float waitPlaying = 0f;
            while (waitPlaying < 6f && _host.HostSession.State != RoomState.FinalDuel)
            {
                waitPlaying += Time.unscaledDeltaTime;
                yield return null;
            }

            // 2-player match enters FinalDuel immediately at End-of-Tick per BA 5.2.
            Assert.AreEqual(RoomState.FinalDuel, _host.HostSession.State, "2-player match must transition to FinalDuel.");

            Assert.IsTrue(_host.Simulation.Combat.TryGetCombatant(hostId, out var hostCombatant));
            Assert.IsTrue(_host.Simulation.Combat.TryGetCombatant(clientId, out var clientCombatant));
            hostCombatant.SetPosition(0f, 0f);
            clientCombatant.SetPosition(4f, 0f);
            float hostStartHp = hostCombatant.CurrentHp;

            _client.SetAimInput(0f, 0f, aimTap: true);

            float waitHit = 0f;
            while (waitHit < 3f && hostCombatant.CurrentHp >= hostStartHp)
            {
                waitHit += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.Less(hostCombatant.CurrentHp, hostStartHp, "Host must take damage from Client auto-aimed ranged shot over UDP.");
            Assert.Greater(clientCombatant.TotalPlayerDamageDealt, 0f);
        }

        [UnityTest]
        public IEnumerator HostLocalPose_UpdatesImmediatelyBetween20HzSnapshots()
        {
            const ushort port = 17775;
            _host = CreateRuntime("HostSmooth", out _hostGo);
            var hostId = PlayerId.NewId();

            Assert.IsTrue(_host.StartHost(hostId, "SmoothHost", "SmoothRoom", 4, string.Empty, port, enableBroadcast: false));
            Assert.IsTrue(_host.TryGetHostAvatarPose(hostId, out HostAvatarPose startPose));
            _host.SetMoveInput(1f, 0f);
            _host.SetAimInput(0f, 1f, false);

            // Advance a single frame (< 50ms 20 Hz snapshot interval) and verify live Host pose moved immediately.
            yield return null;
            Assert.IsTrue(_host.TryGetHostAvatarPose(hostId, out HostAvatarPose movedPose));
            Assert.Greater(movedPose.PosX, startPose.PosX, "Host local pose must move immediately before next 20 Hz snapshot.");
        }

        [UnityTest]
        public IEnumerator HostAndClient_FullPcLoop_DuplicateChar_Damage_Rematch_AndReconnect()
        {
            const ushort port = 17776;
            _host = CreateRuntime("HostPcLoop", out _hostGo);
            _client = CreateRuntime("ClientPcLoop", out _clientGo);

            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();

            _host.SelectLocalCharacter("NV02");
            Assert.IsTrue(_host.StartHost(hostId, "HostPC", "PcLoopRoom", 7, string.Empty, port, enableBroadcast: false));
            Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
            Assert.IsTrue(_client.StartClient(clientId, "ClientPC", ep));

            yield return WaitUntilConnected(_client, 5f);
            Assert.IsTrue(_client.IsConnected);
            Assert.AreEqual(2, _host.HostSession.Slots.Count);
            Assert.AreEqual(7, _host.HostSession.MaxPlayers);
            int originalSlot = _client.LocalSlotIndex;
            string validToken = _client.SavedReconnectToken;

            _client.SelectLocalCharacter("NV02");
            yield return new WaitForSecondsRealtime(0.2f);
            _client.ToggleLocalReady();

            float wait = 0f;
            while (wait < 2f && !_host.HostSession.FindSlot(clientId).IsReady)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(_host.HostSession.FindSlot(clientId).IsReady);
            Assert.AreEqual("NV02", _host.HostSession.FindSlot(hostId).CharacterId);
            Assert.AreEqual("NV02", _host.HostSession.FindSlot(clientId).CharacterId);

            Assert.IsTrue(_host.StartMatch());
            wait = 0f;
            while (wait < 6f && _host.HostSession.State != RoomState.FinalDuel)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(RoomState.FinalDuel, _host.HostSession.State);
            Assert.IsTrue(_host.Simulation.Combat.TryGetCombatant(hostId, out var hostC));
            Assert.IsTrue(_host.Simulation.Combat.TryGetCombatant(clientId, out var clientC));

            // Test movement + wall clamping on Host.
            hostC.SetPosition(-14.2f, 0f);
            _host.SetMoveInput(1f, 0f);
            yield return new WaitForSecondsRealtime(0.25f);
            _host.SetMoveInput(0f, 0f);
            Assert.IsFalse(_host.Simulation.Map.OverlapsAnyWall(hostC.PosX, hostC.PosZ, 0.54f), "Host must not penetrate wall.");

            // Test ranged damage & HP sync from Client -> Host -> Client snapshot.
            hostC.SetPosition(0f, 0f);
            clientC.SetPosition(4f, 0f);
            float startHp = hostC.CurrentHp;
            _client.SetAimInput(0f, 0f, aimTap: true);

            wait = 0f;
            while (wait < 3f && hostC.CurrentHp >= startHp)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.Less(hostC.CurrentHp, startHp);
            Assert.Greater(clientC.TotalPlayerDamageDealt, 0f);

            // Test Rematch -> Lobby -> reset HP -> Start again -> Playing.
            Assert.IsTrue(_host.ReturnToLobby());
            Assert.AreEqual(RoomState.Lobby, _host.HostSession.State);
            Assert.AreEqual(hostC.MaxHp, hostC.CurrentHp, 0.01f);

            yield return new WaitForSecondsRealtime(0.2f);
            _client.ToggleLocalReady();
            wait = 0f;
            while (wait < 2f && !_host.HostSession.FindSlot(clientId).IsReady)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(_host.StartMatch());
            wait = 0f;
            while (wait < 6f && _host.HostSession.State != RoomState.FinalDuel)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(RoomState.FinalDuel, _host.HostSession.State);

            // Test disconnect + valid token reconnect restores exact slot without duplicate avatar.
            _client.StopSession();
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual(ConnectionState.ReconnectingBot, _host.HostSession.FindSlot(clientId).ConnectionState);

            _client = CreateRuntime("ClientPcLoopRec", out _clientGo);
            Assert.IsTrue(_client.StartClient(clientId, "ClientPC", ep, reconnectToken: validToken));
            yield return WaitUntilConnected(_client, 5f);

            Assert.IsTrue(_client.IsConnected);
            Assert.AreEqual(originalSlot, _client.LocalSlotIndex);
            Assert.AreEqual(2, _host.HostSession.Slots.Count);
            Assert.AreEqual(2, _host.Simulation.ActiveAvatarCount);
        }

        [UnityTest]
        public IEnumerator HostAndClient_ExpPickup_CardOffer_K1_AndK2IdempotentOverUdp()
        {
            const ushort port = 17777;
            _host = CreateRuntime("HostMod4", out _hostGo);
            _client = CreateRuntime("ClientMod4", out _clientGo);

            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();

            _host.SelectLocalCharacter("NV01");
            Assert.IsTrue(_host.StartHost(hostId, "HostM4", "Mod4Room", 7, string.Empty, port, enableBroadcast: false));
            Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
            Assert.IsTrue(_client.StartClient(clientId, "ClientM4", ep));

            yield return WaitUntilConnected(_client, 5f);
            _client.ToggleLocalReady();

            float wait = 0f;
            while (wait < 2f && !_host.HostSession.FindSlot(clientId).IsReady)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(_host.StartMatch());
            wait = 0f;
            while (wait < 6f && _host.HostSession.State != RoomState.FinalDuel)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(RoomState.FinalDuel, _host.HostSession.State);
            Assert.Greater(_host.Simulation.Combat.ExpOrbs.RemainingGroundExp, 0, "EXP orbs must spawn at match start.");

            // Place a test orb right on Client and grant enough EXP for an upgrade offer.
            Assert.IsTrue(_host.Simulation.Combat.TryGetCombatant(clientId, out var clientC));
            _host.Simulation.Combat.ExpOrbs.AddOrbForTesting(clientC.PosX, clientC.PosZ, 50);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.GreaterOrEqual(clientC.PendingUpgradeCount, 1, "Client must level up from EXP pickup.");

            _client.RequestLocalCardOffer();
            wait = 0f;
            while (wait < 2f && !_client.HasActiveLocalCardOffer)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(_client.HasActiveLocalCardOffer, "Client must receive private 3-card offer over UDP.");
            _client.SelectLocalCard(_client.ActiveLocalCardOffer.OfferId, 0);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.IsFalse(_client.HasActiveLocalCardOffer);

            // Trigger K1 (Shield on NV01) over UDP.
            _host.TriggerLocalK1();
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.IsTrue(_host.Simulation.Combat.TryGetCombatant(hostId, out var hostC));
            Assert.Greater(hostC.Status.ShieldAmount, 0f);

            // Seed 3-skill K2 chain on Client with zero cooldown and test duplicate seq idempotency over UDP.
            clientC.Stats.AddModifier(new StatModifier("test_cdr", StatId.CooldownReduction, StatModifierLayer.Flat, 1.2f));
            clientC.K2Chain.ForceSeedChain(new[]
            {
                CardCatalog.GetById("K2_FIREBALL"),
                CardCatalog.GetById("K2_LIGHTNING_BOLT"),
                CardCatalog.GetById("K2_WIND_BLADE")
            });

            uint seq = _client.TriggerLocalK2(explicitSeq: 5u);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(2, clientC.K2Chain.Entries.Count, "First K2 cast consumes exactly 1 skill.");

            _client.TriggerLocalK2(explicitSeq: seq);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(2, clientC.K2Chain.Entries.Count, "Duplicate K2 seq=5 must be ignored even at cd=0.");

            // Test Client -> Host K1 trigger over UDP (NV01 Shield or movement).
            float clientK1Before = clientC.K1CooldownRemaining;
            _client.TriggerLocalK1();
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.Greater(clientC.K1CooldownRemaining, clientK1Before, "Client K1 must reach Host and trigger cooldown over UDP.");
        }

        [UnityTest]
        public IEnumerator FourAndSevenSlotRooms_FragmentedExpSync_BossRefill_Reconnect_AndHostOnlyDevMode()
        {
            // Verify both 4-player (98 orbs / 1376B) and 7-player (164 orbs / 2300B) rooms sync ALL orbs cleanly via ReliableFragmentedSequenced.
            int[] roomSizes = { 4, 7 };
            for (int r = 0; r < roomSizes.Length; r++)
            {
                int targetSlots = roomSizes[r];
                ushort port = (ushort)(17780 + r);
                _host = CreateRuntime($"HostRoom{targetSlots}", out _hostGo);
                _client = CreateRuntime($"ClientRoom{targetSlots}", out _clientGo);

                var hostId = PlayerId.NewId();
                var clientId = PlayerId.NewId();
                Assert.IsTrue(_host.StartHost(hostId, "Host", $"Room{targetSlots}", 7, string.Empty, port, enableBroadcast: false));
                Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
                Assert.IsTrue(_client.StartClient(clientId, "Client", ep));
                yield return WaitUntilConnected(_client, 5f);
                Assert.IsTrue(_client.IsConnected);

                string validToken = _client.SavedReconnectToken;
                Assert.IsTrue(_host.ConfigureBots(targetSlots - 2, autoFillEmptySlots: false));
                Assert.AreEqual(targetSlots, _host.HostSession.Slots.Count);

                _client.ToggleLocalReady();
                float wait = 0f;
                while (wait < 2f && !_host.HostSession.FindSlot(clientId).IsReady) { wait += Time.unscaledDeltaTime; yield return null; }
                Assert.IsTrue(_host.StartMatch());
                wait = 0f;
                while (wait < 6f && _host.HostSession.State != RoomState.Playing) { wait += Time.unscaledDeltaTime; yield return null; }
                Assert.AreEqual(RoomState.Playing, _host.HostSession.State);

                int expectedOrbs = (250 + (550 * targetSlots)) / 25;
                wait = 0f;
                while (wait < 3f && _client.LastFullExpSyncOrbCount != expectedOrbs) { wait += Time.unscaledDeltaTime; yield return null; }
                Assert.AreEqual(expectedOrbs, _client.LastFullExpSyncOrbCount, $"{targetSlots}-slot room must receive initial full fragmented sync of all {expectedOrbs} EXP orbs over UDP without OverflowException.");
                wait = 0f;
                while (wait < 2f && _client.LocalExpOrbs.Count != _host.Simulation.Combat.ExpOrbs.GetUncollectedOrbs().Count) { wait += Time.unscaledDeltaTime; yield return null; }
                Assert.AreEqual(_host.Simulation.Combat.ExpOrbs.GetUncollectedOrbs().Count, _client.LocalExpOrbs.Count, "Client EXP orb count must match Host live uncollected count after delta pickups.");

                // Test Host-only DevMode rejects unauthorized Client packet.
                int beforeRejects = _host.DevUnauthorizedAttemptsReceived;
                _client.SendUnauthorizedDevCommandAttemptForTest(new DeveloperCommand(DevCommandKind.SpawnBoss, clientId));
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.Greater(_host.DevUnauthorizedAttemptsReceived, beforeRejects, "Host must reject Client DevCommand packets.");
                Assert.IsFalse(_host.Simulation.Combat.Boss.HasSpawned);

                // Deplete orbs -> verify Boss auto-spawns (< 20% EXP) & refills EXP cap once; DevMode second SpawnBoss must reject.
                foreach (ExpOrbRecord o in _host.Simulation.Combat.ExpOrbs.GetUncollectedOrbs()) o.IsCollected = true;
                _host.Simulation.Combat.ExpOrbsDirty = true;
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsTrue(_host.Simulation.Combat.Boss.HasSpawned, "Boss must auto-spawn when ground EXP falls below 20%.");
                DevCommandResult dupBoss = _host.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.SpawnBoss, hostId));
                Assert.IsFalse(dupBoss.Accepted, "Second Boss spawn via DevMode must be rejected.");
                Assert.AreEqual(GameplayErrorCode.BossAlreadySpawned.ToCodeString(), dupBoss.ErrorCode);
                wait = 0f;
                while (wait < 3f && (!_client.HasWorldProps || !_client.LatestWorldProps.Boss.Spawned || _client.LocalExpOrbs.Count != _host.Simulation.Combat.ExpOrbs.GetUncollectedOrbs().Count))
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }

                Assert.IsTrue(_client.LatestWorldProps.Boss.Spawned, "Boss spawn must sync to Client.");
                Assert.AreEqual(_host.Simulation.Combat.ExpOrbs.GetUncollectedOrbs().Count, _client.LocalExpOrbs.Count, "Post-Boss EXP refill must match Host live count on Client.");

                // Reconnect Client and verify full fragmented EXP sync arrives again.
                _client.StopSession();
                yield return new WaitForSecondsRealtime(0.6f);
                CleanupRuntime(ref _client, ref _clientGo);
                _client = CreateRuntime($"ClientRoom{targetSlots}_Rec", out _clientGo);
                Assert.IsTrue(_client.StartClient(clientId, "Client", ep, reconnectToken: validToken));
                yield return WaitUntilConnected(_client, 5f);
                int hostCountAtReconnect = _host.Simulation.Combat.ExpOrbs.GetUncollectedOrbs().Count;
                wait = 0f;
                while (wait < 3f && _client.LastFullExpSyncOrbCount == 0) { wait += Time.unscaledDeltaTime; yield return null; }
                Assert.Greater(_client.LastFullExpSyncOrbCount, 0, "Reconnected Client must receive full fragmented EXP orb sync.");
                Assert.AreEqual(_host.Simulation.Combat.ExpOrbs.GetUncollectedOrbs().Count, _client.LocalExpOrbs.Count, "Reconnected Client EXP orbs must match Host live count.");

                CleanupRuntime(ref _client, ref _clientGo);
                CleanupRuntime(ref _host, ref _hostGo);
            }
        }

        [UnityTest]
        public IEnumerator SoloPlayerWithSixBots_FullLoop_StartToResults_AndReturnToLobby()
        {
            const ushort port = 17785;
            _host = CreateRuntime("HostSolo6Bots", out _hostGo);
            var hostId = PlayerId.NewId();
            Assert.IsTrue(_host.StartHost(hostId, "SoloHero", "SoloRoom", 7, string.Empty, port, enableBroadcast: false));
            Assert.IsTrue(_host.ConfigureBots(6, autoFillEmptySlots: false));
            Assert.AreEqual(7, _host.HostSession.Slots.Count);
            Assert.IsTrue(_host.StartMatch());

            float wait = 0f;
            while (wait < 6f && _host.HostSession.State != RoomState.Playing) { wait += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(RoomState.Playing, _host.HostSession.State);

            // Fast-eliminate Host & 5 bots leaving 1 champion to verify clean transition to Results -> Lobby.
            for (int i = 0; i < 6; i++)
            {
                PlayerId pid = _host.HostSession.Slots[i].PlayerId;
                if (_host.Simulation.Combat.TryGetCombatant(pid, out CombatantState c))
                {
                    c.UsedHeartRevive = c.UsedAltarRevive = true;
                    _host.Simulation.Combat.KillForTest(pid, _host.HostSession.Slots[6].PlayerId);
                }
            }

            wait = 0f;
            while (wait < 2f && _host.HostSession.State != RoomState.Results) { wait += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(RoomState.Results, _host.HostSession.State);
            Assert.AreEqual(7, _host.Simulation.Combat.LastRankings.Count);
            Assert.IsTrue(_host.ReturnToLobby());
            Assert.AreEqual(RoomState.Lobby, _host.HostSession.State);
            Assert.AreEqual(0, _host.Simulation.Combat.LastRankings.Count);
        }

        [UnityTest]
        public IEnumerator HostQrPayload_ConnectsPasswordRoomClient_AndAll60ProjectileIdsSyncOverUdp()
        {
            const ushort port = 17786;
            const string pass = "BiMatLAN123";
            _host = CreateRuntime("HostQrProj", out _hostGo);
            _client = CreateRuntime("ClientQrProj", out _clientGo);

            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            Assert.IsTrue(_host.StartHost(hostId, "HostQR", "QrRoom", 7, pass, port, enableBroadcast: false));

            string qrString = RoomQrPayloadCodec.Encode(new RoomQrPayload("127.0.0.1", port, _host.HostSession.RoomId, LanNetworkRuntime.ProtocolVersion, hasPassword: true));
            StringAssert.DoesNotContain(pass, qrString);
            RoomQrParseResult parsed = RoomQrPayloadCodec.TryParse(qrString, LanNetworkRuntime.ProtocolVersion);
            Assert.IsTrue(parsed.Success);
            Assert.IsTrue(parsed.Payload.HasPassword);

            Assert.IsTrue(LanConnectionEndpoint.TryParse(parsed.Payload.IpAddress, parsed.Payload.Port, out LanConnectionEndpoint ep));
            Assert.IsTrue(_client.StartClient(clientId, "ClientQR", ep, roomId: parsed.Payload.RoomId, passwordPlain: pass));
            yield return WaitUntilConnected(_client, 5f);
            Assert.IsTrue(_client.IsConnected, "Client must connect to password-protected Host using QR payload + separate password.");

            // Spawn 60 live projectiles on Host (ID #60 dangerous near Client) and verify ALL 60 exact IDs arrive on Client via chunked UnreliableSequenced!
            _host.Simulation.Combat.TryGetCombatant(hostId, out var hostC);
            var expectedIds = new System.Collections.Generic.HashSet<uint>();
            uint dangerousLastId = 0u;
            for (int i = 0; i < 60; i++)
            {
                uint id = _host.Simulation.Combat.AddTestProjectile(hostC, i == 59 ? 0.5f : i * 0.4f, 0f, 0f, 0f, 0.35f);
                expectedIds.Add(id);
                if (i == 59) dangerousLastId = id;
            }

            _host.PublishHostProjectileBatch();
            float wait = 0f;
            while (wait < 2f && _client.ClientSyncedProjectiles.Count < 60)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(60, _client.ClientSyncedProjectiles.Count, "ALL 60 chunked projectiles must arrive on Client without invisible truncation.");
            var actualIds = new System.Collections.Generic.HashSet<uint>(_client.ClientSyncedProjectiles.Select(p => p.Id));
            Assert.IsTrue(expectedIds.SetEquals(actualIds), "Client must receive the exact 60 distinct projectile IDs from Host.");
            Assert.IsTrue(_client.ClientSyncedProjectiles.Any(p => p.Id == dangerousLastId && Mathf.Abs(p.X - 0.5f) < 0.05f), "Dangerous last projectile ID #60 must be visible at Client.");
        }

        [UnityTest]
        public IEnumerator PrivateHearts_TwoSimultaneousGhosts_AreIsolatedPerClientOverUdp()
        {
            const ushort port = 17787;
            _host = CreateRuntime("HostPrivHearts", out _hostGo);
            _client = CreateRuntime("ClientPrivHearts", out _clientGo);

            var hostId = PlayerId.NewId();
            var clientId = PlayerId.NewId();
            Assert.IsTrue(_host.StartHost(hostId, "HostH", "HeartRoom", 7, string.Empty, port, enableBroadcast: false));
            Assert.IsTrue(_host.ConfigureBots(1, autoFillEmptySlots: false));
            Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
            Assert.IsTrue(_client.StartClient(clientId, "ClientH", ep));
            yield return WaitUntilConnected(_client, 5f);
            Assert.IsTrue(_client.IsConnected);

            // Start 3-participant match (Host + Client + Bot) so revives are active.
            _client.ToggleLocalReady();
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.IsTrue(_host.StartMatch());

            float waitPlaying = 0f;
            while (waitPlaying < 6f && _host.HostSession.State != RoomState.Playing)
            {
                waitPlaying += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(RoomState.Playing, _host.HostSession.State);

            // Kill both Host and Client simultaneously -> each receives strictly their own 5 private hearts.
            _host.Simulation.Combat.KillForTest(hostId, PlayerId.Empty);
            _host.Simulation.Combat.KillForTest(clientId, PlayerId.Empty);
            _host.Simulation.Step(0.05f);

            float waitHearts = 0f;
            while (waitHearts < 3f && (_host.LocalPrivateHearts.Count < 5 || _client.LocalPrivateHearts.Count < 5))
            {
                waitHearts += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.AreEqual(5, _host.LocalPrivateHearts.Count, "Host must receive strictly its own 5 private hearts.");
            Assert.AreEqual(5, _client.LocalPrivateHearts.Count, "Client must receive strictly its own 5 private hearts.");
            Assert.AreEqual(0, _client.LatestWorldProps.Hearts.Count, "Broadcast WorldProps must NOT expose private hearts.");

            var hostHeartIds = new System.Collections.Generic.HashSet<uint>(_host.LocalPrivateHearts.Select(h => h.HeartId));
            var clientHeartIds = new System.Collections.Generic.HashSet<uint>(_client.LocalPrivateHearts.Select(h => h.HeartId));
            Assert.IsFalse(hostHeartIds.Overlaps(clientHeartIds), "Host and Client private heart IDs must be strictly disjoint.");
        }

        [UnityTest]
        public IEnumerator SceneNavigation_MainMenuToTestArenaAndBack_HasSingleInstanceAndZeroNre()
        {
            CleanupRuntime(ref _client, ref _clientGo);
            CleanupRuntime(ref _host, ref _hostGo);

            int nreCount = 0;
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Exception && condition.Contains("NullReferenceException"))
                {
                    nreCount++;
                }
            }

            Application.logMessageReceived += OnLog;
            try
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
                yield return null;
                yield return null;
                Assert.AreEqual("MainMenu", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                Assert.AreEqual(0, TestArenaController.ActiveInstanceCount);

                UnityEngine.SceneManagement.SceneManager.LoadScene("TestArena");
                yield return null;
                yield return null;
                Assert.AreEqual("TestArena", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                Assert.AreEqual(1, TestArenaController.ActiveInstanceCount);

                var arenaCtrl = Object.FindFirstObjectByType<TestArenaController>();
                Assert.IsNotNull(arenaCtrl);
                arenaCtrl.ReturnToMainMenu();
                yield return null;
                yield return null;
                Assert.AreEqual("MainMenu", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                Assert.AreEqual(0, TestArenaController.ActiveInstanceCount, "DontDestroyOnLoad LanTestRoot must be destroyed when returning to MainMenu.");

                UnityEngine.SceneManagement.SceneManager.LoadScene("TestArena");
                yield return null;
                yield return null;
                Assert.AreEqual(1, TestArenaController.ActiveInstanceCount, "Re-entering TestArena must keep strictly 1 active controller.");

                arenaCtrl = Object.FindFirstObjectByType<TestArenaController>();
                Assert.IsNotNull(arenaCtrl);
                arenaCtrl.ReturnToMainMenu();
                yield return null;
                yield return null;
                Assert.AreEqual(0, TestArenaController.ActiveInstanceCount);
                Assert.AreEqual(0, nreCount, "Scene cycle must produce zero NullReferenceException logs.");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
        }

        [UnityTest]
        public IEnumerator K2ChainSync_HostToClient_AfterReconnect_PreservesEntryIdIsPlayerChosenAndOrder()
        {
            const ushort port = 7864;
            LanNetworkRuntime host = CreateRuntime("HostK2Sync", out GameObject hostGo);
            LanNetworkRuntime client = CreateRuntime("ClientK2Sync", out GameObject clientGo);
            try
            {
                var hostId = PlayerId.NewId();
                var clientId = PlayerId.NewId();
                Assert.IsTrue(host.StartHost(hostId, "HostK2", "K2SyncRoom", 7, string.Empty, port, enableBroadcast: false));
                Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
                Assert.IsTrue(client.StartClient(clientId, "ClientK2", ep));
                yield return WaitUntilConnected(client, 5f);
                Assert.IsTrue(client.IsConnected, "Client must connect to Host.");

                client.ToggleLocalReady();
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsTrue(host.StartMatch(), "Host must start match.");

                float waitPlaying = 0f;
                while (waitPlaying < 6f && host.HostSession.State != RoomState.Playing && host.HostSession.State != RoomState.FinalDuel)
                {
                    waitPlaying += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsTrue(host.HostSession.State == RoomState.Playing || host.HostSession.State == RoomState.FinalDuel,
                    $"Expected active match state, got {host.HostSession.State}.");

                // Seed Client's authoritative K2Chain on Host: [primary (chosen), counter bonus (not chosen), second pick (chosen)].
                Assert.IsTrue(host.Simulation.Combat.TryGetCombatant(clientId, out CombatantState clientCombatant));
                clientCombatant.K2Chain.ClearAndSet(
                    CardCatalog.GetById("K2_ICE_NEEDLE"),
                    CardCatalog.GetById("K2_QUAKE"));
                clientCombatant.K2Chain.Append(CardCatalog.GetById("K2_FIREBALL"), isPlayerChosen: true);

                uint e0 = clientCombatant.K2Chain.Entries[0].EntryId;
                uint e1 = clientCombatant.K2Chain.Entries[1].EntryId;
                uint e2 = clientCombatant.K2Chain.Entries[2].EntryId;

                // Disconnect and reconnect Client over real UDP.
                string savedToken = client.SavedReconnectToken;
                Assert.IsFalse(string.IsNullOrEmpty(savedToken));
                client.StopSession();
                yield return new WaitForSecondsRealtime(0.25f);

                Assert.IsTrue(client.StartClient(clientId, "ClientK2", ep, reconnectToken: savedToken));
                yield return WaitUntilConnected(client, 5f);
                Assert.IsTrue(client.IsConnected, "Client must reconnect to Host.");

                float wait = 0f;
                while (wait < 3f && client.LocalSyncedK2Chain.Count < 3)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }

                Assert.AreEqual(3, client.LocalSyncedK2Chain.Count, "Client must receive all 3 K2Chain entries after reconnect.");
                Assert.AreEqual(e0, client.LocalSyncedK2Chain[0].EntryId);
                Assert.AreEqual("K2_ICE_NEEDLE", client.LocalSyncedK2Chain[0].CardId);
                Assert.IsTrue(client.LocalSyncedK2Chain[0].IsPlayerChosen);

                Assert.AreEqual(e1, client.LocalSyncedK2Chain[1].EntryId);
                Assert.AreEqual("K2_QUAKE", client.LocalSyncedK2Chain[1].CardId);
                Assert.IsFalse(client.LocalSyncedK2Chain[1].IsPlayerChosen);

                Assert.AreEqual(e2, client.LocalSyncedK2Chain[2].EntryId);
                Assert.AreEqual("K2_FIREBALL", client.LocalSyncedK2Chain[2].CardId);
                Assert.IsTrue(client.LocalSyncedK2Chain[2].IsPlayerChosen);

                // Verify unchanged ticks do NOT resend K2ChainSync redundantly.
                int sentAfterReconnect = host.K2ChainSyncMessagesSent;
                yield return new WaitForSecondsRealtime(0.45f);
                Assert.AreEqual(sentAfterReconnect, host.K2ChainSyncMessagesSent, "Unchanged K2Chain must not be resent every tick.");

                // Seed a 70-entry long chain, reconnect over UDP (fragmented reliable), and verify all 70 entries arrive intact.
                clientCombatant.K2Chain.ClearAll();
                for (int i = 0; i < 70; i++)
                {
                    clientCombatant.K2Chain.Append(
                        CardCatalog.GetById(i % 2 == 0 ? "K2_FIREBALL" : "K2_QUAKE"),
                        isPlayerChosen: i != 1);
                }
                uint lastLongEntryId = clientCombatant.K2Chain.Entries[69].EntryId;

                client.StopSession();
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsTrue(client.StartClient(clientId, "ClientK2", ep, reconnectToken: savedToken));
                yield return WaitUntilConnected(client, 5f);

                float wait70 = 0f;
                while (wait70 < 4f && client.LocalSyncedK2Chain.Count < 70)
                {
                    wait70 += Time.unscaledDeltaTime;
                    yield return null;
                }

                Assert.AreEqual(70, client.LocalSyncedK2Chain.Count, "70-entry K2Chain must sync intact after UDP reconnect.");
                Assert.AreEqual(lastLongEntryId, client.LocalSyncedK2Chain[69].EntryId);
                Assert.IsFalse(client.LocalSyncedK2Chain[1].IsPlayerChosen);

                // Reset chain to empty on Host -> Client must receive empty chain (Count == 0).
                clientCombatant.K2Chain.ClearAll();
                float waitEmpty = 0f;
                while (waitEmpty < 3f && client.LocalSyncedK2Chain.Count > 0)
                {
                    waitEmpty += Time.unscaledDeltaTime;
                    yield return null;
                }

                Assert.AreEqual(0, client.LocalSyncedK2Chain.Count, "Resetting K2Chain on Host must sync empty chain to Client.");
            }
            finally
            {
                CleanupRuntime(ref client, ref clientGo);
                CleanupRuntime(ref host, ref hostGo);
            }
        }

        [UnityTest]
        public IEnumerator MatchEndResults_RematchToLobby_AndMatch2Start_ResetsStateOverUdp()
        {
            const ushort port = 7866;
            LanNetworkRuntime host = CreateRuntime("HostRematch", out GameObject hostGo);
            LanNetworkRuntime client = CreateRuntime("ClientRematch", out GameObject clientGo);
            try
            {
                var hostId = PlayerId.NewId();
                var clientId = PlayerId.NewId();
                Assert.IsTrue(host.StartHost(hostId, "HostR", "RematchRoom", 7, string.Empty, port, enableBroadcast: false));
                Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
                Assert.IsTrue(client.StartClient(clientId, "ClientR", ep));
                yield return WaitUntilConnected(client, 5f);
                Assert.IsTrue(client.IsConnected);

                // Match 1: 2 players -> FinalDuel.
                client.ToggleLocalReady();
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsTrue(host.StartMatch());

                float waitActive = 0f;
                while (waitActive < 6f && host.HostSession.State != RoomState.FinalDuel && host.HostSession.State != RoomState.Playing)
                {
                    waitActive += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.AreEqual(RoomState.FinalDuel, host.HostSession.State, "2-player match must enter FinalDuel.");

                // Kill Client in FinalDuel -> Match ends -> Results state synced to both Host and Client.
                host.Simulation.Combat.KillForTest(clientId, hostId);
                host.Simulation.Step(0.05f);

                float waitResults = 0f;
                while (waitResults < 4f && (!client.HasSnapshot || client.LatestSnapshot.State != RoomState.Results))
                {
                    waitResults += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.AreEqual(RoomState.Results, host.HostSession.State, "Host must transition to Results.");
                Assert.AreEqual(RoomState.Results, client.LatestSnapshot.State, "Client must receive Results state over UDP.");
                Assert.IsTrue(client.HasWorldProps && client.LatestWorldProps.Rankings.Count >= 2, "Client must receive match rankings in Results.");

                // Host clicks Rematch (ReturnToLobby) -> both Host and Client return to Lobby.
                Assert.IsTrue(host.ReturnToLobby(), "Host ReturnToLobby must succeed from Results.");
                float waitLobby = 0f;
                while (waitLobby < 4f && (!client.HasSnapshot || client.LatestSnapshot.State != RoomState.Lobby))
                {
                    waitLobby += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.AreEqual(RoomState.Lobby, host.HostSession.State, "Host must return to Lobby.");
                Assert.AreEqual(RoomState.Lobby, client.LatestSnapshot.State, "Client must return to Lobby over UDP.");

                // Match 2: Client readies up again -> Host starts Match 2 -> HP/Level/K2Chain cleanly reset.
                client.ToggleLocalReady();
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsTrue(host.StartMatch(), "Host must start Match 2 after Rematch.");

                float waitMatch2 = 0f;
                while (waitMatch2 < 6f && (!client.HasSnapshot || (client.LatestSnapshot.State != RoomState.FinalDuel && client.LatestSnapshot.State != RoomState.Playing)))
                {
                    waitMatch2 += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.AreEqual(RoomState.FinalDuel, client.LatestSnapshot.State, "Match 2 must reach active FinalDuel on Client.");
                SyncedSlotState clientSlotM2 = client.LatestSnapshot.Slots.First(s => s.PlayerId == clientId);
                Assert.AreEqual((byte)LifeState.Alive, clientSlotM2.LifeState, "Client must be Alive in Match 2.");
                Assert.Greater(clientSlotM2.CurrentHp, 0f, "Client HP must be restored in Match 2.");
                Assert.AreEqual(1, clientSlotM2.Level, "Client Level must reset to 1 in Match 2.");
                Assert.AreEqual(0, client.LocalSyncedK2Chain.Count, "Client K2Chain must reset to 0 in Match 2.");
            }
            finally
            {
                CleanupRuntime(ref client, ref clientGo);
                CleanupRuntime(ref host, ref hostGo);
            }
        }

        [UnityTest]
        public IEnumerator Performance_SevenSlotHostClientFiveBots_SteadyStateFrameTimeAndRtt()
        {
            const ushort port = 7868;
            LanNetworkRuntime host = CreateRuntime("HostPerf7", out GameObject hostGo);
            LanNetworkRuntime client = CreateRuntime("ClientPerf7", out GameObject clientGo);
            try
            {
                var hostId = PlayerId.NewId();
                var clientId = PlayerId.NewId();
                Assert.IsTrue(host.StartHost(hostId, "HostP7", "Perf7Room", 7, string.Empty, port, enableBroadcast: false));
                Assert.IsTrue(host.ConfigureBots(5, autoFillEmptySlots: false), "Must configure 5 bots for 7/7 slot match.");
                Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
                Assert.IsTrue(client.StartClient(clientId, "ClientP7", ep));
                yield return WaitUntilConnected(client, 5f);
                Assert.IsTrue(client.IsConnected);

                client.ToggleLocalReady();
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsTrue(host.StartMatch());

                float waitActive = 0f;
                while (waitActive < 6f && host.HostSession.State != RoomState.Playing)
                {
                    waitActive += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.AreEqual(RoomState.Playing, host.HostSession.State);
                Assert.AreEqual(7, host.HostSession.Slots.Count, "Match must have full 7/7 slots (Host + Client + 5 Bots).");

                // Warmup 1.5s after startup before measuring steady-state frame time and RTT.
                yield return new WaitForSecondsRealtime(1.5f);

                var frameTimesMs = new System.Collections.Generic.List<float>(300);
                var rttSamplesMs = new System.Collections.Generic.List<int>(300);
                float measureElapsed = 0f;
                while (measureElapsed < 4.0f)
                {
                    float dt = Time.unscaledDeltaTime;
                    measureElapsed += dt;
                    frameTimesMs.Add(dt * 1000f);
                    rttSamplesMs.Add((int)client.PingMs);
                    yield return null;
                }

                frameTimesMs.Sort();
                float avgFrameMs = frameTimesMs.Average();
                float p95FrameMs = frameTimesMs[Mathf.Clamp((int)(frameTimesMs.Count * 0.95f), 0, frameTimesMs.Count - 1)];
                float maxFrameMs = frameTimesMs[frameTimesMs.Count - 1];
                int avgRtt = rttSamplesMs.Count > 0 ? Mathf.RoundToInt((float)rttSamplesMs.Average()) : 0;
                int maxRtt = rttSamplesMs.Count > 0 ? rttSamplesMs.Max() : 0;

                UnityEngine.Debug.Log(
                    $"[PERF 7-SLOT STEADY-STATE] Slots=7/7 Samples={frameTimesMs.Count} " +
                    $"AvgFrameMs={avgFrameMs:F2} P95FrameMs={p95FrameMs:F2} MaxFrameMs={maxFrameMs:F2} " +
                    $"AvgRttMs={avgRtt} MaxRttMs={maxRtt}");

                Assert.Greater(frameTimesMs.Count, 30, "Must collect steady-state frame samples.");
                Assert.Less(p95FrameMs, 50f, "PC 7-slot P95 frame time must stay well under 50ms.");
                Assert.Less(avgRtt, 250, "Localhost UDP 7-slot steady-state RTT must stay under 250ms.");
            }
            finally
            {
                CleanupRuntime(ref client, ref clientGo);
                CleanupRuntime(ref host, ref hostGo);
            }
        }

        [UnityTest]
        public IEnumerator LanPasswordWrongThenCorrect_LeaveAndRejoin_NeverLeaksPlaintextPassword()
        {
            const ushort port = 7870;
            const string secretPass = "TinhThachSecret99";
            const string wrongPass = "SaiMatKhau00";
            bool passwordLeakedInLog = false;
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (!string.IsNullOrEmpty(condition) && (condition.Contains(secretPass) || condition.Contains(wrongPass)))
                {
                    passwordLeakedInLog = true;
                }
            }

            Application.logMessageReceived += OnLog;
            LanNetworkRuntime host = CreateRuntime("HostPassTest", out GameObject hostGo);
            LanNetworkRuntime client = CreateRuntime("ClientPassTest", out GameObject clientGo);
            try
            {
                var hostId = PlayerId.NewId();
                var clientId = PlayerId.NewId();
                Assert.IsTrue(host.StartHost(hostId, "HostPass", "LockedRoom", 7, secretPass, port, enableBroadcast: false));
                Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));

                // 1. Wrong password must be rejected cleanly.
                string roomId = host.HostSession.RoomId;
                Assert.IsTrue(client.StartClient(clientId, "ClientPass", ep, roomId: roomId, passwordPlain: wrongPass));
                float waitReject = 0f;
                while (waitReject < 3f && string.IsNullOrEmpty(client.LastErrorCode))
                {
                    waitReject += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsFalse(client.IsConnected, "Wrong password must not connect.");
                Assert.IsTrue(client.LastErrorCode.Contains("PASSWORD"), $"Expected password error code, got {client.LastErrorCode}");
                Assert.IsFalse(client.LastStatusMessage.Contains(wrongPass), "Status message must not leak wrong password.");

                // 2. Retry with correct password -> connects cleanly.
                client.StopSession();
                yield return new WaitForSecondsRealtime(0.50f);
                Assert.IsTrue(client.StartClient(clientId, "ClientPass", ep, roomId: roomId, passwordPlain: secretPass));
                yield return WaitUntilConnected(client, 5f);
                Assert.IsTrue(client.IsConnected, "Correct password must connect.");
                Assert.AreEqual(2, host.HostSession.Slots.Count);
                Assert.IsFalse(client.LastStatusMessage.Contains(secretPass), "Status message must not leak secret password.");
                Assert.IsFalse(host.LastStatusMessage.Contains(secretPass), "Host status must not leak secret password.");

                // 3. Leave room and rejoin cleanly with no duplicate slots.
                client.StopSession();
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsTrue(client.StartClient(clientId, "ClientPass", ep, roomId: roomId, passwordPlain: secretPass));
                yield return WaitUntilConnected(client, 5f);
                Assert.IsTrue(client.IsConnected, "Rejoin after leaving must succeed.");
                Assert.AreEqual(2, host.HostSession.Slots.Count, "Rejoin must not create duplicate player slots.");
                Assert.IsFalse(passwordLeakedInLog, "Plaintext password must NEVER appear in Unity logs.");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                CleanupRuntime(ref client, ref clientGo);
                CleanupRuntime(ref host, ref hostGo);
            }
        }

        [UnityTest]
        public IEnumerator CardOffer_Dismiss_Reroll_SelectCard_UpdatesPendingUpgradesAndK2OverUdp()
        {
            const ushort port = 7872;
            LanNetworkRuntime host = CreateRuntime("HostCardFlow", out GameObject hostGo);
            LanNetworkRuntime client = CreateRuntime("ClientCardFlow", out GameObject clientGo);
            try
            {
                var hostId = PlayerId.NewId();
                var clientId = PlayerId.NewId();
                Assert.IsTrue(host.StartHost(hostId, "HostCF", "CardFlowRoom", 7, string.Empty, port, enableBroadcast: false));
                Assert.IsTrue(LanConnectionEndpoint.TryParse("127.0.0.1", port, out LanConnectionEndpoint ep));
                Assert.IsTrue(client.StartClient(clientId, "ClientCF", ep));
                yield return WaitUntilConnected(client, 5f);
                Assert.IsTrue(client.IsConnected);

                client.ToggleLocalReady();
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsTrue(host.StartMatch());

                float waitActive = 0f;
                while (waitActive < 6f && host.HostSession.State != RoomState.FinalDuel && host.HostSession.State != RoomState.Playing)
                {
                    waitActive += Time.unscaledDeltaTime;
                    yield return null;
                }

                // Grant Client +1 Level and 1 Reroll charge on Host.
                Assert.IsTrue(host.Simulation.Combat.TryGetCombatant(clientId, out CombatantState c));
                c.RerollCharges = 1;
                host.ExecuteHostDevCommand(new DeveloperCommand(DevCommandKind.LevelUp, clientId));

                float waitUpgrade = 0f;
                while (waitUpgrade < 3f && (!client.HasSnapshot || client.LatestSnapshot.Slots.First(s => s.PlayerId == clientId).PendingUpgradeCount < 1))
                {
                    waitUpgrade += Time.unscaledDeltaTime;
                    yield return null;
                }
                SyncedSlotState slotBefore = client.LatestSnapshot.Slots.First(s => s.PlayerId == clientId);
                Assert.GreaterOrEqual(slotBefore.PendingUpgradeCount, 1, "Client must have at least 1 pending upgrade.");
                Assert.AreEqual(1, slotBefore.RerollCharges, "Client must have 1 reroll charge.");

                // 1. Open offer -> Dismiss ("Để sau") -> PendingUpgradeCount preserved.
                client.RequestLocalCardOffer();
                float waitOffer1 = 0f;
                while (waitOffer1 < 3f && !client.HasActiveLocalCardOffer)
                {
                    waitOffer1 += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsTrue(client.HasActiveLocalCardOffer, "Client must receive 3-card offer.");
                Assert.AreEqual(3, client.ActiveLocalCardOffer.Items.Count);
                uint firstOfferId = client.ActiveLocalCardOffer.OfferId;

                client.DismissLocalCardOffer();
                Assert.IsFalse(client.HasActiveLocalCardOffer, "Dismiss must hide card offer locally.");

                // 2. Re-open offer -> Reroll ("Đổi bài") -> new OfferId and RerollCharges decremented to 0.
                client.RequestLocalCardOffer();
                float waitOffer2 = 0f;
                while (waitOffer2 < 3f && !client.HasActiveLocalCardOffer)
                {
                    waitOffer2 += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsTrue(client.HasActiveLocalCardOffer);
                uint offerBeforeReroll = client.ActiveLocalCardOffer.OfferId;

                client.SelectLocalCard(offerBeforeReroll, -1, isReroll: true);
                float waitReroll = 0f;
                while (waitReroll < 3f && (!client.HasActiveLocalCardOffer || client.ActiveLocalCardOffer.OfferId == offerBeforeReroll))
                {
                    waitReroll += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsTrue(client.HasActiveLocalCardOffer, "Reroll must deliver a refreshed 3-card offer.");
                Assert.AreNotEqual(offerBeforeReroll, client.ActiveLocalCardOffer.OfferId);

                // 3. Select first card (preferring an ActiveK2 card if present so K2 sync is also exercised).
                SyncedCardOfferMessage currentOffer = client.ActiveLocalCardOffer;
                int pickIdx = 0;
                bool pickedK2 = false;
                for (int i = 0; i < currentOffer.Items.Count; i++)
                {
                    CardDefinition def = CardCatalog.GetById(currentOffer.Items[i].CardId);
                    if (def != null && def.Type == CardType.ActiveK2)
                    {
                        pickIdx = i;
                        pickedK2 = true;
                        break;
                    }
                }

                client.SelectLocalCard(currentOffer.OfferId, pickIdx);
                float waitPicked = 0f;
                while (waitPicked < 3f && client.LatestSnapshot.Slots.First(s => s.PlayerId == clientId).PendingUpgradeCount >= slotBefore.PendingUpgradeCount)
                {
                    waitPicked += Time.unscaledDeltaTime;
                    yield return null;
                }
                SyncedSlotState slotAfter = client.LatestSnapshot.Slots.First(s => s.PlayerId == clientId);
                Assert.Less(slotAfter.PendingUpgradeCount, slotBefore.PendingUpgradeCount, "Selecting card must consume pending upgrade.");
                Assert.AreEqual(0, slotAfter.RerollCharges, "Reroll charge must be consumed.");
                if (pickedK2)
                {
                    Assert.GreaterOrEqual(slotAfter.K2SkillCount, 1, "Picking ActiveK2 card must increment K2SkillCount.");
                }
            }
            finally
            {
                CleanupRuntime(ref client, ref clientGo);
                CleanupRuntime(ref host, ref hostGo);
            }
        }

        private static IEnumerator WaitUntilConnected(LanNetworkRuntime client, float timeoutSeconds)
        {
            float elapsed = 0f;
            while (elapsed < timeoutSeconds && (!client.IsConnected || string.IsNullOrEmpty(client.SavedReconnectToken)))
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static LanNetworkRuntime CreateRuntime(string name, out GameObject go)
        {
            go = new GameObject(name);
            var nm = go.AddComponent<NetworkManager>();
            var utp = go.AddComponent<UnityTransport>();
            var runtime = go.AddComponent<LanNetworkRuntime>();
            runtime.Initialize(nm, utp, GameConfig.CreateDefault());
            return runtime;
        }

        private static void CleanupRuntime(ref LanNetworkRuntime runtime, ref GameObject go)
        {
            if (runtime != null)
            {
                runtime.StopSession();
                runtime = null;
            }

            if (go != null)
            {
                Object.DestroyImmediate(go);
                go = null;
            }
        }
    }
}
