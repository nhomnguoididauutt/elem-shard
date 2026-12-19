# LỘ TRÌNH THỰC THI ĐẾN BẢN 1.0 NỘI BỘ (DURABLE EXECUTION PLAN)

Cập nhật: 2026-12-19 | Chủ dự án đã gỡ cổng dừng từng team; tiếp tục tự động đến bản ứng viên `v1.0.0` nội bộ (không tự phát hành, không push remote, không chi phí, không ký phát hành).
Giữ nguyên các đường dẫn riêng của Codex: `Tools/build_status.py` và `Docs/Review/`.

## Nguyên tắc vận hành xuyên suốt
1. **Không gián đoạn build đang chạy; không chạy 2 Unity process cùng project.**
2. **TDD + Verification thật:** Viết test trước → triển khai → chạy EditMode/PlayMode/PC 2-instance → tích hợp scene thật → cập nhật QA/BA/Dashboards → commit local riêng từng mốc (KHÔNG `git push`).
3. **Trung thực trạng thái:** Mọi kiểm thử điện thoại thật, 7 máy thật, chỉ số Galaxy A12 và review mỹ thuật thiếu bằng chứng thực tế bắt buộc giữ **Pending**.
4. **Chiến lược build tiết kiệm thời gian:** Dùng môi trường PC 2-instance (Team 3.2) làm vòng lặp test chính; gom thay đổi vào APK Android tại các mốc thực sự cần test thiết bị. Luôn giữ `Game/Library/`, `BurstCache`, `Gradle` cache và mọi APK cũ.
5. **Tách kiến trúc chuẩn & zero hardcode:** Mọi thông số cân bằng đặt trong `GameConfig` / `ScriptableObject`; không thêm `TODO` hack hay `UnityEngine.Input` cũ (`activeInputHandler: 1`).

## Trình tự mốc thực thi đến v1.0 nội bộ
- **Team 3.1 — Smooth Host Hotfix (`[x]` Đã hoàn tất mã/APK `8bd186d` | Android 3.1 test thật: Pending):**
  - Tách hiển thị pose/aim/đạn cục bộ của Host khỏi nhịp mạng 20 Hz, đồng bộ + camera `LateUpdate`.
  - Cache `GetBroadcastEndpoints` + payload, ngừng quét `NetworkInterface` khi đang trận.
  - Zero-alloc `DrainVisualEvents` + reusable snapshot buffers.
  - `FrameTimeTracker` HUD dev (`FPS | Max | Slow | Ping`).
  - Xác minh `77/77 EditMode`, `7/7 PlayMode`, APK `Arena_Team3_1_SmoothHost.apk` (`135.41 MB`) dual-ABI (`1955.25s`, 470+470 C++ files, overlap `1727.0s`).
- **Team 3.2 — Môi trường Test LAN 2 Instance trên PC (`[x]` Hoàn tất, không build APK):**
  - `WindowsStandaloneSupport` Mono (`ArenaPcTest.exe`) + `Tools/Start-LanPcTest.ps1` / `Stop-LanPcTest.ps1` + `Docs/PC_LAN_TEST_GUIDE.md`.
  - `80/80 EditMode`, `8/8 PlayMode`, smoke test 2 chu kỳ OS process thật (`12.63s` & `12.58s` từ khởi chạy tới `[Playing]`, `2/7`, chọn trùng `NV02`, ~307–318 FPS).
  - Chừa sẵn 7 slot cho Bot ở Module 5; chưa triển khai AI/EXP/K2 sớm.
- **Module 4 (Team 4) — EXP, Bộ thẻ, K1 & K2 đồng bộ Host (`[x]` Hoàn tất, không build APK):**
  - `ExpOrbTable` (`ExpCap = 250 + 550×N`, `ExpRequired = 40 + 15×(L-1)` từ `GameConfig`, atomic pickup, không trùng).
  - `CardCatalog` (`24+16+4=44` lá từ `bộthẻ.md`, ánh xạ 8 hệ BA) + `CardDrawEngine` (`Tiên tri → chuẩn hóa → May mắn`, bảo hiểm K2 chu kỳ `6→4`, lõi Legendary, `Con bạc`, `Song tuyển`, Monte Carlo 100k lượt đạt chuẩn `±1%`).
  - K1 thực thụ cho 4 nhân vật MVP (Shield, Dash, Teleport, Stealth — sửa bug tự hủy tàng hình khi giữ ngắm).
  - `K2ChainManager` (8 hệ / 4 cặp khắc BA 4.3, trùng lá K2 có `entryId` riêng, tiêu hao ngang nhau kể cả chủ đạo, fallback đầu chuỗi, `TriggerK2` Reliable + `k2CommandSeq` idempotency cả khi `cd == 0` & reconnect).
  - Tích hợp `StatusEffectController` (DoT `0.5s` đúng tổng sát thương, CC cap `1.5s` + miễn `0.5s`, Root không tước đánh/K1/K2), `ExpOrbSyncCodec`, `CardSyncCodec`, UI tinh thể EXP + K1/K2/Upgrade + bảng 3 lá trong `TestArena`.
  - Gia cố `Tools/Stop-LanPcTest.ps1` (kiểm tra PID + startTime + exePath, bỏ kill theo tên).
  - `96/96 EditMode`, `9/9 PlayMode`, rebuild Windows Mono incremental **`95.9s`**, PC 2-process smoke test `2/2` (`12.42s`/`12.55s`).
- **Module 5 (Team 5) — Hồi sinh 3 mạng, Boss, Final Duel, Bot AI & Developer Mode Phase 1 (`[x]` Hoàn tất, không build APK):**
  - `Revival`: Ghost xuyên tường kẹp biên, 10 tim, tế đàn tích lũy 5s, bất tử 2s hủy khi đánh, khóa 1 lần/mạng.
  - `Boss`: 1 lần (`60–120s` hoặc `< 20%` EXP mặt đất), bổ sung `ExpCap - remaining`, kết liễu `+1 cấp` giữ `% EXP`, từ chối trùng `ERR_BOSS_ALREADY_SPAWNED`.
  - `Final Duel` & `EndOfTickEvaluator`: `ALIVE >=3 / =2 / =1 / =0` (tie-breaker `Kills -> Level -> TotalPlayerDamageDealt -> Đồng hạng 1`), 2 người vào `FinalDuel` ngay, `4->1` bỏ qua `FinalDuel`, chỉ hướng mép màn hình dùng chung Boss/Final Duel.
  - `BotBrain` (`5–10 Hz` trên Host, `RandomStream.Bots`, unstuck `0.5s`, dùng chung `CharacterCommand` + `CardDrawEngine` + `K2Chain`, tự lấp slot, 1 người + 6 Bot chơi hết trận tới `Results`).
  - `DeveloperConsole` (`#if DEVELOPMENT_BUILD || UNITY_EDITOR`, chỉ Host, chặn remote `Arena.DevCmd`, đủ 10 công cụ + FPS/RAM/Ping).
  - Xử lý cảnh báo Codex: `ExpSync` dùng `ReliableFragmentedSequenced` (4p 98 hạt / `1376B`, 7p 164 hạt / `2300B`, `0 OverflowException`) + `ExpOrbDeltaCodec`, nén `RoomSnapshotCodec <= 1200B` giữ 20Hz `UnreliableSequenced`, sửa bug trùng ID trong `DrawThreeCards`.
  - **`106/106 EditMode`**, **`10/10 PlayMode`**, rebuild Windows Mono incremental **`99.09s`**, PC 2-process smoke test `2/2` (`FinalDuel`, `12.23s`/`12.59s`).
- **Vòng chơi hoàn chỉnh (Core Loop & Scene Flow):**
  - `Bootstrap` → `MainMenu` → `Host/Join` → `Lobby` → `Arena` → `Results` → quay lại `Lobby` cũ (chơi được cả 1 người + Bot lẫn LAN nhiều người).
  - Đồng bộ Client-Side Prediction cơ bản + reconciliation + interpolation mượt cho nhân vật ở xa.
- **Module 6 & Phase 2/3 — Cài đặt, QR, Mỹ thuật/Âm thanh miễn phí, Tối ưu & RC v1.0 nội bộ:**
  - `SaveSettings` JSON cục bộ (tên, âm lượng, chất lượng, 30/60 FPS, độ nhạy joystick, kích thước nút, rung).
  - QR code phòng (chứa IP/port/roomId/version, không chứa mật khẩu).
  - Đồ họa Low Poly 3D/VFX 8 hệ/UI tiếng Việt/SFX (miễn phí, CC0/tự dựng, có file ghi công giấy phép).
  - Tối ưu pooling/batching/shader/RAM hướng tới Galaxy A12.
  - Stress tests `ST-001..ST-015` (mô phỏng tự động PC/Editor + danh sách Pending trên máy thật).
  - Đóng gói APK ứng viên nội bộ `v1.0.0-rc1` (không ký phát hành, không push).

## Quyết định kỹ thuật / tạm cân bằng đã được Codex phân xử (2026-12-19 — để người dùng review sau)
1. **8 hệ & 4 cặp tương khắc K2 (theo BA 4.3):** `Hỏa↔Băng`, `Lôi↔Phong`, `Độc↔Thổ`, `Ánh sáng↔Bóng tối`. Ánh xạ thẻ `Mộc → Độc`, `Quang → Ánh sáng`, `Ám → Bóng tối` (không tạo thêm hệ).
2. **Quy đổi thẻ cận chiến (theo BA 3.2):** `Xuyên phá` (`+Pierce`) mở rộng góc quét cận chiến; `Range` tăng bán kính chém.
3. **Final Duel (theo BA 5.2):** Cuối tick còn 2 người sống → vào `FINAL_DUEL`, bật chỉ hướng, khóa hồi sinh, bỏ tim/tế đàn, ma → `SPECTATOR` (kể cả trận khởi đầu 2 người). Giữ Boss chạy độc lập.
4. **Công thức EXP (theo `GameConfig`):** `ExpCap = 250 + 550×N` (`N` chốt đầu trận), Boss bù thiếu đúng 1 lần, kết liễu Boss `+1 cấp` giữ `%` tiến độ EXP.
5. **Quy tắc chi tiết Module 4 (dữ liệu thay được, cấu hình qua `GameConfig`/SO):**
   - Cho phép nhiều bản sao cùng lá K2 qua các lần chọn; mỗi phần tử chuỗi có `entryId` riêng để tiêu hao ngang nhau; không giới hạn kích thước chuỗi bằng code.
   - Rút bài: `Tiên tri` nhân trọng số trước rồi chuẩn hóa → `May mắn` cộng điểm `%` Legendary sau, co phần còn lại theo tỷ lệ, kẹp hợp lệ `0–100%`.
   - DoT: nhịp `0.5s` theo tick Host, tổng sát thương đúng mô tả cả khi có phần thời gian lẻ.
   - Khống chế (CC): cùng loại giữ hiệu lực mạnh nhất (không cộng dồn thời lượng); giới hạn tạm `1.5s` khóa cứng liên tục rồi `0.5s` miễn khóa cứng (`Root` không tước đánh thường/K1/K2); cấu hình và test riêng.
   - Quy mô thẻ: `12+8` (mốc thử sớm) → tối thiểu `20+12` + lõi theo BA → `24+16+4` ở bản ứng viên `v1.0.0`.

*(Đồng bộ BA & các ví dụ mâu thuẫn trong `readmeplan.md` / `contexttree.md` / `bộthẻ.md` khi làm module tương ứng.)*
