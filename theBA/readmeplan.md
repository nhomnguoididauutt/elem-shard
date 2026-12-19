# KẾ HOẠCH TỔ CHỨC & ĐẶC TẢ KIẾN TRÚC (HIGH-LEVEL SKELETON) - DO BA LẬP

## 1. Thông Tin Tổng Quan & Mục Tiêu (Executive Summary)
- **Dự án:** Đấu Trường Tinh Thạch Nguyên Tố (Android LAN Multiplayer PvPvE Survival Arena)
- **Thư mục đích:** `d:\du an\appandroi`
- **Thư mục BA:** `d:\du an\appandroi\theBA`
- **Tài liệu nguồn đầu vào:** `d:\du an\appandroi\contexttree.md` (đã khóa toàn bộ quyết định qua 2 vòng Grill-me và 1 vòng Plan Revision)
- **Công nghệ cốt lõi (Tech Stack):**
  - **Engine & Ngôn ngữ:** Unity `6000.7.1f1 LTS` (cài đặt tại `D:\Unity\Editor\6000.7.1f1`, project tại `D:\du an\appandroi\Game`, giữ `6000.6.7f1` để dự phòng; khóa phiên bản Editor và thư viện qua Git, không tự động nâng cấp, mọi bản vá phải chạy lại toàn bộ bộ test), C#, Universal Render Pipeline (URP), Assembly Definition (`.asmdef`).
  - **Networking LAN:** Unity Netcode for GameObjects (NGO `3.3.1`) + Unity Transport (UDP thuần trên LAN, không Internet/Relay), UDP Broadcast Discovery, QR Code (`ZXing.Net`).
  - **Nền tảng & Cấu hình Android:** Minimum Android API 28 (Android 9), Target API 37, Scripting Backend IL2CPP (ARM64 + ARMv7), Graphics API OpenGL ES 3.1+ (đối chiếu Vulkan), Landscape, ETC2.
  - **Đồ họa & Góc nhìn:** 3D Low Poly trên mặt phẳng gameplay 2D, Camera trực giao (Orthographic) góc nhìn 90° từ trên xuống.
  - **Kiến trúc Cấu hình (Data-Driven):** Toàn bộ thông số cân bằng gameplay (EXP, ngưỡng cấp, phẩm chất thẻ, sát thương, giáp, cooldown, thời gian Boss, tim, tế đàn) được quản lý tập trung bằng `GameConfig` hoặc `ScriptableObject`; cấm tuyệt đối hardcode thông số cân bằng trong logic xử lý.
  - **Kiểm thử:** Unity Test Framework (Edit Mode cho C# thuần, Play Mode cho Unity runtime), Multiplayer Play Mode, Multiplayer Tools, Android Logcat.
- **Mục tiêu kinh doanh & KPI đo lường:**
  - Hỗ trợ 2 đến 7 người tham chiến qua mạng LAN (gồm Host, Client và Bot AI), không yêu cầu kết nối Internet.
  - Vào phòng trong `<= 5 giây`, độ trễ khứ hồi (RTT) `<= 30 ms` trong điều kiện mạng LAN tiêu chuẩn, chơi liên tục `>= 60 phút` không tự ngắt kết nối và không rò rỉ RAM (mục tiêu RAM `< 300 MB`, kích thước APK `< 100 MB`).
  - Hiệu năng trên thiết bị tham chiếu **Samsung Galaxy A12** đạt mục tiêu `60 FPS` (khung hình `<= 16.67 ms`) và chế độ máy yếu `>= 30 FPS` (khung hình `<= 33.33 ms`) khi đủ 7 nhân vật (hoặc 1 Host + 6 Bot) giao tranh đồng thời.
- **Definition of Done (DoD):**
  - 100% logic luật phòng (`Session`) và luật trận đấu (`Gameplay`) viết bằng C# thuần, đọc toàn bộ thông số cân bằng từ `GameConfig` / `ScriptableObject`, có Unit Test (Edit Mode) đạt PASS 100%.
  - 100% tiêu chí `Acceptance Criteria` (`Given / When / Then`) ở Phase 1 được xác minh bằng log thực thi Unity Test Runner và kiểm thử trên tối thiểu 2 điện thoại Android thật (bao gồm Samsung Galaxy A12 ở cả vai trò Host và Client).
  - Không có lỗi biên dịch, không có cảnh báo rò rỉ kết nối sau 30 chu kỳ tạo/đóng phòng liên tiếp, không có lỗi nhân đôi EXP hoặc sai lệch trạng thái giữa Host và Client.
  - Tái xuất `theBA/ba_dashboard.html` bằng `render_ba_dashboard.py` sau mỗi lần cập nhật `readmeplan.md` hoặc `readmetree.md`.

## 2. Phạm Vi & Ngoài Phạm Vi (Scope & Out-of-Scope)
### Trong Phạm Vi (In-Scope)
- **Phase 1 (Core MVP — Graybox LAN PvPvE hoàn chỉnh trên Unity `6000.7.1f1 LTS`):**
  - Khung kiến trúc 6 module tách biệt (`Core`, `Session`, `Gameplay`, `Networking`, `Presentation`, `Bootstrap`) kèm `.asmdef` và cấu hình cân bằng tập trung `GameConfig` / `ScriptableObject`.
  - Kết nối LAN Host/Client qua nhập IP, UDP Broadcast tự tìm phòng, mật khẩu phòng (SHA-256 hash), kiểm tra tương thích phiên bản, giữ chỗ 30 giây khi mất kết nối và Bot đánh thay trong 30 giây đó.
  - **Mô hình đồng bộ LAN (Client-Side Prediction + Host Authoritative Reconciliation):** Mọi máy cài sẵn dữ liệu/mã mô phỏng gameplay; khách dự đoán chuyển động và tự mô phỏng đạn/kỹ năng/hiệu ứng từ sự kiện khởi tạo; Host giữ trạng thái chuẩn (va chạm, HP, EXP, chọn thẻ, K2, hồi sinh, thắng thua) và gửi snapshot kèm tick/input cuối đã xử lý để khách hiệu chỉnh và mô phỏng lại input chưa xác nhận (không phải deterministic lockstep).
  - Luồng phòng chờ (Lobby 2–7 người, chọn trùng nhân vật, Ready/Start, Countdown 3s, Loading timeout 15s, Bảng xếp hạng và quay lại phòng chờ cũ).
  - Bản đồ phẳng 80×80 đơn vị, tường chặn di chuyển/đạn thường, camera trực giao 90° (tầm nhìn 24×13.5 đơn vị ở tỉ lệ 16:9), 2 joystick độc lập (kéo giữ đánh liên tục + chạm nhanh tự ngắm mục tiêu gần nhất), nút K1 và K2 (kích hoạt K2 đi duy nhất qua RPC Reliable).
  - 4 nhân vật mẫu (Kiếm sĩ, Xạ thủ, Pháp sư, Sát thủ) với khung 19 chỉ số, quy đổi thẻ đạn cho cận chiến, hệ thống chiến đấu (giáp giảm % tối đa 75%).
  - Hệ thống EXP hữu hạn theo mục tiêu cân bằng thử nghiệm trung bình 10 lượt chọn bài/người (`ExpCap = 250 + 550 × N`, `ExpRequired(L) = 40 + (L - 1) × 15`, quản lý qua `GameConfig`), bộ bài 5 phẩm chất, bảo hiểm K2 lặp lại chu kỳ (6 lượt không K2 $\rightarrow$ 4 lượt có K2), 8 hệ nguyên tố K2 (4 cặp đối nghịch, mọi skill trong chuỗi có xác suất tiêu hao ngang nhau kể cả chủ đạo, mất chủ đạo thì skill đầu tiên còn lại thành chủ đạo mới), chống xử lý trùng lệnh K2 kể cả khi cooldown bằng 0 và khi reconnect.
  - Hệ thống 3 mạng (10 tim hoặc tế đàn 5 giây tích lũy, 2 giây bất tử khi hồi sinh), sự kiện Boss 1 lần (60–120 giây hoặc EXP mặt đất `< 20%`, thưởng +1 cấp giữ % EXP), Final Duel xử lý cuối mỗi tick (bao quát mọi trường hợp `ALIVE >= 3`, `= 2`, `= 1`, `= 0`), Bot AI V0–V10 và **Developer Mode Phase 1** (10 công cụ kiểm thử tối thiểu chỉ Host thực thi được).
- **Phase 2 (Expanded Features — Mỹ thuật, QR, Cài đặt & Mở rộng nội dung):**
  - Tích hợp quét và tạo mã QR (`ZXing.Net`), cài đặt lưu cục bộ (`SaveSettings`: tên, âm lượng, đồ họa, giới hạn 30/60 FPS, độ nhạy joystick, kích thước nút, rung) và mở rộng lệnh thống kê xác suất trên Developer Console.
  - Đồ họa 3D Low Poly (KayKit Adventurers, Ultimate Monsters cho Boss, 50 Low Poly Crystals, VFX theo 8 hệ, UI Fantasy + font Be Vietnam Pro, 10 nhóm âm thanh SFX).
  - Mở rộng kho thẻ (20–40+ thẻ bị động, 12–24+ thẻ K2, 3–8+ lõi Legendary) và mở rộng lên 7+ nhân vật.
- **Phase 3 (Optimization, Stress Testing & Release):**
  - Tối ưu hóa CPU/RAM/GPU/Network chuyên sâu trên Samsung Galaxy A12 (Object Pooling toàn diện, Texture Atlas, Culling, Network bandwidth profiling).
  - Kiểm thử tải nặng 15 kịch bản Stress Test (`ST-001` đến `ST-015`), 7 điện thoại thật, chơi liên tục 60 phút và đóng gói APK `Release` (`v1.0.0`).

### Ngoài Phạm Vi (Out-of-Scope - Won't-Have)
- **Chơi Online qua Internet / Relay / Dedicated Server:** *Lý do:* Kiến trúc bản 1.0 chỉ phục vụ mạng nội bộ LAN trực tiếp không cần máy chủ thuê ngoài.
- **Hệ thống Tài khoản, Đăng nhập, Cloud Save & Bảng xếp hạng trực tuyến:** *Lý do:* Game chơi cục bộ không yêu cầu đăng nhập; cài đặt lưu trên bộ nhớ máy.
- **Chuyển quyền Chủ phòng (Host Migration):** *Lý do:* Bản 1.0 kết thúc phòng và thông báo cho Client nếu Host đóng hoàn toàn ứng dụng nhằm giảm rủi ro phức tạp đồng bộ.
- **Thanh toán trong ứng dụng (IAP), Gacha, Cửa hàng và Quảng cáo:** *Lý do:* Không thuộc mục tiêu sản phẩm phiên bản 1.0.
- **Hỗ trợ hệ điều hành iOS / WebGL / Console:** *Lý do:* Tập trung 100% vào thiết bị Android (cùng bản build Windows chỉ dùng để kiểm thử nội bộ).
- **Bản đồ nhỏ (Minimap), Vòng bo thu hẹp, Hệ thống trang bị/đổi vũ khí:** *Lý do:* Đi ngược lại thiết kế gameplay lõi đã khóa (dùng chỉ hướng Boss/Final Duel, đòn đánh thường và K1 gắn cố định theo nhân vật).

## 3. Tác Nhân & Ma Trận Phân Quyền (Actors & RBAC Matrix)
| Tác nhân (Role) | Mô tả trách nhiệm | Quyền Xem | Quyền Tạo/Sửa | Quyền Xóa/Duyệt |
| :--- | :--- | :--- | :--- | :--- |
| **Host (Chủ phòng — Authority)** | Vừa điều khiển 1 nhân vật vừa chạy máy chủ NGO xác thực toàn bộ luật phòng và luật trận đấu | Toàn bộ trạng thái phòng, danh sách thành viên, thông số Ping/FPS/RAM, Developer Console (bản Dev) | Tạo phòng, sửa sức chứa (2–7), đặt mật khẩu, chọn nhân vật, thêm/bớt/cấu hình Bot, gửi lệnh điều khiển nhân vật của mình, chạy lệnh Dev Mode | Kick thành viên ở Lobby, bấm Start bắt đầu trận, đóng phòng, xác nhận mọi kết quả EXP/Combat/K2/Hồi sinh |
| **Client (Máy khách)** | Kết nối vào phòng của Host qua LAN và điều khiển đúng 1 nhân vật của mình | Danh sách phòng LAN công khai/có khóa (không thấy mật khẩu), trạng thái Lobby, khung hình camera 24×13.5 quanh nhân vật của mình (hoặc mục tiêu Spectator khi bị loại) | Gửi yêu cầu vào phòng, chọn nhân vật, bật/tắt Sẵn sàng, gửi lệnh di chuyển/ngắm/K1/K2/chọn thẻ, sửa cài đặt cục bộ trên máy mình | Tự rời phòng; không có quyền kick, không có quyền Start, không được tự sửa chỉ số hay trạng thái gameplay kể cả qua Developer Mode |
| **Bot AI (Host-Side Actor)** | Thực thể đối thủ do Host điều khiển bằng cùng giao diện `CharacterCommand` như người thật (chiếm slot trong giới hạn 2–7) | Dữ liệu trạng thái sân đấu trong bộ nhớ Host (theo tần suất 5–10 Hz) | Phát lệnh `CharacterCommand` (di chuyển, ngắm, đánh, K1, K2, chọn thẻ, tìm tim/tế đàn) trên máy Host | Không có quyền quản trị phòng; bị gỡ bỏ khi Host giảm số Bot hoặc khi trận đấu kết thúc |
| **Boss (Sự kiện PvE)** | Quái vật sự kiện xuất hiện tối đa 1 lần mỗi trận, không chiếm slot phòng | Vị trí người chơi trong vùng nhận diện của Boss trên máy Host | Di chuyển, tấn công mục tiêu trong tầm | Không có quyền hồi sinh; bị xóa vĩnh viễn sau khi `HP <= 0` |

## 4. Phân Rã Chức Năng (Functional Breakdown)

### Module 1: Core Architecture (`Core` & `Bootstrap`)
- **Chức năng 1.1: Hệ thống Định danh, Thời gian, Ngẫu nhiên & Cấu hình Cân bằng tập trung** (Priority: Must-Have | Phase 1)
  - **Input:** `sessionSeed` (int64, bắt buộc khi tạo trận), `deltaTime` (float, `>= 0`), danh sách tên luồng ngẫu nhiên (`Cards`, `K2`, `EXP`, `Boss`, `Bots`), tài nguyên cấu hình `GameConfig` / `ScriptableObject`.
  - **Process:** Khởi tạo các kiểu định danh bất biến `PlayerId` (UUID v4 lưu theo phiên), `MatchId` (UUID v4 mỗi trận), `EntityId` (uint32 tự tăng tuần tự từ 1 trên Host). Cung cấp `GameClock` quản lý thời gian logic độc lập với `Time.deltaTime` để hỗ trợ tua nhanh kiểm thử. Cung cấp `GameRandom` tạo các bộ sinh số ngẫu nhiên tách biệt theo từng luồng mục đích từ `sessionSeed` để việc gọi ngẫu nhiên ở `Bots` không làm lệch kết quả của `Cards`. Nạp toàn bộ thông số cân bằng gameplay (EXP, ngưỡng cấp, bảng độ hiếm, công thức giáp, cooldown, Boss, tim, tế đàn) từ `GameConfig` / `ScriptableObject` và khóa chỉ đọc trong suốt trận; tuyệt đối không hardcode hằng số cân bằng trong mã xử lý.
  - **Output:** Bộ đối tượng `CoreContext` chứa `GameClock`, bảng `GameRandom` theo luồng và `GameConfig` chỉ đọc cho toàn bộ module `Session` và `Gameplay`.
  - **Edge Cases:** `deltaTime = 0` hoặc `deltaTime > 0.25s` (giật khung hình Android) phải được kẹp ngưỡng `maxStep = 0.1s` để tránh nhân vật nhảy xuyên tường; file `GameConfig` chứa giá trị âm hoặc bằng 0 ở các trường bắt buộc dương (ví dụ `expPerPlayer <= 0`).
  - **Error Handling:** `ERR_CORE_INVALID_SEED` (trả về lỗi khởi tạo và dừng chuyển trạng thái), `ERR_CORE_INVALID_CONFIG` (từ chối vào trận và báo tên trường cấu hình vi phạm), `ERR_CORE_NEGATIVE_DELTA` (bỏ qua bước cập nhật và ghi cảnh báo `GameLogger`).
  - **Acceptance Criteria:**
    - `Given` hai phiên kiểm thử Edit Mode khởi tạo cùng `sessionSeed = 42` `When` luồng `Bots` gọi `NextInt()` 500 lần ở phiên 2 nhưng không gọi ở phiên 1 `Then` chuỗi 100 kết quả rút bài từ luồng `Cards` của cả hai phiên phải trùng khớp 100%.
    - `Given` thay đổi giá trị `expBase` trong `GameConfig` từ `250` sang `400` mà không sửa mã nguồn C# `When` khởi tạo trận đấu mới `Then` trần EXP mặt đất cập nhật đúng theo giá trị `400` từ `GameConfig`.

### Module 2: Quản lý Phòng, LAN & Khôi phục Kết nối (`Session` & `Networking`)
- **Chức năng 2.1: Tạo phòng, Tìm phòng LAN & Xác thực kết nối** (Priority: Must-Have | Phase 1)
  - **Input:** `roomName` (string, 1–32 ký tự), `maxPlayers` (int, 2–7), `passwordPlain` (string, 0–32 ký tự, tùy chọn), `clientVersion` (string dạng `major.minor.patch`), `playerId` (PlayerId), `targetIp` (IPv4 hợp lệ), `port` (uint16, 1024–65535).
  - **Process:** Host mở Unity Transport trên UDP LAN và phát gói tin UDP Broadcast định kỳ mỗi 1 giây chứa `roomId`, `roomName`, `currentCount`, `maxPlayers`, `hasPassword` (bool), `roomState`, `protocolVersion` (tuyệt đối không phát mật khẩu). Client nhận Broadcast hoặc lấy địa chỉ từ nhập IP (hoặc QR ở Phase 2), tính `SHA-256(roomId + passwordPlain)` nếu phòng có khóa rồi gửi trong Connection Approval Payload của NGO. Host kiểm tra tuần tự tại `Session`: (1) khớp `protocolVersion`, (2) khớp mật khẩu hash, (3) nếu `playerId` đang trong danh sách giữ chỗ thì khôi phục slot cũ, ngược lại kiểm tra `roomState == LOBBY` và `currentCount < maxPlayers`.
  - **Output:** Phản hồi `JoinResult` (`Approved` kèm `slotIndex` và snapshot phòng, hoặc `Rejected` kèm mã lỗi tường minh).
  - **Edge Cases:** Hai Client gửi yêu cầu vào slot thứ 7 cùng một lúc trên Host (chỉ 1 người được duyệt, người thứ 2 bị từ chối); phòng đang ở trạng thái `PLAYING` nhận kết nối mới từ `playerId` lạ (bị từ chối) vs từ `playerId` đang mất kết nối trong hạn 30 giây (được duyệt vào đúng slot cũ); thiết bị Android 17 từ chối quyền `ACCESS_LOCAL_NETWORK`.
  - **Error Handling:** `ERR_ROOM_FULL` (từ chối người thứ 8 hoặc vượt `maxPlayers`), `ERR_PASSWORD_INVALID` (sai mật khẩu hash), `ERR_VERSION_MISMATCH` (lệch `protocolVersion`, báo rõ hai phiên bản), `ERR_MATCH_IN_PROGRESS` (từ chối người lạ khi trận đã chạy), `ERR_LAN_PERMISSION_DENIED` (hiện hướng dẫn cấp quyền và nút thử lại).
  - **Acceptance Criteria:**
    - `Given` phòng Host đặt `maxPlayers = 4` đã có 4 thành viên (gồm cả Bot) `When` Client thứ 5 gửi yêu cầu kết nối đúng IP và mật khẩu `Then` Host từ chối với mã `ERR_ROOM_FULL` trong `<= 1000 ms` và số thành viên giữ nguyên là 4.
    - `Given` Host tạo phòng có mật khẩu `1234` `When` bắt gói tin UDP Broadcast trên LAN `Then` gói tin chỉ chứa `hasPassword = true` và không chứa chuỗi `1234` hay hash mật khẩu.

- **Chức năng 2.2: Vòng đời Trận đấu, Chọn nhân vật, Loading & Hồi phục kết nối 30 giây** (Priority: Must-Have | Phase 1)
  - **Input:** `characterId` (1 trong 4 nhân vật MVP), `isReady` (bool), lệnh `StartMatch` (chỉ Host), sự kiện `OnClientDisconnect(playerId)`, gói `LoadingCompleted(playerId)`.
  - **Process:** Trong `LOBBY`, mọi người chọn nhân vật (cho phép tối đa 7 người chọn trùng 1 nhân vật). Host chỉ bấm được `StartMatch` khi `totalParticipants >= 2` (tính cả Bot đã thêm hoặc chế độ tự lấp chỗ trống) và tất cả Client đã `isReady == true`. Chuyển sang `COUNTDOWN` (3 giây) $\rightarrow$ `LOADING` (tối đa 15 giây). Khi tất cả máy báo `LoadingCompleted` hoặc hết 15 giây, Host chuyển sang `PLAYING` và mở khóa điều khiển; máy tải chậm sau 15 giây sẽ nhận Full State Snapshot khi tải xong.
    - **Đồng bộ & Phục hồi (Client-Side Prediction + Host Authoritative Reconciliation):** Mọi máy cài sẵn bản đồ, dữ liệu nhân vật, thẻ bài, kỹ năng và cùng mã mô phỏng gameplay (kiểm tra tương thích phiên bản khi vào phòng). Khách dự đoán chuyển động nhân vật mình ngay khi nhận input và gửi input kèm `seq` + `tick` lên Host. Khách tự mô phỏng đạn, kỹ năng và hiệu ứng từ dữ liệu cùng sự kiện khởi tạo (`ID`, `tick`, `position`, `direction`, tham số) mà không cần gửi vị trí mọi đạn từng khung hình. Host vẫn giữ trạng thái chuẩn: kiểm tra va chạm và chốt trúng đòn, HP, EXP, chọn bài, hồi chiêu, tiêu hao K2, hồi sinh và thắng thua. Host gửi snapshot đối chiếu định kỳ kèm `tick` và `lastProcessedInputSeq`; khách lưu input chưa xác nhận, sửa trạng thái theo Host rồi mô phỏng lại các input còn lại (Presentation làm mượt hiệu chỉnh). Nhân vật ở xa được nội suy từ snapshot (ngoại suy nếu có phải giới hạn thời gian). Sự kiện dự đoán có ID ghép với xác nhận từ Host để tránh nhân đôi đạn/hiệu ứng/sát thương/tiêu hao K2; hành động bị Host từ chối thì khách hủy/điều chỉnh phần dự đoán. Không tự cấp thẻ, EXP hay kết quả trận trước xác nhận. Đây **không phải deterministic lockstep** và cần triển khai lớp dự đoán/đối chiếu riêng trên NGO/Unity Transport.
    - Khi một Client mất kết nối trong trận: Host cảnh báo sau 3 giây không phản hồi, kích hoạt giữ chỗ 30 giây và giao nhân vật đó cho Bot AI điều khiển tạm thời; phía Client thử nối lại tự động theo các khoảng chờ `1s, 2s, 4s, 8s`. Nếu nối lại trong 30 giây, Host tắt AI và trả quyền điều khiển kèm Full Snapshot (đúng vị trí, HP, EXP, chuỗi K2, `lastProcessedK2Seq`, lịch sử hồi sinh) để khởi tạo lại mô phỏng. Nếu quá 30 giây chưa nối lại, Host giải phóng slot, đặt `HP = 0` và chuyển nhân vật sang `ELIMINATED`. Khi Host đóng hẳn ứng dụng, kết thúc phòng và gửi thông báo ngắt phiên cho các Client.
  - **Output:** Chuyển trạng thái máy trạng thái `MatchStateMachine` đồng bộ qua kênh `Reliable` tới tất cả Client.
  - **Edge Cases:** Client tắt Wi-Fi giữa lúc `LOADING` (không làm treo vô hạn nhờ timeout 15 giây); Client mất mạng rồi nối lại 3 lần liên tiếp trong cùng một trận (không tạo thêm nhân vật trùng, không cộng thêm mạng hay EXP, giữ nguyên `lastProcessedK2Seq`); Client mất kết nối đúng lúc chỉ còn 2 người sống (sau 30 giây bị loại sẽ kích hoạt đánh giá cuối tick kết thúc trận).
  - **Error Handling:** `ERR_NOT_ENOUGH_PLAYERS` (từ chối Start khi chỉ có 1 Host và 0 Bot), `ERR_CLIENT_NOT_READY` (từ chối Start khi còn Client chưa Ready), `ERR_HOST_DISCONNECTED` (đưa Client về Menu chính kèm thông báo rõ nguyên nhân và giải phóng toàn bộ listener/timer).
  - **Acceptance Criteria:**
    - `Given` trận đấu 4 người đang ở trạng thái `PLAYING` và Client B tắt Wi-Fi trong 5 giây rồi bật lại `When` Client B tự động nối lại trong hạn 30 giây `Then` Client B khôi phục đúng nhân vật gốc với đúng cấp độ, chuỗi K2, `lastProcessedK2Seq` và trạng thái hồi sinh, đồng thời tổng số nhân vật trên sân vẫn là 4.
    - `Given` Client C mất kết nối quá 30 giây `When` bộ đếm giữ chỗ chạm mốc 30.0 giây trên Host `Then` Host ngừng Bot tạm quyền, chuyển nhân vật C sang `ELIMINATED` và giải phóng slot giữ chỗ.

### Module 3: Bản đồ, Camera, Điều khiển & Chiến đấu (`Gameplay` & `Presentation`)
- **Chức năng 3.1: Bản đồ 80×80, Camera trực giao 90° & Điều khiển 2 Joystick** (Priority: Must-Have | Phase 1)
  - **Input:** `moveVector` (Vector2 chuẩn hóa độ dài `[0, 1]` từ Joystick trái), `aimVector` (Vector2 từ Joystick phải), `isAimTap` (bool khi chạm nhanh `< 150 ms` không kéo vượt deadzone), `pressK1` (bool). *(Lưu ý: kích hoạt K2 đi tách riêng qua `Gameplay.TriggerK2Rpc` Reliable ở Chức năng 4.3, không nằm trong gói di chuyển Unreliable).*
  - **Process:** Sân đấu kích thước `80 × 80` đơn vị (đọc từ `GameConfig`) đặt trên mặt phẳng 2D (`XZ`), có tường vật lý và biên sân cố định. Camera trực giao góc `90°` từ trên xuống luôn bám tâm nhân vật của máy hiện tại với vùng nhìn `24 × 13.5` đơn vị (tỉ lệ 16:9), tường không che khuất hiển thị nhân vật/hạt EXP phía sau. Joystick trái di chuyển 360° theo tốc độ chạy (chuẩn hóa vector để đi chéo không vượt quá đi thẳng). Joystick phải hoạt động độc lập: kéo giữ vượt ngưỡng deadzone (`>= 0.2`) sẽ tự động đánh thường liên tục theo chu kỳ `1 / attackSpeed` về hướng ngắm; thả ra ngừng đánh; chạm nhanh (`tap`) sẽ tự ngắm mục tiêu sống gần nhất trong tầm đánh và thực hiện 1 đòn đánh thường. Nhân vật sống và đạn thường bị tường chặn; kỹ năng AOE/mặt đất vượt qua tường; linh hồn đi xuyên tường và xuyên nhân vật/quái nhưng bị chặn cứng tại biên sân `[0, 80]`.
  - **Output:** Lệnh `CharacterCommandDto` (chỉ gồm `seq`, `moveVec`, `aimVec`, `aimTap`, `k1`) gửi từ Client lên Host ở tần suất `15–20 Hz` (kênh Unreliable có thứ tự số sequence) và cập nhật vị trí nội suy trên màn hình Client.
  - **Edge Cases:** Người chơi đang kéo joystick thì chuyển ứng dụng xuống nền (phải reset `moveVector = (0,0)` và `aimVector = (0,0)` để không kẹt hướng); nhân vật có tốc độ chạy tăng cao (200%) chạy thẳng vào góc tường (dùng kiểm tra va chạm liên tục swept collision để không xuyên tường).
  - **Error Handling:** `ERR_CMD_OUT_OF_ORDER` (Host bỏ qua gói di chuyển có `sequenceNumber <= lastProcessedSequence`), `ERR_ACTION_FORBIDDEN_IN_STATE` (từ chối lệnh đánh/K1 khi nhân vật đang là `GHOST`, `ELIMINATED` hoặc trận đang `LOADING`).
  - **Acceptance Criteria:**
    - `Given` nhân vật sống đứng sát tường tại tọa độ `(40, 40)` `When` người chơi kéo joystick trái chéo góc 45° hướng vào tường trong 2 giây `Then` vận tốc di chuyển không vượt quá tốc độ đi thẳng và tọa độ nhân vật không xuyên qua mặt tường hay biên `[0, 80]`.
    - `Given` người chơi chạm nhanh (`tap < 150 ms`) vào Joystick phải khi có 2 đối thủ cách 4 đơn vị và 9 đơn vị `When` Host xử lý lệnh `CharacterCommandDto` `Then` nhân vật tự xoay hướng về đối thủ cách 4 đơn vị và tung 1 đòn đánh thường.

- **Chức năng 3.2: 4 Nhân vật MVP, Khung 19 Chỉ số & Công thức Chiến đấu** (Priority: Must-Have | Phase 1)
  - **Input:** `CharacterDefinition` (ScriptableObject bất biến gồm chỉ số gốc, đòn đánh thường và K1 của 4 nhân vật: Kiếm sĩ, Xạ thủ, Pháp sư, Sát thủ), danh sách modifier từ thẻ bị động và hiệu ứng trạng thái, sự kiện va chạm trúng đòn (`DamageContext`).
  - **Process:** Khi vào trận, tạo `RuntimeStats` độc lập cho từng người chơi từ `CharacterDefinition` (kể cả khi 7 người chọn cùng 1 nhân vật). Quản lý đủ 19 chỉ số (4 Sinh tồn, 4 Tấn công, 1 Di chuyển, 4 Đạn, 3 Kỹ năng, 2 Tài nguyên, 1 May mắn). Tính toán chỉ số theo thứ tự cố định: `Base -> +Flat -> *(1 + PercentSum) -> SpecialRules -> LegendaryRules`, chỉ tính lại khi có sự kiện đổi thẻ/hiệu ứng/hồi sinh (dirty flag). Quy đổi thẻ nhóm Đạn cho nhân vật cận chiến (Kiếm sĩ, Sát thủ) theo bảng quy đổi trong `GameConfig`: `+1 Đạn` $\rightarrow$ thêm 1 nhát chém phụ/sóng kiếm; `+Tầm bắn` $\rightarrow$ tăng bán kính chém tương ứng; `+Xuyên mục tiêu` $\rightarrow$ mở rộng góc quét chém. Công thức sát thương trên Host: (1) kiểm tra mục tiêu sống và không có trạng thái bất tử, (2) xét chí mạng (`CritDamage = RawDamage * critMultiplier` nếu trúng `critChance`), (3) tính giảm sát thương từ Giáp theo phần trăm cố định `armorReduction = clamp(armor / 100.0, 0.0, maxArmorCap)` (mặc định `maxArmorCap = 0.75` trong `GameConfig`), `FinalDamage = max(1, round(PreArmorDamage * (1 - armorReduction)))`, (4) trừ HP, cộng `FinalDamage` vào `totalPlayerDamageDealt` nếu mục tiêu là người chơi/Bot (không tính Boss) và áp dụng Hút máu (`heal = FinalDamage * lifeSteal`), (5) ghi nhận tử vong để đánh giá tổng hợp ở bước cuối tick (Chức năng 5.2).
  - **Output:** Cập nhật `HP`, `totalPlayerDamageDealt`, hiệu ứng trạng thái (Slow, Stun, Shield, DoT), sự kiện trúng đòn và sự kiện hạ gục gửi qua kênh `Reliable`.
  - **Edge Cases:** Nhân vật tích lũy thẻ Giáp lên 120 điểm (tỷ lệ giảm sát thương bị kẹp cứng ở mức `maxArmorCap = 75%`, không bất tử); nhân vật vừa hồi sinh trong 2 giây bất tử nhận đòn đánh (bỏ qua sát thương) nhưng nếu tự tung đòn đánh thường/K1/K2 sẽ mất ngay trạng thái bất tử.
  - **Error Handling:** `ERR_INVALID_CHARACTER_ID` (fallback về nhân vật mặc định `NV01` tại Lobby và ghi log lỗi), `ERR_DAMAGE_NEGATIVE` (chặn giá trị sát thương âm làm tăng máu đối thủ).
  - **Acceptance Criteria:**
    - `Given` nhân vật có `Armor = 90` (vượt trần `75%` trong `GameConfig`) nhận đòn đánh thường `RawDamage = 100` không chí mạng `When` `DamageCalculator` trên Host xử lý `Then` sát thương thực tế bị trừ đúng bằng `25` và `totalPlayerDamageDealt` của người tấn công tăng thêm `25`.
    - `Given` hai người chơi A và B cùng chọn Kiếm sĩ `When` người A nhặt thẻ `+1 Đạn` và `+20% Sát thương` `Then` chỉ có nhân vật A nhận thêm 1 nhát chém phụ và tăng 20% sát thương, chỉ số của người B giữ nguyên gốc.

### Module 4: EXP Hữu hạn, Thẻ bài & Hệ thống Kỹ năng K1/K2 (`Gameplay`)
- **Chức năng 4.1: Hệ thống EXP Hữu hạn & Thăng cấp tích trữ lượt** (Priority: Must-Have | Phase 1)
  - **Input:** `initialParticipantCount` (`N` từ 2 đến 7 gồm người thật và Bot lúc bắt đầu trận), tham số cân bằng từ `GameConfig` (`expBase = 250`, `expPerPlayer = 550`, `levelExpBase = 40`, `levelExpStep = 15`), vị trí các nhân vật sống, bán kính hút EXP và hệ số tăng EXP.
  - **Process:** Thiết kế thông số cân bằng thử nghiệm hướng tới trung bình **10 lượt nâng cấp/người** trong một trận đầy đủ (gồm đợt Boss bổ sung) để người chơi thường xuyên chạm ngưỡng bảo hiểm K2 (lượt 6–10); đây là **mục tiêu cân bằng thử nghiệm**, không phải giới hạn cấp độ hay điều kiện bắt buộc của mỗi trận. Host tính trần EXP mặt đất một lần duy nhất lúc vào trận từ `GameConfig`: `ExpCap = expBase + expPerPlayer * N` (mặc định `250 + 550 * N`; ví dụ `N = 7` cho `4.100 EXP` đầu trận và tối đa `8.200 EXP` tính cả đợt Boss bổ sung). Sinh các hạt EXP tại vị trí hợp lệ (không nằm trong tường) có tổng giá trị bằng `ExpCap`, lưu trong bảng dữ liệu trung tâm `ExpOrbTable` trên Host (không tạo `NetworkObject` riêng cho từng hạt). Hạt đã nhặt không tự mọc lại theo thời gian. Khi nhân vật sống đi vào phạm vi hút, Host đánh dấu `orbId` đã thu thập nguyên tử (atomic), cộng `orbValue * (1 + expBonus)` cho người chơi. Ngưỡng lên cấp từ cấp `L` sang `L+1` đọc từ `GameConfig`: `ExpRequired(L) = levelExpBase + (L - 1) * levelExpStep` (mặc định `40 + (L - 1) * 15`, tổng 10 cấp đầu bằng `1.075 EXP`, không đặt trần cấp độ cố định). Mỗi lần vượt ngưỡng tăng 1 cấp và cộng `+1` vào `pendingUpgradeCount`; trận đấu tiếp tục chạy không tạm dừng, nâng cấp chỉ có hiệu lực sau khi người chơi chọn xong.
  - **Output:** Sự kiện `ExpCollected(orbId, playerId, newExp, newLevel, pendingUpgradeCount)` gửi qua kênh `Reliable` để Client chạy hiệu ứng hút và xóa tinh thạch.
  - **Edge Cases:** Hai nhân vật cùng đi vào phạm vi hút của cùng 1 hạt EXP trong cùng 1 tick (Host duyệt theo thứ tự khoảng cách gần hơn, rồi theo `EntityId` nhỏ hơn, chỉ trao EXP đúng 1 lần); 1 hạt EXP lớn đủ giúp nhân vật vượt liền 2 cấp (cộng đủ 2 cấp và `+2` vào `pendingUpgradeCount`); nhân vật đang là `GHOST` đi qua hạt EXP (không được hút).
  - **Error Handling:** `ERR_ORB_ALREADY_COLLECTED` (bỏ qua yêu cầu nhặt trùng), `ERR_EXP_SYNC_MISMATCH` (Client ghi đè theo giá trị chuẩn từ Host).
  - **Acceptance Criteria:**
    - `Given` trận đấu có `N = 5` người tham chiến với cấu hình mặc định trong `GameConfig` (`ExpCap = 250 + 550 * 5 = 3.000`) và hai người A, B cùng chạm hạt EXP `ID = 12` trị giá 20 EXP trong cùng 1 tick `When` Host xử lý thu thập `Then` chỉ duy nhất 1 người nhận 20 EXP, hạt `ID = 12` bị đánh dấu đã thu thập và không xuất hiện lại khi Client nối lại mạng.
    - `Given` người chơi ở cấp 1 (`0 EXP`) nhận `1.075 EXP` với công thức `40 + (L - 1) * 15` trong `GameConfig` `When` Host tính thăng cấp `Then` người chơi đạt đúng cấp 11 và có đúng `10` lượt nâng cấp tích lũy (`pendingUpgradeCount = 10`).

- **Chức năng 4.2: Bộ bài 5 Phẩm chất, Bảo hiểm K2 chu kỳ & Lõi Legendary** (Priority: Must-Have | Phase 1)
  - **Tham chiếu danh sách thẻ đề xuất:** [bộthẻ.md](../bộthẻ.md) (24 thẻ bị động, 16 kỹ năng K2, 4 lõi Legendary — bản đề xuất để duyệt và thử cân bằng, chưa phải thông số chính thức).
  - **Input:** Yêu cầu mở lượt chọn bài (`pendingUpgradeCount > 0`), yêu cầu chọn 1 trong 3 lá (`selectedIndex` thuộc `{0, 1, 2}`), hoặc kích hoạt thẻ đổi bài (`reroll`), bảng trọng số phẩm chất từ `GameConfig`.
  - **Process:** Host dùng luồng `GameRandom["Cards"]` rút 3 lá theo trọng số phẩm chất gốc trong `GameConfig` (mặc định `Common 45%`, `Uncommon 30%`, `Rare 15%`, `Epic 8%`, `Legendary 2%`). Mỗi thẻ `May mắn` cộng `+25%` của tỷ lệ Legendary gốc (`+0.5` điểm phần trăm mỗi lá, trừ tương ứng từ trọng số `Common` sao cho tổng luôn bằng `100%`). Áp dụng **Bảo hiểm K2 lặp lại chu kỳ suốt trận**: theo dõi `drawsWithoutK2` và `guaranteedK2Remaining` của từng người (giữ nguyên bộ đếm ngay cả sau khi hồi sinh; thẻ đổi bài `Con bạc` tính như 1 lượt rút mới). Nếu 6 lượt rút liên tiếp đều không xuất hiện bất kỳ lá K2 nào (nếu xuất hiện K2 dù người chơi bỏ qua thì reset `drawsWithoutK2 = 0`), đặt `guaranteedK2Remaining = 4`; trong 4 lượt tiếp theo, ít nhất 1 vị trí ngẫu nhiên trong 3 lá bắt buộc là thẻ chủ động K2 (phẩm chất vẫn rút ngẫu nhiên). Khi có nhiều lõi Legendary tác động cùng một quy tắc (ví dụ `Người hồi quy` + `Kẻ chuyển sinh`), áp dụng đồng thời không giới hạn số lượng theo thứ tự cố định: `Phase 1 (Bảo lưu trạng thái)` trước $\rightarrow$ `Phase 2 (Cộng buff/chỉ số)` sau.
  - **Output:** Danh sách 3 `CardOffer` gửi về đúng Client sở hữu (kèm cờ hiển thị trước `WillFuse` hoặc `WillReplaceChain` nếu là thẻ K2); sau khi chọn, áp dụng hiệu ứng và trừ `pendingUpgradeCount` đi 1.
  - **Edge Cases:** Người chơi bị hạ trong lúc đang mở bảng chọn bài (hủy phiên chọn bài chưa xác nhận, nếu bị chết thường sẽ xóa các lượt chưa dùng trừ khi có lõi quy định khác); Client gửi chọn cùng `offerId` 2 lần do lag (Host kiểm tra `offerId` để chỉ áp dụng 1 lần).
  - **Error Handling:** `ERR_NO_PENDING_UPGRADE` (từ chối rút bài khi `pendingUpgradeCount == 0`), `ERR_INVALID_CARD_SELECTION` (chỉ số ngoài `{0, 1, 2}` hoặc `offerId` đã dùng).
  - **Acceptance Criteria:**
    - `Given` người chơi đã rút 6 lượt liên tiếp không xuất hiện lá K2 nào `When` người chơi mở lượt thứ 7, 8, 9, 10 (kể cả có hồi sinh giữa chừng ở lượt 8) `Then` mỗi lượt trong 4 lượt này đều xuất hiện ít nhất 1 lá chủ động K2.
    - `Given` người chơi sở hữu đồng thời `Người hồi quy` (giữ bị động khi hồi sinh) và `Kẻ chuyển sinh` (tăng chỉ số khi hồi sinh) `When` người chơi hồi sinh thành công `Then` Host giữ lại toàn bộ thẻ bị động trước rồi cộng tiếp buff của `Kẻ chuyển sinh`, không ghi đè lẫn nhau.

- **Chức năng 4.3: Hệ thống Chuỗi Kỹ năng K2 (8 Hệ Nguyên tố, Tiêu hao Ngang nhau & Chống trùng Lệnh)** (Priority: Must-Have | Phase 1)
  - **Input:** Sự kiện chọn lá chủ động K2 (`skillId`, `element`), hoặc RPC Reliable duy nhất `Gameplay.TriggerK2Rpc(k2CommandSeq, aimDirection)`.
  - **Process:** Hỗ trợ đủ 8 hệ nguyên tố chia thành 4 cặp đối nghịch (đọc từ `ElementMatrix` ScriptableObject): `Hỏa ↔ Băng`, `Lôi ↔ Phong`, `Độc ↔ Thổ`, `Ánh sáng ↔ Bóng tối` (mọi cặp khác đều tương thích). **Đã chốt:** K2 là cơ chế **tung đồng thời các kỹ năng độc lập** trong chuỗi — mỗi kỹ năng giữ nguyên hành vi và hiệu ứng riêng, **không ghép thành kỹ năng mới** (ví dụ cầu lửa và lốc xoáy cùng được tung ra, không dung hợp thành lốc lửa). Thuật ngữ "dung hợp" chỉ việc đưa kỹ năng vào cùng chuỗi K2.
    - **Khi nhận lá K2 mới:** Nếu chuỗi trống $\rightarrow$ thêm skill và đặt skill ở chỉ số `0` làm chủ đạo (`dominantElement`). Nếu tương thích với `dominantElement` $\rightarrow$ nối thêm vào cuối chuỗi (không giới hạn độ dài). Nếu tương khắc với `dominantElement` $\rightarrow$ xóa toàn bộ chuỗi cũ, đặt skill mới ở chỉ số `0` làm chủ đạo mới và tự động thêm ngẫu nhiên đúng 1 skill tương thích từ `GameRandom["K2"]`. Nếu chuỗi thay đổi trong lúc K2 đang hồi chiêu $\rightarrow$ cập nhật ngay chuỗi mới nhưng giữ nguyên thời gian hồi chiêu đang đếm ngược.
    - **Đường kích hoạt duy nhất & Chống xử lý trùng lệnh:** Kích hoạt K2 chỉ đi qua duy nhất 1 kênh `Gameplay.TriggerK2Rpc` (Reliable), hoàn toàn tách khỏi `CharacterCommandDto` (Unreliable). Mỗi yêu cầu bấm K2 mang `k2CommandSeq` tăng đơn điệu theo phiên `PlayerId`. Host lưu `lastProcessedK2Seq` gắn với `PlayerId` (được bảo toàn trong bộ nhớ Host và đồng bộ về Client khi reconnect). Host từ chối ngay mọi lệnh có `k2CommandSeq <= lastProcessedK2Seq` — quy tắc này áp dụng bắt buộc **kể cả khi `cooldownRemaining == 0` và ngay sau khi reconnect**, ngăn tuyệt đối kích hoạt kép do gói truyền lại.
    - **Khi bấm K2 hợp lệ:** Host kiểm tra chuỗi có `>= 1` skill và `cooldownRemaining <= 0`, cập nhật `lastProcessedK2Seq = k2CommandSeq`, chụp trạng thái chuỗi tại thời điểm bấm và thi triển đồng thời tất cả skill trong chuỗi. Tính cooldown theo chuỗi **tại lúc bấm** (trước tiêu hao): nếu chuỗi có `>= 2` skill thì `cd = max(0, avgBaseCooldown * (1 - cdr))`; nếu chuỗi chỉ có 1 skill thì áp dụng hình phạt: `cdr < 1.0 -> cd = baseCooldown * 2`, `cdr >= 1.0 -> cd = baseCooldown * 2 * cdr` (ví dụ `base = 10s`, `cdr = 1.2` $\rightarrow$ `cd = 24s`). Sau đó xử lý tiêu hao trên Host bằng `GameRandom["K2"]`: nếu chuỗi có `>= 2` skill, **mọi kỹ năng trong chuỗi đều có xác suất bị tiêu hao ngang nhau (kể cả kỹ năng chủ đạo)**; nếu mất kỹ năng chủ đạo, **kỹ năng đầu tiên còn lại trong chuỗi trở thành kỹ năng chủ đạo mới**, giữ nguyên thứ tự các kỹ năng còn lại, và **không kiểm tra lại tương khắc** giữa các kỹ năng đang tồn tại (chỉ xét tương khắc khi nhận kỹ năng mới). Nếu chỉ còn duy nhất 1 kỹ năng thì giữ lại không xóa. Không tự kích hoạt liên tục khi `cd == 0` (phải bấm lại với `k2CommandSeq` mới).
  - **Output:** Sự kiện `K2Triggered(playerId, k2CommandSeq, castSkillIds, consumedSkillId, newDominantElement, newCooldown, remainingChain)` gửi qua kênh `Reliable`.
  - **Edge Cases:** Giảm hồi chiêu đạt `300%` (`cdr = 3.0`) khiến `cd = 0` và Client gửi trùng gói `k2CommandSeq = 15` hai lần do mạng rung hoặc reconnect (Host chỉ kích hoạt đúng 1 lần cho `seq = 15`, bỏ qua gói trùng thứ 2); chuỗi `[Hỏa (chủ đạo), Lôi, Phong]` bị mất ngẫu nhiên `Hỏa` (còn `[Lôi, Phong]`, `Lôi` trở thành chủ đạo mới dù `Lôi` và `Phong` là cặp tương khắc, không tự xóa chuỗi cho tới khi nhận thêm kỹ năng mới).
  - **Error Handling:** `ERR_K2_CHAIN_EMPTY` (bỏ qua khi chuỗi rỗng), `ERR_K2_ON_COOLDOWN` (bỏ qua khi `cooldownRemaining > 0`), `ERR_K2_DUPLICATE_CAST` (từ chối lệnh có `k2CommandSeq <= lastProcessedK2Seq`, kể cả khi `cooldown == 0` hoặc sau reconnect).
  - **Acceptance Criteria:**
    - `Given` người chơi có chuỗi K2 gồm `[Hỏa (Chủ đạo, 6s), Lôi (4s), Phong (8s)]` và `cdr = 0%` `When` Host xử lý bấm K2 và `GameRandom["K2"]` chọn xóa phần tử chỉ số `0` (`Hỏa`) `Then` cả 3 kỹ năng đều thi triển, cooldown đặt bằng `6.0 giây`, chuỗi còn lại đúng thứ tự `[Lôi, Phong]` với `Lôi` là chủ đạo mới và không kích hoạt tương khắc lên `Phong`.
    - `Given` người chơi có `cdr = 120%`, chuỗi 3 skill (`cd = 0s`) và đã kích hoạt thành công lệnh `k2CommandSeq = 7` `When` mạng gián đoạn, Client reconnect và gói trùng `k2CommandSeq = 7` gửi lại tới Host `Then` Host trả về `ERR_K2_DUPLICATE_CAST`, không thi triển lại K2 và không xóa thêm kỹ năng nào.

### Module 5: Tử vong, Hồi sinh, Boss, Final Duel, Bot AI & Developer Mode (`Gameplay` & `Developer`)
- **Chức năng 5.1: Hệ thống 3 Mạng (Linh hồn, 10 Tim, Tế đàn 5 giây & Bất tử 2 giây)** (Priority: Must-Have | Phase 1)
  - **Input:** Sự kiện nhân vật đạt `HP <= 0` ở bước xử lý cuối tick, vị trí linh hồn (`GHOST`), tiến độ nhặt tim (`heartsCollected`), tiến độ đứng tế đàn (`altarProgressSeconds`), tham số từ `GameConfig` (`heartsRequired = 10`, `altarDurationSec = 5.0`, `reviveInvulnSec = 2.0`).
  - **Process:** Mỗi người có tối đa 3 mạng: mạng khởi đầu, 1 lần hồi sinh bằng Tim (`usedHeartRevive = false`), 1 lần hồi sinh bằng Tế đàn (`usedAltarRevive = false`). Khi `HP <= 0` và kết quả cuối tick cho thấy trận đấu tiếp tục (`ALIVE >= 3`): nếu cả hai cờ hồi sinh đều `true` $\rightarrow$ chuyển sang `ELIMINATED` (`SPECTATOR`); nếu còn cách hồi sinh $\rightarrow$ chuyển sang `GHOST` (không giới hạn thời gian làm ma, đi xuyên tường và xuyên nhân vật/quái, bị chặn ở biên sân, không nhận sát thương, không đánh/dùng K1/K2, không nhặt EXP). Nếu chưa dùng Tim, nhặt đủ `heartsRequired` (10) tim trên bản đồ sẽ hồi sinh và đánh dấu `usedHeartRevive = true`. Nếu chưa dùng Tế đàn, đứng trong vùng tế đàn đủ `altarDurationSec` (5.0 giây) tích lũy (rời vùng không mất tiến độ) sẽ hồi sinh và đánh dấu `usedAltarRevive = true`. Khi hồi sinh: quay về cấp 1, `EXP = 0`, máu cơ bản đầy, giữ nhân vật, đòn đánh thường, K1, lịch sử hồi sinh và lịch sử bảo hiểm K2; mặc định xóa chuỗi K2, toàn bộ thẻ bị động và lượt chọn chưa dùng (trừ ngoại lệ lõi Legendary); nhận `reviveInvulnSec` (2.0 giây) trạng thái bất tử (hủy ngay nếu tấn công hoặc dùng kỹ năng).
  - **Output:** Sự kiện `PlayerStateChanged(playerId, newLifeState, reviveMethod, invulnerableUntil)` đồng bộ qua `Reliable`.
  - **Edge Cases:** Nhân vật đã dùng Tim, chết lần 2 biến thành ma đi ngang qua Tim (không được nhặt Tim nữa, chỉ kích hoạt được Tế đàn); nhân vật đứng tế đàn được 3 giây rồi chạy ra ngoài 10 giây sau quay lại (chỉ cần đứng thêm 2 giây là đủ 5 giây và hồi sinh).
  - **Error Handling:** `ERR_REVIVE_METHOD_EXHAUSTED` (chặn tái sử dụng cách hồi sinh đã dùng), `ERR_REVIVE_LOCKED_IN_FINAL_DUEL` (hủy tiến độ hồi sinh ngay khi vào Final Duel).
  - **Acceptance Criteria:**
    - `Given` nhân vật chết lần đầu (`usedHeartRevive = false, usedAltarRevive = false`) trong trận còn `>= 3` người sống, đứng trong vùng tế đàn 3.0 giây rồi rời đi, sau đó quay lại đứng thêm 2.0 giây `When` bộ đếm chạm 5.0 giây `Then` nhân vật hồi sinh ở cấp 1 với `usedAltarRevive = true`, có 2.0 giây bất tử, và nếu tự đánh sau 0.5 giây thì trạng thái bất tử lập tức kết thúc.

- **Chức năng 5.2: Sự kiện Boss 1 lần, Final Duel & Quy tắc Xử lý Cuối Tick (End-of-Tick Evaluation)** (Priority: Must-Have | Phase 1)
  - **Input:** `matchElapsedTime` (giây), tổng giá trị EXP còn trên mặt đất, danh sách người tham chiến ở đầu tick và cuối tick sau khi áp dụng toàn bộ sát thương, tham số từ `GameConfig` (`bossMinTime = 60`, `bossMaxTime = 120`, `bossEarlyExpRatio = 0.2`).
  - **Process:**
    - **Boss Event:** Host chọn trước 1 thời điểm ngẫu nhiên `bossSpawnTime` trong `[bossMinTime, bossMaxTime]` (`60–120s`) từ `GameRandom["Boss"]`. Boss xuất hiện đúng 1 lần khi `matchElapsedTime >= bossSpawnTime` HOẶC ngay khi tổng EXP mặt đất còn `< bossEarlyExpRatio` (`20%`) của `ExpCap` (tùy điều kiện nào đến trước). Khi Boss xuất hiện: sinh Boss tại vị trí hợp lệ, hiện chỉ hướng Boss ở mép màn hình mọi máy, đồng thời bổ sung hạt EXP đúng bằng `ExpCap - remainingGroundExp` (giữ nguyên các hạt cũ, không bổ sung thêm lần thứ 2). Khi `Boss.HP <= 0`: khóa sinh Boss vĩnh viễn, gỡ chỉ hướng Boss, người gây đòn kết liễu lập tức `+1 cấp`, `+1 pendingUpgradeCount`, và **giữ nguyên tỷ lệ phần trăm tiến độ EXP hiện tại** sang cấp mới.
    - **Quy tắc Xử lý Cuối Mỗi Tick (End-of-Tick Evaluation):** Host bắt buộc áp dụng **toàn bộ sát thương trong cùng một tick** trước khi xét chuyển trạng thái hoặc kết thúc trận. Sau khi xử lý toàn bộ sát thương, đếm số người tham chiến (gồm người thật và Bot, không tính Boss và `GHOST`) còn `ALIVE`:
      1. `ALIVE >= 3`: Tiếp tục trận đấu bình thường; người chết trong tick nếu còn quyền hồi sinh chuyển sang `GHOST`, hết quyền chuyển sang `ELIMINATED`.
      2. `ALIVE == 2`: Kích hoạt `FINAL_DUEL` ngay lập tức — khóa toàn bộ quyền hồi sinh, dừng sinh và xóa sạch tim và tế đàn trên sân, chuyển toàn bộ người chơi đang ở dạng `GHOST` sang `SPECTATOR` (`ELIMINATED`), và bật chỉ hướng đối thủ cho 2 người còn sống (giữ sân 80×80, không vòng bo).
      3. `ALIVE == 1`: Người sống duy nhất chiến thắng ngay lập tức (`RESULTS`), bỏ qua `FINAL_DUEL` nếu số người sống nhảy thẳng từ `>= 3` xuống `1`.
      4. `ALIVE == 0`: Chỉ xét nhóm người chơi còn `ALIVE` ở **đầu tick cuối cùng**; xếp hạng theo thứ tự ưu tiên tuyệt đối: `(1) Số mạng hạ gục (kills) cao nhất` $\rightarrow$ `(2) Cấp độ (level) cao nhất tại thời điểm tử vong` $\rightarrow$ `(3) Tổng sát thương gây ra cho người chơi (totalPlayerDamageDealt) trong trận` $\rightarrow$ `(4) Đồng hạng nhất`. **Cấm tuyệt đối** dùng thứ tự xử lý `EntityId`, `PlayerId` hay thứ tự nhận gói tin mạng để quyết định người chiến thắng.
  - **Output:** Sự kiện `BossSpawned`, `BossDefeated`, `FinalDuelStarted`, `MatchEnded(rankings[])` gửi qua kênh `Reliable`, sau đó giữ kết nối đưa toàn bộ phòng về `LOBBY`.
  - **Edge Cases:** 3 người sống cuối cùng chết trong cùng 1 tick bởi cùng 1 đòn K2 AOE (`ALIVE` nhảy từ `3 -> 0`: xét tie-breaker trên đúng 3 người đó theo `Kills -> Level -> totalPlayerDamageDealt -> Đồng hạng 1`); 4 người sống mà 3 người chết trong cùng 1 tick (`ALIVE` nhảy từ `4 -> 1`: người sống duy nhất thắng ngay, bỏ qua Final Duel); trận bắt đầu chỉ có 2 người (`ALIVE == 2` ngay khi vào `PLAYING`, vào thẳng `FINAL_DUEL`).
  - **Error Handling:** `ERR_BOSS_ALREADY_SPAWNED` (chặn sinh Boss lần 2 hoặc bổ sung EXP lần 2 kể cả khi có Client reconnect).
  - **Acceptance Criteria:**
    - `Given` 3 người sống cuối cùng (A: 2 kills, cấp 6, 400 dmg; B: 2 kills, cấp 6, 550 dmg; C: 1 kill, cấp 8, 700 dmg) đều nhận sát thương chí mạng `HP <= 0` trong cùng 1 tick mô phỏng `When` Host chạy bước End-of-Tick Evaluation (`ALIVE == 0`) `Then` Host chỉ xét A, B, C và tuyên bố B hạng 1 (vì hòa kills=2 và cấp=6 nhưng `totalPlayerDamageDealt` 550 > 400), không phụ thuộc thứ tự `EntityId`.
    - `Given` 4 người đang `ALIVE` và 3 người cùng bị hạ trong 1 tick khiến `ALIVE == 1` `When` Host chạy bước End-of-Tick Evaluation `Then` người sống duy nhất thắng ngay lập tức, chuyển sang `RESULTS` và bỏ qua giai đoạn `FINAL_DUEL`.

- **Chức năng 5.3: Hệ thống Bot AI dùng chung Lệnh điều khiển (`BotBrain`)** (Priority: Must-Have | Phase 1)
  - **Input:** Trạng thái sân đấu trên máy Host, cấu hình độ khó và tính cách Bot (`Thợ săn`, `Tham lam`, `Sinh tồn`, `Cơ hội`, `Tích trữ`, `Ngẫu nhiên`), số lượng Bot (thủ công hoặc tự lấp chỗ trống).
  - **Process:** Chỉ chạy trên máy Host với tần suất ra quyết định `5–10 Hz` (chia lệch pha giữa các Bot để tránh đột biến CPU). Bot đọc môi trường theo cây quyết định ưu tiên: `ELIMINATED` (dừng) $\rightarrow$ `GHOST` (tìm tim hoặc tế đàn còn dùng được) $\rightarrow$ `ALIVE` (máu thấp né/rút lui $\rightarrow$ giao tranh theo tương quan lực lượng $\rightarrow$ nhặt EXP gần $\rightarrow$ tranh Boss $\rightarrow$ khám phá). Bot phát ra đúng cấu trúc lệnh điều khiển chung và đi qua cùng bộ xử lý `Gameplay` như người thật, tuân thủ 100% luật K1/K2/EXP/hồi sinh.
  - **Output:** Lệnh điều khiển gửi trực tiếp vào bộ xử lý của Host mỗi nhịp mô phỏng.
  - **Edge Cases:** 1 Host + 6 Bot chơi hết trận không có Client nào khác; Bot bị kẹt góc tường (tự tính lại điểm né sau `0.5s` không đổi vị trí); 2 Bot là 2 người sống cuối cùng trong Final Duel (vẫn tự tìm nhau kết thúc trận, không đứng yên vô hạn).
  - **Error Handling:** `ERR_BOT_SLOT_OVERFLOW` (chặn thêm Bot vượt quá `maxPlayers - humanPlayerCount`), `ERR_BOT_NULL_TARGET` (chuyển về trạng thái khám phá và không ném ngoại lệ `NullReferenceException` nếu mục tiêu vừa biến mất).
  - **Acceptance Criteria:**
    - `Given` phòng chỉ có 1 Host và bật chế độ `Tự lấp chỗ trống` với `maxPlayers = 7` `When` Host bấm `StartMatch` `Then` hệ thống tự thêm đúng 6 Bot, tổng số tham chiến bằng 7 và nếu Host bị loại sớm thì 6 Bot vẫn tự đánh nhau cho đến khi có đúng 1 Bot thắng trận.

- **Chức năng 5.4: Developer Mode Tối thiểu phục vụ Kiểm thử Nội bộ** (Priority: Must-Have | Phase 1)
  - **Input:** Lệnh thao tác từ giao diện `DeveloperConsole` trên máy Host (chỉ biên dịch khi bật `#if DEVELOPMENT_BUILD || UNITY_EDITOR`).
  - **Process:** Cung cấp ngay từ Phase 1 trọn bộ 10 công cụ kiểm thử thiết yếu để tự kiểm chứng EXP, K2, Boss, hồi sinh và Bot mà không cần nhiều điện thoại:
    1. Thêm EXP (`+EXP` tùy chọn)
    2. Tăng cấp trực tiếp (`+1 Level`)
    3. Chọn thẻ tùy ý từ `CardDatabase` (kể cả thẻ K2 và lõi Legendary)
    4. Thêm hoặc xóa kỹ năng bất kỳ trong chuỗi K2
    5. Triệu hồi Boss ngay lập tức (kích hoạt luôn đợt bổ sung EXP)
    6. Giả lập tử vong (`HP = 0`) và hồi sinh (Tim / Tế đàn)
    7. Thêm Bot phục vụ kiểm thử (và bật/tắt đóng băng AI)
    8. Điều chỉnh cooldown K1/K2 (Reset về 0 hoặc chỉnh hệ số giảm hồi)
    9. Hiển thị overlay chỉ số thực `FPS`, `RAM (MB)`, `Ping (ms)`
    10. Khóa quyền thực thi: **chỉ duy nhất Host** được phép thay đổi trạng thái trận đấu qua Developer Mode; mọi lệnh đi qua bộ xử lý `Gameplay` chung và đồng bộ tới Client.
  - **Output:** Trạng thái trận đấu thay đổi tức thời theo lệnh Host và hiển thị thông số FPS/RAM/Ping cập nhật mỗi `0.5 giây`.
  - **Edge Cases:** Client mở bản build `Development` cố gửi lệnh Developer Mode lên Host (bị từ chối tuyệt đối); biên dịch bản `Release` (`DEVELOPMENT_BUILD = false`) phải loại bỏ hoàn toàn mã và UI của Developer Console.
  - **Error Handling:** `ERR_DEV_CMD_UNAUTHORIZED` (chặn lệnh Dev không xuất phát từ Host), `ERR_DEV_INVALID_CARD_ID` (báo lỗi trên Console khi chọn ID thẻ không tồn tại, không làm crash trận).
  - **Acceptance Criteria:**
    - `Given` Host mở `DeveloperConsole` trong bản `Development` ở Phase 1 `When` Host lần lượt bấm `Thêm EXP`, `Chọn thẻ tùy ý`, `Triệu hồi Boss` và `Giả lập tử vong` `Then` trạng thái EXP, thẻ bài, Boss và chuyển hóa linh hồn của nhân vật cập nhật đúng trên cả Host và Client, đồng thời overlay hiển thị `FPS`, `RAM`, `Ping`.
    - `Given` bản build là `Release` (`DEVELOPMENT_BUILD = false`) `When` kiểm tra mã biên dịch và giao diện trận đấu `Then` toàn bộ lớp và giao diện `DeveloperConsole` bị loại bỏ 100% khỏi bản build.

### Module 6: QR Code, Cài đặt, Mỹ thuật & Tối ưu (`Presentation` & `Developer`)
- **Chức năng 6.1: Mã QR phòng, Cài đặt cục bộ & Thống kê Xác suất Dev** (Priority: Should-Have | Phase 2)
  - **Input:** Thông tin phòng Host (`ip`, `port`, `roomId`, `protocolVersion` — không có mật khẩu), cấu hình người dùng (`playerName`, `sfxVolume`, `qualityLevel`, `fpsCap` thuộc `{30, 60}`, `joystickSensitivity`, `buttonScale`, `vibration`), lệnh mô phỏng xác suất 100.000 lượt rút bài trên bản Dev.
  - **Process:** Sinh mã QR bằng `ZXing.Net` tại phòng chờ Host và quét QR bằng camera trên Client để tự điền thông tin kết nối vào chung luồng kiểm tra của Chức năng 2.1. Lưu/đọc cài đặt bằng JSON cục bộ trên thiết bị (`Application.persistentDataPath`). Bổ sung nút chạy kiểm thử thống kê 100.000 lượt rút bài vào `DeveloperConsole` để kiểm tra cân bằng trọng số phẩm chất.
  - **Output:** Kết nối phòng từ QR, tệp `settings.json` cục bộ và báo cáo phân bố xác suất trên Console.
  - **Edge Cases:** Client quét mã QR không đúng định dạng hoặc khác `protocolVersion`; Client từ chối quyền Camera Android; thiết bị hết dung lượng lưu `settings.json`.
  - **Error Handling:** `ERR_QR_MALFORMED` (báo mã QR không hợp lệ, giữ màn hình quét), `ERR_CAMERA_PERMISSION_DENIED` (gợi ý chuyển sang nhập IP thủ công), `ERR_SETTINGS_IO_FAILED` (dùng cấu hình mặc định và ghi cảnh báo).
  - **Acceptance Criteria:**
    - `Given` Host tạo phòng có mật khẩu và hiển thị mã QR `When` Client quét mã QR đó `Then` Client tự điền đúng IP, cổng, ID phòng, không đọc thấy mật khẩu trong QR và hiển thị hộp thoại nhập mật khẩu để vào phòng.

- **Chức năng 6.2: Đồ họa 3D Low Poly, VFX 8 Hệ, UI Tiếng Việt & Tối ưu Galaxy A12** (Priority: Should-Have | Phase 2 & 3)
  - **Input:** Bộ asset miễn phí đã chọn (KayKit Adventurers, Quaternius Ultimate Monsters, 50 Low Poly Crystals, Fantasy UI Kit, Simple Mobile Joystick, font Be Vietnam Pro, Game-icons.net kèm danh sách ghi công CC BY).
  - **Process:** Áp dụng quy trình 3 đợt (Graybox $\rightarrow$ Kiểm chứng phong cách 1 nhân vật/1 Boss/1 K2 dưới camera 90° $\rightarrow$ Hoàn thiện toàn bộ). Triển khai Object Pooling cho đạn, tinh thạch EXP, hiệu ứng K2 và chữ sát thương; dùng bóng giả phẳng (blob shadow), tắt Dynamic Shadows/HDR/Post-Processing ở cấu hình thấp; áp dụng giới hạn ngân sách tam giác (`1.000–3.000` tris/nhân vật, `3.000–8.000` tris/Boss, texture `256–512 px`, icon `128×128 px`). Kiểm tra Safe Area không bị camera đục lỗ che HUD và đảm bảo icon chỉ hướng Boss/Final Duel không chồng lên joystick hay nút K1/K2.
  - **Output:** Bản build APK đạt ngân sách hiệu năng trên Samsung Galaxy A12 và bảng ghi công giấy phép đầy đủ.
  - **Edge Cases:** 7 nhân vật chọn trùng mẫu đứng tụ tập cùng tung chuỗi 5 kỹ năng K2 gần Boss lúc bổ sung EXP (`ST-002`, `ST-003`) — tự động cắt giảm hạt trang trí trước nhưng giữ nguyên 100% hitbox và vùng cảnh báo nguy hiểm.
  - **Error Handling:** `ERR_POOL_EXHAUSTED` (tái sử dụng phần tử cũ nhất trong pool trang trí thay vì cấp phát rác bộ nhớ gây GC spike).
  - **Acceptance Criteria:**
    - `Given` Samsung Galaxy A12 làm Host chạy cùng 6 Bot trên sân đầy đủ mỹ thuật ở cấu hình Thấp `When` cả 7 nhân vật cùng kích hoạt chuỗi K2 gần Boss `Then` thời gian khung hình duy trì `<= 33.33 ms` (`>= 30 FPS`), RAM `< 300 MB` và không xảy ra crash trong 60 phút liên tục.

## 5. Định Nghĩa Thực Thể Cốt Lõi & Kiến Trúc Dữ Liệu (Core Entities & ERD)
- `GameConfig` (Static ScriptableObject): `expBase` (`INT`), `expPerPlayer` (`INT`), `levelExpBase` (`INT`), `levelExpStep` (`INT`), `maxArmorCap` (`FLOAT = 0.75`), `heartsRequired` (`INT = 10`), `altarDurationSec` (`FLOAT = 5.0`), `reviveInvulnSec` (`FLOAT = 2.0`), `bossMinTimeSec` (`FLOAT = 60`), `bossMaxTimeSec` (`FLOAT = 120`), `bossEarlyExpRatio` (`FLOAT = 0.2`), `rarityWeights[]` (`IMMUTABLE` trong trận).
- `RoomSession`: `roomId` (`PK`, `UUID`, `IMMUTABLE`), `roomName` (`NOT NULL`), `hostPlayerId` (`FK`), `maxPlayers` (`CHECK 2..7`), `passwordHash` (`NULLABLE`, `SHA-256`), `protocolVersion` (`NOT NULL`), `roomState` (`ENUM: LOBBY, COUNTDOWN, LOADING, PLAYING, FINAL_DUEL, RESULTS`).
- `PlayerSlot`: `playerId` (`PK`, `UUID`), `roomId` (`FK`), `slotIndex` (`UNIQUE(roomId, slotIndex)`), `isBot` (`BOOL`), `characterId` (`FK`), `isReady` (`BOOL`), `connectionState` (`ENUM: CONNECTED, RECONNECTING_BOT, DISCONNECTED`), `reconnectDeadline` (`FLOAT`), `lastProcessedK2Seq` (`UINT32`).
- `MatchRuntime`: `matchId` (`PK`, `UUID`), `roomId` (`FK`), `sessionSeed` (`INT64`, `IMMUTABLE`), `expCap` (`INT`, `expBase + expPerPlayer*N`, `IMMUTABLE`), `bossSpawned` (`BOOL`), `bossDefeated` (`BOOL`), `elapsedSeconds` (`FLOAT`).
- `CombatantState`: `entityId` (`PK`, `UINT32`), `playerId` (`FK`, `UNIQUE`), `lifeState` (`ENUM: ALIVE, GHOST, ELIMINATED`), `level` (`INT >= 1`), `currentExp` (`INT >= 0`), `pendingUpgradeCount` (`INT >= 0`), `currentHp` (`FLOAT`), `kills` (`INT >= 0`), `totalPlayerDamageDealt` (`FLOAT >= 0`), `usedHeartRevive` (`BOOL`), `usedAltarRevive` (`BOOL`), `heartsCollected` (`INT 0..10`), `altarProgressSec` (`FLOAT 0..5`), `invulnerableUntil` (`FLOAT`), `drawsWithoutK2` (`INT`), `guaranteedK2Remaining` (`INT`).
- `K2ChainState`: `playerId` (`PK/FK`), `dominantElement` (`ENUM: 8 hệ`), `skillIds` (`ORDERED LIST`, phần tử chỉ số `0` là kỹ năng chủ đạo hiện tại), `cooldownRemaining` (`FLOAT >= 0`).
- `ExpOrbRecord`: `orbId` (`PK`, `UINT32`), `matchId` (`FK`), `posX` (`FLOAT 0..80`), `posZ` (`FLOAT 0..80`), `value` (`INT > 0`), `isCollected` (`BOOL`).
- `CardDefinition` & `CharacterDefinition` (Static ScriptableObject): `id` (`PK`, `UNIQUE`, `IMMUTABLE`), `rarity` (`ENUM: 5 phẩm chất`), `cardType` (`ENUM: ACTIVE_K2, PASSIVE, LEGENDARY_CORE`), `element` (`ENUM`), `baseCooldown` (`FLOAT`).

```mermaid
erDiagram
    GameConfig ||--o{ MatchRuntime : configures
    RoomSession ||--|{ PlayerSlot : contains
    RoomSession ||--o| MatchRuntime : runs
    PlayerSlot ||--o| CombatantState : controls
    CharacterDefinition ||--o{ PlayerSlot : selected_by
    CombatantState ||--|| K2ChainState : owns
    CombatantState }o--o{ CardDefinition : acquires
    MatchRuntime ||--|{ ExpOrbRecord : tracks
```

## 6. Luồng Nghiệp Vụ & Hợp Đồng Giao Tiếp (Flows & API Contracts)
### Luồng Xử Lý Lõi (Diagram)
```mermaid
sequenceDiagram
    participant C as Client (Presentation)
    participant N as Networking (NGO/UDP)
    participant H as Host (Session & Gameplay)
    C->>N: CharacterCommandDto (Move/Aim/K1 - Unreliable Seq)
    C->>N: TriggerK2Rpc (k2CommandSeq, aimDir - Reliable)
    N->>H: Chuyển lệnh kèm PlayerId & Sequence
    H->>H: Session kiểm tra quyền, giai đoạn & chống trùng k2CommandSeq
    H->>H: Gameplay xử lý toàn bộ sát thương/EXP/K2 trong tick
    H->>H: End-of-Tick Evaluation (ALIVE >=3 / =2 / =1 / =0)
    H->>N: Phát kết quả chuẩn (Unreliable vị trí / Reliable sự kiện)
    N->>C: Đồng bộ trạng thái & hiển thị VFX/UI
```

```mermaid
stateDiagram-v2
    [*] --> LOBBY
    LOBBY --> COUNTDOWN : Host Start (>=2 người, All Ready)
    COUNTDOWN --> LOADING : Hết 3 giây
    LOADING --> PLAYING : Đủ máy hoặc Timeout 15s
    PLAYING --> FINAL_DUEL : Cuối tick ALIVE == 2
    PLAYING --> RESULTS : Cuối tick ALIVE <= 1 (bỏ qua Final Duel)
    FINAL_DUEL --> RESULTS : Cuối tick ALIVE <= 1
    RESULTS --> LOBBY : Quay lại phòng chờ cũ
```

### Hợp Đồng API / Interface & Bảng Mã Lỗi (Error Code Registry)
| Endpoint / Interface | Method | Request DTO | Response DTO | Mã lỗi có thể trả về |
| :--- | :--- | :--- | :--- | :--- |
| `LanDiscovery.Broadcast` | UDP Broadcast (1 Hz) | `None` (Listener) | `RoomBroadcastDto { roomId, roomName, count, max, hasPassword, state, version }` | `ERR_LAN_PERMISSION_DENIED` |
| `Session.ApproveConnection` | NGO Approval (Reliable) | `JoinRequestDto { playerId, clientVersion, passwordSha256 }` | `JoinResponseDto { approved, slotIndex, roomSnapshot, errorCode }` | `ERR_ROOM_FULL`, `ERR_PASSWORD_INVALID`, `ERR_VERSION_MISMATCH`, `ERR_MATCH_IN_PROGRESS` |
| `Session.LobbyActionRpc` | ServerRpc (Reliable) | `LobbyActionDto { playerId, characterId, isReady, botConfig }` | `LobbySnapshotDto { slots[], roomState }` | `ERR_NOT_ENOUGH_PLAYERS`, `ERR_CLIENT_NOT_READY`, `ERR_BOT_SLOT_OVERFLOW` |
| `Gameplay.SubmitCommandRpc` | ServerRpc (Unreliable Seq) | `CharacterCommandDto { seq, moveVec, aimVec, aimTap, k1 }` | `WorldSnapshotDto { tick, entityStates[] }` | `ERR_CMD_OUT_OF_ORDER`, `ERR_ACTION_FORBIDDEN_IN_STATE` |
| `Gameplay.TriggerK2Rpc` | ServerRpc (Reliable — Kênh duy nhất cho K2) | `K2CastDto { k2CommandSeq, aimDir }` | `K2ResultDto { k2CommandSeq, castSkills[], lostSkillId, newDominant, newCooldown }` | `ERR_K2_CHAIN_EMPTY`, `ERR_K2_ON_COOLDOWN`, `ERR_K2_DUPLICATE_CAST` |
| `Gameplay.CardSelectionRpc` | ServerRpc (Reliable) | `CardSelectDto { offerId, selectedIndex, isReroll }` | `CardAppliedDto { cardId, newStats, k2Chain }` | `ERR_NO_PENDING_UPGRADE`, `ERR_INVALID_CARD_SELECTION` |
| `Session.RequestFullSnapshot` | ServerRpc (Reliable) | `ReconnectDto { playerId, matchId }` | `FullMatchSnapshotDto { clock, lastProcessedK2Seq, players[], orbs[], boss, finalDuel }` | `ERR_HOST_DISCONNECTED`, `ERR_SESSION_EXPIRED` |
| `Developer.ExecuteHostCmd` | Local Host Only (`#if DEV`) | `DevCommandDto { cmdType, targetPlayerId, payload }` | `DevResultDto { success, message }` | `ERR_DEV_CMD_UNAUTHORIZED`, `ERR_DEV_INVALID_CARD_ID` |

## 7. Yêu Cầu Phi Chức Năng (Non-Functional Requirements - SLA)
- **Hiệu năng (Performance — Samsung Galaxy A12):**
  - Mục tiêu `60 FPS` (`<= 16.67 ms/frame`) ở cấu hình Chuẩn và `>= 30 FPS` (`<= 33.33 ms/frame`) ở cấu hình Thấp khi có 7 nhân vật cùng giao tranh (hoặc 1 Host + 6 Bot).
  - Network Tick Rate thử nghiệm `20 Hz`, gửi lệnh điều khiển `15–20 Hz` khi có thay đổi, tách biệt khỏi FPS hiển thị.
  - Độ trễ LAN `RTT <= 30 ms` trong điều kiện mạng nội bộ không nhiễu; thời gian vào phòng `<= 5 giây`; dung lượng RAM `< 300 MB`; kích thước APK `< 100 MB`.
- **Bảo mật & Toàn vẹn phiên (Security & Integrity):**
  - Kiến trúc Host-Authoritative 100%: Client chỉ gửi ý định điều khiển (`CharacterCommandDto`, `TriggerK2Rpc`, `CardSelectionRpc`), mọi phép tính sát thương, EXP, rút bài, tiêu hao K2 và hồi sinh đều chạy duy nhất trên Host.
  - Mật khẩu phòng băm bằng `SHA-256` trước khi gửi qua kết nối NGO; tuyệt đối không xuất hiện trong UDP Broadcast, mã QR hay file log.
  - Mã lệnh `DeveloperMode` bị loại bỏ 100% ở bước biên dịch bằng `#if DEVELOPMENT_BUILD || UNITY_EDITOR` cho mọi bản phát hành và chỉ chấp nhận lệnh từ Host.
- **Toàn vẹn dữ liệu, Data-Driven & Khả dụng (Reliability):**
  - 100% thông số cân bằng gameplay lưu trong `GameConfig` / `ScriptableObject`, không hardcode trong mã nguồn.
  - Chơi liên tục `>= 60 phút` không tự ngắt kết nối và không tăng RAM tuyến tính qua 20 trận liên tiếp (`ST-014`).
  - Vượt qua 30 chu kỳ tạo/đóng phòng liên tiếp (`NET-020`, `ST-015`) không rò rỉ cổng UDP, không giữ sự kiện cũ gây xử lý lệnh trùng.
  - Bảo toàn tính xác định (Determinism) của `GameRandom` theo từng luồng để chạy được bài kiểm thử mô phỏng `100.000` lượt rút bài trong Edit Mode với sai số thống kê `<= 0.5%`.
  - Mọi cập nhật vào `theBA/readmeplan.md` hoặc `theBA/readmetree.md` bắt buộc tái xuất `theBA/ba_dashboard.html` bằng `render_ba_dashboard.py` để giữ trạng thái hiển thị đồng bộ 100%.

## 8. Lộ Trình Triển Khai 3 Giai Đoạn (MVP Roadmap)
- **Phase 1 (Core MVP — Graybox LAN PvPvE hoàn chỉnh trên Unity `6000.7.1f1 LTS`, phiên bản `0.0.1` đến `0.3.0`):**
  - Cài đặt Unity `6000.7.1f1 LTS` vào `D:\Unity\Editor\6000.7.1f1` (giữ `6000.6.7f1` dự phòng), khởi tạo project URP tại `D:\du an\appandroi\Game`, thiết lập Git/Git LFS, `.asmdef`, Unity Test Framework và build APK rỗng chạy trên Android.
  - Xây dựng `Core` (`PlayerId`, `MatchId`, `EntityId`, `GameClock`, `GameRandom`, `GameConfig` Data-Driven) và `Session` (phòng 2–7 người, mật khẩu SHA-256, giữ chỗ 30s, vòng đời 7 trạng thái).
  - Cột mốc kiểm chứng LAN 2 điện thoại thật không Internet (15 phút, cả Galaxy A12 làm Host và Client).
  - Triển khai trọn vẹn gameplay Graybox: sân 80×80, camera 90°, 2 joystick (giữ đánh + tap tự ngắm), 4 nhân vật + 19 chỉ số + giáp % tối đa 75%, EXP hữu hạn (`250 + 550×N`, `40 + (L-1)×15`) + thăng cấp, bộ bài 5 phẩm chất + bảo hiểm K2 lặp chu kỳ, chuỗi K2 8 hệ (1 kênh Reliable duy nhất, tiêu hao ngang nhau kể cả chủ đạo, chống trùng lệnh kể cả khi `cd = 0` và sau reconnect), 3 mạng (10 tim / tế đàn 5s / bất tử 2s), Boss 1 lần + Final Duel End-of-Tick (bao quát mọi trường hợp `ALIVE >=3 / =2 / =1 / =0`), Bot AI V0–V10 và **Developer Mode Phase 1** (10 công cụ kiểm thử tối thiểu chỉ Host thực thi).
- **Phase 2 (Expanded Features — Mỹ thuật, QR, Cài đặt & Nội dung, phiên bản `0.4.0` đến `0.6.0`):**
  - Bổ sung tạo/quét mã QR (`ZXing.Net`), cài đặt lưu cục bộ (`settings.json`) và mở rộng công cụ thống kê xác suất 100k trên Developer Console.
  - Tích hợp mỹ thuật 3D Low Poly (KayKit, Ultimate Monsters, Crystals, VFX 8 hệ, Fantasy UI, font Be Vietnam Pro, 10 nhóm âm thanh SFX) theo quy trình kiểm chứng 1 mẫu trước khi làm hàng loạt.
  - Mở rộng nội dung: từ 4 lên 7+ nhân vật, 20–40+ thẻ bị động, 12–24+ thẻ K2 và 3–8+ lõi Legendary.
- **Phase 3 (Optimization, Stress Testing & Release, phiên bản `0.7.0` đến `1.0.0`):**
  - Tối ưu hóa CPU/RAM/GPU/Network chuyên sâu cho Samsung Galaxy A12 (Object Pooling, Texture Atlas, Culling, giới hạn hạt trang trí).
  - Chạy trọn bộ ma trận kiểm thử thiết bị (2 máy, 4 máy, 7 điện thoại thật, Hotspot, Router không WAN) và 15 kịch bản Stress Test (`ST-001` đến `ST-015`), kiểm thử 60 phút liên tục.
  - Đóng gói APK `Release Candidate` (`0.9.0`) và `Release` (`1.0.0`) sạch toàn bộ mã debug.

## 9. Quản Trị Rủi Ro (Risk Register)
| Mã Rủi Ro | Mô tả rủi ro | Mức độ (H/M/L) | Phương án giảm thiểu |
| :--- | :--- | :--- | :--- |
| R01 | Android 17 (API 37) chặn gói UDP LAN hoặc Wi-Fi router bật AP Isolation làm tìm phòng tự động thất bại | H | Kiểm chứng LAN 2 điện thoại thật ngay ở tuần đầu (Cột mốc 6.4); khai báo quyền `ACCESS_LOCAL_NETWORK` kèm màn hình hướng dẫn và cung cấp fallback nhập IP/quét QR dùng chung luồng kết nối. |
| R02 | Samsung Galaxy A12 tụt dưới 30 FPS hoặc tràn RAM khi 7 nhân vật tung chuỗi K2 cùng lúc với Boss | H | Áp dụng Object Pooling cho đạn/EXP/VFX, lưu EXP dạng bảng ID thay vì 1.000 `NetworkObject`, tắt bóng động/hậu kỳ ở cấu hình thấp, tách nhịp Bot AI 5–10 Hz lệch pha và cắt hạt trang trí trước hitbox. |
| R03 | Ổ đĩa C chỉ còn khoảng 11 GB gây lỗi khi cài Unity `6000.7.1f1 LTS` hoặc build Gradle Android | H | Đặt toàn bộ Unity Editor (`D:\Unity\Editor\6000.7.1f1`), UnityCache, Project (`D:\du an\appandroi\Game`) và cấu hình `GRADLE_USER_HOME` sang ổ D (còn ~118 GB). |
| R04 | Mất đồng bộ trạng thái (desync) hoặc kích hoạt kép K2 khi `cd = 0` và khi Client reconnect nhiều lần | M | Giữ 100% nguồn sự thật trên Host, tách K2 thành duy nhất 1 kênh Reliable (`TriggerK2Rpc`) kèm `k2CommandSeq` bảo toàn qua reconnect, gửi Full State Snapshot qua `Reliable` và viết Unit/Integration Test cho `NET-011`, `NET-012`, `K2-014`, `K2-017`. |
| R05 | Xung đột giấy phép asset miễn phí (CC BY / giới hạn phân phối mã nguồn công khai) | M | Tách asset bên thứ ba vào `Assets/ThirdParty/`, không đưa asset cấm phân phối lại lên repo Git công khai, duy trì bảng ghi công tác giả/giấy phép ngay khi nhập từng gói. |
