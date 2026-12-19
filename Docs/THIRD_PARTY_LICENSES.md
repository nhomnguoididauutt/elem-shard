# Third-Party Licenses & Asset Provenance

Cập nhật: 2026-12-19 | Phiên bản dự án: `v0.6.0` (Module 6A — nội bộ)

Tất cả tài nguyên hiện có trong bản dựng đều là gói Unity chính thức hoặc mã nguồn/âm thanh/hình khối thủ tục do dự án tự tạo — **0 asset trả phí, 0 asset không rõ giấy phép**.

| Thành phần | Nguồn / Tác giả | Giấy phép | Ghi chú sử dụng |
|---|---|---|---|
| Unity Engine `6000.7.1f1 LTS` | Unity Technologies | Unity Personal/Pro License | Engine chính |
| `com.unity.netcode.gameobjects` `3.3.1` | Unity Technologies | Unity Companion License | LAN Host/Client networking |
| `com.unity.transport` `6.7.0` | Unity Technologies | Unity Companion License | UDP LAN transport |
| `com.unity.inputsystem` `6.7.0` | Unity Technologies | Unity Companion License | Cảm ứng đa điểm & bàn phím PC (`activeInputHandler: 1`) |
| `com.unity.render-pipelines.universal` `17.7.0` | Unity Technologies | Unity Companion License | URP Unlit pipeline cho máy yếu |
| `com.unity.test-framework` `1.9.0` | Unity Technologies | Unity Companion License | EditMode & PlayMode automated tests |
| `LowPolyVisualFactory` (NV01–NV04, Boss Golem, Crystals, Hearts, Altars) | Tự sinh thủ tục (`Game/Assets/_Game/Presentation/Visuals/LowPolyVisualFactory.cs`) | Nội bộ dự án (First-party) | `< 300 tris`/nhân vật, URP Unlit, bóng giả phẳng |
| `ProceduralSfxBank` (10 nhóm SFX PCM 22050 Hz) | Tự tổng hợp bằng code (`Game/Assets/_Game/Presentation/Audio/ProceduralSfxBank.cs`) | Nội bộ dự án (First-party) | 0 file audio bản quyền |
| `QrMatrixEncoder` (ISO/IEC 18004 Byte-mode ECC L V1–V6) | Tự cài đặt C# thuần (`Game/Assets/_Game/Networking/Discovery/QrMatrixEncoder.cs`) | Nội bộ dự án (First-party) | 0 DLL bên ngoài, QR không chứa mật khẩu |

## Kế hoạch thay thế mỹ thuật tùy chọn (Phase 2 Art Pass — chỉ nạp sau khi kiểm tra từng gói)
Nếu nâng cấp từ hình khối thủ tục lên bộ model/font bên ngoài ở các mốc sau, bắt buộc ghi nhận giấy phép chính thức vào bảng trên trước khi đưa vào `Game/Assets/`:
- **KayKit Adventurers** (CC0 1.0) — nhân vật 3D Low Poly (chỉ import 1 mẫu nhân vật thử nghiệm dưới camera 90° trước).
- **Quaternius Ultimate Monsters** (CC0 1.0) — model Boss.
- **Be Vietnam Pro** (SIL OFL 1.1) — font tiếng Việt.
- **Game-icons.net** (CC BY 3.0) — bắt buộc ghi công tác giả theo danh sách icon thực tế sử dụng.
