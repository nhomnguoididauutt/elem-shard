# Hướng dẫn kiểm thử LAN 2 máy trên PC (Team 3.2)

Môi trường này cho phép chạy **2 cửa sổ riêng biệt (`HostPC` + `ClientPC`) ngay trên cùng 1 máy PC** qua **NGO + Unity Transport UDP loopback thật (`127.0.0.1`)**, dùng đúng scene `TestArena.unity`, 4 nhân vật, mã mạng và chiến đấu thật — **không tạo code gameplay song song** và **không cần build APK Android** cho mỗi lần chỉnh logic.

## 1. Lệnh chạy & dừng nhanh (một dòng)

Mở PowerShell tại thư mục `d:\du an\appandroi`:

- **Chạy 2 cửa sổ (tự kiểm tra khi cần build lại `ArenaPcTest.exe`):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\Tools\Start-LanPcTest.ps1
  ```
- **Chạy nhanh dùng lại bản build sẵn (không kiểm tra/build lại):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\Tools\Start-LanPcTest.ps1 -NoBuild
  ```
- **Chạy với cấu hình nhân vật & sức chứa tùy chọn (mặc định `7` slot để chừa chỗ Bot ở Module 5):**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\Tools\Start-LanPcTest.ps1 -HostChar NV02 -ClientChar NV02 -MaxPlayers 7 -Port 7777
  ```
- **Tự Ready & tự Start để vào ngay trận `[Playing]`:**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\Tools\Start-LanPcTest.ps1 -AutoReady -AutoStart
  ```
- **Chạy smoke test tự động 2 chu kỳ khởi động → vào `[Playing]` → tắt/mở lại:**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\Tools\Start-LanPcTest.ps1 -SmokeTest -HostChar NV02 -ClientChar NV02
  ```
- **Dừng sạch cả 2 cửa sổ:**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\Tools\Stop-LanPcTest.ps1
  ```

### Từ Unity Editor
- `Arena > Test > Build PC LAN Test Player (Windows Mono)` — build riêng `Builds/Windows/LanPcTest/ArenaPcTest.exe` (chỉ cấu hình `Standalone Mono2x`, **không chạm cấu hình Android `IL2CPP / ARM64|ARMv7`**).
- `Arena > Test > Launch 2-Instance PC LAN Test` — gọi launcher mở 2 cửa sổ cạnh nhau.

## 2. Điều khiển trên 2 cửa sổ PC
Cả 2 cửa sổ đều bật `runInBackground = true`: khi bạn click sang cửa sổ kia, cửa sổ nền **vẫn giữ kết nối UDP, mô phỏng và nhận snapshot bình thường** (đồng thời reset phím/joystick để không kẹt hướng).
- **Di chuyển:** `WASD` hoặc các phím mũi tên.
- **Ngắm / bắn:** Giữ chuột trái để kéo bắn liên tục theo con trỏ, hoặc nhấn `Space` để tự ngắm (`tap`) mục tiêu gần nhất trong tầm.
- **Phím tắt Lobby / Rematch:**
  - `R`: `READY`/`UNREADY` trên Client, `START` trên Host.
  - `F5` (Host): `REMATCH` quay về Lobby khi đang trong trận.
- **Tránh xung đột cổng Discovery:** mặc định launcher truyền `-lanNoDiscovery` (nối thẳng `127.0.0.1:7777`), tránh 2 instance tranh cổng UDP Broadcast `47777`. Nếu cần thử discovery thật, thêm cờ `-EnableDiscovery`.

## 3. Khi nào cần build lại `ArenaPcTest.exe`?
Launcher `Start-LanPcTest.ps1` tự tính mã băm SHA-256 trên `Game/Assets/_Game/**`, `ProjectSettings.asset` và `manifest.json` rồi so với `Builds/Windows/LanPcTest/.build_stamp.json`.
- **Tự build lại** khi có thay đổi code C#, scene `TestArena.unity`, material, asset nhân vật, config hoặc package.
- Ép build lại thủ công bằng cờ `-Rebuild`.
- Nếu `Game/Temp/UnityLockfile` đang tồn tại (Editor/build khác đang mở dự án), script sẽ báo lỗi rõ ràng thay vì chạy đè 2 tiến trình Unity lên cùng project.

## 4. Khi nào bắt buộc phải test trên điện thoại Android thật?
PC test giúp rút ngắn vòng lặp kiểm tra gameplay, mạng loopback, va chạm tường, HP/Kills/Dmg, chọn trùng, rematch và reconnect logic. Tuy nhiên, **bắt buộc phải gom và build APK test trên Android thật** cho:
- Hiệu năng CPU/GPU/RAM/nhiệt độ và độ mượt khung hình thực tế (Samsung Galaxy A12).
- Cảm ứng đa điểm thực tế (kéo đồng thời 2 joystick trái/phải, vùng an toàn notch/camera).
- Quyền mạng LAN theo `SDK_INT` (`ACCESS_LOCAL_NETWORK` trên Android 17+), `MulticastLock`, UDP Broadcast trên Wi-Fi router/hotspot thật.
- Tắt/bật Wi-Fi thật (reconnect 30s) và tải 7 điện thoại thật.
- Dung lượng APK, shader stripping URP và đóng gói IL2CPP dual-ABI (`ARM64` + `ARMv7`).
