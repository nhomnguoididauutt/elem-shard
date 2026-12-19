# readmeteam5.md — Module 5: Hồi sinh 3 Mạng, Boss, Final Duel, Bot AI, Developer Mode Phase 1 & Tối ưu Mạng Phòng 4–7 Người
Tạo bởi: /thetasker
Ngày: 2026-12-19
Team: 5
Feature: Module 5 — Hệ thống Hồi sinh 3 mạng (Ghost xuyên tường, 10 tim, tế đàn tích lũy 5s, bất tử 2s), Boss Tinh Thạch Vương (bù EXP 1 lần, +1 cấp giữ %), Final Duel & Tie-breaker 3 chiều (`Kills -> Level -> TotalPlayerDamageDealt -> Đồng hạng 1`), Bot AI 5–10 Hz (1 người + 6 Bot chơi hết trận), Developer Mode Phase 1 Host-only (10 công cụ + FPS/RAM/Ping), khắc phục triệt để phân mảnh EXP 4/7 người & ngân sách snapshot 20Hz `<= 1200B`

---

## Task List

### Task 5.1: Viết TDD EditMode Tests & Đóng 3 Khoảng Trống Phủ Test Theo Review Của Codex
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:02]
```text
TDD suites added:
  - RevivalBossAndFinalDuelTests.cs (4 tests: altar cumulative 5s + 10 hearts + invuln 2s, Boss spawn/refill/+1 keep %, 3-way simultaneous death, 4->1 skip FinalDuel & 2-alive immediate FinalDuel + Rematch reset)
  - BotAiAndDevModeTests.cs (3 tests: 1 Host + 6 Bots AutoFill full match to Results even after Host eliminated, DevMode Host-only 10 tools + rejections, Bot real K2 chain)
Codex test gaps closed:
  - CardsAndPityTests: 34,000 x 3-card = 102,000 real draws through CardDrawEngine.TryCreateOffer (caught & fixed real duplicate-card-ID bug via excludedIds HashSet)
  - K1K2AndStatusTests: K2 chain earned organically via CardDrawEngine offers (zero ForceSeedChain)
  - NetworkingProtocolAndDiscoveryTests: 7-player + 60-projectile 20Hz snapshot byte budget <= 1200B & ExpOrbDeltaCodec roundtrip
EditMode (Tools\Test-Core.ps1): result: Passed | total: 106 | passed: 106 | failed: 0 | skipped: 0 | CS0618: 0
Report: D:\du an\appandroi\Builds\Tests\20261219-220159-053.xml
```

### Task 5.2: Triển khai Hệ thống Hồi sinh 3 Mạng (`RevivalSystem`) & Boss Sự kiện (`BossSystem`)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:02]
```text
- Gameplay/Revival/RevivalSystem.cs: 3 altars (cumulative 5s progress preserved when leaving), hearts pool (10 required, once each), Ghost state clears DoTs/CCs/buffs/pending offers, post-revive 2s invulnerability revoked on attack/K1/K2, single revive per death epoch (ERR_REVIVE_METHOD_EXHAUSTED), locked in FinalDuel (ERR_REVIVE_LOCKED_IN_FINAL_DUEL), 3rd death -> Eliminated
- Gameplay/Boss/BossSystem.cs: spawns once at 60-120s OR <20% ground EXP, exact deficit refill once (ExpOrbs.RefillToCapOnce), duplicate ERR_BOSS_ALREADY_SPAWNED,Boss excluded from TotalPlayerDamageDealt, kill grants +1 level keeping % progress
- Gameplay/Diagnostics/GameplayErrorCode.cs: +5 error codes (ReviveMethodExhausted, ReviveLockedInFinalDuel, BossAlreadySpawned, DevCmdUnauthorized, DevInvalidCardId)
```

### Task 5.3: Triển khai `EndOfTickEvaluator` (Final Duel & Tie-Breaker) & `BotBrain` (5–10 Hz)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:02]
```text
- Gameplay/FinalDuel/EndOfTickEvaluator.cs: ALIVE >=3 keeps Playing, ALIVE ==2 enters FinalDuel (incl. 2-player match start) clearing hearts/altars & eliminating ghosts, 4->1 skips FinalDuel straight to Results, 3-way simultaneous death ranks by Kills -> Level -> TotalPlayerDamageDealt -> Shared Rank 1 (never EntityId)
- Gameplay/Bots/BotBrain.cs: staggered 5-10 Hz decisions (RandomStream.Bots), unstuck 0.5s, spends real CardDrawEngine offers, casts real K1 & K2 chains, handles ReconnectingBot slots; 1 Host + 6 Bots completes full match to RoomState.Results even after Host is eliminated
```

### Task 5.4: Triển khai `Game.Developer` (Host-Only Phase 1, 10 Công cụ) & UI Trong `TestArenaController`
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:02]
```text
- Developer/Game.Developer.asmdef (noEngineReferences: true) + Developer/DeveloperCommandExecutor.cs: strict Host check (ERR_DEV_CMD_UNAUTHORIZED), invalid card guard (ERR_DEV_INVALID_CARD_ID), all 10 tools (+EXP, +Level, GrantCard, +K2/-K2, SpawnBoss, Kill/Revive, AddBot, CooldownScale)
- LanNetworkRuntime: rejects every remote Client Arena.DevCmd packet & logs Arena.Core.LogLevel.Warning
- TestArenaController: Lobby +Bot/-Bot/AutoFill, pooled Boss/Heart/Altar meshes, Ghost revival progress bar, FinalDuel banner, shared Edge Directional Indicators (BOSS / ĐỐI THỦ), Results ranking overlay + PLAY AGAIN -> LOBBY, #if DEVELOPMENT_BUILD || UNITY_EDITOR Dev Console (F1 / DEV, FPS/RAM/Ping every 0.5s)
```

### Task 5.5: Sửa Phân mảnh EXP 4/7 Người, Delta Sync & Ngân sách 20Hz Snapshot `<= 1200B` (Codex Finding) + PlayMode 10/10
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:07]
```text
- RoomSnapshotCodec.cs: compact binary (16-byte GUIDs, quantized pos/aim/cd/HP, HeartsCollected & AltarProgressSeconds), hard MaxUnreliableSnapshotBytes=1200 guard keeping 20Hz UnreliableSequenced strictly below NGO 1296B limit
- CombatVisualEventCodec: batch capped at 32 events (<1032B)
- LanNetworkRuntime: full EXP sync switched to NetworkDelivery.ReliableFragmentedSequenced (handles 4p 98 orbs / 1376B and 7p 164 orbs / 2300B safely) + ExpOrbDeltaCodec (ReliableSequenced) for incremental pickups + WorldPropsSyncCodec
- PlayMode (team5_playmode.xml): EXIT_CODE=0 | Total=10 Passed=10 Failed=0 Skipped=0 | OverflowException count: 0
  - FourAndSevenSlotRooms_FragmentedExpSync_BossRefill_Reconnect_AndHostOnlyDevMode : Passed
  - HostAndClient_ExpPickup_CardOffer_K1_AndK2IdempotentOverUdp (incl. Client -> Host K1) : Passed
```

### Task 5.6: Rebuild Windows Mono Incremental, PC 2-Instance Smoke Test & Post-Build EditMode Regression
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 22:09]
```text
Start-LanPcTest.ps1 -SmokeTest -HostChar NV02 -ClientChar NV02:
  [Start-LanPcTest] Built ArenaPcTest.exe in 99.09s.
  [SMOKE CYCLE 1 PASSED] state=FinalDuel | launchToPlaying=12.23s | slots=2/7 | hostChar=NV02 | clientChar=NV02 | hostFps=280 | clientFps=318 | clientPing=124ms
  [SMOKE CYCLE 2 PASSED] state=FinalDuel | launchToPlaying=12.59s | slots=2/7 | hostChar=NV02 | clientChar=NV02 | hostFps=269 | clientFps=319 | clientPing=115ms
PC SMOKE EXIT: 0
```
**Post-Windows-build EditMode (`Tools\Test-Core.ps1`):**
```text
result: Passed | total: 106 | passed: 106 | failed: 0 | skipped: 0
Report: D:\du an\appandroi\Builds\Tests\20261219-220916-814.xml
```

---

## Merge Notes
- Xử lý trọn vẹn **3 cảnh báo kỹ thuật từ Codex**: (1) `ExpSyncMessageName` dùng `ReliableFragmentedSequenced` + `ExpOrbDeltaCodec` (`ReliableSequenced`) cho room 4/7 người (98/164 hạt, `0 OverflowException`); (2) nén `RoomSnapshotCodec` + khóa cứng `1200B` giữ luồng 20Hz là `UnreliableSequenced`; (3) đóng cả 3 lỗ hổng test (102k lượt rút 3 lá qua `CardDrawEngine`, Client K1 tới Host qua UDP thật, và chuỗi K2 tự tích qua lượt chọn).
- Bắt được và sửa **1 lỗi thực tế** trong `CardDrawEngine.DrawThreeCards`: có thể xuất hiện 2 lá trùng ID trong cùng 1 offer 3 lá khi rút cùng phẩm chất hiếm; đã thêm `excludedIds` + fallback để đảm bảo 100% offer có 3 lá khác nhau.
- Các bản sửa nhỏ ở kiểm thử: cập nhật 3 test 2 người & `Start-LanPcTest.ps1` kỳ vọng `RoomState.FinalDuel` ngay đầu trận theo đúng BA 5.2; tách `LastFullExpSyncOrbCount` để phân biệt gói full ban đầu với delta nhặt sớm của Bot; xác nhận Boss tự sinh khi EXP `< 20%` và lệnh `SpawnBoss` thứ 2 bị chặn bằng `ERR_BOSS_ALREADY_SPAWNED`.
- **Không build APK Android ở mốc này** để tiết kiệm thời gian; rebuild Windows Mono incremental mất `99.09s`.
- **Giữ nguyên Pending trên thiết bị Android thật:** retest mượt Host 3.1, cảm ứng UI Module 4–5 (thẻ, K1/K2, Ghost, Results, Dev Console), Wi-Fi reconnect 30s thật, tải 7 điện thoại thật, chỉ số Galaxy A12 và đo RTT steady-state (giá trị `115–124 ms` trên PC loopback chỉ là mẫu ban đầu lúc khởi động).

## QA Verification
Tester: /theqa (ISTQB)
Date: 2026-12-19

### Test Matrix
| TC ID | Suite | Input | Expected | Actual | Status | Terminal Log | Notes |
|-------|-------|-------|----------|--------|--------|--------------|-------|
| TC-501 | Happy Path | Hồi sinh tế đàn tích lũy 5s + 10 tim (bất tử 2s hủy khi đánh); Boss `<20%` EXP bù 1 lần + giết `+1` cấp giữ `%`; 1 Host + 6 Bot chơi tới `Results`; chuỗi K2 tự tích qua offer; Client K1 qua UDP | Đủ luồng Module 5, 1+6 kết thúc kể cả khi Host bị loại, K1 kích hoạt phía Host | Đạt 100% EditMode & PlayMode | PASSED | `total=106 passed=106 failed=0; PlayMode: Total=10 Passed=10 Failed=0` | Reports `20261219-220916-814.xml`, `team5_playmode.xml` |
| TC-502 | Boundary | 3 người chết đồng thời (`Kills->Level->Damage->Đồng hạng 1`); `4->1` bỏ qua FinalDuel; 2 người vào `FinalDuel` ngay; 4p 98 hạt (`1376B`) & 7p 164 hạt (`2300B`) qua UDP; 7p + 60 đạn `<=1200B`; 34k×3=`102k` lá qua `CardDrawEngine` | Không `OverflowException`, không trùng ID trong offer 3 lá, gói 20Hz giữ `<=1200B` | 0 `OverflowException`, offer 3 lá duy nhất, snapshot trong ngân sách | PASSED | `OverflowException count in team5_playmode.log: 0; Total=10 Passed=10` | Đã sửa bug trùng lá trong `DrawThreeCards` |
| TC-503 | Security | Non-Host gọi DevMode cục bộ & Client gửi gói `Arena.DevCmd` qua UDP; thẻ không tồn tại; gọi hồi sinh trong FinalDuel; gọi hồi sinh trùng cùng mạng; gọi Boss lần 2 | Chặn đúng mã lỗi (`ERR_DEV_CMD_UNAUTHORIZED`, `ERR_DEV_INVALID_CARD_ID`, `ERR_REVIVE_LOCKED_IN_FINAL_DUEL`, `ERR_REVIVE_METHOD_EXHAUSTED`, `ERR_BOSS_ALREADY_SPAWNED`) | 100% bị chặn an toàn, `DevUnauthorizedAttemptsReceived > 0` | PASSED | `BotAiAndDevModeTests + FourAndSevenSlotRooms: Passed (EXIT_CODE=0)` | Dev Console ẩn ngoài Development/Editor |
| TC-504 | Data Integrity | `Rematch` reset sạch Boss/RevivesLocked/Hearts/Altars; reconnect nhận lại full fragmented EXP & khớp số lượng sống với Host; PC 2-process smoke `NV02/NV02` | Sạch trạng thái cũ, khớp `2/7` `FinalDuel` trên 2 tiến trình thật | Đạt cả 2 chu kỳ smoke + post-build EditMode 106/106 | PASSED | `SMOKE CYCLE 1=12.23s (FinalDuel); CYCLE 2=12.59s (FinalDuel); 106/106 Passed` | RTT `115-124ms` là mẫu loopback khởi động |

### Kết Luận
**MODULE 5 AUTOMATED + PC 2-PROCESS VERIFIED — ANDROID TESTING PENDING** — Toàn bộ **4/4 suites ISTQB**, **106/106 EditMode** (gồm post-Windows-build & `102,000` lượt rút bài qua engine thật), **10/10 PlayMode** (gồm 4p `98` hạt & 7p `164` hạt qua `ReliableFragmentedSequenced`, `0 OverflowException`), và **2/2 chu kỳ PC 2-instance thật** đều đạt `PASSED` với log terminal thực tế:
```text
EDITMODE: 106/106 Passed (failed: 0, skipped: 0, CS0618: 0) | Report: 20261219-220916-814.xml
PLAYMODE: 10/10 Passed (failed: 0, skipped: 0, OverflowException: 0) | Report: team5_playmode.xml
WINDOWS REBUILD: ArenaPcTest.exe in 99.09s | PC SMOKE: 2/2 Passed (12.23s / 12.59s, FinalDuel)
```
*(Không build APK Android ở mốc này. Sẵn sàng chuyển sang **Module 6 & Phase 2/3 — Core Loop Scene Flow, SaveSettings, QR, Mỹ thuật/SFX miễn phí, Stress Tests & RC v1.0 nội bộ**.)*

---
*Status tổng thể: HOÀN TẤT MODULE 5 — 6/6 tasks tự động (106/106 EditMode, 10/10 PlayMode, PC 2/2 Passed)*
