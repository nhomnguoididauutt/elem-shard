# CÂY TIẾN ĐỘ DỰ ÁN (DYNAMIC PROGRESS TREE) - DO BA KHỞI TẠO & TASKER CẬP NHẬT

Cập nhật lần cuối: 2026-12-19 21:09:00
Trạng thái tổng quan: [22/53 Tasks Completed - 42%]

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
│           │   ├── [/] Discovery/ (Runtime: UDP Subnet+Broadcast 1Hz + MulticastLock + Host IPv4 + 1-Tap Join | Pending Phase 2: QR Entry)
│           │   ├── [/] Commands/ (Runtime: MoveInput + JoinPayload done | DTO+Guard only chờ Module 4: TriggerK2Rpc, CardRpc)
│           │   ├── [/] Snapshots/ (Runtime: RoomSnapshot + SessionToken done | Chờ Module 3-5: WorldSnapshot/FullReconnectSnapshot kèm lastProcessedInputSeq & lastProcessedK2Seq)
│           │   └── [/] Synchronization/ (Runtime: 20Hz NetworkTick + AutoReconnect done | Cần triển khai thêm: Client-Side Prediction, Replay unconfirmed inputs, Reconciliation, Event ID dedupe & Interpolation)
│           ├── Gameplay/
│           │   ├── [x] Gameplay.asmdef
│           │   ├── [x] Arena/ (Map80x80, WallCollision, SpawnPoints)
│           │   ├── [x] Characters/ (CharacterDefinition SO: Kiếm sĩ, Xạ thủ, Pháp sư, Sát thủ)
│           │   ├── [x] Stats/ (19StatsCalculator, MeleeProjectileConversion, ArmorCap75)
│           │   ├── [x] Movement/ (Movement360, GhostWallPassThrough)
│           │   ├── [/] Combat/ (Done: DamageCalculator, BasicAttack, PlayerDamageTracker | Pending: StatusEffects, K1Skills)
│           │   ├── [/] Projectiles/ (Done: ProjectileSystem, WallBlock, Pierce, ExplosiveOrb | Pending: K2 AOE Skills)
│           │   ├── [ ] Experience/ (ExpOrbTable, ExpCap 250+550N, ExpCurve 40+15(L-1) từ GameConfig)
│           │   ├── [ ] Cards/ (CardDatabase SO, Rarity5Tier, K2CyclePity6to4, LegendaryCores)
│           │   ├── [ ] Skills/ (K2ChainManager, EqualRandomConsume, DominantFallbackFirst, K2Idempotency)
│           │   ├── [ ] Elements/ (ElementMatrix8Systems SO, 4OpposingPairs)
│           │   ├── [ ] Revival/ (ThreeLivesSystem, GhostState, Hearts10, Altar5s, Invuln2s)
│           │   ├── [ ] Boss/ (BossEventOnce, ExpRefill, KillRewardKeepPercent)
│           │   ├── [ ] FinalDuel/ (EndOfTickEvaluator ALIVE>=3/=2/=1/=0, TieBreaker Kills->Level->Damage->Draw)
│           │   └── [ ] Bots/ (BotBrain 5-10Hz, Personalities, AutoFillSlots)
│           ├── Developer/
│           │   ├── [ ] Developer.asmdef (#if DEVELOPMENT_BUILD || UNITY_EDITOR — Phase 1 Must-Have)
│           │   └── [ ] DeveloperConsole/ (Host-Only: +EXP, +Level, PickCard, Add/Del K2, SpawnBoss, Die/Revive, AddBot, Cooldown, FPS/RAM/Ping)
│           ├── Presentation/
│           │   ├── [ ] Presentation.asmdef
│           │   ├── [x] Camera/ (Orthographic90Camera 24x13.5)
│           │   ├── [/] Input/ (Done: DualJoystick HoldAutoFire + TapAutoAim | Pending: K1/K2 Buttons)
│           │   ├── [ ] UI/ (MainMenu, HostJoin, Lobby, HUD, CardOffer, DirectionalIndicator, Results)
│           │   ├── [ ] Animation/ (Graybox & KayKit Animator Controllers)
│           │   ├── [ ] VFX/ (ObjectPool, 8ElementVFX, HitVFX)
│           │   └── [ ] Audio/ (10 SFX Groups & SaveSettings)
│           ├── [ ] Bootstrap/ (Bootstrap.asmdef, AppBootstrapper, SceneFlow)
│           ├── [/] Scenes/ (Done: TestArena.unity URP Unlit + Walls 80x80 + 4 Chars + Dual Joysticks | Pending: Bootstrap, MainMenu, Lobby, Arena)
│           └── Tests/
│               ├── [/] EditMode/ (Done: Core, Session, Networking, LanHotfixRegression, Arena, Characters, Stats, Combat, HostSmoothness 77/77 | Pending: EXP, Cards 100k, K2, Revival, Boss, EndOfTick)
│               ├── [/] PlayMode/ (Done: LAN Host+Client + Timeout + DuplicateChar Combat + HostLocalPose 7/7 | Pending: Bot6v1, DevConsoleHostOnly)
│               ├── [/] Integration/ (Done: Localhost UDP + 30 Cycles + Team 2.6 LAN cơ bản 2 Android thật 2/7 30FPS 97ms | Pending: Retest Host mượt Team 3.1 trên 2 Android thật, Reconnect thật, tải 7 máy thật, QR Join)
│               └── [ ] Performance/ (Galaxy A12 FPS/RAM, Stress Tests ST-001..ST-015)
└── [/] Builds/ (Done: Minimal 75.68 MB + Team 2.5 107.05 MB + Team 2.6 134.81 MB + Team 3.0 134.86 MB + Team 3.1 SmoothHost 135.41 MB IL2CPP ARM64+ARMv7 | Pending: retest 3.1 trên 2 Android thật & tối ưu Release <100 MB)
