# CÂY TIẾN ĐỘ DỰ ÁN (DYNAMIC PROGRESS TREE) - DO BA KHỞI TẠO & TASKER CẬP NHẬT

Cập nhật lần cuối: 2026-12-19 15:52:00
Trạng thái tổng quan: [7/53 Tasks Completed - 13%]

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
│   ├── [/] Packages/manifest.json (Đã có Unity 6000.7.1f1 LTS, URP, Input System, Test Framework | Pending Team 2: NGO 3.3.1, Unity Transport)
│   ├── [/] ProjectSettings/ (Đã cấu hình & verify APK: Android API 28-37, IL2CPP, ARM64/ARMv7, Landscape, ES3.1, ETC2 | Pending Team 2: ACCESS_LOCAL_NETWORK)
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
│           │   ├── [ ] Session.asmdef
│           │   ├── [ ] Rooms/ (RoomSession, PasswordHashSHA256, Capacity 2-7)
│           │   ├── [ ] Players/ (PlayerSlot, DuplicateCharacterSupport, LastProcessedK2Seq)
│           │   ├── [ ] Match/ (MatchStateMachine: 7 trạng thái, Countdown 3s, Loading 15s)
│           │   └── [ ] Reconnection/ (SlotReservation30s, BotTakeover)
│           ├── Networking/
│           │   ├── [ ] Networking.asmdef
│           │   ├── [ ] Transport/ (NGO 3.3.1 + UnityTransport UDP LAN)
│           │   ├── [ ] Discovery/ (UdpLanDiscovery Broadcast 1Hz, IP & QR Entry)
│           │   ├── [ ] Commands/ (CharacterCommandDto Unreliable [Move/Aim/K1], TriggerK2Rpc Reliable duy nhất, CardRpc)
│           │   ├── [ ] Snapshots/ (WorldSnapshot, FullReconnectSnapshot kèm lastProcessedK2Seq)
│           │   └── [ ] Synchronization/ (NetworkTick20Hz, Interpolation)
│           ├── Gameplay/
│           │   ├── [ ] Gameplay.asmdef
│           │   ├── [ ] Arena/ (Map80x80, WallCollision, SpawnPoints)
│           │   ├── [ ] Characters/ (CharacterDefinition SO: Kiếm sĩ, Xạ thủ, Pháp sư, Sát thủ)
│           │   ├── [ ] Stats/ (19StatsCalculator, MeleeProjectileConversion, ArmorCap75)
│           │   ├── [ ] Movement/ (Movement360, GhostWallPassThrough)
│           │   ├── [ ] Combat/ (DamageCalculator, BasicAttack, StatusEffects, K1Skills, PlayerDamageTracker)
│           │   ├── [ ] Projectiles/ (ProjectileSystem, HitDetection, AreaDamage)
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
│           │   ├── [ ] Camera/ (Orthographic90Camera 24x13.5)
│           │   ├── [ ] Input/ (DualJoystick HoldAutoFire + TapAutoAim, K1/K2 Buttons)
│           │   ├── [ ] UI/ (MainMenu, HostJoin, Lobby, HUD, CardOffer, DirectionalIndicator, Results)
│           │   ├── [ ] Animation/ (Graybox & KayKit Animator Controllers)
│           │   ├── [ ] VFX/ (ObjectPool, 8ElementVFX, HitVFX)
│           │   └── [ ] Audio/ (10 SFX Groups & SaveSettings)
│           ├── [ ] Bootstrap/ (Bootstrap.asmdef, AppBootstrapper, SceneFlow)
│           ├── [ ] Scenes/ (Bootstrap, MainMenu, Lobby, Arena, TestArena)
│           └── Tests/
│               ├── [/] EditMode/ (Core, Session, Stats, Combat, EXP, Cards 100k, K2 Idempotency, Revival, Boss, EndOfTick)
│               ├── [ ] PlayMode/ (LobbyFlow, DualJoystick, Bot6v1, Reconnect30s, DevConsoleHostOnly)
│               ├── [ ] Integration/ (LAN 2-7 Devices, QR Join, 30 Room Cycles)
│               └── [ ] Performance/ (Galaxy A12 FPS/RAM, Stress Tests ST-001..ST-015)
└── [/] Builds/ (Đã build & verify APK tối thiểu IL2CPP ARM64+ARMv7 | Pending: kiểm thử trên thiết bị thật)
