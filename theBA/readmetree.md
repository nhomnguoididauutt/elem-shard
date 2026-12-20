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
│           │   ├── [x] Boss/ (Done: spawn 1 lần + bù EXP + +1 cấp giữ % + UX-005 fix 6 hàm sát thương Boss + BossConfig thử nghiệm trong GameConfig — Pending duyệt cảm giác thực tế)
│           │   ├── [x] FinalDuel/ (EndOfTickEvaluator ALIVE>=3/=2/=1/=0, TieBreaker Kills->Level->Damage->Draw)
│           │   └── [x] Bots/ (Done: BotBrain 5-10Hz 1+6 full match + UX-005 config giảm độ khó Bot thử nghiệm trong GameConfig — Pending duyệt cảm giác thực tế)
│           ├── Developer/
│           │   ├── [x] Developer.asmdef (#if DEVELOPMENT_BUILD || UNITY_EDITOR — Phase 1 Must-Have)
│           │   └── [x] DeveloperConsole/ (Host-Only: +EXP, +Level, PickCard, Add/Del K2, SpawnBoss, Die/Revive, AddBot, Cooldown, FPS/RAM/Ping)
│           ├── Presentation/
│           │   ├── [x] Presentation.asmdef
│           │   ├── [x] Camera/ (Orthographic90Camera 24x13.5)
│           │   ├── [/] Input/ (Done RC1: DualJoystick HoldAutoFire + TapAutoAim | Pending UX-004: K2 aiming mode + tạm ngừng đánh thường + chưa chốt PC/cancel)
│           │   ├── [x] UI/ (Done: MainMenu/Lobby/HUD/CardOffer/DirectionalIndicator/Results + UX-001 Back/Exit + UX-002 fix chồng lớp & 0 NRE + 6C áp dụng 4 trường SaveSettings)
│           │   ├── [x] Animation/ (LowPolyVisualFactory procedural silhouettes NV01-NV04 + Boss Golem w/ crown + blob shadows; Pending art pass: KayKit)
│           │   ├── [x] VFX/ (Done: VfxRingPool runtime + RecycleAllVfx + ElementVfxPalette 8 hệ + UX-003 hình ảnh/VFX phân biệt từng chiêu)
│           │   └── [x] Audio/ (Done: SaveSettings JSON + 10/10 SFX wired + edge-triggered chống phát lặp snapshot trùng)
│           ├── [x] Bootstrap/ (Bootstrap.asmdef, AppBootstrapper, SceneFlow Bootstrap->MainMenu->TestArena, -lanMode auto-redirect)
│           ├── [x] Scenes/ (Bootstrap.unity, MainMenu.unity, TestArena.unity URP Unlit + EditorBuildSettings)
│           └── Tests/
│               ├── [x] EditMode/ (Done: 129/129 Passed — gồm 6C, UX-003/005/006/007/008, QR offline, K2 preview, low-poly/VFX/anim)
│               ├── [x] PlayMode/ (Done: 19/19 Passed, 0 NRE/Overflow — gồm PrivateHearts, K2ChainSync, Rematch, CardOffer, Password no-leak, 7-slot nographics)
│               ├── [/] Integration/ (Done: Localhost UDP + 30 Cycles + PC 2-Process Smoke 2/2 60FPS 0 NRE + Team 2.6 LAN cơ bản 2 Android thật 2/7 30FPS 97ms | Pending: test bản 6C/UX trên 2-7 Android thật, Reconnect thật, camera QR)
│               └── [ ] Performance/ (Galaxy A12 FPS/RAM, Stress Tests ST-001..ST-015)
├── [/] Builds/ (Done: Android Minimal/2.5/2.6/3.0/3.1 + Arena_v1_0_0_rc1.apk 135.12MB 3-scene dual-ABI + Windows PC LAN Test ArenaPcTest.exe mới | Pending: build APK RC mới sau 6C/UX, test 2-7 Android thật & tối ưu Release <100 MB)
└── UX & 6C Playtest Backlog/
    ├── [/] 6C-QR-Camera (Done: QrMatrixDecoder + CameraQrScannerGate + WebCamTexture trong MainMenu + fallback ERR_CAMERA_PERMISSION_DENIED + unit test giải mã ảnh QR thật | Pending: test camera trực tiếp trên điện thoại Android thật)
    ├── [x] 6C-Settings (Áp dụng JoystickSensitivity, ButtonScale, VibrationEnabled, QualityLevel vào TestArenaController & kiểm chứng sau restart)
    ├── [x] 6C-Pred-VfxPool (Nối ClientMotionPredictor runtime & VfxRingPool trả pool khi Rematch)
    ├── [x] 6C-Sfx-Dedupe (Nối nốt BasicRanged, ExpPickup, LevelUp, BossSpawn, Revive & chống phát lặp theo cạnh chuyển trạng thái)
    ├── [x] UX-001 (Nút ← Về menu chính & Thoát rõ ràng trên LAN, Esc PC, Back Android, giải phóng socket gọn)
    ├── [x] UX-002 (Fix chồng lớp MainMenu/LAN & 0 NullReferenceException khi chuyển scene / Dev Console)
    ├── [x] UX-003 (Phân biệt hình dáng, đường bay, màu hệ & vùng nổ/trúng từng chiêu thay cho đạn cầu vàng chung)
    ├── [ ] UX-004 (Chế độ ngắm K2 bằng joystick phải, preview duy nhất theo kỹ năng chọn cuối, tầm riêng cho chiêu phụ — chờ chốt thả-cast/hủy & PC)
    ├── [x] UX-005 (Sửa root-cause Boss 0.00 dmg + test Hỏa cầu x7 & x70 chain + giảm độ khó Boss/Bot thử nghiệm qua GameConfig — Pending duyệt cảm giác)
    ├── [x] UX-006 (Phân tán vị trí xuất hiện đầu trận SpawnRingRatio=0.72 cho cả người & Bot trên bản đồ 80x80)
    ├── [x] UX-007 (Bộ 5 tim riêng mỗi người/ván, chỉ ma chủ sở hữu thấy/nhặt qua Arena.PrivateHearts, không mất/nhân đôi khi reconnect)
    ├── [x] UX-008 (18 tường nhỏ <=4.0m, đảm bảo lối đi/Bot/EXP/hiệu năng máy yếu)
    ├── [x] UX-009 (Đổi nhân vật tái dựng đúng thân, vũ khí, hoạt ảnh NV01-NV04 khi đổi/chơi lại)
    ├── [x] UX-010 (Sàn phẳng màu be trơn, tường xanh vát cạnh nổi bật EXP/đạn/nhãn)
    ├── [x] UX-011 (Boss chỉ xuất hiện 1 lần khi tổng EXP trên sân <= 20%, bỏ hẹn giờ 120s)
    ├── [x] UX-012 (Lớp khiên bao quanh thân + thanh khiên riêng + chớp hấp thụ, tách tàng hình NV04)
    ├── [x] UX-013 (Người sống sót cuối cùng thắng #1 kể cả Bot; tách nhãn [NGƯỜI SỐNG SÓT] vs [PHÂN HẠNG TICK CUỐI])
    ├── [x] UX-014 (Viền hitbox mảnh trên mặt đất khớp đúng tâm & bán kính DefaultCharacterRadius Host xét trúng)
    ├── [x] UX-015 (Tạo hình Hồn ma riêng trắng-xanh chỉ chủ nhân thấy, ẩn điều khiển tấn công/nâng cấp khi là ma)
    └── [/] UX-016 (VFX 8 hệ rõ hướng bay đầu/đuôi, vùng AoE viền rõ lòng mờ, phản hồi điểm trúng — chờ duyệt chơi thử bản PlaytestUX)
