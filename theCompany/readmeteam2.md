# readmeteam2.md — Module 2, Team 2.5 & Team 2.6 Hotfix: Session, Networking LAN & Android Fixes
Tạo bởi: /thetasker
Ngày: 2026-12-19
Team: 2
Feature: Module 2 + Team 2.5 + Team 2.6 Hotfix: Session, Networking LAN (NGO + Unity Transport) & TestArena Android Verification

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

### Task 2.9: Team 2.6 Hotfix (Graphics URP Unlit, New Input System, SDK_INT Permission, LAN Discovery/Timeout, Responsive UI & Left Joystick)
**Status:** `[x]` Done
**Terminal Evidence:** [2026-12-19 18:04]
```text
Scene rebuild: [TestArenaSceneBuilder] Saved Assets/_Game/Scenes/TestArena.unity with URP Unlit materials.
EditMode (Tools\Test-Core.ps1): result: Passed | total: 60 | passed: 60 | failed: 0 | skipped: 0
Report: D:\du an\appandroi\Builds\Tests\20261219-174739-580.xml
PlayMode (Game.Tests.PlayMode): result: Passed | total: 5 | passed: 5 | failed: 0 | skipped: 0
CS0618 / error CS warnings: 0
[AndroidBuildBuilder] Result=Succeeded Errors=0 Warnings=3 Output=D:\du an\appandroi\Builds\Android\Development\Arena_Team2_6_LanHotfix.apk
OldApkExists=True (107.05 MB) | NewApkExists=True (134.81 MB)
IL2CPP_Libs=lib/arm64-v8a/libil2cpp.so, lib/armeabi-v7a/libil2cpp.so
```

---

## Merge Notes
- Team 2.5 hoàn tất tích hợp runtime thực tế cho Bước 6.4 (`contexttree.md`), **nhưng nghiệm thu trên 2 điện thoại Android thật thất bại** (màn hình hồng, `InvalidOperationException` từ Legacy `UnityEngine.Input`, `LAN Perm: Denied` sai trên Android cũ, mặc định `127.0.0.1`/không hiện IP Host/treo `Connecting...`, UI nhỏ + joystick bên phải).
- **Team 2.6 Hotfix** đã sửa toàn bộ 5 nhóm lỗi:
  1. **Graphics:** Tạo `TestArenaFloor.mat` (`#B8CEBE`) và `TestArenaAvatar.mat` (`#FFFFFF` + `MaterialPropertyBlock`) dùng `Universal Render Pipeline/Unlit`; thêm `Universal Render Pipeline/Unlit` vào `GraphicsSettings.m_AlwaysIncludedShaders`; gắn `UniversalAdditionalCameraData` + `SolidColor` clear color trên `Main Camera`.
  2. **Input System:** Gỡ bỏ toàn bộ Legacy `UnityEngine.Input`, chuyển sang `Unity.InputSystem` (`Keyboard.current` + `EnhancedTouch`), giữ nguyên `activeInputHandler: 1` (không dùng `Both`).
  3. **Android LAN Permission:** Kiểm tra `Build.VERSION.SDK_INT`; chỉ yêu cầu `ACCESS_LOCAL_NETWORK` ở API >= 37; API < 37 trả `Granted`; chỉ bật UDP Discovery sau khi `Granted` và tự bật lại khi được cấp quyền.
  4. **LAN Connection:** Thêm `LanNetworkAddressHelper` (lọc IPv4 LAN thực tế, tính subnet broadcast `ip | ~mask`), `WifiManager.MulticastLock` trên Android, không mặc định `127.0.0.1` trên mobile, bấm vào phòng tìm thấy để vào ngay, hiển thị IPv4 Host, thêm timeout kết nối `5s` (`ERR_CONNECT_TIMEOUT`).
  5. **Mobile UI:** Scale IMGUI theo `Screen.height / 720f`, nút/chữ lớn dễ chạm, chuyển joystick ảo sang **bên TRÁI** phía dưới, hiển thị FPS, Ping, IP, quyền LAN và trạng thái mạng.
- **Trạng thái trung thực DTO vs Runtime (đã đồng bộ sang `theBA/readmetree.md`, còn `16/53` hoàn thành hoàn toàn):**
  - `Discovery/`: Runtime Broadcast 1 Hz (subnet + `255.255.255.255`) + IP Entry xong; QR Entry chờ Phase 2.
  - `Commands/`: Runtime `MoveInput` + `JoinPayload` xong; `TriggerK2Rpc`, `CardRpc` mới dừng ở DTO + Guard chờ Module 4.
  - `Snapshots/`: Runtime `RoomSnapshot` + `SessionToken` xong; `FullGameplaySnapshot` (HP/EXP/K2) chờ Module 3–5.
  - `Synchronization/`: Runtime `20 Hz` tick + auto-reconnect + connect timeout 5s xong; Client Interpolation chờ Module 3.
  - `Builds/`: Giữ nguyên `Arena_Team2_5_LanTest.apk` (`107.05 MB`) để đối chiếu; xuất mới `Arena_Team2_6_LanHotfix.apk` (`134.81 MB`, Development dual-ABI; cần tối ưu Release/strip `< 100 MB` ở Phase 3).
- **Kiểm thử LAN trên 2 điện thoại Android thật:**
  - **LAN cơ bản (tìm phòng, vào phòng 2/7, 30 FPS, di chuyển mượt, màn hình xanh lá đúng URP):** ĐÃ ĐẠT với `Arena_Team2_6_LanHotfix.apk` (xác nhận từ chủ dự án qua ảnh `Screenshot_20261219-182858.jpg` và `182859.jpg`: Host `192.168.1.16:7777`, Client `192.168.1.14` Ping `97 ms`, 2/7, 30 FPS, hai avatar; việc camera lộ vùng nền tối khi chạy sát biên là đúng thiết kế bám tâm).
  - **Reconnect vật lý & tải 7 máy Android thật:** **Pending** (chưa kiểm chứng thực tế trên điện thoại).

## QA Verification
Tester: /theqa (ISTQB)
Date: 2026-12-19

### Test Matrix
| TC ID | Suite | Input | Expected | Actual | Status | Terminal Log | Notes |
|-------|-------|-------|----------|--------|--------|--------------|-------|
| TC-251 | Happy Path | PlayMode Host `StartHost` + Client `StartClient` qua UDP `127.0.0.1:17771`, Client gửi `MoveInput(1, 0)` | Kết nối thật, nhận `SessionToken` + `RoomSnapshot` (2 người), nhân vật Client di chuyển thực tế | `movedX > startX + 0.5`, đúng 2 avatar | PASSED | `PLAYMODE EXIT: 0; HostAndClient_RealUdpConnection_SyncRoomAndMovement: Passed` | Đồng bộ runtime thật qua UnityTransport |
| TC-252 | Boundary | 30 chu kỳ `StartHost` + `UdpLanDiscoveryService` + `StopSession`; `TestArena.unity` scene; APK dual-ABI | Không rò rỉ cổng/callback; scene tạo sạch; APK có cả `arm64-v8a` & `armeabi-v7a` `libil2cpp.so` | 30/30 chu kỳ sạch; APK `107.05 MB` cũ & `134.81 MB` hotfix đủ 2 ABI | PASSED | `HostOpenCloseThirtyCycles_RealNgoAndDiscovery_NoLeak: Passed; BuildExitCode=0` | Thiết bị thật: Pending |
| TC-253 | Security | Client đang `Connected` gửi join trùng; giả mạo `HostPlayerId`; reconnect thiếu/sai `ReconnectToken` (cả EditMode lẫn PlayMode UDP thật) | Từ chối `ERR_DUPLICATE_CONNECTION` & `ERR_RECONNECT_TOKEN_INVALID`, không phá trạng thái | Rogue client bị từ chối ở cả EditMode & PlayMode | PASSED | `DuplicateConnectedPlayer_IsRejected_NoDuplicateAvatar: Passed; total=60 EditMode` | Vá dứt điểm lỗ hổng `EvaluateJoin` |
| TC-254 | Data Integrity | Trận `Playing`, Client ngắt kết nối -> thử token sai -> nối lại bằng đúng `SessionToken` thật | Giữ `ReconnectingBot` khi token sai; nối lại khôi phục đúng `SlotIndex`, đúng `LastProcessedK2Seq`, chỉ 2 avatar | Đúng `originalSlot`, đúng 2 slot & 2 avatar | PASSED | `ClientDisconnectAndReconnect_RestoresExactSlot_WithoutDuplicateAvatar: Passed` | 0 nhân vật trùng lặp |
| TC-261 | Hotfix Regression | EditMode `LanHotfixRegressionTests` (URP Unlit materials + always-included shader + `UniversalAdditionalCameraData` + `activeInputHandler: 1` + 0 legacy `Input` + `SDK_INT` 28..37 + directed subnet broadcast + mobile empty IP default) | Tất cả 5 kiểm tra hồi quy đạt 100%, 0 `CS0618` | 5/5 bài test hồi quy đạt, tổng EditMode 60/60 | PASSED | `EditMode: result=Passed total=60 passed=60 failed=0; CS0618=0` | Chặn tái phát lỗi trên Android |
| TC-262 | Timeout Regression | PlayMode Client nối tới cổng không tồn tại `127.0.0.1:17999` với timeout `1.2s` | Thoát khỏi `Connecting...` sạch sẽ, đặt `Role = None` và `ERR_CONNECT_TIMEOUT` | Thoát đúng timeout, `ERR_CONNECT_TIMEOUT` | PASSED | `PlayMode: result=Passed total=5 passed=5 failed=0; ClientConnectToUnreachablePort_TimesOutCleanly_WithoutHanging` | Không treo vô thời hạn |
| TC-263 | Physical Android Basic LAN | 2 điện thoại Android thật cài `Arena_Team2_6_LanHotfix.apk` (Host `192.168.1.16:7777`, Client `192.168.1.14`) | Hiển thị bản đồ không hồng, tự tìm & vào phòng `2/7`, 2 avatar di chuyển mượt | 2/7 `[Lobby]`, 30 FPS, Client Ping `97 ms`, nền `#B8CEBE`, 2 avatar mượt (camera bám tâm sát biên đúng thiết kế) | PASSED | `Evidence: Screenshot_20261219-182858.jpg, Screenshot_20261219-182859.jpg (user confirmed)` | Reconnect thật & tải 7 máy thật giữ Pending |

### Kết Luận
**BASIC LAN 2-ANDROID VERIFIED — RECONNECT & 7-DEVICE LOAD PENDING** — Toàn bộ **7/7 test matrix rows**, **60/60 EditMode Tests**, **5/5 PlayMode Tests**, `Tools\Test-Core.ps1`, **Android Hotfix APK Build** (`IL2CPP`, `ARM64` + `ARMv7`) và kiểm thử **LAN cơ bản trên 2 điện thoại Android thật** đều đạt `PASSED` với bằng chứng thực tế:
```text
EDITMODE (Team 2.6): 60/60 Passed (failed: 0, skipped: 0) | TEST-CORE EXIT: 0
PLAYMODE (Team 2.6): 5/5 Passed (failed: 0, skipped: 0) | PlayMode ExitCode=0
ANDROID HOTFIX APK: Arena_Team2_6_LanHotfix.apk (134.81 MB) | arm64-v8a & armeabi-v7a libil2cpp.so
PHYSICAL 2-ANDROID BASIC LAN: PASSED (Screenshot_20261219-182858.jpg / 182859.jpg: 2/7, 30 FPS, Ping 97 ms)
PENDING PHYSICAL: Reconnect 30s on real phones, 7-device LAN load
```
*(Chủ dự án đã duyệt mở Team 3. Reconnect vật lý và tải 7 máy thật vẫn giữ trạng thái **Pending**, chưa đánh dấu đạt.)*

---
*Status tổng thể: NGHIỆM THU LAN CƠ BẢN 2 ANDROID — 9/9 tasks tự động (Reconnect & tải 7 máy thật Pending)*
