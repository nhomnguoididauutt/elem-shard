# readmeteam3.md — Module 3: Arena 80×80, Camera 90°, Dual Joysticks, 4 MVP Characters, 19 Stats & Authoritative Combat
Tạo bởi: /thetasker
Ngày: 2026-12-19
Team: 3
Feature: Module 3 (3.1 & 3.2) — Bản đồ 80×80 có tường, Camera trực giao 90°, 2 Joystick cảm ứng độc lập, 4 nhân vật MVP (chọn trùng), 19 chỉ số & chiến đấu Host-Authoritative tích hợp LAN thật

---

## Task List

### Task 3.1: Cấu hình cân bằng tập trung Module 3 trong GameConfig / GameConfigAsset & Assembly Game.Gameplay
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 18:42]
```text
Game.Gameplay.asmdef (noEngineReferences: true, references: Game.Core, Game.Session)
Game.Gameplay.Unity.asmdef (references: Game.Core, Game.Core.Unity, Game.Session, Game.Gameplay)
GameConfigDefaults / GameConfig / GameConfigAsset / DefaultGameConfig.asset updated:
  CameraOrthoHeight=13.5, AimDeadzone=0.20, AimTapMaxSeconds=0.15, DefaultCharacterRadius=0.55,
  MeleeBaseSweepAngleDeg=100, MeleeExtraProjectileAngleDeg=18, MeleePierceAngleBonusDeg=20, SecondarySlashDamageRatio=0.40
```

### Task 3.2: Viết TDD EditMode Tests trước cho Arena 80×80, Movement, 4 nhân vật, 19 chỉ số & Combat
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 18:44]
```text
ArenaAndMovementTests.cs (5 tests) + CharactersStatsAndCombatTests.cs (8 tests)
LanHotfixRegressionTests.cs extended: TestArenaWall.mat URP Unlit, ortho size 6.75, DefaultGameConfig.asset CameraOrthoHeight=13.5
EditMode (Tools\Test-Core.ps1): result: Passed | total: 73 | passed: 73 | failed: 0 | skipped: 0
Report: D:\du an\appandroi\Builds\Tests\20261219-184323-726.xml
```

### Task 3.3: Triển khai pure C# ArenaMap (80×80, tường chắn, swept collision, Ghost xuyên tường)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 18:44]
```text
Game/Assets/_Game/Gameplay/Arena/ArenaMap.cs:
  - 80x80 centered [-40, 40], 10 symmetric cover walls, spawn points guaranteed clear of walls
  - NormalizeMoveVector (diagonal <= 1), MoveWithSweptCollision (substep 0.25f, zero wall tunneling)
  - Ghost passes interior walls while staying clamped to arena bounds
  - SegmentHitsWall blocks normal projectiles
```

### Task 3.4: Triển khai 4 nhân vật MVP (chọn trùng), RuntimeStats 19 chỉ số & CombatSystem Host-Authoritative
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 18:44]
```text
- Characters/CharacterDefinition.cs + CharacterCatalog (NV01 Kiếm sĩ, NV02 Xạ thủ, NV03 Pháp sư, NV04 Sát thủ; invalid -> NV01 + ERR_INVALID_CHARACTER_ID)
- Gameplay/Unity/CharacterDefinitionAsset.cs + 4 assets (NV01_Shield, NV02_Dash, NV03_Teleport, NV04_Stealth)
- Stats/StatId.cs (19 stats) + RuntimeStats.cs (Base -> Flat -> Percent -> Special -> Legendary, dirty-flag cache, melee projectile conversion)
- Combat/DamageCalculator.cs (armor cap 75%, negative dmg guard, Boss excluded from TotalPlayerDamageDealt, lifesteal, invulnerability)
- Combat/CombatSystem.cs (pooled projectiles, melee arcs, explosive orbs, aimTap auto-aim nearest, hold auto-fire, Loading/Ghost/Eliminated guards)
```

### Task 3.5: Tích hợp LAN thật (giữ nguyên tìm/vào phòng 2.6) & PlayMode Combat Integration Test
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 18:45]
```text
RoomSnapshotCodec extended (CharacterId, IsReady, Aim, HP/MaxHp, LifeState, IsInvulnerable, Kills, TotalPlayerDamageDealt, Projectiles)
Added CombatVisualEventCodec + LobbyActionCodec + LanNetworkRuntime (SelectLocalCharacter, ToggleLocalReady, StartMatch, ReturnToLobby, sticky aimTap)
PlayMode (Game.Tests.PlayMode): result: Passed | total: 6 | passed: 6 | failed: 0 | skipped: 0
  - HostAndClient_DuplicateCharacter_StartMatch_AndCombatDamageSyncsOverUdp : Passed
Report: D:\du an\appandroi\Builds\Tests\team3_playmode.xml
```

### Task 3.6: Nâng cấp TestArena.unity (tường URP Unlit, Camera 90° 24×13.5, 2 joystick cảm ứng độc lập)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 18:42]
```text
SCENE EXIT: 0 | [TestArenaSceneBuilder] Saved Assets/_Game/Scenes/TestArena.unity with URP Unlit materials.
TestArenaWall.mat exists: True | CS0618 / error CS warnings: 0
Features: 80x80 walls + border strips, character colors + facing indicator + green self ring/HP vs red enemy HP + floating name/ID tag,
          pooled projectiles & slash/explosion VFX, dual EnhancedTouch joysticks (left MOVE, right AIM Tap/Hold) + PC WASD/Mouse/Space,
          OnApplicationPause/Focus input reset, Lobby char picker + READY/START/REMATCH preserving Team 2.6 discovery/IP/timeout/SDK_INT.
```

### Task 3.7: Build APK Android Team 3 riêng (incremental, dual-ABI, giữ nguyên APK 2.5 & 2.6)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 19:37]
```text
TEAM3 APK BUILD EXIT: 0
[AndroidBuildBuilder] Result=Succeeded Scene=Assets/_Game/Scenes/TestArena.unity DurationSec=3103,53 Errors=0 Warnings=3
APK3: d:\du an\appandroi\Builds\Android\Development\Arena_Team3_Combat.apk (134.86 MB)
IL2CPP_Libs=lib/arm64-v8a/libil2cpp.so, lib/armeabi-v7a/libil2cpp.so
APK26_Exists=True (134.81 MB) | APK25_Exists=True (107.05 MB)
Build breakdown: Burst ARM=276.7s, Burst ARM64=280.7s, Bee backend4 (IL2CPP+Burst)=47m43s, Gradle=62.8s
```

### Task 3.8: Team 3.1 Hotfix (Tách pose/camera Host sang LateUpdate, cache broadcast/IP, zero-alloc visual events, dev FrameTimeTracker HUD)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 21:08]
```text
EditMode (Tools\Test-Core.ps1): result: Passed | total: 77 | passed: 77 | failed: 0 | skipped: 0 | CS0618=0
Report: D:\du an\appandroi\Builds\Tests\20261219-203303-076.xml
PlayMode (Game.Tests.PlayMode): result: Passed | total: 7 | passed: 7 | failed: 0 | skipped: 0
  - HostLocalPose_UpdatesImmediatelyBetween20HzSnapshots : Passed
Report: D:\du an\appandroi\Builds\Tests\team3_1_playmode.xml
TEAM3_1 APK BUILD EXIT: 0 | [AndroidBuildBuilder] Result=Succeeded DurationSec=1955,25 Errors=0 Warnings=2
APK31: d:\du an\appandroi\Builds\Android\Development\Arena_Team3_1_SmoothHost.apk (135.41 MB)
IL2CPP_Libs=lib/arm64-v8a/libil2cpp.so, lib/armeabi-v7a/libil2cpp.so
Bee backend4 traceevents:
  C_Android_arm64: files=470, cpu_sum=6637.1s, window=[0.8s, 1727.8s] (28m47s)
  C_Android_arm32: files=470, cpu_sum=6607.2s, window=[0.8s, 1728.2s] (28m47s)
  PARALLEL_OVERLAP: 1727.0s ([0.8s, 1727.8s]) | Burst ARM=259.0s | Burst ARM64=250.0s | Gradle=50.5s
PRESERVED: Arena_Team3_Combat.apk (134.86 MB), Arena_Team2_6_LanHotfix.apk (134.81 MB), Arena_Team2_5_LanTest.apk (107.05 MB)
```

### Task 3.9: Team 3.2 — Môi trường Test LAN 2 Instance trên PC (Windows Mono + Launcher PowerShell, không build APK)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 21:32]
```text
Added: LanLaunchArgs.cs, WindowsTestPlayerBuilder.cs, Tools/Start-LanPcTest.ps1, Tools/Stop-LanPcTest.ps1, Docs/PC_LAN_TEST_GUIDE.md
Updated: TestArenaController.cs (runInBackground on PC, -lanNoDiscovery, -lanAutoReady/-lanAutoStart/-lanStateFile, R/F5 shortcuts)
EditMode (post-Windows-build Android settings check): result: Passed | total: 80 | passed: 80 | failed: 0 | skipped: 0
Report: D:\du an\appandroi\Builds\Tests\20261219-213115-293.xml
PlayMode (Game.Tests.PlayMode): result: Passed | total: 8 | passed: 8 | failed: 0 | skipped: 0
  - HostAndClient_FullPcLoop_DuplicateChar_Damage_Rematch_AndReconnect : Passed
Report: D:\du an\appandroi\Builds\Tests\team3_2_playmode.xml
Windows Mono build (first-time target switch): Built ArenaPcTest.exe in 873.13s
Real 2-process smoke test (Start-LanPcTest.ps1 -NoBuild -SmokeTest -HostChar NV02 -ClientChar NV02):
  [SMOKE CYCLE 1 PASSED] launchToPlaying=12.63s | slots=2/7 | hostChar=NV02 | clientChar=NV02 | hostFps=309 | clientFps=318 | clientPing=163ms
  [SMOKE CYCLE 2 PASSED] launchToPlaying=12.58s | slots=2/7 | hostChar=NV02 | clientChar=NV02 | hostFps=313 | clientFps=307 | clientPing=114ms
PC SMOKE EXIT: 0
```

---

## Merge Notes
- Team 3 hoàn tất toàn bộ phạm vi Module 3 (chức năng 3.1 và 3.2) theo `theBA/readmeplan.md` và giữ chặt ranh giới: **chưa** triển khai EXP, bộ thẻ, chuỗi K2 đầy đủ, Boss, Bot AI hay Team 4.
- Mọi thông số cân bằng Module 3 được đưa về `GameConfigDefaults` / `GameConfig` / `DefaultGameConfig.asset` và 4 asset `CharacterDefinitionAsset`.
- Bảo toàn 100% tính năng tìm/vào phòng LAN của Team 2.6 (UDP subnet+broadcast, `MulticastLock`, `SDK_INT` guard, timeout `5s`, 1-tap join, nhập IP thủ công).
- Lưu ý hiệu năng build: lần build dual-ABI này mất `3103.53s` (~51m44s; wall 52m30s) do thêm 2 assembly mới (`Game.Gameplay`, `Game.Gameplay.Unity`) và sửa `Game.Core`/`Game.Networking` khiến Burst ARM/ARM64 compile lại (`276.7s` + `280.7s`) và IL2CPP compile lại C++ cho cả 2 ABI (`47m43s`). Gradle chỉ mất `62.8s`. Không thay đổi cấu hình build mặc định; cache `Library/Bee`, `BurstCache`, `Gradle` vẫn được giữ nguyên.
- **Team 3.1 Hotfix (tối ưu giật/khựng trên Host, phạm vi Module 3):**
  1. Tách hiển thị cục bộ trên Host (pose + aim + đạn) khỏi nhịp gửi mạng 20 Hz: `LanNetworkRuntime` mở `TryGetHostAvatarPose`, `CopyHostAvatarPoses` và `HostActiveProjectiles`; `TestArenaController.LateUpdate()` đọc trực tiếp sau mô phỏng mỗi frame và bám camera trong cùng `LateUpdate()`, tránh snapshot 20 Hz cũ ghi đè. Giữ nguyên tốc độ, luật chơi và nhịp mạng 20 Hz.
  2. Cache địa chỉ broadcast & payload trong `UdpLanDiscoveryService` qua `CachedBroadcastEndpointProvider` (chỉ làm mới khi lỗi toàn bộ socket hoặc `Refresh`), và ngừng gọi `UpdateLocalIpPeriodically()` trong khi đang trận (`Playing`).
  3. Giảm GC trên đường nóng Host: thêm zero-alloc `CombatSystem.DrainVisualEvents(List<CombatVisualEvent>)`, tái sử dụng `_visualEventBuffer`, `_snapshotSlotsBuffer`, `_snapshotProjectilesBuffer`.
  4. Thêm `FrameTimeTracker` nhẹ (cửa sổ `1.0s`, ngưỡng `34ms`) hiển thị `FPS | Max | Slow | Ping` trên HUD bản Development/Editor.
  5. Ghi nhận hiệu năng build 3.1 (`1955.25s`, nhanh hơn 3.0 là `3103.53s`): `C_Android_arm64` 470 file (`cpu_sum 6637.1s`) và `C_Android_arm32` 470 file (`cpu_sum 6607.2s`) chạy song song chồng lấp `1727.0s` (`[0.8s, 1727.8s]`), Burst ARM `259.0s` + ARM64 `250.0s`, Gradle `50.5s`.
  6. **Chưa xác nhận hết giật trên điện thoại thật** (chủ dự án mới xác nhận bản 3.0 chơi được sau READY/START nhưng Host giật; bản 3.1 giữ trạng thái **Pending** chờ test thực tế).
- **Team 3.2 (PC 2-instance LAN test env, không build APK Android):**
  - Đóng gói riêng `Builds/Windows/LanPcTest/ArenaPcTest.exe` (`StandaloneWindows64`, `Mono2x`) — **không** thay đổi cấu hình Android (`AndroidProjectTests` trong 80/80 EditMode xác nhận `IL2CPP` + `ARM64|ARMv7` giữ nguyên).
  - Launcher `Tools/Start-LanPcTest.ps1` tự kiểm tra SHA-256 fingerprint nguồn để biết khi nào cần build lại, tránh đụng cổng discovery `47777` (`-lanNoDiscovery`), đặt 2 cửa sổ cạnh nhau, hỗ trợ `runInBackground = true`, shortcut `R` (Ready/Start) & `F5` (Rematch), dừng sạch bằng `Tools/Stop-LanPcTest.ps1`.
  - Thời gian build Windows lần đầu (`873.13s`) do chuyển target `StandaloneWindows64` lần đầu; khởi chạy 2 cửa sổ thực tế tới `[Playing]` chỉ mất **`12.58–12.63s`**.
  - **Đã sửa lỗi quoting trong `Start-LanPcTest.ps1`** (đường dẫn có khoảng trắng `d:\du an\appandroi\...` trước đó làm không ghi được state file).
  - Hướng dẫn tiếng Việt đầy đủ tại `Docs/PC_LAN_TEST_GUIDE.md`.
- **Các hạng mục vật lý CHƯA kiểm chứng (giữ Pending):**
  - Kiểm thử chiến đấu Module 3 (tường, 2 joystick đa điểm, 4 nhân vật trùng mẫu, đánh thường, HP/Kills/Dmg) trên **2 điện thoại Android thật** bằng `Arena_Team3_Combat.apk`.
  - Kiểm thử reconnect 30s trên thiết bị Android thật.
  - Kiểm thử tải 7 điện thoại Android thật.
  - Nút và logic kỹ năng K1 (chỉ mới khai báo metadata trong `CharacterDefinition` chờ giai đoạn tiếp theo).

## QA Verification
Tester: /theqa (ISTQB)
Date: 2026-12-19

### Test Matrix
| TC ID | Suite | Input | Expected | Actual | Status | Terminal Log | Notes |
|-------|-------|-------|----------|--------|--------|--------------|-------|
| TC-301 | Happy Path | `ArenaMap` 80×80 + `CharacterCatalog` (4 MVP chars) + `RuntimeStats` 19 stats pipeline (`Base->Flat->Percent->Special->Legendary`) + `AimTap` nearest enemy | Kích thước khớp config, spawn sạch tường, 19 chỉ số đúng thứ tự & dùng dirty-flag cache, tự ngắm mục tiêu gần nhất | Tất cả đạt, 73/73 EditMode Passed | PASSED | `TEST-CORE EXIT: 0; result=Passed total=73 passed=73 failed=0` | Report `20261219-184323-726.xml` |
| TC-302 | Boundary | Di chuyển chéo trượt dọc tường (`15 ticks`), tốc độ cao qua tường (`swept collision`), `Ghost` xuyên tường nhưng kẹp biên, `Armor = 90` (trần `75%`), bất tử chặn sát thương & hủy khi tấn công | Không xuyên tường, không tunnel, `Ghost` kẹp biên, nhận đúng `25` sát thương từ `100` | Tất cả đạt đúng biên | PASSED | `ArenaAndMovementTests + CharactersStatsAndCombatTests: Passed (in 73/73)` | Đã chỉnh bài trượt chéo từ 40 xuống 15 bước để giữ sát mặt tường |
| TC-303 | Security | `CharacterId` sai fallback `NV01` + ghi `ERR_INVALID_CHARACTER_ID`; sát thương âm `ERR_DAMAGE_NEGATIVE`; Boss không cộng `TotalPlayerDamageDealt`; `Loading`/`Ghost`/`Eliminated` chặn đánh `ERR_ACTION_FORBIDDEN_IN_STATE`; 0 legacy `UnityEngine.Input` | Mọi trường hợp vi phạm bị từ chối rõ mã lỗi, `activeInputHandler = 1` | Tất cả đạt, giữ nguyên bảo mật Team 2 (`EvaluateJoin`) | PASSED | `LanHotfixRegressionTests + Security tests: Passed (in 73/73)` | Không dùng Input Both |
| TC-304 | Data Integrity | 2 Kiếm sĩ chọn trùng (`A` +1 đạn/+20% dmg/+1.5 range/+1 pierce, `B` giữ gốc); PlayMode UDP thật: Host + Client cùng chọn `NV02`, Ready, Start -> `Playing`, Client `aimTap` bắn trúng Host | Chỉ số độc lập 100%, Host mất HP & `TotalPlayerDamageDealt > 0` đồng bộ UDP thật | Đạt cả EditMode & PlayMode | PASSED | `PLAYMODE EXIT: 0; HostAndClient_DuplicateCharacter_StartMatch_AndCombatDamageSyncsOverUdp: Passed` | Report `team3_1_playmode.xml` |
| TC-311 | Hotfix SmoothHost | EditMode `HostSmoothnessRegressionTests` (pose Host giữa 20 Hz ticks, `DrainVisualEvents` buffer, `FrameTimeTracker`, `CachedBroadcastEndpointProvider`) + PlayMode `HostLocalPose_UpdatesImmediatelyBetween20HzSnapshots` | Pose cập nhật ngay sau 1 frame (`< 50ms`), cache chỉ resolve 1 lần, tracker báo đúng `Max`/`Slow` | Tất cả đạt, 77/77 EditMode & 7/7 PlayMode | PASSED | `TEST-CORE EXIT: 0 (77/77); PLAYMODE EXIT: 0 (7/7); CS0618=0` | Android 3.1 test thật: Pending |
| TC-312 | Hotfix APK Verification | `Arena_Team3_1_SmoothHost.apk` dual-ABI (`ARM64` + `ARMv7`), phân tích `backend4.traceevents` | Build thành công `Errors=0`, đủ 2 `libil2cpp.so`, giữ APK cũ 2.5/2.6/3.0 | `135.41 MB`, `DurationSec=1955.25`, 470+470 C++ files chồng lấp `1727.0s` | PASSED | `TEAM3_1 APK BUILD EXIT: 0; Errors=0; Warnings=2; IL2CPP_Libs=arm64-v8a, armeabi-v7a` | Chưa kết luận hết giật trước khi test máy thật |
| TC-321 | PC LAN Full Loop | EditMode `PcLanLaunchTests` + PlayMode `HostAndClient_FullPcLoop_DuplicateChar_Damage_Rematch_AndReconnect` + post-Windows-build `Test-Core.ps1` | Đọc đúng CLI flags/clamp, 2/7 giữ 5 slot cho Bot, full loop UDP thật (trùng `NV02`, tường, sát thương, rematch, reconnect) và cấu hình Android nguyên vẹn | 80/80 EditMode, 8/8 PlayMode đều Passed | PASSED | `FINAL TEST-CORE EXIT: 0 (80/80); PLAYMODE EXIT: 0 (8/8)` | Không làm AI/EXP/K2 sớm |
| TC-322 | PC 2-Process Real Launch | `Start-LanPcTest.ps1 -NoBuild -SmokeTest -HostChar NV02 -ClientChar NV02` qua 2 chu kỳ tắt/mở lại | Cả 2 tiến trình OS thật nối UDP `127.0.0.1:7777`, `2/7`, trùng `NV02`, vào `[Playing]`, ID riêng, tắt sạch | Cycle 1: `12.63s` (309/318 FPS); Cycle 2: `12.58s` (313/307 FPS) | PASSED | `PC SMOKE EXIT: 0; SMOKE CYCLE 1 & 2 PASSED` | Chưa test điều khiển thủ công 2 tay & Android 3.1 vẫn Pending |

### Kết Luận
**TEAM 3.1 & 3.2 AUTOMATED + PC 2-PROCESS VERIFIED — ANDROID 3.1 RETEST PENDING** — Toàn bộ **8/8 test matrix rows**, **80/80 EditMode**, **8/8 PlayMode**, **2/2 chu kỳ OS process PC thật** và **APK Android Team 3.1 SmoothHost** (`IL2CPP`, `ARM64` + `ARMv7`) đều đạt `PASSED` với log terminal thực tế:
```text
EDITMODE: 80/80 Passed (failed: 0, skipped: 0) | FINAL TEST-CORE EXIT: 0
PLAYMODE: 8/8 Passed (failed: 0, skipped: 0) | PLAYMODE EXIT: 0
PC 2-PROCESS SMOKE: 2/2 Cycles Passed (12.63s / 12.58s launchToPlaying, 2/7, NV02/NV02, 307-318 FPS)
ANDROID TEAM 3.1 APK: Arena_Team3_1_SmoothHost.apk (135.41 MB) | arm64-v8a & armeabi-v7a libil2cpp.so
```
*(Android 3.1 retest, reconnect vật lý, tải 7 máy thật và review mỹ thuật giữ trạng thái **Pending**. Tự động chuyển sang **Module 4 — EXP, Thẻ bài, K1 & K2** theo lộ trình `ROADMAP_TO_V1.md`.)*

---
*Status tổng thể: HOÀN TẤT TEAM 3.1 & 3.2 — 9/9 tasks tự động (80/80 EditMode, 8/8 PlayMode, PC 2-process 2/2 Passed)*
