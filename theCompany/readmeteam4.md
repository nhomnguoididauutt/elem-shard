# readmeteam4.md — Module 4: EXP Hữu hạn, Bộ thẻ 24+16+4, K1 Thực thụ, Status/DoT/CC & Chuỗi K2 8 Hệ
Tạo bởi: /thetasker
Ngày: 2026-12-19
Team: 4
Feature: Module 4 (4.1, 4.2, 4.3) — EXP hữu hạn (`ExpOrbTable`), Bộ bài 5 phẩm chất + bảo hiểm K2 chu kỳ `6→4` + 4 lõi Legendary, K1 thực thụ cho 4 nhân vật MVP, Status/DoT/CC và Chuỗi K2 8 hệ (Reliable idempotent `k2CommandSeq`) tích hợp LAN & PC 2-instance

---

## Task List

### Task 4.1: Mở rộng GameConfig (DoT/CC/EXP) & Viết TDD EditMode Tests trước (gồm Monte Carlo 100.000 lượt rút bài)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 21:45]
```text
Added to GameConfigDefaults / GameConfig / GameConfigAsset / DefaultGameConfig.asset:
  DotTickIntervalSeconds=0.5, HardCcMaxContinuousSeconds=1.5, HardCcImmunitySeconds=0.5, DefaultExpOrbValue=25
TDD suites: ExpAndLevelingTests.cs (5 tests), CardsAndPityTests.cs (6 tests incl. 100k draws), K1K2AndStatusTests.cs (5 tests)
EditMode (Tools\Test-Core.ps1): result: Passed | total: 96 | passed: 96 | failed: 0 | skipped: 0
Report: D:\du an\appandroi\Builds\Tests\20261219-214930-262.xml
```

### Task 4.2: Triển khai ElementMatrix 8 hệ, StatusEffectController (DoT/CC/Shield/Stealth) & ExpOrbTable
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 21:45]
```text
- Elements/ElementType.cs (Fire<->Ice, Lightning<->Wind, Poison<->Earth, Light<->Dark theo BA 4.3; ánh xạ Mộc->Poison, Quang->Light, Ám->Dark)
- Combat/StatusEffectSystem.cs (Shield trước HP, Stealth, DoT nhịp 0.5s đúng tổng sát thương kể cả thời gian lẻ, CC mạnh nhất không cộng dồn, Hard CC cap 1.5s + miễn 0.5s, Root cho phép đánh/K1/K2)
- Experience/ExpOrbTable.cs (ExpCap=250+550*N, spawn sạch tường, atomic pickup ưu tiên gần hơn rồi EntityId nhỏ hơn, Ghost bị chặn, RefillToCapOnce, GrantDirectLevelKeepPercent)
```

### Task 4.3: Triển khai CardCatalog (24+16+4=44 lá), CardDrawEngine (Tiên tri -> chuẩn hóa -> May mắn, bảo hiểm K2 6->4, Legendary cores)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 21:45]
```text
- Cards/CardDefinition.cs + CardCatalog.cs (24 passives, 16 K2, 4 Legendary: Người hồi quy, Kẻ chuyển sinh, Kho dự trữ, Song tuyển)
- Cards/CardSystem.cs: Prophet scales Epic*1.2/Leg*1.1 -> normalize -> Luck adds points & scales remainder [0, 100]; repeating K2 pity 6->4 preserved across revival; Con bạc reroll; Song tuyển double pick; Phase 1->Phase 2 revival ordering
- 100,000-draw Monte Carlo: all 5 tiers within +-1.0% of 45/30/15/8/2
```

### Task 4.4: Triển khai K2ChainManager & K1 thực thụ cho 4 nhân vật MVP
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 21:45]
```text
- Skills/K2ChainManager.cs (multiple copies via unique EntryId, opposing replaces +1 compatible random while keeping CD, >=2 avg*(1-cdr), 1-skill penalty base*2 or base*2*cdr, equal random consume incl. index 0, dominant fallback without re-checking opposition, Kho dự trữ 25%, Dư chấn wave)
- Reliable k2CommandSeq idempotency rejects ERR_K2_DUPLICATE_CAST even when cd==0s and after reconnect
- Active K1 for NV01-NV04 (Shield, Dash, Teleport, Stealth) — fixed real bug where K1 Stealth self-cancelled if aim joystick held on same tick
```

### Task 4.5: Tích hợp mạng LAN, PlayMode Test & UI EXP/K1/K2/Cards trong TestArena
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 21:46]
```text
RoomSnapshotCodec extended (Level, EXP, PendingUpgrades, K1/K2 CD, K2 count/dominant, Shield, Stealth, Rerolls)
Added K2CastCodec, CardSyncCodec, ExpOrbSyncCodec + Reliable handlers in LanNetworkRuntime
TestArenaController: pooled cyan EXP crystals, K1(Q), K2(E), UPGRADE(Tab), 3-card overlay (1/2/3, Đổi bài, Để sau)
PlayMode (Game.Tests.PlayMode): result: Passed | total: 9 | passed: 9 | failed: 0 | skipped: 0
  - HostAndClient_ExpPickup_CardOffer_K1_AndK2IdempotentOverUdp : Passed
Report: D:\du an\appandroi\Builds\Tests\team4_playmode.xml
```

### Task 4.6: Gia cố Tools/Stop-LanPcTest.ps1 (theo review 3.2 của Codex) & PC 2-Instance Incremental Smoke Test
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 21:49]
```text
PC 2-process smoke test (Start-LanPcTest.ps1 -SmokeTest -HostChar NV02 -ClientChar NV02):
  [SMOKE CYCLE 1 PASSED] launchToPlaying=12.42s | slots=2/7 | hostChar=NV02 | clientChar=NV02 | hostFps=286 | clientFps=326 | clientPing=121ms
  [SMOKE CYCLE 2 PASSED] launchToPlaying=12.55s | slots=2/7 | hostChar=NV02 | clientChar=NV02 | hostFps=270 | clientFps=323 | clientPing=122ms
PC SMOKE EXIT: 0
Incremental Windows Mono rebuild: Built ArenaPcTest.exe in 95.9s
Hardened Stop-LanPcTest.ps1 & Start-LanPcTest.ps1: stores exePath + hostStartTicks + clientStartTicks, removes kill-by-name, cleans partial launch
Mismatched PID safety test: [Stop-LanPcTest] Skip PID 15780 (executable path mismatch; likely recycled PID). Stopped 0 | SELF_ALIVE=True
Post-Windows-build Android settings check (Tools\Test-Core.ps1): 96/96 Passed | FINAL TEST-CORE EXIT: 0
```

---

## Merge Notes
- Áp dụng đầy đủ **5 quyết định phân xử của Codex** (dữ liệu thay được qua `GameConfig`/catalog để người dùng review sau): 8 hệ BA 4.3 (`Mộc→Poison`, `Quang→Light`, `Ám→Dark`), `Xuyên phá` mở rộng góc quét cận chiến, Final Duel chuẩn BA 5.2 (triển khai ở Module 5), `ExpCap = 250 + 550×N`, trùng lá K2 có `EntryId` riêng, `Tiên tri → chuẩn hóa → May mắn`, DoT `0.5s` đúng tổng sát thương, Hard CC cap `1.5s` + miễn `0.5s`, và đủ toàn bộ bộ thẻ `24+16+4=44` lá ngay từ mốc này.
- Bắt được và sửa **2 lỗi thực tế** trong lúc kiểm thử:
  1. `K1Kind.Stealth` bị tự hủy nếu người chơi đang giữ joystick ngắm trong cùng một lệnh → đã chặn đánh thường trong chính lệnh kích hoạt tàng hình.
  2. `Stop-LanPcTest.ps1` dùng `Write-Output` trong hàm trả `bool` làm PowerShell coi mảng `[string, $false]` là `true` → đổi sang `Write-Host` và xác nhận `Skip PID` / `Stopped 0` / tiến trình ngoài sống nguyên.
- **Không build APK Android ở mốc này** theo chiến lược tiết kiệm thời gian; rebuild Windows Mono incremental chỉ mất **`95.9s`**.
- **Chưa kiểm chứng trên thiết bị Android thật (giữ Pending):** toàn bộ UI thẻ/K1/K2 cảm ứng, Android 3.1 retest, reconnect Wi-Fi thật, tải 7 máy thật, và đo RTT steady-state (giá trị `121–122 ms` trên PC loopback chỉ là mẫu ban đầu lúc khởi động).

## QA Verification
Tester: /theqa (ISTQB)
Date: 2026-12-19

### Test Matrix
| TC ID | Suite | Input | Expected | Actual | Status | Terminal Log | Notes |
|-------|-------|-------|----------|--------|--------|--------------|-------|
| TC-401 | Happy Path | `ExpOrbTable` (`N=5`), `1075 EXP`, direct Boss `+1` level, `CardCatalog` (`24+16+4`), 4 active K1 skills (`Shield`, `Dash`, `Teleport`, `Stealth`), K2 compatible fuse | `ExpCap=3000`, Level 11 + 10 lượt, giữ % khi +1 cấp, 44 lá đủ 8 hệ BA, cả 4 K1 chạy đúng, `Stealth` vỡ khi đánh sau | Toàn bộ đạt 96/96 EditMode | PASSED | `FINAL TEST-CORE EXIT: 0; total=96 passed=96 failed=0` | Report `20261219-214930-262.xml` |
| TC-402 | Boundary | 100,000 lượt rút bài Monte Carlo; tranh chấp nhặt EXP cùng tick (gần hơn rồi `EntityId` nhỏ hơn); DoT `60` trong `1.25s` (nhịp `0.5s`); Hard CC cap `1.5s` + miễn `0.5s`; Root; K2 penalty `cdr=1.2` (`24s`); tiêu hao index `0` | Xác suất trong `±1.0%`, 1 người nhận EXP, DoT đủ `60`, Hard CC dừng ở `1.5s`, Root không khóa đánh/K1/K2, mất chủ đạo đẩy skill kế không check khắc | Tất cả đạt đúng biên | PASSED | `CardsAndPityTests + ExpAndLevelingTests + K1K2AndStatusTests: Passed (in 96/96)` | Đã sửa bug `Stealth` self-cancel |
| TC-403 | Security | Ghost nhặt EXP; `PendingUpgradeCount==0`; chọn trùng `OfferId`; gửi trùng `k2CommandSeq=5` khi `cd==0s` qua UDP thật; `Stop-LanPcTest.ps1` với PID sai exe/startTime | Tất cả từ chối đúng mã lỗi (`ERR_ACTION_FORBIDDEN_IN_STATE`, `ERR_NO_PENDING_UPGRADE`, `ERR_INVALID_CARD_SELECTION`, `ERR_K2_DUPLICATE_CAST`); script bỏ qua PID lạ | 100% bị chặn an toàn, `SELF_ALIVE=True` | PASSED | `PLAYMODE EXIT: 0 (9/9); [Stop-LanPcTest] Skip PID 15780; Stopped 0` | Khắc phục dứt điểm review 3.2 của Codex |
| TC-404 | Data Integrity | `Tiên tri -> chuẩn hóa -> May mắn`; hồi sinh giữ `Người hồi quy` rồi cộng `Kẻ chuyển sinh`; `Song tuyển` chọn 2 lá/1 cấp; PC 2-process smoke test `NV02/NV02` | Tổng xác suất `100%`, không ghi đè buff, đúng `2/7` trên 2 tiến trình Windows thật | Đạt cả EditMode, PlayMode 9/9 và PC 2/2 | PASSED | `PC SMOKE EXIT: 0; CYCLE 1=12.42s, CYCLE 2=12.55s; ArenaPcTest built in 95.9s` | Chưa test cảm ứng Android thật |

### Kết Luận
**MODULE 4 AUTOMATED + PC 2-PROCESS VERIFIED — ANDROID TESTING PENDING** — Toàn bộ **4/4 suites ISTQB**, **96/96 EditMode** (gồm Monte Carlo 100k lượt), **9/9 PlayMode**, **2/2 chu kỳ PC 2-instance thật** và kiểm tra an toàn **`Stop-LanPcTest.ps1`** đều đạt `PASSED` với log terminal thực tế:
```text
EDITMODE: 96/96 Passed (failed: 0, skipped: 0) | FINAL TEST-CORE EXIT: 0
PLAYMODE: 9/9 Passed (failed: 0, skipped: 0) | PLAYMODE EXIT: 0
WINDOWS REBUILD: ArenaPcTest.exe in 95.9s | PC SMOKE: 2/2 Passed (12.42s / 12.55s)
STOP-LAN SAFETY: Skip PID 15780 (path mismatch) | Stopped 0 | SELF_ALIVE=True
```
*(Không build APK Android ở mốc này. Tự động chuyển sang **Module 5 — Hồi sinh 3 mạng, Boss, Final Duel, Bot AI & Developer Mode Phase 1**.)*

---
*Status tổng thể: HOÀN TẤT MODULE 4 — 6/6 tasks tự động (96/96 EditMode, 9/9 PlayMode, PC 2/2 Passed)*
