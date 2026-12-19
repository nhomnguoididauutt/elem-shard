# readmeteam2.md — Module 2 & Team 2.5: Session, Networking LAN & Integration Verification
Tạo bởi: /thetasker
Ngày: 2026-12-19
Team: 2
Feature: Module 2 + Team 2.5: Session, Networking LAN (NGO + Unity Transport) & TestArena Verification

---

## Task List

### Task 2.1: Cài đặt và kiểm tra tương thích NGO, Unity Transport và AndroidManifest (ACCESS_LOCAL_NETWORK)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 17:28]
```text
Game/Packages/packages-lock.json (Unity 6000.7.1f1 LTS):
- com.unity.netcode.gameobjects: 3.3.1 (source: registry)
- com.unity.transport: 6.7.0 (source: builtin)
- com.unity.test-framework: 1.9.0 (source: builtin)
AndroidManifest.xml: INTERNET, ACCESS_NETWORK_STATE, ACCESS_WIFI_STATE, ACCESS_LOCAL_NETWORK, CHANGE_WIFI_MULTICAST_STATE
CS0618 warnings: 0 | AndroidProjectTests: 4/4 Passed
```

### Task 2.2: Viết Unit Tests TDD và triển khai Session (Rooms, Players, MatchStateMachine, Reconnection 30s)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 17:28]
```text
Game.Session.asmdef (noEngineReferences: true, references: Game.Core)
- Diagnostics/SessionErrorCode.cs (16 explicit error codes including ERR_DUPLICATE_CONNECTION, ERR_RECONNECT_TOKEN_INVALID)
- Players/PlayerSlot.cs (32-byte CSPRNG ReconnectToken)
- Rooms/RoomState.cs, PasswordHasher.cs, RoomSession.cs
- Match/MatchStateMachine.cs, Reconnection/ReconnectPolicy.cs
```

### Task 2.3: Viết Unit Tests TDD và triển khai Networking LAN (Broadcast 1Hz, DTOs, Command/K2 Guard, NGO Bridge)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 17:28]
```text
Game.Networking.asmdef + Game.Networking.Unity.asmdef
- Discovery/RoomBroadcastDto.cs, LanBroadcastCodec.cs, LanRoomRegistry.cs, LanConnectionEndpoint.cs
- Commands/NetworkDtos.cs (JoinPayloadCodec incl. ReconnectToken; CharacterCommandDto has NO K2 flag), CommandSequenceGuard.cs
- Snapshots/RoomSnapshotCodec.cs (RoomSnapshotCodec, SessionTokenCodec, MovementInputCodec)
- Synchronization/NetworkTickAccumulator.cs, LanClientReconnectController.cs, LanArenaSimulation.cs
```

### Task 2.4: Chạy Regression + EditMode Tests (Module 1 + Module 2)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 17:28]
```text
$ unity test "d:\du an\appandroi\Game" --mode EditMode --editor-version 6000.7.1f1 --output "d:\du an\appandroi\Builds\Tests\team2_5_editmode.xml" --no-color -- -nographics
UNITY TEST EXIT: 0 | result: Passed | total: 55 | passed: 55 | failed: 0 | skipped: 0
$ powershell -ExecutionPolicy Bypass -File "d:\du an\appandroi\Tools\Test-Core.ps1"
TEST-CORE EXIT: 0
```

### Task 2.5: Sửa lỗi bảo mật RoomSession.EvaluateJoin (chặn trùng Connected & xác thực ReconnectToken)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 17:28]
```text
- Connected player sending duplicate join -> ERR_DUPLICATE_CONNECTION (also blocks HostPlayerId spoofing)
- ReconnectingBot missing/wrong token -> ERR_RECONNECT_TOKEN_INVALID (keeps ReconnectingBot state)
- Valid ReconnectToken within 30s -> Approved (isReconnect: true), preserves SlotIndex & LastProcessedK2Seq
SessionRoomAndApprovalTests + MatchLifecycleAndReconnectTests: 100% Passed (part of 55/55 EditMode)
```

### Task 2.6: Tích hợp Networking Runtime & Android LAN Permission Helper
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 17:28]
```text
- Transport/AndroidLanPermissionHelper.cs (ACCESS_LOCAL_NETWORK runtime check/request on Android)
- Transport/NgoLanSessionBridge.cs (local Host bypass check, TryConsumeApprovedJoin, clean detach)
- Transport/LanNetworkRuntime.cs (StartHost, StartClient, UDP Broadcast 1Hz, IP join, CustomMessagingManager, auto-reconnect 1/2/4/8s, PingMs via UnityTransport.GetCurrentRtt, clean StopSession)
```

### Task 2.7: Tạo Scene TestArena.unity tối thiểu & PlayMode LAN Integration Tests
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 17:28]
```text
$ Unity.exe -executeMethod Arena.Editor.TestArenaSceneBuilder.BuildScene
SCENE EXIT: 0 | TestArena exists: True (Assets/_Game/Scenes/TestArena.unity)
$ unity test "d:\du an\appandroi\Game" --mode PlayMode --editor-version 6000.7.1f1 --output "d:\du an\appandroi\Builds\Tests\team2_5_playmode.xml" --no-color -- -nographics
PLAYMODE EXIT: 0 | result: Passed | total: 4 | passed: 4 | failed: 0 | skipped: 0
  - HostAndClient_RealUdpConnection_SyncRoomAndMovement : Passed
  - DuplicateConnectedPlayer_IsRejected_NoDuplicateAvatar : Passed
  - ClientDisconnectAndReconnect_RestoresExactSlot_WithoutDuplicateAvatar : Passed
  - HostOpenCloseThirtyCycles_RealNgoAndDiscovery_NoLeak : Passed
```

### Task 2.8: Build APK Android LAN Test (IL2CPP, ARM64 + ARMv7)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 17:28]
```text
ANDROID LAN BUILD EXIT: 0
APK PATH: D:\du an\appandroi\Builds\Android\Development\Arena_Team2_5_LanTest.apk
APK SIZE MB: 107.05
IL2CPP LIBS FOUND:
  - lib/arm64-v8a/libil2cpp.so
  - lib/armeabi-v7a/libil2cpp.so
BUILD LOG: D:\du an\appandroi\Builds\Reports\android_lan_test_build.log
```

---

## Merge Notes
- Team 2.5 hoàn tất tích hợp runtime thực tế cho Bước 6.4 (`contexttree.md`).
- **Trạng thái trung thực DTO vs Runtime (đã đồng bộ sang `theBA/readmetree.md`, còn `16/53` hoàn thành hoàn toàn):**
  - `Discovery/`: Runtime Broadcast 1 Hz + IP Entry xong; QR Entry chờ Phase 2.
  - `Commands/`: Runtime `MoveInput` + `JoinPayload` xong; `TriggerK2Rpc`, `CardRpc` mới dừng ở DTO + Guard chờ Module 4.
  - `Snapshots/`: Runtime `RoomSnapshot` + `SessionToken` xong; `FullGameplaySnapshot` (HP/EXP/K2) chờ Module 3–5.
  - `Synchronization/`: Runtime `20 Hz` tick + auto-reconnect xong; Client Interpolation chờ Module 3.
  - `Builds/`: APK Development dual-ABI `107.05 MB` (cần tối ưu Release/strip `< 100 MB` ở Phase 3).
- **Kiểm thử LAN trên điện thoại Android thật:** **Pending** (chờ người dùng kết nối thiết bị).

## QA Verification
Tester: /theqa (ISTQB)
Date: 2026-12-19

### Test Matrix
| TC ID | Suite | Input | Expected | Actual | Status | Terminal Log | Notes |
|-------|-------|-------|----------|--------|--------|--------------|-------|
| TC-251 | Happy Path | PlayMode Host `StartHost` + Client `StartClient` qua UDP `127.0.0.1:17771`, Client gửi `MoveInput(1, 0)` | Kết nối thật, nhận `SessionToken` + `RoomSnapshot` (2 người), nhân vật Client di chuyển thực tế | `movedX > startX + 0.5`, đúng 2 avatar | PASSED | `PLAYMODE EXIT: 0; HostAndClient_RealUdpConnection_SyncRoomAndMovement: Passed` | Đồng bộ runtime thật qua UnityTransport |
| TC-252 | Boundary | 30 chu kỳ `StartHost` + `UdpLanDiscoveryService` + `StopSession`; `TestArena.unity` scene; APK dual-ABI | Không rò rỉ cổng/callback; scene tạo sạch; APK có cả `arm64-v8a` & `armeabi-v7a` `libil2cpp.so` | 30/30 chu kỳ sạch; APK `107.05 MB` đủ 2 ABI | PASSED | `HostOpenCloseThirtyCycles_RealNgoAndDiscovery_NoLeak: Passed; ANDROID LAN BUILD EXIT: 0` | Thiết bị thật: Pending |
| TC-253 | Security | Client đang `Connected` gửi join trùng; giả mạo `HostPlayerId`; reconnect thiếu/sai `ReconnectToken` (cả EditMode lẫn PlayMode UDP thật) | Từ chối `ERR_DUPLICATE_CONNECTION` & `ERR_RECONNECT_TOKEN_INVALID`, không phá trạng thái | Rogue client bị từ chối ở cả EditMode & PlayMode | PASSED | `DuplicateConnectedPlayer_IsRejected_NoDuplicateAvatar: Passed; total=55 EditMode` | Vá dứt điểm lỗ hổng `EvaluateJoin` |
| TC-254 | Data Integrity | Trận `Playing`, Client ngắt kết nối $\rightarrow$ thử token sai $\rightarrow$ nối lại bằng đúng `SessionToken` thật | Giữ `ReconnectingBot` khi token sai; nối lại khôi phục đúng `SlotIndex`, đúng `LastProcessedK2Seq`, chỉ 2 avatar | Đúng `originalSlot`, đúng 2 slot & 2 avatar | PASSED | `ClientDisconnectAndReconnect_RestoresExactSlot_WithoutDuplicateAvatar: Passed` | 0 nhân vật trùng lặp |

### Kết Luận
**NGHIỆM THU THÀNH CÔNG** — Toàn bộ **4/4 ISTQB suites**, **55/55 EditMode Regression Tests**, **4/4 PlayMode LAN Integration Tests**, `Tools\Test-Core.ps1` và **Android LAN Test APK Build** (`IL2CPP`, `ARM64` + `ARMv7`) đều đạt `PASSED` với log terminal thực tế:
```text
EDITMODE: 55/55 Passed (failed: 0, skipped: 0) | TEST-CORE EXIT: 0
PLAYMODE: 4/4 Passed (failed: 0, skipped: 0) | PLAYMODE EXIT: 0
ANDROID LAN APK: Arena_Team2_5_LanTest.apk (107.05 MB) | arm64-v8a & armeabi-v7a libil2cpp.so
```
*(Kiểm thử trên điện thoại Android thật giữ trạng thái Pending chờ người dùng kết nối thiết bị.)*
Dừng tại Team 2.5 theo yêu cầu để người dùng nghiệm thu trước khi triển khai Team 3.

---
*Status tổng thể: NGHIỆM THU THÀNH CÔNG — 8/8 tasks (55/55 EditMode, 4/4 PlayMode, APK LAN Test xác minh)*
