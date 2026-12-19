# readmeteam2.md — Module 2: Session, Phòng chơi 2-7 người & Networking LAN (NGO + Unity Transport)
Tạo bởi: /thetasker
Ngày: 2026-12-19
Team: 2
Feature: Module 2: Session, Phòng chơi 2-7 người & Networking LAN (NGO + Unity Transport)

---

## Task List

### Task 2.1: Cài đặt và kiểm tra tương thích NGO, Unity Transport và AndroidManifest (ACCESS_LOCAL_NETWORK)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 16:14]
```text
Game/Packages/packages-lock.json (resolved cleanly on Unity 6000.7.1f1 LTS):
- com.unity.netcode.gameobjects: 3.3.1 (source: registry)
- com.unity.transport: 6.7.0 (source: builtin)
- com.unity.test-framework: 1.9.0 (source: builtin)
AndroidManifest.xml: INTERNET, ACCESS_NETWORK_STATE, ACCESS_WIFI_STATE, ACCESS_LOCAL_NETWORK, CHANGE_WIFI_MULTICAST_STATE
CS0618 warnings (openGLRequireES31): 0
AndroidProjectTests: 4/4 Passed (includes AndroidManifest_ContainsRequiredLanPermissions)
```

### Task 2.2: Viết Unit Tests TDD và triển khai Session (Rooms, Players, MatchStateMachine, Reconnection 30s)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 16:14]
```text
Game.Session.asmdef (noEngineReferences: true, references: Game.Core, rootNamespace: Arena.Session)
- Diagnostics/SessionErrorCode.cs (14 explicit error codes)
- Rooms/RoomState.cs, PasswordHasher.cs (SHA-256 + FixedTimeEquals), RoomSession.cs
- Players/PlayerSlot.cs (duplicate characters allowed, LastProcessedK2Seq & CommandSeq preserved)
- Match/MatchStateMachine.cs (7-state lifecycle, Countdown 3s, Loading timeout 15s)
- Reconnection/ReconnectPolicy.cs (warning 3s, hold 30s, backoff 1/2/4/8s)
SessionRoomAndApprovalTests: 5/5 Passed | MatchLifecycleAndReconnectTests: 5/5 Passed
```

### Task 2.3: Viết Unit Tests TDD và triển khai Networking LAN (Broadcast 1Hz, DTOs, Command/K2 Guard, NGO Bridge)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 16:14]
```text
Game.Networking.asmdef (noEngineReferences: true, references: Game.Core, Game.Session)
- Discovery/RoomBroadcastDto.cs, LanBroadcastCodec.cs (never carries password/hash), LanRoomRegistry.cs (3.5s expiry), LanConnectionEndpoint.cs
- Commands/NetworkDtos.cs (CharacterCommandDto has NO K2 flag; K2CastDto Reliable-only; JoinPayloadCodec; FullMatchSnapshotDto)
- Commands/CommandSequenceGuard.cs (ERR_CMD_OUT_OF_ORDER & ERR_K2_DUPLICATE_CAST across reconnect)
- Synchronization/NetworkTickAccumulator.cs (20 Hz decoupled from FPS)
Game.Networking.Unity.asmdef (references: Game.Core, Game.Session, Game.Networking, Unity.Netcode.Runtime, Unity.Networking.Transport)
- Transport/LanTransportConfigurator.cs, NgoLanSessionBridge.cs (ConnectionApproval + OnDisconnect + clean detach)
- Discovery/UdpLanDiscoveryService.cs (IDisposable, 30 open/close socket cycles OK)
NetworkingProtocolAndDiscoveryTests: 6/6 Passed
```

### Task 2.4: Chạy Regression + EditMode Tests (Module 1 + Module 2), nghiệm thu ISTQB 4 suites và đồng bộ Dashboard
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 16:14]
```text
$ unity test "d:\du an\appandroi\Game" --mode EditMode --editor-version 6000.7.1f1 --output "d:\du an\appandroi\Builds\Tests\team2_editmode.xml" --no-color -- -nographics
Test run completed. Exiting with code 0 (Ok). Run completed.
UNITY TEST EXIT: 0

$ powershell -ExecutionPolicy Bypass -File "d:\du an\appandroi\Tools\Test-Core.ps1"
result  : Passed
total   : 54
passed  : 54
failed  : 0
skipped : 0
Report: D:\du an\appandroi\Builds\Tests\20261219-161202-961.xml
TEST-CORE EXIT: 0
```

---

## Merge Notes
- Đã hoàn tất 3 điểm nhỏ trước Team 2:
  1. `GameClock.AdvanceFastForward(3600.001, 0.03125f)` dùng phép tính `decimal` chính xác cho kết quả đúng `115201` ticks (đã thêm regression test).
  2. Đã xóa `PlayerSettings.openGLRequireES31` gây cảnh báo `CS0618` ở cả `ProjectSettingsConfigurator.cs` và `AndroidProjectTests.cs`.
  3. Đã sửa ký hiệu thừa trong `Merge Notes` của `readmeteam1.md` để Company Dashboard đếm đúng `4/4 tasks` cho Team 1.
- Đã xác minh tương thích thực tế trên Unity `6000.7.1f1 LTS`: `com.unity.netcode.gameobjects` `3.3.1` (`registry`) và `com.unity.transport` `6.7.0` (`builtin`).
- Kiểm thử LAN thực tế trên điện thoại Android thật: **Pending** (chờ người dùng kết nối thiết bị).
- Quét/tạo mã QR (`ZXing.Net`): giữ Pending cho Phase 2 (`Discovery/` đang ở trạng thái In Progress).

## QA Verification
Tester: /theqa (ISTQB)
Date: 2026-12-19

### Test Matrix
| TC ID | Suite | Input | Expected | Actual | Status | Terminal Log | Notes |
|-------|-------|-------|----------|--------|--------|--------------|-------|
| TC-201 | Happy Path | Tạo phòng 7 người có mật khẩu `1234`, 6 Client vào đúng hash, cả 7 chọn trùng `NV01`, Host Start $\rightarrow$ Countdown (3s) $\rightarrow$ Loading $\rightarrow$ Playing $\rightarrow$ FinalDuel $\rightarrow$ Results $\rightarrow$ Lobby | Toàn bộ bước chuyển hợp lệ, Client reset `IsReady` khi về Lobby | 100% đúng trạng thái | PASSED | `SessionRoomAndApprovalTests 5/5; MatchLifecycleAndReconnectTests 5/5` | Không phá vỡ 37 tests Module 1 |
| TC-202 | Boundary | Phòng `4` từ chối người `5`; phòng `7` từ chối người `8`; 1 Host không Bot bị chặn Start; 1 Host + 1 Bot Start được; Loading timeout 15s không treo; `UdpLanDiscoveryService` 30 chu kỳ mở/đóng; `GameClock.AdvanceFastForward(3600.001, 0.03125f)` | `ERR_ROOM_FULL`; `ERR_NOT_ENOUGH_PLAYERS`; timeout chuyển `Playing`; 30 socket sạch; `115201` ticks | Tất cả đúng biên tuyệt đối | PASSED | `Test-Core.ps1: total=54, passed=54, failed=0, skipped=0` | Cả `NET-006..009`, `NET-019..020` và regression clock đạt |
| TC-203 | Security | Sai mật khẩu, lệch version, Bot overflow, người lạ vào giữa trận, gói Broadcast của phòng có mật khẩu, `CharacterCommandDto` không có K2, `K2CastDto` gửi trùng seq sau reconnect, `AndroidManifest.xml` chứa quyền `ACCESS_LOCAL_NETWORK` | Chặn đúng mã lỗi; Broadcast không chứa mật khẩu/hash; chặn trùng K2 (`ERR_K2_DUPLICATE_CAST`); đủ 4 quyền LAN | 100% đạt yêu cầu bảo mật & 0 cảnh báo `CS0618` | PASSED | `NetworkingProtocolAndDiscoveryTests 6/6; AndroidProjectTests 4/4` | Tách duy nhất 1 đường K2 Reliable |
| TC-204 | Data Integrity | Auto-fill không tính trùng Bot sẵn có; reconnect 3 lần liên tiếp trong hạn 30s giữ nguyên slot & `LastProcessedK2Seq = 7`; quá 30s bị `ERR_SESSION_EXPIRED`; `JoinPayloadCodec` round-trip; `NetworkTickAccumulator(20Hz)`; 30 chu kỳ mở/đóng `RoomSession` | Không nhân bản slot; giữ nguyên sequence; xóa sạch dữ liệu sau `CloseRoom()` | Tất cả assertions passed (`54/54`) | PASSED | `Builds\Tests\20261219-161202-961.xml: result=Passed, 54/54` | Tái sử dụng 100% `Game.Core` |

### Kết Luận
**NGHIỆM THU THÀNH CÔNG** — Toàn bộ **4/4 ISTQB test suites**, **54/54 EditMode tests** (38 tests Module 1 + 16 tests Module 2) và `Tools\Test-Core.ps1` đều đạt `PASSED` với log terminal thực tế trên Unity `6000.7.1f1 LTS`:
```text
UNITY TEST EXIT: 0 | result: Passed | total: 54 | passed: 54 | failed: 0 | skipped: 0
NGO: com.unity.netcode.gameobjects 3.3.1 (registry) | Transport: com.unity.transport 6.7.0 (builtin)
Report: D:\du an\appandroi\Builds\Tests\20261219-161202-961.xml
```
*(Ghi chú: Kiểm thử LAN trên thiết bị Android thật giữ trạng thái Pending cho tới khi người dùng kết nối điện thoại.)*
Dừng tại Team 2 theo yêu cầu để người dùng nghiệm thu trước khi triển khai Module 3.

---
*Status tổng thể: NGHIỆM THU THÀNH CÔNG — 4/4 tasks (54/54 tests đạt, 0 cảnh báo CS0618)*
