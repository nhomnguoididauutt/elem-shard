# Release Candidate Nội Bộ — `Arena_v1_0_0_rc1.apk`

Cập nhật: 2026-12-19 | Trạng thái: **Internal RC1 (không ký phát hành, không push remote, 0 chi phí)**

## 1. Thông tin gói APK
- **Đường dẫn:** `Builds/Android/Development/Arena_v1_0_0_rc1.apk`
- **Dung lượng APK thực tế:** `141,683,082` bytes (`135.12 MB`)
- **Build log:** `Builds/Reports/android_v1_0_0_rc1_build.log`
- **Thời gian build (dual-ABI IL2CPP):** `3495.61s` (`Errors=0`, `Warnings=8`)
- **Kiến trúc & API đã xác minh trong APK:**
  - `lib/arm64-v8a/libil2cpp.so`: **Có (`True`)**
  - `lib/armeabi-v7a/libil2cpp.so`: **Có (`True`)**
  - `AndroidManifest.xml`: **Có (`True`)**
- **Thứ tự scene đóng gói:** `Bootstrap.unity` → `MainMenu.unity` → `TestArena.unity`
  - Mở trực tiếp trên Android luôn vào `MainMenu` (`AppBootstrapper` chỉ chuyển thẳng vào `TestArena` khi có cờ PC `-lanMode host/client`).
- **Tất cả 5 APK cũ vẫn được giữ nguyên** trong `Builds/Android/Development/`:
  - `Arena_Module1_Minimal.apk` (`75.68 MB`)
  - `Arena_Team2_5_LanTest.apk` (`107.05 MB`)
  - `Arena_Team2_6_LanHotfix.apk` (`134.81 MB`)
  - `Arena_Team3_Combat.apk` (`134.86 MB`)
  - `Arena_Team3_1_SmoothHost.apk` (`135.41 MB`)

## 2. Chạy test nhanh 2 tiến trình trên PC (không cần build lại Android)
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "d:\du an\appandroi\Tools\Start-LanPcTest.ps1" -NoBuild
```

## 3. Bằng chứng kiểm thử tự động đã PASS
- **EditMode (`Tools\Test-Core.ps1`):** `112/112 Passed`, `0 failed`, `0 skipped`, `0 CS0618` (pre-, post-Windows-, và post-Android-build: `20261219-221943-130.xml`, `20261219-222600-850.xml`, `20261219-232855-085.xml`).
- **PlayMode (`team6_playmode.xml`):** `12/12 Passed`, `0 failed`, `0 skipped`, `0 OverflowException` — gồm:
  - 4 slot (`98` hạt EXP) & 7 slot (`164` hạt EXP) qua `ReliableFragmentedSequenced` + delta nhặt lẻ.
  - 60 đạn chunked `20Hz UnreliableSequenced` (`expectedIds.SetEquals(actualIds)` đủ ID nguy hiểm #60 tại `X=0.5m`).
  - Solo `1 người + 6 Bot` chạy trọn vòng tới `Results` → `Lobby`.
  - QR payload phòng có mật khẩu (không chứa mật khẩu/hash) kết nối qua UDP thật.
  - Chặn mọi gói `Arena.DevCmd` từ Client phía Host.
- **PC 2-instance 3-scene smoke test:** `2/2 Passed` (`FinalDuel`, `13.07s`/`12.35s`, `hostFps=59–60`, `clientFps=60`).
- **ISTQB:** Teams 1–6 đều đạt pre-check `4/4 suites`; **BA Quality Lint:** `PASSED (48/53 — 91%)`.
- **Giấy phép tài nguyên:** `Docs/THIRD_PARTY_LICENSES.md` (100% first-party & Unity official, 0 asset trả phí).

## 4. Hạng mục còn Pending (Trung thực — KHÔNG quảng cáo tính năng chưa nối)
### A. Nối runtime bổ sung cho **Milestone 6C** (theo review `b421076` của Codex)
1. **Camera quét QR thật (`WebCamTexture` + decoder + fallback `ERR_CAMERA_PERMISSION_DENIED`):** RC1 mới có **tạo mã QR `Texture2D`, sao chép & dán chuỗi payload QR kèm hộp mật khẩu** (chưa quét từ camera thật).
2. **Áp dụng thực tế các trường cài đặt còn lại vào `TestArenaController`:** `JoystickSensitivity`, `ButtonScale`, `VibrationEnabled`, `QualityLevel` đã lưu/đọc JSON trong `settings.json`; RC1 mới áp dụng runtime `FpsCap` và shadows.
3. **Nối `ClientMotionPredictor` & `VfxRingPool` vào runtime trận đấu:** hiện cả hai mới được kiểm chứng trong EditMode unit tests (hiển thị Client hiện dùng `RemotePoseInterpolator` + tách pose Host).
4. **Nối 5/10 nhóm SFX còn lại:** hiện đã nối `BasicMelee`, `HitImpact`, `K1Cast`, `K2Cast`, `UiClick`; còn `BasicRanged`, `ExpPickup`, `LevelUp`, `BossSpawn`, `Revive` chờ nối ở 6C.

### B. Kiểm thử bắt buộc trên thiết bị Android vật lý
- [ ] Mở trực tiếp `Arena_v1_0_0_rc1.apk` trên điện thoại → vào đúng `MainMenu`.
- [ ] Chế độ Chơi đơn `1 người + 6 Bot` chạy trọn vòng tới `Results` → `PLAY AGAIN -> LOBBY`.
- [ ] Độ mượt Host (bản sửa Team 3.1 + 6A) trên 2 máy thật không giật cục.
- [ ] Cảm ứng đa điểm (Move + Aim + K1/K2 + Upgrade + bảng 3 thẻ + Ghost + Results + Dev Console).
- [ ] Kết nối LAN 2–7 điện thoại thật & Wi-Fi reconnect 30 giây.
- [ ] Đo hiệu năng thực tế trên **Samsung Galaxy A12** (`>= 30 FPS` / `<= 33.33 ms`, RAM `< 300 MB`, chạy ổn định 60 phút, đo RTT steady-state — mẫu `109–114 ms` trên PC loopback chỉ là lúc khởi động).
- [ ] Đánh giá mỹ thuật Low-Poly thủ tục / âm thanh SFX và quyết định có nâng cấp lên KayKit/Quaternius/Be Vietnam Pro hay không.
