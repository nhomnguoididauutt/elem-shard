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

---

## Merge Notes
- Team 3 hoàn tất toàn bộ phạm vi Module 3 (chức năng 3.1 và 3.2) theo `theBA/readmeplan.md` và giữ chặt ranh giới: **chưa** triển khai EXP, bộ thẻ, chuỗi K2 đầy đủ, Boss, Bot AI hay Team 4.
- Mọi thông số cân bằng Module 3 được đưa về `GameConfigDefaults` / `GameConfig` / `DefaultGameConfig.asset` và 4 asset `CharacterDefinitionAsset`.
- Bảo toàn 100% tính năng tìm/vào phòng LAN của Team 2.6 (UDP subnet+broadcast, `MulticastLock`, `SDK_INT` guard, timeout `5s`, 1-tap join, nhập IP thủ công).
- Lưu ý hiệu năng build: lần build dual-ABI này mất `3103.53s` (~51m44s; wall 52m30s) do thêm 2 assembly mới (`Game.Gameplay`, `Game.Gameplay.Unity`) và sửa `Game.Core`/`Game.Networking` khiến Burst ARM/ARM64 compile lại (`276.7s` + `280.7s`) và IL2CPP compile lại C++ cho cả 2 ABI (`47m43s`). Gradle chỉ mất `62.8s`. Không thay đổi cấu hình build mặc định; cache `Library/Bee`, `BurstCache`, `Gradle` vẫn được giữ nguyên.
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
| TC-304 | Data Integrity | 2 Kiếm sĩ chọn trùng (`A` +1 đạn/+20% dmg/+1.5 range/+1 pierce, `B` giữ gốc); PlayMode UDP thật: Host + Client cùng chọn `NV02`, Ready, Start -> `Playing`, Client `aimTap` bắn trúng Host | Chỉ số độc lập 100%, Host mất HP & `TotalPlayerDamageDealt > 0` đồng bộ UDP thật | Đạt cả EditMode & PlayMode 6/6 | PASSED | `PLAYMODE EXIT: 0; HostAndClient_DuplicateCharacter_StartMatch_AndCombatDamageSyncsOverUdp: Passed` | Report `team3_playmode.xml` |

### Kết Luận
**AUTOMATED MODULE 3 VERIFIED — PHYSICAL 2-ANDROID COMBAT TEST PENDING** — Toàn bộ **4/4 suites ISTQB tự động**, **73/73 EditMode**, **6/6 PlayMode**, dựng `TestArena.unity` (0 lỗi, 0 `CS0618`) và **APK Android Team 3** (`IL2CPP`, `ARM64` + `ARMv7`) đều đạt `PASSED` với log terminal thực tế:
```text
EDITMODE: 73/73 Passed (failed: 0, skipped: 0) | TEST-CORE EXIT: 0
PLAYMODE: 6/6 Passed (failed: 0, skipped: 0) | PLAYMODE EXIT: 0
ANDROID TEAM 3 APK: Arena_Team3_Combat.apk (134.86 MB) | arm64-v8a & armeabi-v7a libil2cpp.so
BUILD DURATION: 3103.53s (Burst ARM 276.7s, Burst ARM64 280.7s, Bee backend4 47m43s, Gradle 62.8s)
PRESERVED APKS: Arena_Team2_6_LanHotfix.apk (134.81 MB), Arena_Team2_5_LanTest.apk (107.05 MB)
```
*(Kiểm thử chiến đấu Team 3 trên 2 điện thoại Android thật, reconnect thật và tải 7 máy thật giữ trạng thái **Pending**. Dừng chờ nghiệm thu, chưa triển khai Team 4.)*

---
*Status tổng thể: SẴN SÀNG TEST ANDROID TEAM 3 — 7/7 tasks tự động (73/73 EditMode, 6/6 PlayMode, APK Team 3 sẵn sàng)*
