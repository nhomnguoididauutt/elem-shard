# readmeteam6.md — Module 6A: Core Loop Scene Flow, SaveSettings, QR, Prediction/Interpolation, Chunked Projectiles, Low-Poly Visuals, VFX/SFX & Stress Tests
Tạo bởi: /thetasker
Ngày: 2026-12-19
Team: 6
Feature: Module 6A — Luồng hoàn chỉnh (`Bootstrap -> MainMenu -> TestArena -> Results -> Lobby`), Chơi đơn `1 người + 6 Bot`, `SaveSettings` JSON, QR phòng thuần C# (ISO/IEC 18004, không chứa mật khẩu), `ClientMotionPredictor` + `RemotePoseInterpolator`, tách luồng đạn 20Hz `ProjectileBatchCodec` (xử lý đạn vô hình của Codex), `LowPolyVisualFactory` (`< 300 tris`/nhân vật), `VfxRingPool` + `ElementVfxPalette` 8 hệ, 10 nhóm SFX PCM nội bộ, `Docs/THIRD_PARTY_LICENSES.md` và Stress Tests `ST-002/003`, `ST-005`, `ST-010`

---

## Task List

### Task 6.1: Viết TDD EditMode Tests & Sửa Rủi Ro Đạn Vô Hình Của Codex (`ProjectileBatchCodec` + UTF-8 Cap)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:20]
```text
- Networking/Snapshots/RoomSnapshotCodec.cs: UTF-8 length cap (RoomName 24, DisplayName 16) keeping header + 7 worst-case Vietnamese slots strictly <= 1200B; 0 projectiles sent inside RoomSnapshot
- Networking/Snapshots/ProjectileBatchCodec.cs: dedicated 20Hz UnreliableSequenced chunked stream (<= 1200B/chunk, 30 proj/chunk) + ProjectileBatchAssembler (same-tick commit, rejects stale ticks, never erases active visuals on dropped chunk)
- Module6PresentationAndStressTests.cs: 6/6 tests Passed incl. 7 long UTF-8 slots <= 1200B and ALL 60 projectiles incl. ID #60 at X=0.5m
EditMode (Tools\Test-Core.ps1): result: Passed | total: 112 | passed: 112 | failed: 0 | skipped: 0 | CS0618: 0
Report: D:\du an\appandroi\Builds\Tests\20261219-221943-130.xml
```

### Task 6.2: Triển khai `SaveSettings` JSON, QR Code Thuần C# & `ClientMotionPredictor`/`RemotePoseInterpolator`
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:20]
```text
- Presentation/Settings/SaveSettings.cs: settings.json save/load, clamps FpsCap {30,60}, SfxVolume [0,1], QualityLevel [0,2], JoystickSensitivity [0.5,2], ButtonScale [0.8,1.5], ERR_SETTINGS_IO_FAILED fallback + PendingSceneLaunch static bridge
- Networking/Discovery/RoomQrPayload.cs & QrMatrixEncoder.cs: arena-lan://join?... without password/hash, ERR_QR_MALFORMED / ERR_VERSION_MISMATCH, pure-C# ISO/IEC 18004 ECC-L V1-V6 matrix generator
- Networking/Synchronization/ClientMotionPredictor.cs: wall-clamped prediction, smooth reconcile <2.5m / snap >=2.5m, RemotePoseInterpolator snap >3.5m
```

### Task 6.3: Triển khai `Game.Presentation` (Low-Poly Visuals, `VfxRingPool` 8 Hệ, 10 Nhóm SFX) & Tài liệu Giấy phép
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:20]
```text
- Presentation/Visuals/LowPolyVisualFactory.cs: distinct NV01-NV04 silhouettes + weapons + flat blob shadows (<300 tris/hero, URP Unlit, zero dynamic shadows), crowned Boss Golem
- Presentation/VFX/VfxRingPool.cs: fixed-capacity ring buffer recycling oldest on ERR_POOL_EXHAUSTED + ElementVfxPalette (8 BA elements)
- Presentation/Audio/ProceduralSfxBank.cs & AudioManager.cs: 10 synthesized PCM SFX groups (22050 Hz, 8-voice cap, respects SfxVolume)
- Docs/THIRD_PARTY_LICENSES.md: full provenance & license audit (0 paid assets, 0 unverified external files)
```

### Task 6.4: Triển khai `Game.Bootstrap` (`Bootstrap.unity`, `MainMenu.unity`, `TestArena.unity`) & PlayMode 12/12
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:23]
```text
GameSceneFlowBuilder.BuildAllScenes: EXIT_CODE=0 (Bootstrap.unity, MainMenu.unity, TestArena.unity + EditorBuildSettings)
PlayMode (team6_playmode.xml): EXIT_CODE=0 | Total=12 Passed=12 Failed=0 Skipped=0 | OverflowException count: 0
  - SoloPlayerWithSixBots_FullLoop_StartToResults_AndReturnToLobby : Passed
  - HostQrPayload_ConnectsPasswordRoomClient_AndAll60ProjectileIdsSyncOverUdp (exact 60-ID HashSet + dangerous #60 at X=0.5m) : Passed
```

### Task 6.5: Rebuild 3-Scene Windows Mono, PC 2-Instance Smoke Test & Post-Build EditMode 112/112
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:26]
```text
Start-LanPcTest.ps1 -SmokeTest -HostChar NV02 -ClientChar NV02:
  [Start-LanPcTest] Built ArenaPcTest.exe in 118.57s.
  [SMOKE CYCLE 1 PASSED] state=FinalDuel | launchToPlaying=13.07s | slots=2/7 | hostChar=NV02 | clientChar=NV02 | hostFps=60 | clientFps=60 | clientPing=114ms
  [SMOKE CYCLE 2 PASSED] state=FinalDuel | launchToPlaying=12.35s | slots=2/7 | hostChar=NV02 | clientChar=NV02 | hostFps=59 | clientFps=60 | clientPing=109ms
PC SMOKE EXIT: 0
```
**Post-Windows-build EditMode (`Tools\Test-Core.ps1`):**
```text
result: Passed | total: 112 | passed: 112 | failed: 0 | skipped: 0
Report: D:\du an\appandroi\Builds\Tests\20261219-222600-850.xml
```

### Task 6.6: Stress Tests Tự Động (`ST-002/003`, `ST-005`, `ST-010`)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:26]
```text
Module6PresentationAndStressTests.Stress_ST002_ST005_ST010_SevenDuplicateMages_ThirtyCycles_AndOneHourSimulation:
  - ST-002/003: 7 duplicate NV03 casting 5-skill K2 chains simultaneously next to Boss after EXP refill (0 exceptions)
  - ST-005: 30 consecutive ResetAllForNewMatch cycles (0 leaked orbs/projectiles/rankings)
  - ST-010: 1200 fast-forward bot/combat ticks (0 NaN PosX/PosZ/CurrentHp, 0 exceptions)
```

### Task 6.7: Đóng gói APK Nội Bộ `Arena_v1_0_0_rc1.apk` (3 Scene, IL2CPP Dual-ABI) & Hồi Quy Sau Build
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 23:30]
```text
[AndroidBuildBuilder] Result=Succeeded Scenes=Assets/_Game/Scenes/Bootstrap.unity,Assets/_Game/Scenes/MainMenu.unity,Assets/_Game/Scenes/TestArena.unity
Output: D:\du an\appandroi\Builds\Android\Development\Arena_v1_0_0_rc1.apk (141,683,082 bytes / 135.12 MB)
DurationSec=3495.61 | Errors=0 | Warnings=8 | Log: Builds/Reports/android_v1_0_0_rc1_build.log
APK contents verified: lib/arm64-v8a/libil2cpp.so=True | lib/armeabi-v7a/libil2cpp.so=True | AndroidManifest.xml=True
All 5 prior APKs preserved untouched.
Post-Android-build EditMode (Tools\Test-Core.ps1): result: Passed | total: 112 | passed: 112 | failed: 0 | skipped: 0
Report: D:\du an\appandroi\Builds\Tests\20261219-232855-085.xml
```

---

## Merge Notes
- Xử lý triệt để cảnh báo **đạn vô hình** của Codex bằng cách tách `Arena.ProjectileBatch` (`20Hz UnreliableSequenced`, chunk `<= 1200B`, `ProjectileBatchAssembler` không trộn tick / không xóa sớm khi rớt chunk), giới hạn UTF-8 trong `RoomSnapshotCodec` và xác minh **chính xác tập 60 ID đạn** (gồm ID nguy hiểm #60 ở `X=0.5m`) qua cả EditMode lẫn PlayMode UDP thật.
- Tách sạch đồ thị assembly (`Game.Presentation` độc lập với `Game.Networking.Unity`, cầu nối `PendingSceneLaunch` trong `Game.Presentation`), 0 circular dependency.
- Smoke test 3 scene trên PC cho thấy `hostFps=60 | clientFps=60` (từ `59–60 FPS`), chứng minh `Bootstrap.unity` đã chạy đầu tiên, nạp `SaveSettings` (`FpsCap=60`), phát hiện `-lanMode` và tự chuyển thẳng vào `TestArena.unity`.
- Ghi nhận đầy đủ nguồn và giấy phép trong `Docs/THIRD_PARTY_LICENSES.md` (100% first-party/Unity official, 0 asset trả phí).
- **Chưa nối runtime (ghi rõ Pending — chuyển sang Milestone 6C theo review `b421076` của Codex, KHÔNG quảng cáo trước):**
  1. Quét QR bằng camera thật (`WebCamTexture` + decoder + fallback `ERR_CAMERA_PERMISSION_DENIED`) — RC1 mới có tạo QR `Texture2D`, sao chép và dán chuỗi payload kèm hộp mật khẩu.
  2. Áp dụng thực tế `JoystickSensitivity`, `ButtonScale`, `VibrationEnabled`, `QualityLevel` vào `TestArenaController` (mới lưu/đọc JSON, áp dụng `FpsCap` và shadows).
  3. Nối `ClientMotionPredictor` vào di chuyển Client cục bộ và `VfxRingPool` vào spawning VFX thực tế (mới có unit test).
  4. Nối 5/10 nhóm SFX còn lại (`BasicRanged`, `ExpPickup`, `LevelUp`, `BossSpawn`, `Revive` — đã nối `BasicMelee`, `HitImpact`, `K1Cast`, `K2Cast`, `UiClick`).
- **Đã hoàn tất đóng gói APK nội bộ `Arena_v1_0_0_rc1.apk`** (`135.12 MB`, dual-ABI, 3 scene, không ký phát hành, không push). Xem `Docs/RELEASE_CANDIDATE_V1_0_0_RC1.md`.
- **Giữ nguyên Pending trên thiết bị Android thật:** đo FPS/RAM/60 phút trên Galaxy A12, tải 7 điện thoại thật, Wi-Fi reconnect 30s thật, cảm ứng UI Module 4–6, camera quét QR thật, RTT steady-state (`109–114 ms` trên PC loopback là mẫu khởi động), và đánh giá mỹ thuật/âm thanh từ chủ dự án.

## QA Verification
Tester: /theqa (ISTQB)
Date: 2026-12-19

### Test Matrix
| TC ID | Suite | Input | Expected | Actual | Status | Terminal Log | Notes |
|-------|-------|-------|----------|--------|--------|--------------|-------|
| TC-601 | Happy Path | `SaveSettings` round-trip; `Bootstrap->MainMenu->TestArena`; Solo `1+6 Bot` chơi tới `Results -> Lobby`; QR phòng có mật khẩu kết nối qua UDP; Low-Poly rigs & 10 SFX | Lưu/nạp đúng JSON, luồng hoàn chỉnh, QR không lộ mật khẩu, 3 scene build & chuyển `-lanMode` | Đạt 100% EditMode, PlayMode & PC smoke | PASSED | `112/112 EditMode; 12/12 PlayMode; Built ArenaPcTest.exe in 118.57s` | Reports `20261219-222600-850.xml`, `team6_playmode.xml` |
| TC-602 | Boundary | 7 slot tên tiếng Việt UTF-8 rất dài `<=1200B`; 60 đạn chunk `<=1200B` (gồm ID #60 gần Client); `VfxRingPool` tràn capacity; `ClientMotionPredictor` blend/snap; `ST-002/003`, `ST-005` 30 chu kỳ, `ST-010` 1200 ticks | Không vượt `1200B`, đủ 60 ID chính xác, recycle cũ nhất (`ERR_POOL_EXHAUSTED`), 0 NaN/leak | Tất cả đạt đúng biên, `0 OverflowException` | PASSED | `OverflowException count: 0; expectedIds.SetEquals(actualIds): True` | Khắc phục dứt điểm rủi ro đạn vô hình |
| TC-603 | Security | QR chứa mật khẩu; QR sai format/sai `protocolVersion`; JSON cài đặt hỏng; chunk đạn cũ trộn tick mới | Không lộ pass/hash trong QR, trả đúng `ERR_QR_MALFORMED`, `ERR_VERSION_MISMATCH`, `ERR_SETTINGS_IO_FAILED`, từ chối chunk cũ | 100% được chặn an toàn | PASSED | `Module6PresentationAndStressTests: 6/6 Passed (in 112/112)` | Không có DLL bên thứ ba |
| TC-604 | Data Integrity | Đầy đủ `Docs/THIRD_PARTY_LICENSES.md`; PC 2-process 3-scene smoke `NV02/NV02` (`Bootstrap` -> `TestArena`); post-Windows-build EditMode | 0 asset không rõ giấy phép, 2/2 smoke cycles `FinalDuel` áp dụng `60 FPS` cap, EditMode giữ `112/112` | Đạt 100% cả 3 tiêu chí | PASSED | `PC SMOKE EXIT: 0 (60/60 FPS, 13.07s/12.35s); 112/112 Passed` | RTT `109-114ms` là mẫu loopback khởi động |

### Kết Luận
**MODULE 6A AUTOMATED + 3-SCENE PC VERIFIED — READY FOR MILESTONE 6B RC APK** — Toàn bộ **4/4 suites ISTQB**, **112/112 EditMode** (pre & post-Windows-build, `0 CS0618`), **12/12 PlayMode** (`0 OverflowException`, exact 60-ID projectile set), và **2/2 chu kỳ PC 2-instance 3-scene** đều đạt `PASSED` với log terminal thực tế:
```text
EDITMODE: 112/112 Passed (failed: 0, skipped: 0, CS0618: 0) | Report: 20261219-222600-850.xml
PLAYMODE: 12/12 Passed (failed: 0, skipped: 0, OverflowException: 0) | Report: team6_playmode.xml
3-SCENE PC BUILD: ArenaPcTest.exe in 118.57s | PC SMOKE: 2/2 Passed (60 FPS cap active, 13.07s/12.35s)
```
*(Chuyển sang **Milestone 6B — Build APK nội bộ `Arena_v1_0_0_rc1.apk`** gom trọn Modules 1–6A.)*

---
*Status tổng thể: HOÀN TẤT MODULE 6A — 6/6 tasks tự động (112/112 EditMode, 12/12 PlayMode, PC 2/2 Passed)*

---

## Milestone 6C + UX-001..003, UX-005..008 (PC Verification — Chưa Build APK)

### 1. Hạng mục đã hoàn tất & kiểm chứng thực tế
- **UX-001 & UX-002 (Điều hướng & Fix chồng lớp/NRE):**
  - Chặn tạo trùng `TestArenaController` (`ERR_UI_STACK_CONFLICT`), thống nhất `ReturnToMainMenu()` dừng session, dọn visual, hủy `DontDestroyOnLoad` `LanTestRoot` trước khi `SceneManager.LoadScene("MainMenu")`.
  - Bổ sung `← Về menu chính`, `Thoát game`, xử lý `Esc` (PC) / `Back` (Android) theo thứ tự modal.
- **UX-005 (Root-cause Boss 0.00 damage & cân bằng thử nghiệm Boss/Bot):**
  - Nguyên nhân gốc: `_boss.State` không nằm trong `_combatants`, khiến 6 hàm sát thương (`DealRadialDamage`, `ExecuteLineInstant`, `ExecuteChainLightning`, `ExecuteConeSlow`, `StepGroundZones`, `ExecuteMeleeArc`) bỏ qua Boss (`0.00` dmg). Đã bổ sung kiểm tra `_boss.State` (`BossHitRadius = 1.15f`) và bộ đếm `BossHitsAccepted` / `BossTotalDamageAccepted`.
  - Số đo chẩn đoán thực tế (EditMode `20261220-000629-302.xml`):
    - `[UX-005 FIREBALL CHAIN x70] CastSkills=70 SpawnedProj=70 RemainingEntries=69 BossInitialHp=790,0 BossHitsAccepted=30 BossTotalDamageAccepted=810,0 BossAlive=False CasterLevel=2`
    - `[UX-005 SINGLE-ENTRY FIREBALL x7 CASTS] BossInitialHp=790,0 BossRemainingHp=601,0 BossHitsAccepted=7 BossTotalDamageAccepted=189,0` (7 × 27.0 sau giáp `BossArmor=20`)
    - `[UX-005 MeleeArc] Hits=1 Dmg=16,0` | `[UX-005 LineInstant] Hits=1 Dmg=22,0` | `[UX-005 ConeSlow] Hits=1 Dmg=25,0` | `[UX-005 GroundLineDot] Hits=3 Dmg=12,0`
  - **Bảng thông số Boss & Bot thử nghiệm trong `GameConfig` (Pending người dùng duyệt):**
    | Tham số | Trước | Thử nghiệm hiện tại |
    |---|---|---|
    | `BossMaxHpBase` / `BossHpPerPlayer` / `BossArmor` | `1200` / `200` / `35` | `550` / `120` / `20` |
    | `BossAttackDamage` / `BossMoveSpeed` / `BossAttackRange` / `BossAttackInterval` | `35` / `5.5` / `3.2` / `0.9` | `28` / `4.2` / `2.8` / `1.15` |
    | `BotMinDecisionInterval` / `BotMaxDecisionInterval` | `0.10` / `0.20` | `0.22` / `0.42` |
    | `BotAimSpreadDeg` / `BotAttackChance` | `5` / `0.90` | `14` / `0.65` |
    | `SpawnRingRatio` | `0.45` | `0.72` |
- **UX-006 & UX-008:** Phân tán vị trí xuất hiện đầu trận trên vòng ngoài (`SpawnRingRatio=0.72`) và thay bố cục thành 18 tường nhỏ (`<= 4.0m`).
- **UX-007 (5 tim riêng mỗi người/ván):** `HeartsRequired=5`, mỗi tim có `OwnerPlayerId`, đồng bộ riêng từng client qua `Arena.PrivateHearts` (không broadcast trong `WorldProps`), chỉ hiện cho chủ sở hữu khi ở trạng thái `Ghost`, không respawn khi reconnect, khóa khi `FinalDuel`.
- **UX-003 (Hình ảnh & VFX phân biệt theo chiêu):** 8 dạng projectile (`EncodeProjectileVisualKind` + `ApplyProjectileVisual`) và 6 nhóm combat VFX (`MeleeSlash`, `RangedShot`, `LightningBeam`, `GroundZone`, `Explosion`, `SkillCast`).
- **6C Runtime Wiring:** Đã nối `JoystickSensitivity`, `ButtonScale`, `VibrationEnabled` (haptic mobile), `QualityLevel` (giới hạn VFX); `VfxRingPool<ActiveVfxInstance>` + `RecycleAllVfx()`; `ClientMotionPredictor` cho client cục bộ; 5/10 SFX còn lại (`BasicRanged`, `ExpPickup`, `LevelUp`, `BossSpawn`, `Revive`) chống phát lặp theo cạnh chuyển trạng thái; sửa nhãn QR trung thực trên `MainMenu`.

### 2. Bằng chứng Terminal Thực Tế (ISTQB)
```text
# EditMode Regression (Post-Build): Tools\Test-Core.ps1
result  : Passed
total   : 120
passed  : 120
failed  : 0
skipped : 0
Report: D:\du an\appandroi\Builds\Tests\20261220-000629-302.xml
CS0618_Count=0

# PlayMode Integration: Builds\Tests\team6c_ux_playmode.xml
ExitCode=0
Total=14 Passed=14 Failed=0 Skipped=0
Log_NRE_or_Overflow=0

# PC 2-Instance LAN Smoke Test: Tools\Start-LanPcTest.ps1 -SmokeTest -HostChar NV02 -ClientChar NV02
[SMOKE CYCLE 1 PASSED] state=FinalDuel | launchToPlaying=26.39s | slots=2/7 | hostChar=NV02 | clientChar=NV02 | hostFps=60 | clientFps=60 | clientPing=106ms
[SMOKE CYCLE 2 PASSED] state=FinalDuel | launchToPlaying=12.58s | slots=2/7 | hostChar=NV02 | clientChar=NV02 | hostFps=60 | clientFps=60 | clientPing=175ms
PlayerLog=C:\Users\lamco\AppData\LocalLow\DefaultCompany\Game\Player.log NRE_or_Overflow=0
```

### 3. Cập nhật 6C-QR-Camera & Nền chung UX-004 (Chưa Build APK)
- **`QrMatrixDecoder` + `CameraQrScannerGate` + `WebCamTexture` (`MainMenuController`):**
  - Giải mã ISO/IEC 18004 Byte-mode QR (Versions 1..6, 4 hướng xoay 0°/90°/180°/270°) trực tiếp từ ảnh grayscale của `QrMatrixEncoder` và frame `WebCamTexture` ở nhịp 5Hz, có dừng/hủy `WebCamTexture` gọn khi đóng modal hoặc đổi scene.
  - Khi từ chối quyền camera hoặc không có thiết bị camera → trả `ERR_CAMERA_PERMISSION_DENIED` và giữ fallback dán mã QR / Danh sách phòng LAN hoạt động ngay.
- **`K2AimPreviewModel` (phần nền chung độc lập của UX-004):**
  - Chọn kỹ năng thêm gần nhất trong `K2Chain`, tính tầm/bán kính/góc nón riêng theo từng kỹ năng, và trả cờ tạm ngừng đánh thường khi đang ngắm K2 (chưa triển khai thao tác thả-cast/hủy và ngắm PC vì chưa chốt).
```text
# EditMode (6C-QR-Camera + UX-004 shared): Tools\Test-Core.ps1
result  : Passed
total   : 123
passed  : 123
failed  : 0
skipped : 0
Report: D:\du an\appandroi\Builds\Tests\20261220-001331-461.xml

# PlayMode Regression: Builds\Tests\team6c_qr_playmode.xml
ExitCode=0
Total=14 Passed=14 Failed=0 Skipped=0
Log_NRE_or_Overflow=0 CS0618=0
```

### 4. Gói Nâng Cấp Đồ Họa, UI Tiếng Việt & Ổn Định PC (`09151eb` → `5e47265` — Chưa Build APK)
- **Đã hoàn tất & kiểm chứng trên PC:**
  - Tạo hình 3D low-poly rõ nét từ góc nhìn 90° cho `NV01–NV04`, `Boss Golem`, vũ khí (`LowPolyVisualFactory.cs`) + tích hợp đủ **56 icon PNG** (`Game/Assets/Resources/ArenaIcons/*.png`, `ArenaIconRegistry.cs`).
  - Hiệu ứng chiến đấu 8 hệ (`ElementalVfxProfile.cs`), bản đồ Bước 5.3 (sàn lát nhẹ, tường vát cạnh, tinh thể EXP, tim 2 thùy, tế đàn 3 tầng) và hoạt ảnh nhân vật Bước 5.2 (`ProceduralCharacterAnimator.cs`).
  - Hoàn thiện HUD & UI tiếng Việt trên `MainMenu`, `Settings`, `Lobby`, `Find LAN` (che mật khẩu `*`, 0 rò rỉ log), `CardOffer` (1280×720 & 1600×720), `Results` (cô lập nền che mờ, bỏ nút trùng) & `Rematch`.
  - Đồng bộ `Arena.K2ChainSync` per-client qua UDP với `SyncVersion` đơn điệu, chống gửi lặp FNV-1a, `ReliableFragmentedSequenced` cho chuỗi dài, không cắt 1024 lá.
```text
# Tổng kết kiểm chứng tự động PC (5e47265)
EditMode : 129/129 PASSED (Builds/Tests/20261220-021457-592.xml)
PlayMode : 19/19 PASSED, Log_NRE_or_Overflow=0, PasswordLeakInLog=0 (Builds/Tests/team6c_cardflow_playmode.xml)
Perf 7-slot (mô phỏng 4s -nographics, KHÔNG suy ra FPS Android): AvgFrameMs=0.70 | P95FrameMs=0.97 | AvgRttMs=3
PC 2-Instance Smoke (NV03 vs NV01): 2/2 PASSED (hostFps=60 | clientFps=60 | clientPing=129ms/133ms)
```

### 5. Hạng mục giữ trạng thái Pending (Chưa thử Android / Chờ quyết định mở)
- **Quyết định thiết kế đang mở (chờ người dùng chốt):** `UX-004` (thao tác thả-cast/hủy K2 mobile, ngắm K2 PC, preview self-aura), duyệt bộ thông số Boss & Bot thử nghiệm trong `GameConfig`.
- **Android thực nghiệm (chưa thử):** Build lại APK RC mới và kiểm thử thực tế trên 2–7 điện thoại thật (Galaxy A12 FPS/RAM/60m, camera QR `WebCamTexture` + quyền runtime, rung phản hồi, Wi-Fi reconnect 30s, tối ưu Release `< 100 MB`).
