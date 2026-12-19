# CÂY TIẾN ĐỘ DỰ ÁN (DYNAMIC PROGRESS TREE) - DO BA KHỞI TẠO & TASKER CẬP NHẬT

Cập nhật lần cuối: 2026-12-19 22:26:00
Trạng thái tổng quan: [48/53 Tasks Completed - 91%]

## Quy Tắc Đồng Bộ Dashboard:
> `theBA/ba_dashboard.html` là bản xuất tĩnh. Mỗi khi cập nhật `theBA/readmeplan.md` hoặc `theBA/readmetree.md`, bắt buộc chạy lại:
> `python "C:\Users\lamco\.gemini\config\skills\theba\scripts\render_ba_dashboard.py" --plan "d:\du an\appandroi\theBA\readmeplan.md" --tree "d:\du an\appandroi\theBA\readmetree.md" --out "d:\du an\appandroi\theBA\ba_dashboard.html"`

## Ký Hiệu Quy Ước:
- [x] ĐÃ HOÀN THÀNH (Tester của đội nghiệm thu PASSED 100% kèm log thực tế)
- [/] ĐANG THỰC HIỆN (Đội Swarm đang lập trình hoặc kiểm thử)
- [ ] CHƯA THỰC HIỆN (Trong hàng đợi của Tasker)

---

## Cấu Trúc File & Tiến Độ Thực Thi
appandroi/
├── theBA/
│   ├── [x] readmeplan.md
│   └── [/] readmetree.md
├── [/] Game/
│   ├── [x] Packages/manifest.json (Unity 6000.7.1f1 LTS, URP 17.7.0, NGO 3.3.1, Unity Transport 6.7.0, Input System 6.7.0, Test Framework 1.9.0)
│   ├── [x] ProjectSettings/ (Android API 28-37, IL2CPP, ARM64/ARMv7, Landscape, ES3.1, ETC2, AndroidManifest.xml ACCESS_LOCAL_NETWORK)
│   └── Assets/
│       └── _Game/
│           ├── Core/
│           │   ├── [x] Core.asmdef
│           │   ├── [x] Identifiers/ (PlayerId, MatchId, EntityId)
│           │   ├── [x] Time/ (GameClock)
│           │   ├── [x] Random/ (GameRandom tách luồng Cards, K2, EXP, Boss, Bots)
│           │   ├── [x] Configuration/ (GameConfig Data-Driven SO — cấm hardcode cân bằng)
│           │   └── [x] Diagnostics/ (GameLogger)
│           ├── Session/
│           │   ├── [x] Session.asmdef
│           │   ├── [x] Rooms/ (RoomSession, PasswordHashSHA256, Capacity 2-7)
│           │   ├── [x] Players/ (PlayerSlot, DuplicateCharacterSupport, LastProcessedK2Seq)
│           │   ├── [x] Match/ (MatchStateMachine: 7 trạng thái, Countdown 3s, Loading 15s)
│           │   └── [x] Reconnection/ (SlotReservation30s, BotTakeover)
│           ├── Networking/
│           │   ├── [x] Networking.asmdef
│           │   ├── [x] Transport/ (NGO 3.3.1 + UnityTransport 6.7.0, LanNetworkRuntime + Timeout 5s, NgoLanSessionBridge, AndroidLanPermissionHelper SDK_INT-aware)
│           │   ├── [x] Discovery/ (Runtime: UDP Subnet+Broadcast 1Hz + MulticastLock + Host IPv4 + 1-Tap Join + QR RoomQrPayloadCodec & ISO/IEC 18004 QrMatrixEncoder không chứa mật khẩu)
│           │   ├── [x] Commands/ (Runtime: MoveInput + JoinPayload + TriggerK2Rpc + CardOffer/Select + DevCmd Reject done)
│           │   ├── [x] Snapshots/ (Runtime: RoomSnapshot <=1200B compact + UTF-8 cap + ProjectileBatch 20Hz chunked UnreliableSequenced + SessionToken + WorldProps + ExpSync ReliableFragmentedSequenced & Delta done)
│           │   └── [x] Synchronization/ (Runtime: 20Hz NetworkTick + AutoReconnect + ClientMotionPredictor + RemotePoseInterpolator done)
│           ├── Gameplay/
│           │   ├── [x] Gameplay.asmdef
│           │   ├── [x] Arena/ (Map80x80, WallCollision, SpawnPoints)
│           │   ├── [x] Characters/ (CharacterDefinition SO: Kiếm sĩ, Xạ thủ, Pháp sư, Sát thủ)
│           │   ├── [x] Stats/ (19StatsCalculator, MeleeProjectileConversion, ArmorCap75)
│           │   ├── [x] Movement/ (Movement360, GhostWallPassThrough)
│           │   ├── [x] Combat/ (DamageCalculator, BasicAttack, StatusEffects/DoT/CC, K1Skills, PlayerDamageTracker)
│           │   ├── [x] Projectiles/ (ProjectileSystem, WallBlock, Pierce, ExplosiveOrb, GroundZones)
│           │   ├── [x] Experience/ (ExpOrbTable, ExpCap 250+550N, ExpCurve 40+15(L-1) từ GameConfig)
│           │   ├── [x] Cards/ (CardCatalog 24+16+4, Rarity5Tier, K2CyclePity6to4, LegendaryCores)
│           │   ├── [x] Skills/ (K2ChainManager, EqualRandomConsume, DominantFallbackFirst, K2Idempotency)
│           │   ├── [x] Elements/ (ElementMatrix 8Systems, 4OpposingPairs theo BA 4.3)
│           │   ├── [x] Revival/ (ThreeLivesSystem, GhostState, Hearts10, Altar5s cumulative, Invuln2s)
│           │   ├── [x] Boss/ (BossEventOnce, ExpRefill, KillRewardKeepPercent)
│           │   ├── [x] FinalDuel/ (EndOfTickEvaluator ALIVE>=3/=2/=1/=0, TieBreaker Kills->Level->Damage->Draw)
│           │   └── [x] Bots/ (BotBrain 5-10Hz, Personalities, AutoFillSlots, 1+6 full match)
│           ├── Developer/
│           │   ├── [x] Developer.asmdef (#if DEVELOPMENT_BUILD || UNITY_EDITOR — Phase 1 Must-Have)
│           │   └── [x] DeveloperConsole/ (Host-Only: +EXP, +Level, PickCard, Add/Del K2, SpawnBoss, Die/Revive, AddBot, Cooldown, FPS/RAM/Ping)
│           ├── Presentation/
│           │   ├── [x] Presentation.asmdef
│           │   ├── [x] Camera/ (Orthographic90Camera 24x13.5)
│           │   ├── [x] Input/ (DualJoystick HoldAutoFire + TapAutoAim, K1/K2 Buttons, Upgrade/Card Keys)
│           │   ├── [x] UI/ (MainMenu tiếng Việt Solo 1+6/Host/Join+QR/Settings, Lobby, HUD, CardOffer, DirectionalIndicator, Results, Safe Area)
│           │   ├── [x] Animation/ (LowPolyVisualFactory procedural silhouettes NV01-NV04 + Boss Golem w/ crown + blob shadows; Pending art pass: KayKit)
│           │   ├── [x] VFX/ (VfxRingPool ERR_POOL_EXHAUSTED, ElementVfxPalette 8 hệ, ObjectPool)
│           │   └── [x] Audio/ (ProceduralSfxBank 10 SFX Groups, AudioManager voice cap & SaveSettings JSON)
│           ├── [x] Bootstrap/ (Bootstrap.asmdef, AppBootstrapper, SceneFlow Bootstrap->MainMenu->TestArena, -lanMode auto-redirect)
│           ├── [x] Scenes/ (Bootstrap.unity, MainMenu.unity, TestArena.unity URP Unlit + EditorBuildSettings)
│           └── Tests/
│               ├── [x] EditMode/ (Done: Core, Session, Networking <=1200B, LanHotfix, Arena, Chars, Stats, Combat, HostSmoothness, PcLanLaunch, EXP, Cards 102k engine, K1/K2 organic/Status, Revival, Boss, EndOfTick, BotAI, DevMode 106/106)
│               ├── [x] PlayMode/ (Done: LAN Host+Client + Timeout + DuplicateChar Combat + HostLocalPose + FullPcLoop + Mod4 EXP/Card/K1-Client/K2 + 4p/7p Fragmented EXP/Boss/Reconnect/DevHostOnly 10/10)
│               ├── [/] Integration/ (Done: Localhost UDP + 30 Cycles + PC 2-Process Smoke 2/2 + Team 2.6 LAN cơ bản 2 Android thật 2/7 30FPS 97ms | Pending: Retest Host mượt Team 3.1 trên 2 Android thật, Reconnect thật, tải 7 máy thật, QR Join)
│               └── [ ] Performance/ (Galaxy A12 FPS/RAM, Stress Tests ST-001..ST-015)
└── [/] Builds/ (Done: Android Minimal/2.5/2.6/3.0/3.1 + Arena_v1_0_0_rc1.apk 135.12MB 3-scene dual-ABI + Windows PC LAN Test ArenaPcTest.exe | Pending: 6C runtime wiring, test RC1 trên 2-7 Android thật & tối ưu Release <100 MB)
