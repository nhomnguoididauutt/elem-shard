# readmeteam1.md — Module 1: Khởi tạo Project Unity 6000.7.1f1 LTS & Core Architecture
Tạo bởi: /thetasker
Ngày: 2026-12-19
Team: 1
Feature: Module 1: Khởi tạo Project Unity 6000.7.1f1 LTS & Core Architecture

---

## Task List

### Task 1.1: Khởi tạo Unity 6000.7.1f1 LTS URP Project và Gitignore
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 15:52]
```text
unity editors verify 6000.7.1f1 --no-color
editor                         ok  D:\Unity\Editor\6000.7.1f1\Editor\Unity.exe
android                        ok  D:\Unity\Editor\6000.7.1f1
android-open-jdk-17.0.21.1+2   ok  .../AndroidPlayer/OpenJDK
android-sdk-ndk-tools          ok  .../AndroidPlayer/SDK
android-ndk-r27c               ok  .../AndroidPlayer/NDK
cmake-3.22.1                   ok  .../SDK/cmake/3.22.1
android-sdk-build-tools-36.0.0 ok  .../SDK/build-tools/36.0.0
android-sdk-platform-tools-37.0.1 ok .../AndroidPlayer/SDK
android-sdk-platforms-34/36/37.0  ok .../SDK/platforms
android-sdk-command-line-tools-21.0 ok .../SDK/cmdline-tools/21.0

ProjectVersion.txt: m_EditorVersion: 6000.7.1f1 (d6f3d73be958)
Template: com.unity.template.urp-blank
ProjectSettingsConfigurator.ApplyDefaults EXIT CODE: 0
DefaultGameConfig exists: True
```

### Task 1.2: Xây dựng Core Identifiers, GameClock, GameRandom tách luồng
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 15:52]
```text
Game.Core.asmdef (noEngineReferences: true, rootNamespace: Arena.Core)
- Identifiers/PlayerId.cs, MatchId.cs, EntityId.cs (EntityIdGenerator)
- Time/GameClock.cs (MaxDeltaStep clamping, TimeScale=0 stops both ElapsedSeconds & TickCount, IEEE-754 tolerance fix so AdvanceFastForward(1.2, 0.03f) == 40 ticks)
- Random/RandomStream.cs, DeterministicRng.cs (SplitMix64 + Xoshiro256**), GameRandom.cs (5 independent streams)
CoreIdentifiersTests: 6/6 | GameClockTests: 10/10 | GameRandomTests: 5/5 (0 failed)
```

### Task 1.3: Xây dựng GameConfig Data-Driven, CoreContext và GameLogger
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 15:52]
```text
- Diagnostics/CoreErrorCode.cs, CoreException.cs, IGameLogger.cs, InMemoryGameLogger.cs (bounded capacity 1024 + DroppedCount)
- Configuration/CardRarity.cs, GameConfigDefaults.cs (Single Source of Truth), GameConfig.cs (2 <= MinRoomPlayers <= MaxRoomPlayers <= 7), CoreContext.cs
- Unity/Game.Core.Unity.asmdef, GameConfigAsset.cs, UnityGameLogger.cs, DefaultGameConfig.asset
- Editor/Game.Editor.asmdef, ProjectSettingsConfigurator.cs, AndroidBuildBuilder.cs
GameConfigAndContextTests: 10/10 | InMemoryGameLoggerTests: 2/2 | AndroidProjectTests: 3/3 (0 failed)
```

### Task 1.4: Viết và chạy EditMode Unit Tests (ISTQB 4 suites) & Android Build Verification
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 15:52]
```text
$ unity test "d:\du an\appandroi\Game" --mode EditMode --editor-version 6000.7.1f1 --output "d:\du an\appandroi\Builds\Tests\team1_final_editmode.xml" --no-color -- -nographics
Test run completed. Exiting with code 0 (Ok). Run completed.
UNITY TEST EXIT: 0

$ powershell -ExecutionPolicy Bypass -File "d:\du an\appandroi\Tools\Test-Core.ps1"
result  : Passed
total   : 36
passed  : 36
failed  : 0
skipped : 0
Report: D:\du an\appandroi\Builds\Tests\20261219-150701-141.xml
TEST-CORE EXIT: 0
```

---

## Android Build Verification
- **Trạng thái Build:** **SUCCEEDED** (`ANDROID BUILD EXIT: 0`)
- **Đường dẫn APK:** `D:\du an\appandroi\Builds\Android\Development\Arena_Module1_Minimal.apk` (`75.68 MB`, Development build, IL2CPP, API 28–37)
- **Đường dẫn Build Log:** `D:\du an\appandroi\Builds\Reports\android_minimal_build.log`
- **Xác minh ABI & IL2CPP trong APK:**
```text
IL2CPP LIBS FOUND:
  - lib/arm64-v8a/libil2cpp.so
  - lib/armeabi-v7a/libil2cpp.so
```
- **Kiểm thử trên điện thoại thật:** **Pending** (`adb devices` trả về 0 thiết bị kết nối).

## Đồng Bộ Phạm Vi Chuyển Giao Sang Team 2 (Pending)
- `com.unity.netcode.gameobjects` (**NGO 3.3.1**) — Pending Team 2.
- `com.unity.transport` (**Unity Transport**) — Pending Team 2.
- Quyền Android `ACCESS_LOCAL_NETWORK` (Android 17 / API 37) — Pending Team 2.

---

## Merge Notes
- Đã hoàn thiện toàn bộ 5 yêu cầu sau independent review Module 1:
  1. `GameClock`: `TimeScale == 0f` dừng đồng thời `ElapsedSeconds` và `TickCount`; sửa sai số dấu phẩy động IEEE 754 trong `AdvanceFastForward` để `(1.2, 0.03f)` trả đúng `40` ticks (thêm 2 Unit Tests mới).
  2. Đồng bộ `theBA/readmetree.md` về đúng bằng chứng thực tế (`7/53 Tasks Completed - 13%`; chuyển `Packages/manifest.json`, `ProjectSettings/`, `Builds/` sang In Progress, tách rõ phần Pending cho Team 2).
  3. Build thành công APK tối thiểu xác minh đủ `IL2CPP`, `ARM64`, `ARMv7`.
  4. Rà soát `.gitignore` và `.gitattributes` (loại trừ `Library/`, `Temp/`, `Logs/`, `Builds/`, `UserSettings/`, `Game/.vscode/`, `Game/.vsconfig`, `*.csproj`, `*.slnx`, `*.apk`, `*.keystore`, `theCompany/*_results.xml`) và tạo local Git commit đầu tiên (không push remote).
  5. Chạy lại 36/36 EditMode tests và đồng bộ cả `ba_dashboard.html` lẫn `company_dashboard.html`.

## QA Verification
Tester: /theqa (ISTQB)
Date: 2026-12-19

### Test Matrix
| TC ID | Suite | Input | Expected | Actual | Status | Terminal Log | Notes |
|-------|-------|-------|----------|--------|--------|--------------|-------|
| TC-101 | Happy Path | `GameRandom(42)`, gọi `Bots` 500 lần ở phiên B rồi rút 100 số `Cards`; `GameConfig.CreateDefault()` tính `ExpCap(5)` và tổng 10 cấp | 100 số `Cards` khớp 100%; `ExpCap(5)=3000`; tổng 10 cấp = `1075` | Khớp 100%; `3000`; `1075` | PASSED | `Test-Core.ps1: result=Passed, total=36, passed=36, failed=0` | Cô lập luồng + công thức EXP đạt |
| TC-102 | Happy Path | `AndroidProjectTests` + Build APK tối thiểu (`BuildMinimalApk`) | 3/3 settings/asset hợp lệ; APK build exit 0 có `arm64-v8a/libil2cpp.so` & `armeabi-v7a/libil2cpp.so` | APK `75.68 MB`, đủ 2 ABI `libil2cpp.so` | PASSED | `ANDROID BUILD EXIT: 0; lib/arm64-v8a/libil2cpp.so; lib/armeabi-v7a/libil2cpp.so` | Thiết bị thật: Pending (0 ADB device) |
| TC-103 | Boundary | `Advance(0f)`, `Advance(0.5f)` kẹp `0.1f`, `AdvanceFastForward(1.0, 0.5f)`, `AdvanceFastForward(1.2, 0.03f)`, `TimeScale=0`, `InMemoryGameLogger(3)` ghi 5 entries | `1.0s/10 ticks`; `1.2s/40 ticks`; `TimeScale=0` dừng cả thời gian & tick; `Count=3, Dropped=2` | Tất cả đúng biên tuyệt đối (`1.2s/40 ticks`, `0/0`) | PASSED | `GameClockTests 10/10, InMemoryGameLoggerTests 2/2` | Đã sửa dứt điểm sai số 41 tick & pause tick |
| TC-104 | Security | `sessionSeed=0`, `deltaTime=-0.1f/NaN`, `deltaTime=-0.05f` khi `TimeScale=0`, `PlayerId.Parse("")`, `EntityId` tràn, phòng `1` và `8` người, `MaxArmorCap=1.2`, weight != 100, `BossMin > BossMax` | Ném đúng mã `ERR_CORE_*` / ghi warning `ERR_CORE_NEGATIVE_DELTA`, giữ nguyên trạng thái | 100% đúng mã lỗi & không thay đổi trạng thái | PASSED | `total: 36, passed: 36, failed: 0, skipped: 0` | Chặn đủ input độc hại và bất biến `2..7` |
| TC-105 | Data Integrity | `10.000` `EntityId`, mô phỏng `100.000` lượt rút phẩm chất `45/30/15/8/2`, mutate mảng nguồn `RarityWeights`, đối chiếu `GameConfigAsset.ToConfig()` vs `GameConfig.CreateDefault()` | Không trùng ID; sai số `<= 0.5%`; config bất biến; mặc định khớp 100% | Tất cả assertions passed (`total=36, failed=0`) | PASSED | `Builds\Tests\20261219-150701-141.xml: result=Passed, 36/36` | Single Source of Truth `GameConfigDefaults` |

### Kết Luận
**NGHIỆM THU THÀNH CÔNG** — Toàn bộ **4/4 ISTQB test suites**, **36/36 EditMode tests**, `Tools\Test-Core.ps1` và **Android Minimal Build Verification (IL2CPP, ARM64 + ARMv7)** đều đạt `PASSED` với log terminal thực tế trên Unity `6000.7.1f1 LTS`:
```text
UNITY TEST EXIT: 0 | result: Passed | total: 36 | passed: 36 | failed: 0 | skipped: 0
ANDROID BUILD EXIT: 0 | Arena_Module1_Minimal.apk (75.68 MB) | arm64-v8a & armeabi-v7a libil2cpp.so
Report: D:\du an\appandroi\Builds\Tests\20261219-150701-141.xml
```
*(Ghi chú: Kiểm thử APK trên thiết bị thật đang Pending do chưa gắn thiết bị ADB. NGO 3.3.1, Unity Transport và `ACCESS_LOCAL_NETWORK` Pending cho Team 2.)*
Dừng tại Team 1 theo yêu cầu để người dùng nghiệm thu lần cuối trước khi sang Module 2.

---
*Status tổng thể: NGHIỆM THU THÀNH CÔNG — 4/4 tasks (36/36 tests đạt, APK IL2CPP ARM64+ARMv7 xác minh)*
