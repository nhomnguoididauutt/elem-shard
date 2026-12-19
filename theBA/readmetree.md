# CÂY TIẾN ĐỘ DỰ ÁN (DYNAMIC PROGRESS TREE) - DO BA KHỞI TẠO & TASKER CẬP NHẬT

Cập nhật lần cuối: 2026-12-19 23:35:00
Trạng thái tổng quan: [33/65 Tasks Completed - 51%]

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
│           │   ├── [/] Discovery/ (Done RC1: UDP Subnet+Broadcast 1Hz + MulticastLock + Host IPv4 + 1-Tap Join + QR payload/matrix/paste | Pending 6C: Camera QR Scan + ERR_CAMERA_PERMISSION_DENIED fallback)
│           │   ├── [/] Commands/ (Done RC1: MoveInput + JoinPayload + TriggerK2Rpc + CardOffer/Select + DevCmd Reject | Pending UX-004: K2CastDto targetDistance + isAimingK2)
│           │   ├── [/] Snapshots/ (Done RC1: RoomSnapshot <=1200B compact + UTF-8 cap + ProjectileBatch 20Hz chunked + SessionToken + WorldProps + ExpSync Fragmented/Delta | Pending UX-007: Revival.PrivateHeartsSync riêng từng chủ sở hữu)
│           │   └── [/] Synchronization/ (Done RC1: 20Hz NetworkTick + AutoReconnect + RemotePoseInterpolator | Pending 6C: nối ClientMotionPredictor runtime sát tường & reconnect snap)
│           ├── Gameplay/
│           │   ├── [x] Gameplay.asmdef
│           │   ├── [/] Arena/ (Done RC1: Map80x80 base | Pending UX-006 phân tán điểm spawn & UX-008 tường nhỏ hơn nhiều hơn)
│           │   ├── [x] Characters/ (CharacterDefinition SO: Kiếm sĩ, Xạ thủ, Pháp sư, Sát thủ)
│           │   ├── [x] Stats/ (19StatsCalculator, MeleeProjectileConversion, ArmorCap75)
│           │   ├── [x] Movement/ (Movement360, GhostWallPassThrough)
│           │   ├── [x] Combat/ (DamageCalculator, BasicAttack, StatusEffects/DoT/CC, K1Skills, PlayerDamageTracker)
│           │   ├── [x] Projectiles/ (ProjectileSystem, WallBlock, Pierce, ExplosiveOrb, GroundZones)
│           │   ├── [x] Experience/ (ExpOrbTable, ExpCap 250+550N, ExpCurve 40+15(L-1) từ GameConfig)
│           │   ├── [x] Cards/ (CardCatalog 24+16+4, Rarity5Tier, K2CyclePity6to4, LegendaryCores)
│           │   ├── [/] Skills/ (Done RC1: K2ChainManager 8 hệ & idempotency | Pending UX-004: chế độ ngắm K2, preview phần tử chọn cuối, tầm riêng cho skill phụ)
│           │   ├── [x] Elements/ (ElementMatrix 8Systems, 4OpposingPairs theo BA 4.3)
│           │   ├── [/] Revival/ (Done RC1: 3 mạng + tế đàn 5s + bất tử 2s | Pending UX-007: đổi 10 tim chung thành 5 tim riêng mỗi người/ván)
│           │   ├── [/] Boss/ (Done RC1: spawn 1 lần + bù EXP + +1 cấp giữ % | Pending UX-005: điều tra đường sát thương Hỏa cầu x70 & đưa chỉ số Boss ra GameConfig)
│           │   ├── [x] FinalDuel/ (EndOfTickEvaluator ALIVE>=3/=2/=1/=0, TieBreaker Kills->Level->Damage->Draw)
│           │   └── [/] Bots/ (Done RC1: BotBrain 5-10Hz 1+6 full match | Pending UX-005: giảm độ khó Bot qua GameConfig)
│           ├── Developer/
│           │   ├── [x] Developer.asmdef (#if DEVELOPMENT_BUILD || UNITY_EDITOR — Phase 1 Must-Have)
│           │   └── [x] DeveloperConsole/ (Host-Only: +EXP, +Level, PickCard, Add/Del K2, SpawnBoss, Die/Revive, AddBot, Cooldown, FPS/RAM/Ping)
│           ├── Presentation/
│           │   ├── [x] Presentation.asmdef
│           │   ├── [x] Camera/ (Orthographic90Camera 24x13.5)
│           │   ├── [/] Input/ (Done RC1: DualJoystick HoldAutoFire + TapAutoAim | Pending UX-004: K2 aiming mode + tạm ngừng đánh thường + chưa chốt PC/cancel)
│           │   ├── [/] UI/ (Done RC1: MainMenu/Lobby/HUD/CardOffer/DirectionalIndicator/Results | Pending UX-001 Back/Exit, UX-002 fix chồng lớp & NullReferenceException, 6C áp dụng 4 trường SaveSettings)
│           │   ├── [x] Animation/ (LowPolyVisualFactory procedural silhouettes NV01-NV04 + Boss Golem w/ crown + blob shadows; Pending art pass: KayKit)
│           │   ├── [/] VFX/ (Done RC1: VfxRingPool unit test + ElementVfxPalette 8 hệ | Pending 6C nối pool runtime + trả pool khi Rematch & UX-003 hình ảnh/đường bay phân biệt từng chiêu)
│           │   └── [/] Audio/ (Done RC1: SaveSettings JSON + 5/10 SFX wired | Pending 6C: nối 5/10 SFX còn lại + chống phát lặp snapshot trùng)
│           ├── [x] Bootstrap/ (Bootstrap.asmdef, AppBootstrapper, SceneFlow Bootstrap->MainMenu->TestArena, -lanMode auto-redirect)
│           ├── [x] Scenes/ (Bootstrap.unity, MainMenu.unity, TestArena.unity URP Unlit + EditorBuildSettings)
│           └── Tests/
│               ├── [/] EditMode/ (Done RC1: 112/112 | Pending: test mới cho 6C & UX-001..UX-008 — cấm dùng test cũ đánh dấu pass)
│               ├── [/] PlayMode/ (Done RC1: 12/12 | Pending: test mới cho 6C & UX-001..UX-008 — cấm dùng test cũ đánh dấu pass)
│               ├── [/] Integration/ (Done: Localhost UDP + 30 Cycles + PC 2-Process Smoke 2/2 + Team 2.6 LAN cơ bản 2 Android thật 2/7 30FPS 97ms | Pending: test RC1 & UX mới trên 2-7 Android thật, Reconnect thật, camera QR)
│               └── [ ] Performance/ (Galaxy A12 FPS/RAM, Stress Tests ST-001..ST-015)
├── [/] Builds/ (Done: Android Minimal/2.5/2.6/3.0/3.1 + Arena_v1_0_0_rc1.apk 135.12MB 3-scene dual-ABI + Windows PC LAN Test ArenaPcTest.exe | Pending: bản RC mới sau 6C & UX-001..UX-008, test 2-7 Android thật & tối ưu Release <100 MB)
└── UX & 6C Playtest Backlog/
    ├── [ ] 6C-QR-Camera (Camera WebCamTexture + decoder kiểm thử từ ảnh mã thật + fallback IP khi ERR_CAMERA_PERMISSION_DENIED + sửa nhãn nút MainMenu)
    ├── [ ] 6C-Settings (Áp dụng JoystickSensitivity, ButtonScale, VibrationEnabled, QualityLevel vào TestArenaController & kiểm chứng sau restart)
    ├── [ ] 6C-Pred-VfxPool (Nối ClientMotionPredictor runtime sát tường/reconnect snap & VfxRingPool trả pool khi Rematch)
    ├── [ ] 6C-Sfx-Dedupe (Nối nốt BasicRanged, ExpPickup, LevelUp, BossSpawn, Revive & chống phát lặp khi nhận snapshot trùng)
    ├── [ ] UX-001 (Nút ← Về menu chính & Thoát rõ ràng trên LAN, Esc PC, Back Android, giải phóng socket gọn)
    ├── [ ] UX-002 (Điều tra Player.log sửa chồng lớp MainMenu/LAN & 0 NullReferenceException ở Dev Console)
    ├── [ ] UX-003 (Phân biệt hình dáng, đường bay, màu hệ & vùng nổ/trúng từng chiêu thay cho đạn cầu vàng chung)
    ├── [ ] UX-004 (Chế độ ngắm K2 bằng joystick phải, preview duy nhất theo kỹ năng chọn cuối, tầm riêng cho chiêu phụ — chờ chốt thả-cast/hủy & PC)
    ├── [ ] UX-005 (Chẩn đoán sát thương Boss kịch bản Hỏa cầu x70 trước khi cân HP; giảm độ khó Bot qua GameConfig kèm số đo trước/sau)
    ├── [ ] UX-006 (Phân tán vị trí xuất hiện đầu trận cho cả người & Bot trên bản đồ 80x80)
    ├── [ ] UX-007 (Bộ 5 tim riêng mỗi người/ván, chỉ ma chủ sở hữu thấy/nhặt qua Revival.PrivateHeartsSync, không mất/nhân đôi khi reconnect)
    └── [ ] UX-008 (Tường nhỏ hơn & nhiều hơn, đảm bảo lối đi/Bot/EXP/hiệu năng máy yếu)
