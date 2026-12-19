# Kế hoạch game Android nhiều người chơi qua LAN

## Bước 1 — Công nghệ đã chọn

- Công cụ phát triển game — **Unity**
- Ngôn ngữ lập trình — **C#**

Unity hiển thị đồ họa 3D Low Poly theo bước 5. Gameplay diễn ra trên mặt phẳng 2D. Ưu tiên tối ưu hiệu năng trên điện thoại cấu hình thấp.

## Mục tiêu dự án

- Nhiều người chơi trên các điện thoại Android kết nối cùng mạng LAN.
- Game chạy mượt trên máy cấu hình thấp, lấy Samsung Galaxy A12 làm thiết bị tham chiếu.

## Bước 2 — Kết nối LAN đã chọn

**Mỗi trận có từ 2 đến 7 người tham chiến, tính cả chủ phòng và Bot.** Chủ phòng vừa chơi vừa làm máy chủ. Nếu chỉ có chủ phòng, có thể thêm 1–6 Bot để chơi thử một mình. Khi chưa có đối thủ, phòng ở trạng thái chờ. Phòng đầy thì từ chối người mới. Người nối lại dùng đúng chỗ đã giữ.

### Tạo và tìm phòng

- Dùng Unity Netcode for GameObjects (NGO) và Unity Transport qua UDP. Các máy kết nối trực tiếp trong LAN, không cần Internet, dịch vụ Relay hay máy chủ thuê ngoài.
- Ưu tiên cùng router Wi-Fi. Khi không có router, máy chủ có thể phát Wi-Fi nếu thiết bị cho phép liên lạc nội bộ. Để đủ phòng, điểm phát của chủ phải hỗ trợ ít nhất 6 máy khách cùng lúc.
- Máy chủ nhận kết nối trên mạng LAN. Máy khách tìm phòng bằng UDP Broadcast, sau đó kết nối trực tiếp đến IP nội bộ và cổng của chủ.
- Nếu không tìm thấy phòng, quét QR chứa IP, cổng, ID phòng và phiên bản game hoặc nhập IP và cổng. Nếu Wi-Fi cô lập thiết bị, cần đổi mạng. Kiểm tra quyền LAN theo phiên bản Android và SDK mục tiêu.

### Đồng bộ và phục hồi

**Quyết định cập nhật: máy khách tự mô phỏng để phản hồi ngay; Host giữ trạng thái chuẩn và hiệu chỉnh sai lệch.** Quyết định này bổ sung và được ưu tiên khi các mô tả đồng bộ phía dưới chỉ nói khách nhận trạng thái để hiển thị.

- Mọi máy cài sẵn bản đồ, dữ liệu nhân vật, thẻ bài, kỹ năng và cùng mã mô phỏng gameplay. Khi vào phòng phải kiểm tra tương thích phiên bản dữ liệu và luật chơi.
- Khách dự đoán chuyển động của nhân vật mình ngay khi nhận input, đồng thời gửi input kèm số thứ tự và tick lên Host. Không đợi phản hồi mạng mới cho nhân vật phản ứng.
- Khách tự mô phỏng đạn, kỹ năng và hiệu ứng từ dữ liệu cùng sự kiện khởi tạo (ID, tick, vị trí, hướng, tham số cần thiết); không cần gửi vị trí mọi đạn trong từng khung hình. Trạng thái mô phỏng trên khách là dự đoán; Host vẫn kiểm tra va chạm và chốt trúng đòn, HP, EXP, chọn bài, hồi chiêu, tiêu hao K2, hồi sinh và thắng thua.
- Host gửi snapshot đối chiếu định kỳ kèm tick và số input cuối đã xử lý. Khách lưu input chưa được xác nhận, sửa trạng thái theo Host rồi mô phỏng lại các input còn lại; phần hiển thị làm mượt hiệu chỉnh khi phù hợp. Các nhân vật ở xa được nội suy từ snapshot; mô phỏng ngoại suy nếu có phải giới hạn thời gian.
- Sự kiện dự đoán có ID để ghép với xác nhận từ Host, tránh sinh đạn, phát hiệu ứng hoặc áp dụng sát thương hai lần. Khi Host từ chối hành động, khách hủy hoặc điều chỉnh phần dự đoán tương ứng. Không tự cấp thẻ, EXP hoặc ghi nhận kết quả trận trước xác nhận.
- Chỉ gửi input, sự kiện và trạng thái cần đối chiếu/thay đổi; không truyền toàn bộ dữ liệu tĩnh hay toàn bộ thế giới mỗi khung hình. Khi vào trận hoặc reconnect, nhận snapshot đầy đủ để khởi tạo lại mô phỏng.
- Đây không phải deterministic lockstep: không yêu cầu mọi máy tính ra kết quả giống tuyệt đối mà không hiệu chỉnh. Cần triển khai lớp dự đoán và đối chiếu trong dự án, không mặc định việc chọn NGO/Unity Transport đã tự cung cấp đủ hành vi này.
- Kiểm thử có độ trễ, mất gói và lệnh bị từ chối: thao tác cục bộ phản hồi ngay, sai lệch được sửa, không nhân đôi đạn/sát thương/tiêu hao K2, reconnect khôi phục đúng trạng thái. Đo tải mô phỏng cả Host và Client trên Galaxy A12.

- Chủ phòng kiểm tra hành động, tính kết quả và giữ trạng thái chuẩn của trận đấu. Dùng Reliable cho sự kiện quan trọng như nhặt đồ, tính điểm và kết thúc trận. Dùng Unreliable cho vị trí, hướng nhìn cập nhật liên tục, bỏ qua dữ liệu cũ và nội suy chuyển động.
- Nếu chơi thời gian thực, thử xử lý mạng 20 lần/giây và gửi chuyển động 15–20 lần/giây khi có thay đổi, độc lập với FPS. Nếu chơi theo lượt, ưu tiên gửi theo hành động.
- Thử cảnh báo sau 3 giây không nhận phản hồi. Khi xác định khách mất kết nối, giữ chỗ 30 giây. Thử nối lại với các khoảng chờ 1, 2, 4 và 8 giây trong thời hạn giữ chỗ.
- Dùng mã riêng của từng người trong phiên để khôi phục nhân vật, điểm, vật phẩm và trạng thái hiện tại. Không dùng ID kết nối tạm thời để nhận diện người quay lại.
- Bản đầu chưa chuyển quyền chủ phòng. Nếu chủ đóng hẳn ứng dụng, kết thúc phòng và thông báo cho khách.

### Kế hoạch kiểm thử

- Bắt đầu với 2 máy, tăng lên 4 và đủ 7 máy. Kiểm tra máy thứ 8 bị từ chối và khách nối lại không chiếm thêm chỗ.
- Thử Galaxy A12 ở cả vai trò chủ và khách. Thử router mất Internet, điểm phát điện thoại, Wi-Fi bật cùng dữ liệu di động và trường hợp tìm phòng tự động thất bại.
- Đặt mục tiêu vào phòng dưới 5 giây, độ trễ khứ hồi (RTT) dưới 30 ms khi mạng tốt và chơi liên tục 60 phút không tự mất kết nối. Ghi nhận cả các đợt tăng độ trễ, mất gói và tụt FPS khi đủ 7 người.
- Thử tắt Wi-Fi máy khách 5 giây rồi bật lại, mô phỏng mất 5% gói tin, đưa ứng dụng chủ xuống nền và tạo rồi đóng phòng 30 lần. Kiểm tra đồng bộ sau khi nối lại.

Các mốc thời gian và hiệu năng trên là mục tiêu thử nghiệm, chưa đo trên máy thật.

## Bước 3 — Khung mã nguồn và quy tắc nâng cấp

**Xây khung dùng chung trước khi viết tính năng riêng. Mọi tính năng phải dùng lại phần khung đã đáp ứng yêu cầu. Mỗi quy tắc chỉ có một nơi định nghĩa và mỗi trạng thái chỉ có một nơi được quyền cập nhật.**

### Các phần cố định và trách nhiệm

| Phần | Trách nhiệm | Khi thêm tính năng |
|---|---|---|
| `Core` | Mã định danh người chơi, mã trận, các kiểu dữ liệu và quy ước thực sự dùng chung | Chỉ đưa vào đây những gì độc lập với thể loại game, giao diện và mạng |
| `Session` | Thành viên, sức chứa, quyền chủ phòng, giữ chỗ, điều kiện bắt đầu và các giai đoạn của trận | Mọi cách vào phòng đều dùng cùng quy tắc xét duyệt |
| `Gameplay` | Luật riêng của từng chế độ, xử lý hành động và tính kết quả | Thêm luật trong chế độ tương ứng, dùng lại vòng đời trận của `Session` |
| `Networking` | Tìm phòng, truyền lệnh, nhận trạng thái và khôi phục kết nối qua NGO và Unity Transport | Dùng chung đường truyền cho các chế độ, chuyển yêu cầu về đúng nơi xử lý luật |
| `Presentation` | Nhận thao tác, hiển thị trạng thái, hoạt ảnh và âm thanh | Gửi yêu cầu và hiển thị kết quả, không tự quyết định điểm hay quyền vào phòng |
| `Bootstrap` | Khởi tạo, kết nối và giải phóng các thành phần khi mở hoặc đóng phiên | Đăng ký thành phần cần dùng tại đây, giữ luật chơi trong phần phụ trách |

Đây là ranh giới trách nhiệm dự kiến. Khi triển khai, chỉ tạo tệp và lớp có công việc cụ thể. Giữ luật phòng và phép tính kết quả trong C# thuần để kiểm thử mà không cần mở cảnh Unity hay kết nối Wi-Fi.

### Luồng xử lý chung

1. Người chơi thao tác trên giao diện. Máy khách gửi yêu cầu qua mạng. Chủ phòng có thể gọi trực tiếp cùng bộ xử lý.
   Máy khách đồng thời chạy mô phỏng dự đoán theo quyết định đồng bộ ở bước 2; trạng thái dự đoán tách khỏi trạng thái chuẩn được Host xác nhận.
2. Trên máy chủ, `Session` kiểm tra người gửi và giai đoạn trận. Với hành động trong trận, `Gameplay` kiểm tra luật và tính kết quả.
3. Phần phụ trách cập nhật trạng thái chuẩn một lần. `Networking` gửi kết quả cho các máy liên quan, rồi `Presentation` cập nhật hiển thị.
4. Máy khách đối chiếu xác nhận/snapshot từ Host với mô phỏng cục bộ, hiệu chỉnh và mô phỏng lại input chưa được xác nhận khi cần; Presentation làm mượt hiển thị và không quyết định kết quả chuẩn.

**Ví dụ áp dụng cho phòng 2–7 người.** Đặt giới hạn 2 và 7 tại một nơi trong `Session`. Nút bắt đầu đọc kết quả kiểm tra của phòng. Máy chủ kiểm tra lại bằng cùng quy tắc khi nhận lệnh. Tìm phòng tự động, quét QR và nhập IP chỉ khác cách lấy địa chỉ. Cả ba dùng chung quy trình vào phòng, kiểm tra chỗ trống và nhận lại chỗ đã giữ khi nối lại.

### Quy tắc bắt buộc trước khi thêm mã

1. **Tìm phần có sẵn.** Kiểm tra chức năng của khung và thư viện đang dùng. Nếu đã đáp ứng yêu cầu, gọi lại trực tiếp.
2. **Ưu tiên cấu hình.** Nếu chỉ khác thông số, dùng chung logic và thay giá trị cấu hình. Tránh sao chép lớp hoặc viết một nhánh riêng cho từng số người.
3. **Mở rộng đúng chỗ.** Nếu thiếu một hành vi dùng chung, bổ sung tại phần phụ trách và kiểm tra các nơi đang dùng. Nếu chỉ một chế độ cần, giữ trong chế độ đó.
4. **Chỉ tách phần mới khi cần.** Nêu rõ trách nhiệm còn thiếu và lý do phần hiện có không phù hợp. Tránh ép các luật khác nhau vào một hàm chỉ vì chúng trông giống nhau.
5. **Giữ đường nâng cấp rõ ràng.** Khi đổi dữ liệu truyền qua mạng, kiểm tra khả năng tương thích. Nếu hai phiên bản không thể chơi chung, báo rõ trước khi vào trận.

### Kiểm tra trước khi hoàn tất một thay đổi

- [ ] Tên lớp, hàm và biến thể hiện mục đích. Mỗi hàm làm một việc rõ ràng. Chú thích giải thích lý do của quyết định khó hiểu.
- [ ] Không có luật bị sao chép, giá trị cố định rải rác, lớp dự phòng chưa dùng, mã cũ bị chú thích hoặc nhật ký gỡ lỗi dư thừa.
- [ ] Khi rời phòng, hủy đăng ký sự kiện, dừng bộ đếm và giải phóng kết nối để lần vào sau không xử lý lệnh trùng.
- [ ] Kiểm thử hành vi mới và các tính năng đang dùng chung phần vừa sửa. Với luật phòng, kiểm tra chủ phòng một mình chưa thêm Bot phải chờ, từng nhóm 2–7 người hoặc Bot đều chơi được, người thứ 8 bị từ chối và nối lại không tăng số chỗ.
- [ ] Nếu đổi trách nhiệm của một phần trong khung, cập nhật bảng trên để người đọc biết cần sửa ở đâu.

## Bước 4 — Ý tưởng gameplay (bản nháp)

**Hướng đang bàn là sinh tồn cạnh tranh PvPvE cho 2–7 người tham chiến, gồm cả Bot nếu có.** Người chơi tranh giành EXP hữu hạn và giao chiến trên cùng bản đồ. Boss xuất hiện một lần để thu hút cả phòng đến cùng một khu vực. Mục tiêu là sống sót cuối cùng.

### Nhặt EXP và thăng cấp

- Hạt kinh nghiệm (EXP) có sẵn trên bản đồ khi bắt đầu trận. Ai nhặt trước nhận EXP của hạt đó. Chỉ sự kiện Boss ở mục 4.7 mới bổ sung hạt trong trận.
- Khi đủ EXP, nhân vật lên cấp và nhận một lượt chọn nâng cấp. Người chơi có thể tích nhiều lượt để chọn lúc an toàn. Trận đấu vẫn tiếp tục và nâng cấp chỉ có hiệu lực sau khi chọn.
- Mục tiêu cân bằng là giữ lợi thế cho người lên cấp sớm nhưng vẫn cho người đi sau cơ hội lật kèo. Các phương án cần thử gồm tăng lượng EXP cần cho cấp sau và tăng phần thưởng khi hạ đối thủ cấp cao.

### 4.1 — Điều khiển và hai ô kỹ năng

| Điều khiển | Chức năng |
|---|---|
| Joystick trái | Di chuyển nhân vật |
| Joystick phải | Ngắm và điều khiển hướng tấn công độc lập với hướng di chuyển |
| K1 | Kỹ năng khởi đầu do người chơi tự quyết định khi chọn nhân vật. Giữ cố định suốt trận, không dung hợp và không tiêu hao |
| K2 | Tích lũy các kỹ năng chủ động được chọn khi lên cấp. Một lần bấm kích hoạt đồng thời toàn bộ chuỗi |

### 4.2 — K2, dung hợp và tương khắc

Chuỗi K2 không giới hạn số kỹ năng. Khi chọn thêm kỹ năng, xét tương thích với hệ chủ đạo của chuỗi.

**Đã chốt: K2 là cơ chế tung chung các kỹ năng độc lập.** Một lần bấm kích hoạt đồng thời các kỹ năng trong chuỗi; mỗi kỹ năng giữ hành vi và hiệu ứng riêng. Ví dụ, cầu lửa và lốc xoáy cùng được tung ra, không dung hợp thành lốc lửa hay một kỹ năng mới. Từ “dung hợp” trong tài liệu chỉ việc đưa kỹ năng vào cùng chuỗi K2. Tương thích và tương khắc quyết định việc giữ hoặc thay chuỗi, không tạo công thức ghép kỹ năng mới.

| Tình huống | Kết quả |
|---|---|
| K2 đang trống | Kỹ năng được chọn mở đầu chuỗi và xác lập hệ chủ đạo |
| Tương thích | Giữ chuỗi hiện tại và thêm kỹ năng mới |
| Tương khắc | **Ưu tiên kỹ năng chọn sau.** Xóa toàn bộ chuỗi cũ. Kỹ năng mới xác lập hệ chủ đạo mới và nhận thêm đúng một kỹ năng ngẫu nhiên tương thích |

Ví dụ, nếu Hỏa và Băng xung khắc, chọn Băng khi đang có chuỗi Hỏa + Phong sẽ thay cả chuỗi bằng Băng + một kỹ năng ngẫu nhiên hợp với Băng. Theo chiều ngược lại, chọn Hỏa khi Băng đang chủ đạo cũng thay cả chuỗi. Thứ tự lựa chọn quyết định hệ được giữ.

#### Tiêu hao và hồi chiêu

| Số kỹ năng khi bấm K2 | Hiệu ứng và tiêu hao | Thời gian hồi cơ sở trước hiệu ứng thẻ ở mục 4.8 |
|---|---|---|
| 0 | Chưa thể sử dụng | Không áp dụng |
| 1 | Thi triển và giữ lại kỹ năng cuối cùng | Gấp đôi thời gian hồi gốc |
| Từ 2 trở lên | Thi triển tất cả cùng lúc, sau đó mất ngẫu nhiên đúng một kỹ năng | Trung bình cộng thời gian hồi gốc của các kỹ năng trong chuỗi |

Ví dụ tính theo chuỗi lúc bấm, hai kỹ năng hồi 4 và 8 giây cùng thi triển sẽ hồi trong 6 giây. Nếu kỹ năng 8 giây còn lại một mình ở lần bấm tiếp theo, lần đó sẽ hồi trong 16 giây.

### 4.3 — Từ màn hình chờ đến trận đấu

Các sơ đồ dưới đây dùng văn bản thuần để mô tả luồng thao tác. Tên nhân vật, thông số và thời gian minh họa có thể thay đổi khi thử game.

```text
Mở game → Màn hình chờ → Menu chính
                          ├─ Cài đặt → Quay về menu
                          └─ Chơi
                              ├─ HOST → Cấu hình → Tạo phòng ────┐
                              └─ JOIN → Tìm phòng → Chọn phòng    │
                                        Nhập mật khẩu nếu có ────┤
                                                                 ↓
                                                            Phòng chờ
                                                                 ↓
                                              Chọn nhân vật → Sẵn sàng
                                                                 ↓
                        Chủ phòng bắt đầu → Tất cả tải bản đồ → Vào trận
                                                                 ↓
                         Về phòng chờ cũ ← Bảng xếp hạng ← Kết thúc trận
```

#### Menu chính và chọn cách chơi

```text
┌──────────────────────────────┐     ┌──────────────────────────────┐
│          [ CHƠI ]            │     │  [ HOST ]       [ JOIN ]     │
│                              │ ──→ │  Tạo phòng      Tìm phòng    │
│        [ CÀI ĐẶT ]           │     │  [ Quay lại ]                │
└──────────────────────────────┘     └──────────────────────────────┘
```

Cài đặt dự kiến gồm tên người chơi, âm lượng, chất lượng hình ảnh, giới hạn FPS, độ nhạy joystick, kích thước nút và rung. Lưu trên máy, không yêu cầu tài khoản.

#### Host — Tạo phòng

```text
┌──────────────────────────────────────────────┐
│ [←]                TẠO PHÒNG                 │
│  Tên phòng         [ Phòng của Lâm        ]  │
│  Sức chứa          [ ◀       7          ▶ ]  │
│  Chế độ            [ Sinh tồn PvPvE     ▼ ]  │
│  Mật khẩu          [ Để trống nếu công khai ]│
│                [ TẠO PHÒNG ]                 │
└──────────────────────────────────────────────┘
```

Chủ phòng chọn sức chứa từ 2 đến 7, bao gồm cả mình. Phòng có thể bắt đầu khi đủ điều kiện tối thiểu dù còn chỗ trống. Nút **Tạo phòng** đưa chủ vào phòng chờ và mở phòng cho các máy khác tìm thấy. Nút **Bắt đầu** nằm trong phòng chờ.

#### Join — Tìm phòng LAN

```text
┌──────────────────────────────────────────────────────────┐
│ [←]                  DANH SÁCH PHÒNG                     │
│ Tên phòng        Chế độ    Số chỗ    Trạng thái          │
│ Phòng của Lâm    PvPvE      3/7      [ Vào ]             │
│ Hội anh em       PvPvE      2/5      [ Vào ] Có mật khẩu │
│ Đấu đôi          PvPvE      2/2      Đã đầy              │
│ Sinh tồn         PvPvE      4/7      Đang chơi           │
│ [ Làm mới ]         [ Nhập IP ]         [ Quét QR ]      │
└──────────────────────────────────────────────────────────┘
```

Danh sách tự cập nhật và loại bỏ phòng đã đóng. Phòng có khóa yêu cầu nhập mật khẩu. Khi trận đã bắt đầu, chỉ cho thành viên nối lại đúng phiên. Cả ba cách tìm phòng đều dùng chung quy trình kiểm tra ở bước 2.

#### Phòng chờ và chọn nhân vật

```text
┌─────────────────────────────────────────────────────────────┐
│ Phòng của Lâm        PvPvE          4/7      [ Cài đặt ]    │
│                                                             │
│  [ Lâm ]        [ Nam ]       [ Hải ]        [ Bot 1 ]      │
│  NV01           NV01          Đang chọn      NV03           │
│  Chủ phòng      Sẵn sàng      Chưa sẵn sàng  Sẵn sàng       │
│                                                             │
│  [ Trống ]      [ Trống ]     [ Trống ]                     │
│                                                             │
│ [ Chọn nhân vật ]    [ Cài đặt Bot ]       [ Bắt đầu ]      │
└─────────────────────────────────────────────────────────────┘

CHỌN NHÂN VẬT
  [ NV01 ] [ NV02 ]       Hình nhân vật đang chọn
  [ NV03 ] [ NV04 ]       Máu, tốc độ, sát thương, tốc đánh
                          K1 và mô tả kỹ năng khởi đầu
  [ Quay lại ]            [ Xác nhận ]
```

- **Cho phép chọn trùng nhân vật**, kể cả khi cả 7 người đều chọn cùng một nhân vật. Dùng tên và dấu hiệu riêng để phân biệt khi vào trận.
- Mỗi ô hiển thị tên, nhân vật, trạng thái chuẩn bị và ký hiệu chủ phòng hoặc Bot. Khách có nút **Sẵn sàng**. Chủ phòng quản lý cấu hình, Bot, thành viên và bắt đầu trận.
- Luồng dự kiến là mọi người chọn xong nhân vật, khách xác nhận sẵn sàng, chủ phòng bấm bắt đầu. Đếm ngược 3 giây rồi tải bản đồ. Host chờ các máy báo tải xong trước khi cho phép di chuyển, đánh quái hoặc nhặt EXP.
- Sau trận, hiển thị hạng, tên, cấp độ, số đối thủ đã hạ và ai kết liễu Boss nếu có. Giữ kết nối, trở về phòng chờ và cho phép chọn lại nhân vật.

### 4.4 — Tử vong, hồi sinh và quyết chiến

**Mỗi người có tối đa 3 mạng trong một trận** gồm mạng khởi đầu, một lần hồi bằng tim và một lần hồi bằng tế đàn. Hai cách hồi sinh độc lập, có thể dùng theo bất kỳ thứ tự nào. Quyết chiến có thể khóa cả những lượt chưa dùng.

```text
Nhân vật bị hạ
  ├─ Đã quyết chiến hoặc hết cả hai cách hồi sinh → Bị loại → Xem trận
  └─ Còn cách hồi sinh → Biến thành ma
                          ├─ Nhặt đủ tim ─────→ Đánh dấu đã dùng tim
                          └─ Tìm và dùng tế đàn → Đánh dấu đã dùng tế đàn
                                      ↓
                         Hồi sinh ở cấp 1, giữ nhân vật và K1
                                      ↓
                         Nếu lại bị hạ, chỉ dùng cách còn lại
```

Ma di chuyển để tìm tim hoặc tế đàn xuất hiện ngẫu nhiên trên bản đồ. Dự kiến ma đi xuyên quái, không nhận sát thương, không tấn công, không nhặt EXP và không dùng K1/K2.

```text
LINH HỒN                         TẾ ĐÀN HỒI SINH
Tim đã nhặt   [#######---] 7/10   Kích hoạt   [######----] 60%
Còn thiếu 3 tim                  Đứng trong vùng tế đàn
```

Khi hồi sinh, nhân vật trở về cấp 1 với máu cơ bản đầy và EXP bằng 0. Giữ nhân vật, đòn đánh thường, K1 và lịch sử các lần hồi sinh. Mặc định xóa chuỗi K2, toàn bộ bị động và lượt chọn chưa dùng. Chỉ lõi ghi rõ ngoại lệ mới thay đổi được quy tắc này (mục 4.8). Người hồi sinh muộn phải tranh lượng EXP còn lại và có thể ở cấp thấp đến hết trận. Đối thủ phải cân nhắc việc tiêu hao một kỹ năng trong chuỗi K2 để hạ người vừa trở lại.

#### Final Duel — Khi chỉ còn hai người sống

Đếm người thật và Bot còn sống, loại trừ Boss và linh hồn. **Ngay khi chỉ còn hai người sống, mỗi người thấy biểu tượng chỉ hướng về đối thủ còn lại.** Dừng sinh tim và tế đàn. Giữ nguyên toàn bộ diện tích bản đồ, không có vòng bo. Việc chỉ hướng không phụ thuộc Boss đã xuất hiện hay đã bị hạ.

```text
2 người thật + 5 Bot → 2 người thật + 2 Bot → 1 người thật + 1 Bot
                                                      ↓
                                                 FINAL DUEL
                                       Hai bên thấy hướng của nhau
                                        Ngừng sinh tim và tế đàn
                                                      ↓
                                             Còn 1 người sống
                                                      ↓
                                        Xếp hạng → Về phòng chờ
```

Hai người cuối vẫn được nhặt EXP, lên cấp và dùng K1/K2. Cách hiển thị chỉ hướng ở mục 4.6. Việc xóa tim và tế đàn có sẵn, khóa các lượt hồi sinh chưa dùng và chuyển linh hồn sang xem trận vẫn đang cân nhắc.

### 4.5 — Bot AI và chơi thử một mình

Chủ phòng có thể tự chơi với Bot trên một điện thoại hoặc thêm Bot khi nhóm thiếu người. Bot là đối thủ có thể thắng trận. Boss là sự kiện và không chiếm chỗ trong phòng.

#### Cấu hình Bot trong phòng chờ

```text
┌───────────────────────────────────────────┐
│              CÀI ĐẶT BOT                  │
│  Sức chứa phòng       [ ◀       7    ▶ ]  │
│  Người thật hiện có                 3     │
│  Số Bot               [ ◀       4    ▶ ]  │
│  Độ khó               [ Trung bình   ▼ ]  │
│  Tự lấp chỗ trống     [ Bật / Tắt      ]  │
│              [ XÁC NHẬN ]                 │
└───────────────────────────────────────────┘
```

- **Thủ công** — Chủ phòng thêm hoặc bớt Bot, tối đa bằng sức chứa trừ số người thật. Có thể để trống chỗ.
- **Tự động** — Khi chủ phòng bắt đầu, tính lại số chỗ còn trống và thêm vừa đủ Bot. Không tính một Bot hai lần nếu đã có Bot trong phòng.

| Người thật, kể cả chủ | Bot | Tổng tham chiến | Mục đích |
|---:|---:|---:|---|
| 1 | 6 | 7 | Thử phòng đầy trên một máy |
| 2 | 5 | 7 | Hai bạn cùng chơi với Bot |
| 3 | 2 | 5 | Thêm Bot thủ công |
| 4 | 0 | 4 | Chỉ người thật |
| 5 | 2 | 7 | Tự lấp chỗ trống |
| 7 | 0 | 7 | Phòng đã đủ người |

#### Hành vi của Bot

Bot đi khám phá, tranh EXP, chọn nâng cấp, săn Boss khi xuất hiện và giao chiến với cả người thật lẫn Bot khác. Áp dụng chung luật K1, dung hợp và tiêu hao K2, biến thành ma, tìm tim hoặc tế đàn và quyết chiến. Khi một cách hồi sinh đã dùng, Bot chỉ tìm cách còn lại.

```text
Bot quan sát môi trường
  ├─ Đã bị loại → Ngừng điều khiển
  ├─ Là linh hồn → Tìm tim hoặc tế đàn còn dùng được
  └─ Còn sống
      ├─ Máu thấp, bị đe dọa → Né và rút lui
      ├─ Có đối thủ gần → So sức mạnh
      │                   ├─ Có lợi → Ngắm, đánh hoặc dùng K1/K2
      │                   └─ Bất lợi → Giữ khoảng cách
      ├─ Có EXP gần → Di chuyển tới nhặt
      ├─ Boss xuất hiện → Cân nhắc tới tranh Boss
      └─ Chưa có mục tiêu → Đi khám phá
```

Các kiểu hành vi để thử gồm **Thợ săn** ưu tiên giao tranh, **Tham lam** tranh EXP, **Sinh tồn** tránh rủi ro, **Cơ hội** nhắm đối thủ yếu máu, **Tích trữ** dành chuỗi K2 cho thời điểm quyết định và **Ngẫu nhiên** thay đổi ưu tiên.

#### Tái sử dụng khung ở bước 3

```text
  Người thật                  Bot trên Host
  Joystick và nút             Quan sát và ra quyết định
         └─────────────┬─────────────┘
                       ↓
             Lệnh điều khiển chung
                       ↓
             Session → Gameplay
             ├─ Di chuyển và chiến đấu
             ├─ Nhặt EXP và lên cấp
             ├─ K1, K2 và hồi chiêu
             └─ Tử vong và hồi sinh
                       ↓
             Host đồng bộ kết quả
```

Bot chỉ thay nguồn phát lệnh. Dùng lại bộ xử lý của nhân vật thật. Host chạy AI, thử cho mỗi Bot ra quyết định 5–10 lần/giây và xử lý chuyển động theo nhịp mô phỏng chung. Đo hiệu năng với 6 Bot trên Galaxy A12 trước khi chốt tần suất.

Khi khách mất kết nối, có thể thử cho Bot tạm điều khiển chính nhân vật đó trong thời gian giữ chỗ ở bước 2. Khi khách nối lại, Host ngừng AI và trả quyền điều khiển với trạng thái hiện tại. Không tạo thêm nhân vật, thêm mạng hoặc chiếm thêm chỗ.

#### Công cụ kiểm thử dự kiến cho bản phát triển

```text
KIỂM THỬ TRÊN MỘT MÁY
  Bot       [Thêm] [Bớt] [Đứng yên] [Bất tử] [Chỉ chạy] [Chỉ đánh]
  Nhân vật  [Tăng cấp] [Chọn kỹ năng K2] [Tạo EXP]
  Trận đấu  [Tạo tim] [Tạo tế đàn] [Tua nhanh]
  Theo dõi  [FPS] [RAM] [Ping khi có máy khách]
```

- [ ] Một chủ phòng và 6 Bot có thể chơi hết trận trên một máy. Bot có thể tấn công nhau và giành chiến thắng.
- [ ] Thử cả hai thứ tự hồi sinh. Mỗi phương thức chỉ dùng một lần, kể cả sau khi nối lại.
- [ ] Khi chỉ còn một người thật và một Bot sống, dừng sinh tim và tế đàn. Thử thêm trường hợp hai Bot là hai đối thủ cuối.
- [ ] Thử tự lấp chỗ khi có khách vào hoặc rời trước lúc bắt đầu. Tổng số tham chiến không vượt sức chứa.
- [ ] Dùng nhiều điện thoại thật để kiểm tra tìm phòng, mật khẩu, độ trễ và nối lại. Chạy Bot trên một máy chỉ kiểm tra được gameplay và tải xử lý cục bộ.

### 4.6 — Bản đồ chung và góc nhìn

**Cả phòng chơi trên một bản đồ chung với mô hình 3D và mặt phẳng di chuyển 2D.** Từ 2 đến 7 người tham chiến đều dùng cùng mặt bằng và vị trí tường. Mỗi điện thoại có camera riêng nhìn thẳng từ trên xuống 90° theo phép chiếu trực giao. Nhân vật của mình ở giữa khung hình khi di chuyển. Không có bản đồ nhỏ (minimap).

- Nền đơn giản, tường chặn di chuyển và hạt EXP để tranh giành. Không thêm bụi ẩn nấp, vùng làm chậm hay địa hình gây sát thương. Tim, tế đàn và Boss thuộc các sự kiện trong trận.
- Tường không che tầm nhìn. Mọi nhân vật và hạt EXP nằm trong khung hình đều hiện rõ, kể cả phía bên kia tường.
- Dùng một bản đồ liền mạch, không chia thành các vùng tải riêng (chunk). Các máy dùng cùng địa hình, Host quản lý trạng thái chung của trận.

#### Cùng một bản đồ, hai vùng quan sát

Sơ đồ toàn cảnh này chỉ dùng để giải thích thiết kế. Trên điện thoại, mỗi người chỉ thấy phần bản đồ trong khung camera của mình. Dấu * là hạt EXP, dấu # là tường.

```text
┌─────────────────────────────────────────────────────────────┐
│      *           #######        *                  *        │
│  ┌─ Camera P1 ────────┐              #                      │
│  │   *        #  *    │     *        #            P4        │
│  │         P1 #  P3   │           ######                    │
│  │   ####     #       │    *             *                  │
│  └────────────────────┘          ┌─ Camera P2 ────────┐     │
│         *           P5           │    *       ####    │     │
│   P6       #####                 │         P2         │     │
│                    *        #    │  *             *   │     │
│         *                   #    └────────────────────┘     │
│                  P7         #                      *        │
└─────────────────────────────────────────────────────────────┘
```

P1 nhìn thấy P3 bên kia tường nhưng phải đi vòng để tiếp cận. P2 ở ngoài khung hình của P1. Hai khung có thể chồng lên nhau khi hai người đến gần.

#### Chỉ hướng trên màn hình

Dùng chung cách chỉ hướng cho hai tình huống. Khi Boss xuất hiện, mỗi máy chỉ hướng từ nhân vật của mình tới Boss. Khi còn hai người sống, mỗi bên có chỉ hướng tới đối thủ. Biểu tượng nằm ở mép màn hình và cập nhật theo vị trí hai bên. Khi mục tiêu vào khung hình, có thể đánh dấu ngay trên mục tiêu để tránh che nút điều khiển.

```text
       BOSS Ở NGOÀI KHUNG HÌNH              FINAL DUEL
┌──────────────────────────────┐  ┌──────────────────────────────┐
│ HP          EXP       Cấp 7  │  │ HP        Còn 2       Cấp 9  │
│                     Boss ↗   │  │  ↖ Đối thủ                   │
│    *       #####             │  │                #        *    │
│              P1              │  │              P1              │
│       *              (K2)    │  │   ####             (K2)      │
│  (Đi)          (K1)  (Ngắm)  │  │  (Đi)          (K1)  (Ngắm)  │
└──────────────────────────────┘  └──────────────────────────────┘

Hai màn hình cùng thời điểm trong Final Duel
  Máy P1 ở phía đông nam → thấy hướng ↖ về P2
  Máy P2 ở phía tây bắc  → thấy hướng ↘ về P1
```

### 4.7 — EXP hữu hạn và sự kiện Boss

#### Nguồn EXP dùng chung

Host tính trần EXP trên mặt đất một lần khi bắt đầu trận. Gọi N là số người thật và Bot lúc vào trận. Giữ nguyên trần này khi có người chết, hồi sinh hoặc rời trận.

```text
Trần EXP trên bản đồ = EXP nền + N × EXP bổ sung mỗi người
EXP cần bổ sung      = Trần EXP − Tổng giá trị các hạt chưa nhặt
```

Đây là giới hạn EXP đang nằm trên bản đồ tại một thời điểm. Người chơi có thể thu được nhiều hơn con số này trong cả ván nhờ lần bổ sung duy nhất khi Boss xuất hiện. Kỹ năng bị động nhận ngẫu nhiên trong trận giúp tối ưu việc thu thập, chẳng hạn tăng tầm hút hoặc lượng EXP nhận được từ một hạt. Các hiệu ứng cụ thể còn cần thử.

Ví dụ với EXP nền 500 và 100 EXP bổ sung mỗi người. Đây là số minh họa để thử cân bằng.

| Người thật + Bot lúc bắt đầu | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---:|---:|---:|---:|---:|---:|
| Trần EXP | 700 | 800 | 900 | 1.000 | 1.100 | 1.200 |

```text
Ví dụ một trận có 7 người                 EXP trên mặt đất
Khởi tạo bản đồ     [####################]  1.200
Đã nhặt 600         [##########..........]    600
Trước khi có Boss   [##..................]    120
Boss xuất hiện      Giữ 120 + bổ sung 1.080
Sau khi bổ sung     [####################]  1.200
Cạn lần cuối        [....................]      0
```

Hạt đã nhặt không tự mọc lại theo thời gian. Khi Boss xuất hiện, giữ nguyên vị trí và giá trị của mọi hạt còn lại. Chỉ thêm phần thiếu, kể cả khi phần thiếu bằng 0. Sau đó không bổ sung lần nữa. Hồi sinh không cấp bù EXP, kể cả khi bản đồ đã cạn.

#### Boss là điểm hẹn giao tranh

Boss xuất hiện **một lần mỗi trận** tại thời điểm và vị trí ngẫu nhiên có thể tiếp cận. Biểu tượng Boss hiện trên từng máy để cả phòng tìm đến cùng một nơi dù không có minimap. Người chơi có thể tranh đòn kết liễu, phục kích đối thủ hoặc đi nhặt EXP vừa được bổ sung.

```text
   Đầu trận                 Boss xuất hiện             Còn hai người
   P1  *   *  P2            P1 ↘      ↙ P2             P1 ↘
       ###                      [BOSS]                       ###
   *    *    P3             P4 ↗      ↖ P3                       ↖ P3
   P4    *    *             Cả phòng có chỉ hướng      Hai bên tìm nhau
```

```text
Khởi tạo lượng EXP hữu hạn → Người chơi tranh tài nguyên
                                    ↓
                          Boss xuất hiện một lần
                          ├─ Hiện icon Boss trên mọi máy
                          └─ Bổ sung EXP tới trần ban đầu
                                    ↓
                           Khi Boss bị tiêu diệt
                          ├─ Người kết liễu lên ngay 1 cấp
                          ├─ Gỡ icon Boss trên mọi máy
                          └─ Không sinh lại Boss hoặc EXP

Độc lập với sự kiện Boss
  Còn 2 người sống → Hiện hướng của nhau ngay → Còn 1 người → Kết thúc
```

Phần thưởng một cấp được cấp trực tiếp cho người kết liễu Boss và cho một lượt chọn nâng cấp theo luật thăng cấp chung. Hạ Boss không tự kết thúc ván. Nếu Boss vẫn còn khi vào Final Duel, chỉ hướng đối thủ vẫn phải xuất hiện.

#### Kiểm tra khi triển khai

- [ ] Hai máy thấy cùng vị trí tường và hạt EXP. Khi hai người cùng nhặt một hạt, Host chỉ trao EXP một lần.
- [ ] Kiểm tra phần bổ sung khi bản đồ còn đầy, còn một phần và đã cạn. Nối lại phòng không kích hoạt lại sự kiện.
- [ ] Khi Boss bị hạ, chỉ người kết liễu lên một cấp. Không có đợt bổ sung EXP thứ hai.
- [ ] Khi còn hai người, hai hướng chỉ đúng về nhau dù Boss còn sống hay đã bị hạ. Diện tích bản đồ giữ nguyên.

### 4.8 — Bộ bài kỹ năng và nâng cấp

**Danh sách thẻ được lưu riêng tại [bộthẻ.md](bộthẻ.md):** 24 thẻ bị động, 16 kỹ năng K2 và 4 lõi Legendary, có phẩm chất và hiệu ứng từng lá. Đây là bản đề xuất để duyệt và thử cân bằng; các thông số chưa phải luật chính thức. K2 tung chung các kỹ năng độc lập, không ghép thành kỹ năng mới.

Mỗi lần lên cấp nhận một lượt chọn bài. Người chơi có thể để dành lượt và chọn sau, trận đấu vẫn tiếp diễn. **Không đặt trần cấp độ cố định.** Lượng EXP hữu hạn giới hạn cơ hội lên cấp. Chia tổng EXP cho số người chỉ giúp ước tính mức trung bình vì mỗi người nhặt được lượng khác nhau. Mốc 10 lượt dưới đây minh họa luật bảo hiểm.

```text
                         BỘ BÀI
                  ┌─────────┴─────────┐
              Chủ động             Bị động
                  │                   │
              Chuỗi K2          Chỉ số và hiệu ứng
                  │                   │
         Dung hợp hoặc thay      Tự áp dụng khi chọn
         chuỗi theo mục 4.2      Cộng dồn trong trận

K1 đi cùng nhân vật từ đầu trận, nằm ngoài bộ bài.
```

#### Một lượt chọn bài

Mặc định rút ngẫu nhiên 3 lá, chọn 1. Có thể gặp cả 3 lá cùng loại. Với lá chủ động, giao diện cho biết sẽ dung hợp hay thay cả chuỗi K2 trước khi người chơi xác nhận.

```text
┌────────────────────────────────────────────────────────┐
│                 LÊN CẤP  5 → 6                         │
│                                                        │
│   [ CHỦ ĐỘNG ]       [ BỊ ĐỘNG ]      [ BỊ ĐỘNG ]      │
│     Cầu lửa            Sức mạnh         May mắn        │
│     Hồi 6 giây         +10% sát thương  Tăng cơ hội    │
│     Dung hợp K2                         gặp Legendary  │
│     [ Chọn ]           [ Chọn ]         [ Chọn ]       │
│                                                        │
│   Còn 2 lượt nâng cấp                     [ Để sau ]   │
└────────────────────────────────────────────────────────┘
```

#### Phẩm chất và đầu tư vào lượt sau

Thẻ có độ hiếm. Bảng này là phân bố thử nghiệm **trên từng lá** trước các hiệu ứng tăng may mắn. Tỷ lệ Legendary là tỷ lệ của cả nhóm, không phải xác suất riêng của từng lõi.

| Phẩm chất | Màu | Tỷ lệ thử | Vai trò gợi ý |
|---|---|---:|---|
| Common | Trắng | 45% | Tăng chỉ số cơ bản |
| Uncommon | Xanh lá | 30% | Chỉ số cao hơn hoặc hiệu ứng phụ |
| Rare | Xanh dương | 15% | Hỗ trợ một lối chơi cụ thể |
| Epic | Tím | 8% | Tạo tổ hợp mạnh |
| Legendary | Vàng | 2% | Có thể thay đổi một quy tắc thông thường |

Chọn thẻ đầu tư đồng nghĩa với bỏ qua một lựa chọn có lợi ngay để tăng cơ hội nhận bài tốt ở các lượt sau. Ví dụ, mỗi lá **May mắn** cộng 25% của tỷ lệ Legendary gốc. Với mức gốc 2%, mỗi lá cộng 0,5 điểm phần trăm.

```text
Số lá May mắn đã chọn       0       1       2       3       4       5
Tỷ lệ Legendary mỗi lá     2,0%    2,5%    3,0%    3,5%    4,0%    4,5%
```

Ý tưởng thẻ khác để thử gồm **Học giả** tăng EXP, **Tiên tri** tăng cơ hội gặp Epic và Legendary, **Con bạc** cho đổi một bộ 3 lá, **Nhà sưu tầm** tăng cơ hội gặp K2 và **Thiên mệnh** bảo đảm bài phẩm chất cao trong một số lượt sau. Chưa chốt chỉ số của từng lá.

#### Bảo hiểm K2 theo từng người chơi

Nếu cả 6 lượt đầu đều không xuất hiện lá chủ động K2, **mỗi lượt trong 4 lượt kế tiếp đều có ít nhất 1 lá K2**. Vị trí được bảo hiểm là ngẫu nhiên, hai vị trí còn lại vẫn rút ngẫu nhiên và có thể ra thêm K2. Bảo hiểm chỉ tác động tới loại thẻ, không ấn định phẩm chất.

```text
Lượt 01    [ Bị động ]  [ Bị động ]  [ Bị động ]
Lượt 02    [ Bị động ]  [ Bị động ]  [ Bị động ]
Lượt 03    [ Bị động ]  [ Bị động ]  [ Bị động ]
Lượt 04    [ Bị động ]  [ Bị động ]  [ Bị động ]
Lượt 05    [ Bị động ]  [ Bị động ]  [ Bị động ]
Lượt 06    [ Bị động ]  [ Bị động ]  [ Bị động ]
              ↓ Kích hoạt đủ 4 lượt bảo hiểm
Lượt 07    [   K2    ]  [Ngẫu nhiên] [Ngẫu nhiên]
Lượt 08    [Ngẫu nhiên] [   K2    ]  [Ngẫu nhiên]
Lượt 09    [Ngẫu nhiên] [Ngẫu nhiên] [   K2    ]
Lượt 10    [   K2    ]  [Ngẫu nhiên] [Ngẫu nhiên]
```

Xét những lá đã xuất hiện, kể cả khi người chơi bỏ qua. Nếu đã gặp K2 trong 6 lượt đầu thì không kích hoạt đợt bảo hiểm này. Khi đã kích hoạt, chọn K2 ở lượt 7 vẫn giữ bảo hiểm ở các lượt 8–10.

#### Cộng dồn và hồi chiêu K2

Không giới hạn số lần cộng dồn bị động. Ví dụ, 5 lá cộng 10% sát thương gốc mỗi lá cho tổng cộng 50%. Các chỉ số xác suất cần có quy tắc tính riêng khi tổng trọng số thay đổi.

Cho phép giảm hồi chiêu K2 vượt 100%. Với chuỗi còn ít nhất 2 kỹ năng, lấy thời gian hồi trung bình ở mục 4.2 nhân với (1 − tỷ lệ giảm hồi). Nếu kết quả bằng hoặc dưới 0, lần bấm tiếp theo có thể thi triển ngay. Mỗi lần bấm vẫn mất ngẫu nhiên một kỹ năng. K2 không tự thi triển liên tục.

Khi chỉ còn 1 kỹ năng, giữ kỹ năng đó và áp dụng hình phạt. Công thức tạm tính dưới đây dùng tỷ lệ giảm hồi tích lũy, ví dụ 120% được viết là 1,2.

```text
Chuỗi từ 2 kỹ năng    Hồi thực tế = max(0, hồi trung bình × (1 − tỷ lệ giảm))
Kỹ năng cuối cùng     Dưới 100%   → hồi gốc × 2
                      Từ 100%     → hồi gốc × 2 × |tỷ lệ giảm|

Ví dụ giảm hồi 120%, kỹ năng Băng có hồi gốc 10 giây
Ban đầu     [Hỏa] [Lôi] [Phong] [Băng]
Lần bấm 1   Tung 4 chiêu → mất Lôi   → còn 3, hồi 0 giây
Lần bấm 2   Tung 3 chiêu → mất Hỏa   → còn 2, hồi 0 giây
Lần bấm 3   Tung 2 chiêu → mất Phong → còn 1, hồi 0 giây
Lần bấm 4   Tung Băng    → giữ Băng  → hồi 10 × 2 × 1,2 = 24 giây
```

#### Tử vong và lõi phá luật

Mặc định mất mọi thẻ chủ động và bị động khi chết, kể cả thẻ tăng tỷ lệ rút bài. Chỉ lõi có mô tả bảo lưu rõ ràng mới được giữ hoặc bảo vệ các thẻ khác. Phẩm chất Legendary tự nó không cho phép giữ thẻ. Hồi sinh vẫn tiêu tốn một trong hai lượt ở mục 4.4.

```text
┌──────────────────────────────────────────────┐
│         LEGENDARY · NGƯỜI HỒI QUY            │
│  Giữ toàn bộ bị động khi hồi sinh.           │
│  Trở về cấp 1, mất K2, tiếp tục cộng dồn.    │
└──────────────────────────────────────────────┘

                         Trước khi chết    Hồi thường    Có Người hồi quy
Cấp độ                         10               1                1
Sát thương cộng thêm          +80%              0%             +80%
Tốc chạy cộng thêm            +30%              0%             +30%
Máu tối đa cộng thêm          +60%              0%             +60%
Giảm hồi chiêu                +50%              0%             +50%
Số kỹ năng trong K2             4               0                0
```

**Kẻ chuyển sinh** là ý tưởng lõi khác, cấp ngay một lượng lớn chỉ số khi hồi sinh, kể cả khi bản đồ hết EXP. Các ý tưởng chưa chốt khác gồm giữ lại một phần K2, tăng số lá được xem, cho chọn thêm một lá hoặc có cơ hội không tiêu hao K2.

#### Dữ liệu dùng chung cho một lá bài

```text
Thẻ bài
├── Nhận diện       ID, tên, mô tả, hình ảnh
├── Rút bài         Loại thẻ, phẩm chất, trọng số xuất hiện
├── Hiệu ứng        Điều kiện kích hoạt, thuộc tính, giá trị
├── Chủ động K2     Hệ nguyên tố, hồi gốc, cách thi triển
└── Quy tắc         Cộng dồn, tiêu hao, ngoại lệ khi chết
```

### 4.9 — Nhân vật và đòn đánh thường

**Chọn phương án C. Mỗi nhân vật có bộ chỉ số gốc, đòn đánh thường và K1 riêng. Đòn đánh thường gắn cố định với nhân vật suốt trận. Không có hệ thống trang bị, nhặt hay đổi vũ khí.** Thẻ bài có thể cường hóa cách đánh của nhân vật. Khi hồi sinh, nhân vật vẫn sử dụng đòn đánh và K1 ban đầu.

```text
                      CHỌN NHÂN VẬT
             ┌──────────────┼──────────────┐
        Chỉ số gốc     Đánh thường       K1 riêng
             └──────────────┼──────────────┘
                       Vào trận
                   ┌────────┴────────┐
             Thẻ bị động         Chuỗi K2
             Tăng chỉ số         Tung cùng lúc
             và hiệu ứng         theo mục 4.2
```

#### Khung 19 chỉ số chung

| Nhóm | Số lượng | Chỉ số |
|---|---:|---|
| Sinh tồn | 4 | Máu, giáp, hồi máu, hút máu |
| Tấn công | 4 | Sát thương, tốc đánh, tỷ lệ chí mạng, sát thương chí mạng |
| Di chuyển | 1 | Tốc độ chạy |
| Đạn | 4 | Tốc độ đạn, số lượng đạn, tầm bắn, xuyên mục tiêu |
| Kỹ năng | 3 | Sát thương kỹ năng, giảm hồi chiêu, phạm vi |
| Tài nguyên | 2 | Tăng EXP, bán kính hút EXP |
| May mắn | 1 | Tỷ lệ xuất hiện thẻ hiếm |

#### Ví dụ để thử sự khác biệt giữa các nhân vật

Tên, chỉ số và chiêu thức dưới đây chỉ minh họa cách dùng khung chung. Danh sách nhân vật chính thức còn để mở.

| Nhân vật | Máu | Giáp | Sát thương | Tốc đánh | Tốc chạy | Chí mạng | Đánh thường | K1 |
|---|---:|---:|---:|---:|---:|---:|---|---|
| Kiếm sĩ | 150 | 10 | 20 | 1,2 | 5 | 5% | Chém hình vòng cung | Khiên chắn |
| Xạ thủ | 100 | 3 | 12 | 1,8 | 5,5 | 10% | Bắn tên theo hướng ngắm | Lướt |
| Pháp sư | 80 | 2 | 25 | 0,8 | 4,5 | 5% | Phóng cầu nổ diện rộng | Dịch chuyển |
| Sát thủ | 90 | 4 | 15 | 2,0 | 6,5 | 15% | Chém nhanh bằng song đao | Tàng hình |

Cùng một nhân vật có thể phát triển theo nhiều hướng tùy lượt rút bài.

```text
Kiếm sĩ                         Xạ thủ
├── Hút máu                     ├── Bắn nhiều đạn
├── Tốc đánh                    ├── Xuyên mục tiêu
├── Chí mạng                    ├── Hút máu
├── Chống chịu                  ├── Tốc chạy
└── Tích lũy phép thuật K2      └── Tích lũy chuỗi K2
```

Để dùng chung bộ bài, có thể thử quy đổi hiệu ứng theo kiểu đánh. Ví dụ thẻ +1 đạn cho xạ thủ thêm một viên và cho kiếm sĩ thêm một đường chém. Tăng tầm bắn có thể tăng bán kính chém. Cần kiểm tra tính hữu dụng và sức mạnh của từng phép quy đổi trước khi chốt.

#### Tái sử dụng khung nhân vật

```text
         Dữ liệu gốc       Đòn đánh thường          K1
        CharacterData        BasicAttack         K1Skill
               └─────────────────┼──────────────────┘
                          Nhân vật chung
                                 ↑
                       Lệnh điều khiển chung
                       ┌─────────┴─────────┐
                   Người thật            Bot AI
```

Khi thêm nhân vật, ưu tiên cấu hình dữ liệu và tái sử dụng hành vi sẵn có. Chỉ bổ sung xử lý riêng cho đòn đánh hoặc K1 nếu khung chưa đáp ứng. Di chuyển, sát thương, thẻ bài, K2, mạng LAN và hồi sinh vẫn dùng chung theo bước 3.

#### Kiểm tra khi triển khai 4.8–4.9

- [ ] Sáu lượt không gặp K2 kích hoạt đủ bốn lượt bảo hiểm. Bỏ qua một lá K2 đã hiện không được tính là thiếu K2.
- [ ] Thử giảm hồi 0%, 100%, 120% và chuỗi giảm từ 2 kỹ năng còn 1. Mỗi lần bấm chỉ tính một lần sử dụng.
- [ ] So sánh hồi sinh thường với Người hồi quy. Kiểm tra cả thẻ tăng may mắn và số lần hồi sinh còn lại.
- [ ] Hai người chọn trùng nhân vật nhưng nâng cấp khác nhau có chỉ số và chuỗi K2 độc lập. Cả hai giữ đúng đòn đánh thường và K1 sau khi hồi sinh.

## Bước 5 — Chủ đề đồ họa và kho asset

### 5.1 — Đấu trường tinh thạch nguyên tố (Fantasy Elemental Arena)

**Chốt phương án D.** Đồ họa 3D Low Poly cách điệu, nhân vật fantasy tỉ lệ chibi, bản đồ tối giản và phép thuật nổi bật. Người chơi di chuyển, ngắm và giao chiến trên một mặt phẳng 2D. Camera trực giao nhìn thẳng từ trên xuống 90°, theo nhân vật, không có minimap hay vòng bo.

Các chiến binh tranh giành những mảnh tinh thạch còn sót lại trong đấu trường cổ. Mỗi lần lên cấp, họ chọn năng lực mới hoặc cường hóa sức mạnh sẵn có. Boss thức tỉnh một lần trong trận, giải phóng đợt tinh thạch cuối cùng và thu hút cả phòng đến giao tranh.

| Tham khảo | Tỷ trọng cảm hứng | Đặc điểm cần giữ |
|---|---:|---|
| Arrow.io | 40% | Sân thoáng, tường rõ cạnh, nhìn ra ngay hướng bắn và đường né |
| Magica.io | 30% | Nhân vật fantasy nhỏ gọn, phép thuật phân biệt được từ xa |
| Thiết kế riêng | 30% | Chuỗi K2 tiêu hao, lõi Legendary, linh hồn, tế đàn và Boss tinh thạch |

Tỷ lệ trên diễn tả hướng mỹ thuật. Tạo hình riêng cho nhân vật, biểu tượng và giao diện của dự án.

```text
ĐẤU TRƯỜNG TINH THẠCH
├── Nền và tường        Khối đơn giản, ít chi tiết, màu dịu
├── Nhân vật            Đầu lớn, dáng rõ, nhận ra hướng ngắm
├── Tinh thể EXP        Hạt sáng nhỏ → thăng cấp → chọn thẻ
├── K1                  Năng lực bẩm sinh, biểu tượng cố định
├── K2                  Lõi chủ đạo và các nguyên tố bao quanh
├── Legendary           Lõi cổ đại có hình minh họa riêng
├── Linh hồn            Trắng xanh, tìm tim và tế đàn
└── Boss                Thức tỉnh → bổ sung EXP → tập hợp người chơi
```

### 5.2 — Nhân vật, Boss và hoạt ảnh

Nhân vật có đầu lớn, thân ngắn, tay và vũ khí đủ nổi bật để đọc hướng đánh từ trên cao. Mỗi nhân vật có một hình dáng và màu chủ đạo riêng. Vũ khí là một phần cố định của tạo hình và đòn đánh thường theo mục 4.9. Khi nhiều người chọn trùng nhân vật, phân biệt bằng tên, vòng dưới chân và dấu chỉ bản thân.

```text
                     NHÂN VẬT
              ┌──────────┴──────────┐
          Ngoại hình             Chuyển động
          ├── Đầu, tóc, mũ        ├── Đứng yên, chạy
          ├── Thân và tay         ├── Đánh thường
          ├── Chân                ├── Dùng K1 và K2
          ├── Vũ khí cố định      ├── Trúng đòn
          └── Dấu nhận diện       └── Tử vong, hồi sinh
```

| Mẫu tạo hình | Màu chính | Dấu hiệu dễ thấy từ trên cao |
|---|---|---|
| Kiếm sĩ | Đỏ | Mũ giáp, kiếm lớn |
| Xạ thủ | Xanh lá | Mũ trùm, cung dài |
| Pháp sư | Tím | Mũ rộng vành, gậy phép |
| Sát thủ | Đen tím | Song đao, khăn choàng |
| Thánh kỵ sĩ | Trắng vàng | Khiên lớn |
| Pháp sư băng | Xanh lam | Vương miện tinh thể |
| Tử thần | Đen đỏ | Lưỡi hái cong |

Đây là ví dụ nhận diện để thử, danh sách nhân vật chính thức vẫn để mở. Bắt đầu bằng KayKit Adventurers và hoạt ảnh cùng bộ. Kiểm tra dáng nhìn từ trên đỉnh đầu trước khi chọn mẫu. Boss cần có hình khối lớn, viền cảnh báo rõ và khác hẳn người chơi. Ưu tiên thử Ultimate Monsters.

| Nguồn và liên kết | Dùng cho dự án |
|---|---|
| [KayKit](https://kaylousberg.itch.io/) | Kho chính để phối nhân vật, chuyển động và địa hình cùng phong cách. |
| [KayKit Adventurers](https://kaylousberg.itch.io/kaykit-adventurers) | Ưu tiên. 5 nhân vật miễn phí, có bộ xương, chuyển động cơ bản và phụ kiện cố định. FBX, GLTF, CC0. |
| [KayKit Skeletons](https://kaylousberg.itch.io/kaykit-skeletons) | 4 nhân vật xương miễn phí để tham khảo tạo hình linh hồn hoặc Boss. CC0. |
| [KayKit Character Animations](https://kaylousberg.itch.io/kaykit-character-animations) | Ưu tiên. Hơn 150 hoạt ảnh nhân vật dạng người, FBX và GLTF, CC0. |
| [KayKit Dungeon Pack](https://kaylousberg.itch.io/kaykit-dungeon-pack) | Bản miễn phí có 200 mẫu 3D, gồm nền và tường. Có FBX cho Unity, CC0. |
| [Quaternius](https://quaternius.com/) | Kho Low Poly để mở rộng nhân vật, Boss và hoạt ảnh. Chọn đúng bản miễn phí của từng gói. |
| [Ultimate Monsters](https://quaternius.com/packs/ultimatemonsters.html) | Ưu tiên cho Boss. Có 50 quái vật kèm hoạt ảnh, CC0. |
| [Animated Monster Pack](https://quaternius.com/packs/animatedmonster.html) | 4 mẫu quái vật có hoạt ảnh riêng, CC0. |
| [Modular Character Outfits — Fantasy](https://quaternius.com/packs/modularcharacteroutfitsfantasy.html) | Ghép ngoại hình cố định cho nhân vật khi thiết kế. |
| [Fantasy Races](https://quaternius.com/packs/charactersfantasyraces.html) | Tham khảo hình dáng các chủng tộc fantasy. |
| [Universal Animation Library](https://quaternius.com/packs/universalanimationlibrary.html) | Chuyển động cho nhân vật dạng người, cần kiểm tra bộ xương. |
| [Universal Animation Library 2](https://quaternius.com/packs/universalanimationlibrary2.html) | Thư viện hoạt ảnh bổ sung. |
| [Fantasy Props MegaKit](https://quaternius.com/packs/fantasypropsmegakit.html) | Tham khảo hình khối và chi tiết của tế đàn. |
| [Vuena — Free Rigged Blocky Characters](https://vuena.itch.io/blocky-characters-free-sample) | Phương án nhân vật khối đơn giản. 8 mẫu, 10 hoạt ảnh, dùng chung bộ xương, CC0. |
| [Mixamo](https://www.mixamo.com/) | Tìm thêm động tác chạy, tấn công, niệm phép, trúng đòn, chết và chiến thắng. |
| [Adobe — Điều kiện dùng Mixamo](https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html) | Miễn phí với tài khoản Adobe. Kiểm tra việc chuyển hoạt ảnh sang bộ xương của nhân vật. |

### 5.3 — Bản đồ và vật thể

Nền đấu trường sáng vừa phải, đường lát mờ, tường tối và vát cạnh nhẹ. Tường chặn đường nhưng không che nhân vật phía sau. Giữ khoảng trống quanh đường đi. Vật thể trên sân gồm tường, tinh thạch, tim, tế đàn và Boss theo luật ở mục 4.4–4.7. Ưu tiên tự dựng hình khối nền và tường hoặc chọn vài mẫu phù hợp từ KayKit.

| Nguồn và liên kết | Dùng cho dự án |
|---|---|
| [Kenney](https://kenney-assets.itch.io/) | Bộ sưu tập mô hình, môi trường và giao diện. |
| [Kenney Castle Kit](https://kenney-assets.itch.io/castle-kit) | Tham khảo tường khối và viền đá, CC0. |
| [Poly Pizza](https://poly.pizza/) | Kho mô hình 3D. Kiểm tra giấy phép từng mẫu. |
| [Poly Haven](https://polyhaven.com/) | Vật liệu và bề mặt. |
| [Stone Floor](https://polyhaven.com/a/stone_floor) | Tham khảo cách lát nền đá. Giảm chi tiết và độ tương phản khi phối vào sân. |
| [50 Low Poly Crystals & Gems](https://agentonair.itch.io/50-low-poly-crystals-gems-free-3d-pack) | Ưu tiên cho hạt EXP. 50 mẫu tinh thể, FBX và GLB, CC0. |
| [Low Poly RPG Bundle](https://gualtierisgg.itch.io/low-poly-mini-rpg-bundle-gold-gems-etc) | Các mẫu đá quý thay thế, CC0. |
| [Pickup Heart — Quaternius](https://poly.pizza/m/Zj4GUkxCG9) | Trái tim dành cho linh hồn, CC0. |

### 5.4 — Hiệu ứng chiến đấu (VFX)

Cho người chơi nhận ra hướng phóng, thời điểm va chạm và phạm vi nguy hiểm. Dùng hình dạng kết hợp màu sắc để phân biệt nguyên tố, chẳng hạn tia gãy cho Lôi, mảnh sắc cho Băng và dải xoáy cho Phong. Giảm hạt trang trí trước khi giảm độ rõ của đường đạn hoặc vùng gây sát thương.

| Nguồn và liên kết | Dùng cho dự án |
|---|---|
| [Unity Asset Store](https://assetstore.unity.com/) | Nguồn hiệu ứng chính. Đối chiếu phiên bản Unity, hệ kết xuất và giấy phép. |
| [Magic Effects FREE](https://assetstore.unity.com/packages/vfx/particles/spells/magic-effects-free-247933) | Phép thuật và đòn đánh nguyên tố. |
| [Slash Effects FREE](https://assetstore.unity.com/packages/vfx/particles/spells/slash-effects-free-295209) | Vệt kiếm, song đao và đòn cận chiến. |
| [Ground Aura Free](https://assetstore.unity.com/packages/vfx/particles/ground-aura-free-316772) | Vòng phép dưới đất và tế đàn. Gói được liệt kê cho URP. |
| [Orbs Effects FREE](https://assetstore.unity.com/packages/vfx/particles/spells/orbs-effects-free-292126) | Quả cầu năng lượng. Gói được liệt kê cho Built-in, cần kiểm tra trước khi dùng với URP. |
| [Slash & Hit VFX HD](https://1snipper.itch.io/slash-hit-vfx-hd-12-animated-sprites-cc0) | 12 hiệu ứng chém và trúng đòn dạng ảnh động, CC0. |
| [Pixel Magic Effects — Foozle](https://foozlecc.itch.io/pixel-magic-sprite-effects) | 10 phép thuật có icon, CC0. Tham khảo nhịp chuyển động và màu nguyên tố. |
| [Free 3D VFX Sampler Vol. 2](https://taproot-solutions-llc.itch.io/free-3d-vfx-sampler-vol2) | Trang gói trả lỗi 404 khi kiểm tra. Xem [tài liệu gói](https://taproot-ue-packs.web.app/docs/free-3d-vfx-sampler-vol2.html) hoặc [kho Taproot](https://taproot-solutions-llc.itch.io/). Chưa xác nhận có thể tải lại. |

Kiểm tra hệ kết xuất của dự án trước khi nhập gói. Danh sách trên gồm nhiều lựa chọn thay thế, không mặc định mọi gói hiệu ứng có thể chạy chung trong một cấu hình Unity.

### 5.5 — Giao diện, icon và chữ

Dùng kiểu hoạt hình fantasy, nét rõ, cùng kiểu khung và khoảng đệm. Dùng Be Vietnam Pro cho nội dung tiếng Việt. Ưu tiên kiểm tra dấu tiếng Việt trên tên dài, số hồi chiêu và mô tả thẻ khi chơi trên điện thoại. Giữ nền nút điều khiển đủ trong để quan sát đạn ở mép màn hình.

```text
┌───────────────────────────────────────────────────┐
│ Máu [######--]       EXP [####----]        Cấp 7  │
│                                      Boss ↗       │
│     *        #######                 *            │
│                       Tên                         │
│                     ( Bạn )            [ K2 ]     │
│   ( Di chuyển )               [ K1 ]    ( Ngắm )  │
└───────────────────────────────────────────────────┘
```

| Nguồn và liên kết | Dùng cho dự án |
|---|---|
| [Game-icons.net](https://game-icons.net/) | Nguồn chính cho icon kỹ năng và thẻ bài dạng SVG hoặc PNG. |
| [Quy định ghi nguồn Game-icons](https://game-icons.net/faq.html) | Phần lớn icon dùng CC BY. Lưu tên tác giả, liên kết, giấy phép và thông tin chỉnh sửa cho phần ghi công. |
| [Thunder Blade](https://game-icons.net/1x1/lorc/thunder-blade.html) | Kiếm sấm sét của Lorc. |
| [Lightning Bow](https://game-icons.net/1x1/lorc/lightning-bow.html) | Cung sấm sét của Lorc. |
| [Fire Spell Cast](https://game-icons.net/1x1/delapouite/fire-spell-cast.html) | Phép thuật lửa của Delapouite. |
| [Fantasy UI Kit — Tinker Tavern](https://tinker-tavern.itch.io/fantasy-ui-kit-free) | Ưu tiên cho thanh máu, nút và khung thẻ. 26 thành phần, có PNG và SVG. |
| [Free Fantasy Game GUI](https://pzuh.itch.io/free-fantasy-game-gui) | Menu và hơn 40 nút fantasy. |
| [Flat Casual UI Free](https://khurdbeen.itch.io/flat-casual-ui-free) | 110 hình giao diện cho thiết bị di động, CC0. |
| [Simple Mobile Joystick Pack](https://rmeldev.itch.io/mobile-joystick-v1) | Ưu tiên cho hai joystick cảm ứng, CC0. |
| [Virtual Joystick Pack](https://3dpyramid.itch.io/virtual) | Bộ nút và joystick thay thế, CC0. |
| [Lucide](https://lucide.dev/icons/) | Biểu tượng cài đặt, âm thanh và điều hướng. |
| [Giấy phép Lucide](https://lucide.dev/license) | Điều kiện sử dụng các biểu tượng của Lucide. |
| [Be Vietnam Pro](https://fonts.google.com/specimen/Be+Vietnam+Pro) | Font chính cho tên nhân vật, mô tả lá bài và giao diện tiếng Việt. |

### 5.6 — Bảng màu và nhận diện

Các mã màu là bảng tham chiếu đầu tiên. Kiểm tra độ tương phản trên điện thoại khi có 7 nhân vật, đặc biệt giữa tinh thạch và đạn Băng. Giữ hình tinh thể cho EXP, mảnh nhọn có hướng bay cho đạn và hình tim cho vật phẩm hồi sinh.

| Thành phần | Cách thể hiện | Màu |
|---|---|---|
| Nền đấu trường | Xanh xám nhạt | `#B8CEBE` |
| Đường lát | Chìm nhẹ vào nền | `#A9C1B2` |
| Mặt trên tường | Xám xanh | `#536474` |
| Cạnh vát tường | Xám đậm | `#354250` |
| Bóng giả dưới chân | Đen bán trong suốt | `#000000` |
| Tinh thạch EXP | Cyan | `#32E5FF` |
| Tim hồi sinh | Hồng đỏ | `#FF4567` |
| Tế đàn | Tím sáng | `#AD64FF` |

Thanh máu bản thân màu xanh lá, đối thủ màu đỏ. Linh hồn trắng xanh bán trong suốt. Boss có viền cảnh báo đỏ đậm. Giữ tên và ký hiệu để người chơi nhận biết ngay cả khi khó phân biệt màu.

| Hệ tham khảo | Màu chính | Màu phụ |
|---|---|---|
| Hỏa | `#FF552B` | `#FFD43B` |
| Băng | `#50D8FF` | `#E4FAFF` |
| Lôi | `#FFDD26` | `#FFFFFF` |
| Phong | `#35EFA4` | `#D9FFF3` |
| Độc | `#83E12F` | `#376D17` |
| Thổ | `#B97942` | `#FFD39A` |
| Bóng tối | `#7135CF` | `#C74FFF` |
| Ánh sáng | `#FFF1A8` | `#FFFFFF` |

Bảng màu không ấn định danh sách nguyên tố hay quy luật tương khắc của K2.

### 5.7 — Nhận diện chuỗi K2

Đặt nguyên tố chủ đạo ở giữa nút K2. Xếp biểu tượng các kỹ năng còn lại quanh viền. Chuỗi dài dùng bộ đếm để giữ nguyên diện tích nút và vùng thao tác. Nếu đổi chuỗi do tương khắc, hiển thị ngay hệ chủ đạo mới và kỹ năng tương thích được tặng.

```text
      1 kỹ năng               3 kỹ năng                 5 kỹ năng
                                Lôi                       Lôi
      ╭───────╮              ╭───────╮                ╭───────╮
      │  Hỏa  │       Phong  │  Hỏa  │         Phong  │  Hỏa  │  Thiên thạch
      ╰───────╯              ╰───────╯                ╰───────╯
                                                          Độc

Ví dụ chuỗi dài     [ Hỏa ]  Lôi · Phong · Độc · +3
```

```text
Bấm K2
  → Năng lượng tụ quanh nhân vật
  → Các kỹ năng thành phần cùng bùng nổ
  → Biểu tượng bị tiêu hao vỡ thành mảnh sáng, dư âm tan dần
  → Cập nhật số chiêu và vòng hồi chiêu
```

Phần tụ năng lượng là tín hiệu thị giác, không thêm thời gian chờ hay thay đổi thời điểm tính sát thương. Thể hiện đúng kết quả tiêu hao của Host. Khi còn một kỹ năng, giữ biểu tượng cuối và làm rõ thời gian hồi bị phạt theo mục 4.8.

### 5.8 — Thẻ nâng cấp và Legendary

Dùng chung cấu trúc thẻ để người chơi nhìn nhanh được tên, loại thẻ, tác dụng và kết quả khi chọn. Phẩm chất có nhãn chữ riêng. Legendary có minh họa, hoa văn cổ đại và âm báo riêng. Giữ mô tả dễ đọc khi hiệu ứng xuất hiện, không che lâu phần chiến đấu vì trận vẫn tiếp diễn lúc chọn bài.

| Phẩm chất | Viền | Hiệu ứng |
|---|---|---|
| Common | Xám trắng | Tĩnh |
| Uncommon | Xanh lá | Ánh sáng nhẹ |
| Rare | Xanh dương | Viền sáng |
| Epic | Tím | Năng lượng chuyển động |
| Legendary | Vàng | Tia sáng, hoa văn cổ đại và âm thanh riêng |

```text
  ┌─────────────┐    ┌─────────────┐    ╔═════════════╗
  │   COMMON    │    │    EPIC     │    ║  LEGENDARY  ║
  │   [Icon]    │    │   [Icon]    │    ║ [Minh họa]  ║
  │  Sát thương │    │  Sát thương │    ║ Lõi phá luật║
  └─────────────┘    └─────────────┘    ╚═════════════╝
     Xám trắng             Tím                Vàng

             ✦          ✧          ✦
          ╔════════════════════════════╗
          ║         LEGENDARY          ║
          ║    [Minh họa hồi quy]      ║
          ║       NGƯỜI HỒI QUY        ║
          ║  Giữ toàn bộ kỹ năng       ║
          ║  bị động sau khi hồi sinh. ║
          ║        LÕI PHÁ LUẬT        ║
          ║          [ CHỌN ]          ║
          ╚════════════════════════════╝
```

### 5.9 — Ngân sách đồ họa cho Galaxy A12

Các con số dưới đây là mục tiêu thử nghiệm. Chưa đo hiệu năng trên máy thật hoặc kiểm tra số tam giác của từng mẫu.

| Thành phần | Mục tiêu ban đầu |
|---|---|
| Nhân vật | 1.000–3.000 tam giác mỗi mẫu |
| Boss | 3.000–8.000 tam giác |
| Texture nhân vật và môi trường | 256–512 px |
| Icon | 128 × 128 px |
| Ánh sáng ở cấu hình thấp | Tối đa 1 nguồn sáng động, bóng giả phẳng, tắt hậu kỳ |
| Đạn, tinh thạch và K2 | Tái sử dụng đối tượng (Object Pooling), hạn chế lớp bán trong suốt chồng nhau |
| Tốc độ hiển thị | Mục tiêu 60 FPS, có tùy chọn 30 FPS |

- [ ] Thử cảnh 7 nhân vật trùng mẫu, cùng tung chuỗi K2 gần Boss lúc bổ sung EXP. Kiểm tra khả năng nhận ra bản thân, đọc hướng đạn và phân biệt tường với nền.
- [ ] Đo FPS, thời gian dựng từng khung hình và bộ nhớ trên Galaxy A12 khi làm cả chủ và khách. Thử riêng chủ phòng chạy 6 Bot.
- [ ] Giảm hạt trang trí, vệt sáng và bóng trước. Giữ đầy đủ sát thương, vùng trúng đòn, thời gian kỹ năng và thông tin cần để né.
- [ ] Kiểm tra icon chỉ hướng Boss và đối thủ khi quyết chiến không đè lên joystick, K1, K2 hoặc nút chọn bài.

### 5.10 — Bộ asset ưu tiên và nguồn dự phòng

```text
Nhân vật và hoạt ảnh   → KayKit Adventurers + Character Animations
Boss                   → Quaternius Ultimate Monsters
Tường và nền           → Khối tự dựng + KayKit Dungeon Pack
EXP và tim             → 50 Low Poly Crystals & Gems + Pickup Heart
VFX                    → Unity Asset Store, theo hệ kết xuất đã chọn
Icon và thẻ            → Game-icons.net + khung fantasy riêng
Giao diện              → Fantasy UI Kit + Simple Mobile Joystick Pack
Chữ tiếng Việt         → Be Vietnam Pro
```

**Dự kiến chi phí mua asset ban đầu là 0 đồng** nếu chỉ dùng các bản miễn phí phù hợp. Danh mục là nguồn tham khảo để lựa chọn. Khi dùng một tệp, lưu tác giả, liên kết, phiên bản, giấy phép và nội dung cần ghi công. Kiểm tra điều kiện của đúng gói và phiên bản, nhất là khi có cả bản miễn phí và bản trả phí.

#### Kho bổ sung và nguồn 2D đã tham khảo

Các gói 2D dưới đây dùng để tham khảo bố cục, đường nét hoặc nhịp chuyển động. Giữ phong cách Low Poly 3D thống nhất cho nhân vật và bản đồ.

| Nguồn và liên kết | Dùng cho dự án |
|---|---|
| [itch.io — Free Game Assets](https://itch.io/game-assets/free) | Tìm thêm asset miễn phí theo thể loại. |
| [OpenGameArt](https://opengameart.org/) | Kho hình ảnh và âm thanh có nhiều loại giấy phép. |
| [GDevelop Asset Store](https://gdevelop.io/asset-store) | Tham khảo bộ sprite và cách phối các thành phần. |
| [Kenney Top-down Shooter](https://gdevelop.io/asset-store/free/kenney-top-down-shooter-kenney-top-down-shooter) | Hướng nhìn, tư thế ngắm và bố cục đấu trường. |
| [Stonecrypt Free](https://callmenath.itch.io/stonecrypt-free) | Cách nối góc tường và chia nền. |
| [Kenney Isometric Dungeon Tiles](https://kenney-assets.itch.io/isometric-dungeon-tiles) | Bản top-down để tham khảo bố cục. |
| [Pixel Art Top Down Basic](https://assetstore.unity.com/packages/2d/environments/pixel-art-top-down-basic-187605) | Tham khảo tỷ lệ vật thể trên bản đồ. |
| [2D Top-Down Pixel Art Characters](https://gamebetweenthelines.itch.io/top-down-pixel-art-characters) | Tham khảo cách phân biệt nhân vật nhỏ. |
| [Pixel VFX Free](https://miraforge.itch.io/free-pixel-spell-effects) | Tham khảo đạn phép và hiệu ứng nguyên tố. |
| [22 Animated Spell Effects](https://pixelwrightstudio.itch.io/magic-effects) | Tham khảo các pha của kỹ năng. |
| [Adventure UI Pixel Asset Pack](https://myuxen.itch.io/adventure-ui-asset-pack) | Tham khảo trạng thái nút bấm. |
| [Universal Indie UI Kit — Fantasy RPG](https://immortalblizz.itch.io/fantasy-rpg-assets) | Tham khảo thanh máu và khung thông tin. |

## Bước 6 — Kế hoạch triển khai game từ A–Z

**Trạng thái:** Bản kế hoạch được lưu lại để tiếp tục thảo luận; chưa triển khai. Việc cập nhật tài liệu này không tạo project Unity, không cài phần mềm, không sửa mã game và không xác nhận đã build hay test trên điện thoại.

**Cột mốc kỹ thuật đầu tiên (chưa đạt):** Hai điện thoại Android vào cùng một bản đồ qua LAN không có Internet. Mỗi máy điều khiển đúng một nhân vật và nhìn thấy nhân vật bên kia di chuyển ổn định. Bản kiểm chứng ở mục 6.4 chạy thử 15 phút; mục tiêu kiểm thử dài của dự án vẫn là 60 phút (Bước 2 và mục 6.17).

**Cách đọc:** Đây là kế hoạch triển khai của Codex. Các phiên bản, thông số và lịch bên dưới là đề xuất hoặc mục tiêu thử nghiệm, không thay thế các quyết định đã ghi ở Bước 1–5. Tình trạng máy ở mục 6.1.1 là ghi nhận trong bản kế hoạch gốc, chưa được kiểm tra lại khi cập nhật tài liệu. Các luật còn mở không mặc nhiên được chốt.

Phương pháp đề xuất: kiểm thử trước khi viết mã (TDD), kiến trúc theo module và thiết kế dựa trên dữ liệu. Ưu tiên chứng minh kết nối LAN trên máy thật trước khi hoàn thiện gameplay và mỹ thuật.

### MỤC LỤC TRIỂN KHAI

| Giai đoạn | Nội dung | Mức độ ưu tiên |
|---|---|---|
| 6.1 | Chuẩn bị môi trường và phần mềm | P0 |
| 6.2 | Thiết kế bài kiểm thử chức năng | P0 |
| 6.3 | Xây dựng khung kiến trúc nền | P0 |
| 6.4 | Kiểm chứng kết nối LAN và Android | P0 |
| 6.5 | Hệ thống phòng chơi, phiên và đồng bộ | P0 |
| 6.6 | Bản đồ, camera và điều khiển | P0 |
| 6.7 | Nhân vật và hệ thống chỉ số | P0 |
| 6.8 | Hệ thống chiến đấu | P0 |
| 6.9 | EXP và thăng cấp | P0 |
| 6.10 | Bộ bài và kỹ năng bị động | P0 |
| 6.11 | Hệ thống K1, K2 và nguyên tố | P0 |
| 6.12 | Tử vong, hồi sinh và linh hồn | P0 |
| 6.13 | Boss, Final Duel và kết thúc trận | P0 |
| 6.14 | Hệ thống Bot AI | P0 |
| 6.15 | Developer Mode | P1 |
| 6.16 | Hoàn thiện đồ họa, UI và âm thanh | P1 |
| 6.17 | Tối ưu hiệu năng và mạng | P0 |
| 6.18 | Kiểm thử tổng thể và cân bằng | P0 |
| 6.19 | Đóng gói APK và quản lý phiên bản | P0 |
| 6.20 | Bảo trì và phát triển lâu dài | P1 |

- **P0:** Chức năng thiết yếu để hoàn thành game.
- **P1:** Chức năng quan trọng phục vụ trải nghiệm và phát triển.
- **P2:** Chức năng mở rộng có thể thực hiện sau khi bản đầu ổn định.

---

### 6.1. CHUẨN BỊ MÔI TRƯỜNG LẬP TRÌNH

#### 6.1.1. Kiểm tra cấu hình máy tính hiện tại

Mình đã kiểm tra trực tiếp trên máy bạn và thu được kết quả sau.

| Thành phần | Cấu hình hiện tại | Đánh giá |
|---|---|---|
| Hệ điều hành | Windows 11 Home 64-bit | ✅ |
| CPU | AMD Ryzen 5 7235HS | ✅ |
| RAM | 24 GB | ✅ |
| GPU | NVIDIA RTX 3050 Laptop 6 GB | ✅ |
| Ổ C | Còn khoảng 11 GB | ⚠️ Khá ít |
| Ổ D | Còn khoảng 118 GB | ✅ |
| Unity Hub | 4.0.3 | ✅ |
| Visual Studio Code | 1.149.0 | ✅ |
| Git | 2.56.1 | ✅ |
| Git LFS | 3.8.1 | ✅ |
| Android ADB | 37.0.3 | ✅ |
| Unity Extension VS Code | Đã có | ✅ |
| .NET SDK độc lập | Chưa tìm thấy | Cần kiểm tra bổ sung |

Máy bạn đủ khả năng phát triển dự án này. Điểm cần lưu ý nhất hiện tại là dung lượng ổ C.

##### Các phiên bản Unity đang có

| Phiên bản | Vị trí | Android Build Support |
|---|---|---|
| 6000.5.6f1 | Ổ C | ❌ |
| 6000.6.7f1 | Ổ D | ✅ |

Bản Unity trên ổ D đã có:

- Android SDK.
- Android NDK 27.2.12479018.
- OpenJDK 17.
- Android API 34, 36 và 37.
- IL2CPP.
- Mono.

Như vậy chúng ta đã có sẵn một bộ công cụ để kiểm tra khả năng build Android.

---

#### 6.1.2. Lựa chọn phiên bản Unity chính thức cho dự án

##### Mình đề xuất Unity 6.7 LTS — `6000.7.1f1`

Đây là phiên bản LTS đã được Unity phát hành và phù hợp để khởi tạo dự án mới. Unity công bố hỗ trợ dòng 6.7 LTS trong hai năm với các bản sửa lỗi và cập nhật nền tảng quan trọng. [Thông báo chính thức Unity 6.7 LTS](https://unity.com/blog/unity-6.7-lts-is-now-available).

| Thuộc tính | Lựa chọn |
|---|---|
| Unity Editor | 6000.7.1f1 |
| Dòng phiên bản | LTS |
| Ngôn ngữ | C# |
| Template | Universal 3D |
| Render Pipeline | URP |
| Nền tảng chính | Android |
| Nền tảng kiểm thử phụ | Windows |
| Đồ họa | Low Poly 3D |
| Logic gameplay | Mặt phẳng 2D |
| Camera | Orthographic |
| Hướng màn hình | Landscape |

##### Nguồn tải

- [Unity Hub](https://unity.com/download)
- [Unity 6000.7.1f1 — Trang phiên bản chính thức](https://unity.com/releases/editor/whats-new/6000.7.1f1)
- [Unity Download Archive](https://unity.com/releases/editor/archive)
- [Tài liệu Unity 6.7](https://docs.unity3d.com/6000.7/Documentation/Manual/)

##### Các module cần cài

```text
Unity 6000.7.1f1
│
├── Unity Editor
│
├── Android Build Support
│   ├── Android SDK & NDK Tools
│   └── OpenJDK
│
└── Windows Build Support
    └── IL2CPP (tùy chọn)
```

Chưa cần cài iOS, WebGL, Linux, Dedicated Server hoặc các nền tảng khác cho bản Unity mới.

Theo [tài liệu phiên bản phụ thuộc Android của Unity](https://docs.unity3d.com/6000.7/Documentation/Manual/android-supported-dependency-versions.html), cấu hình tương ứng gồm:

| Công cụ | Phiên bản |
|---|---|
| Android SDK Build Tools | 36.0.0 |
| Android SDK Command-line Tools | 21.0 |
| Android SDK Platform Tools | 37.0.1 |
| Android NDK | r27c |
| OpenJDK | 17 |

Nên để Unity Hub tự quản lý những thành phần này.

##### Quy tắc quản lý phiên bản Unity

- Khóa phiên bản Editor sau khi build thử thành công.
- Không cập nhật Unity tùy tiện giữa giai đoạn phát triển.
- Mọi lần nâng cấp Editor hoặc thư viện quan trọng phải có bản sao Git và chạy lại bộ test.
- Có thể giữ bản 6000.6.7f1 đang có để đối chiếu nếu gặp lỗi công cụ mới.

---

#### 6.1.3. Danh sách phần mềm cần thiết

##### Nhóm bắt buộc

| Phần mềm | Nguồn tải | Công dụng |
|---|---|---|
| Unity Hub | [Download](https://unity.com/download) | Quản lý Editor |
| Unity Editor | [Download](https://unity.com/releases/editor/whats-new/6000.7.1f1) | Phát triển game |
| VS Code | [Download](https://code.visualstudio.com/) | Viết và debug C# |
| .NET 10 SDK | [Download](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) | Hỗ trợ công cụ IDE nếu cần |
| Git | [Download](https://git-scm.com/downloads/win) | Quản lý mã nguồn |
| Git LFS | [Download](https://git-lfs.com/) | Quản lý asset dung lượng lớn |
| Android Platform Tools | [Download](https://developer.android.com/studio/releases/platform-tools) | ADB và kiểm tra thiết bị |
| Samsung USB Driver | [Download](https://developer.samsung.com/android-usb-driver) | Kết nối điện thoại Samsung khi Windows thiếu driver |

Phần lớn những phần mềm này máy bạn đã có. Không cần cài trùng.

.NET SDK độc lập phục vụ công cụ phát triển bên ngoài Unity khi cần. Phiên bản .NET chạy trong game vẫn do Unity quản lý.

##### Nhóm hỗ trợ đồ họa và âm thanh

| Phần mềm | Nguồn tải | Công dụng |
|---|---|---|
| Blender | [Download](https://www.blender.org/download/) | Chỉnh model Low Poly, animation |
| Krita | [Download](https://krita.org/en/download/) | Vẽ UI và hình minh họa |
| Inkscape | [Download](https://inkscape.org/release/) | Chỉnh sửa icon SVG |
| GIMP | [Download](https://www.gimp.org/downloads/) | Chỉnh texture |
| Audacity | [Download](https://www.audacityteam.org/) | Chỉnh âm thanh |
| GitHub Desktop | [Download](https://desktop.github.com/) | Quản lý Git trực quan |
| Android Studio | [Download](https://developer.android.com/studio) | Phân tích Android chuyên sâu khi cần |

Trong giai đoạn đầu, mình ưu tiên Unity, VS Code, Git và ADB. Blender cùng các công cụ đồ họa sẽ bổ sung khi bắt đầu sản xuất asset.

---

#### 6.1.4. Extension VS Code

| Extension | Mức độ | Nguồn |
|---|---|---|
| Unity | Bắt buộc | [Microsoft Unity](https://marketplace.visualstudio.com/items?itemName=visualstudiotoolsforunity.vstuc) |
| C# | Bắt buộc | [Microsoft C#](https://marketplace.visualstudio.com/items?itemName=ms-dotnettools.csharp) |
| C# Dev Kit | Khuyến nghị | [C# Dev Kit](https://marketplace.visualstudio.com/items?itemName=ms-dotnettools.csdevkit) |
| EditorConfig | Khuyến nghị | [EditorConfig](https://marketplace.visualstudio.com/items?itemName=EditorConfig.EditorConfig) |
| Error Lens | Tùy chọn | [Error Lens](https://marketplace.visualstudio.com/items?itemName=usernamehw.errorlens) |
| GitLens | Tùy chọn | [GitLens](https://marketplace.visualstudio.com/items?itemName=eamodio.gitlens) |

Microsoft hướng dẫn sử dụng Unity Extension cùng gói Visual Studio Editor từ phiên bản 2.0.20 trở lên trong Unity. [Tài liệu tích hợp VS Code và Unity](https://code.visualstudio.com/docs/other/unity).

---

#### 6.1.5. Thư viện Unity cần sử dụng

Đây là danh sách quan trọng nhất của phần môi trường.

##### Nhóm thư viện nền

| Thư viện | Package ID | Phiên bản đề xuất | Công dụng |
|---|---|---|---|
| Universal Render Pipeline | `com.unity.render-pipelines.universal` | Theo Editor 6.7 | Kết xuất đồ họa |
| Input System | `com.unity.inputsystem` | Theo Editor 6.7 | Joystick, cảm ứng |
| Unity UI | `com.unity.ugui` | Theo Editor 6.7 | Giao diện |
| Netcode for GameObjects | `com.unity.netcode.gameobjects` | **3.3.1** | Multiplayer |
| Unity Transport | `com.unity.transport` | Theo Editor 6.7 | UDP LAN |
| Test Framework | `com.unity.test-framework` | Theo Editor 6.7 | Unit Test |
| Visual Studio Editor | `com.unity.ide.visualstudio` | 2.0.30 | IDE, Debug |
| Multiplayer Play Mode | `com.unity.multiplayer.playmode` | Theo Editor 6.7 | Mô phỏng nhiều máy |

Unity đã phát hành NGO 3.3.1 cho Editor 6000.7. Các gói Core như Input System, Unity Transport, Test Framework và URP đi theo phiên bản Editor và nên được quản lý thông qua Unity Package Manager.

Nguồn chính thức: [Netcode for GameObjects](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-safe/com-unity-netcode-gameobjects), [Unity Core Packages](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-core).

##### Nhóm thư viện kiểm thử và tối ưu

| Thư viện | Phiên bản đề xuất | Công dụng |
|---|---|---|
| Multiplayer Tools | 2.2.13 | Kiểm tra lưu lượng và mô phỏng mạng |
| Memory Profiler | 1.2.2 | Phân tích RAM |
| Android Logcat | 1.5.0 | Xem lỗi trên Android |
| Performance Testing API | Theo Editor | Kiểm thử hiệu năng tự động |
| AI Navigation | 2.0.17 | Tìm đường cho Bot nếu cần |

- [Multiplayer Tools](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-safe/com-unity-multiplayer-tools)
- [Android Logcat](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-safe/com-unity-mobile-android-logcat)
- [Multiplayer Play Mode](https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-core/com-unity-multiplayer-playmode)

Các phiên bản bổ sung sẽ được kiểm tra khả năng tương thích thực tế trong Package Manager trước khi khóa cấu hình dự án.

---

#### 6.1.6. Danh sách GitHub cần lưu lại

Mình đã chọn những repository có giá trị sử dụng thực tế cho dự án.

| Repository | Công dụng | Ưu tiên |
|---|---|---|
| [Unity Netcode for GameObjects](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects) | Tham khảo mã nguồn networking | P0 |
| [Unity Multiplayer Community Contributions](https://github.com/Unity-Technologies/multiplayer-community-contributions) | Các tiện ích multiplayer | P0 |
| [LAN Network Discovery](https://github.com/Unity-Technologies/multiplayer-community-contributions/tree/main/com.community.netcode.extensions/Runtime/NetworkDiscovery) | Tham khảo tìm phòng bằng UDP Broadcast | P0 |
| [Unity Boss Room](https://github.com/Unity-Technologies/com.unity.multiplayer.samples.coop) | Quản lý phiên, kết nối lại, đồng bộ | P0 |
| [Unity Multiplayer Samples](https://github.com/Unity-Technologies/com.unity.multiplayer.samples.bitesize) | Các ví dụ multiplayer nhỏ | P1 |
| [Unity Input System](https://github.com/Unity-Technologies/InputSystem) | Input, cảm ứng và điều khiển | P0 |
| [Unity Graphics](https://github.com/Unity-Technologies/Graphics) | URP, Shader và kết xuất | P1 |
| [ZXing.Net](https://github.com/micjahn/ZXing.Net) | Tạo và đọc mã QR | P1 |
| [Unity Gitignore](https://github.com/github/gitignore/blob/main/Unity.gitignore) | Loại file rác khỏi Git | P0 |
| [Git LFS](https://github.com/git-lfs/git-lfs) | Quản lý file nhị phân lớn | P0 |
| [UnityCsReference](https://github.com/Unity-Technologies/UnityCsReference) | Tham khảo cách Unity hoạt động | P2 |
| [GameCI Unity Test Runner](https://github.com/game-ci/unity-test-runner) | Tự động chạy test trên GitHub Actions | P2 |
| [GameCI Unity Builder](https://github.com/game-ci/unity-builder) | Tự động build game | P2 |

##### Các thư viện có thể cân nhắc sau

| Repository | Chức năng |
|---|---|
| [UniTask](https://github.com/Cysharp/UniTask) | Xử lý bất đồng bộ |
| [VContainer](https://github.com/hadashiA/VContainer) | Quản lý phụ thuộc giữa module |
| [MessagePack-CSharp](https://github.com/MessagePack-CSharp/MessagePack-CSharp) | Tuần tự hóa dữ liệu |
| [R3](https://github.com/Cysharp/R3) | Lập trình hướng sự kiện |
| [NuGetForUnity](https://github.com/GlitchEnzo/NuGetForUnity) | Quản lý package NuGet trong Unity |

**Không cài tất cả các thư viện trên ngay từ đầu.** Chúng ta cần tuân thủ bước 3, tận dụng khả năng sẵn có của Unity trước khi thêm phụ thuộc.

Các repository mẫu cũng cần được đối chiếu API với NGO 3.3.1 vì nhiều ví dụ được viết cho phiên bản cũ hơn.

---

#### 6.1.7. Tổ chức ổ đĩa

Do ổ C hiện chỉ còn khoảng 11 GB, mình đề xuất đặt toàn bộ phần có thể quản lý được trên ổ D.

```text
D:\
├── Unity\
│   ├── Editor\
│   │   ├── 6000.6.7f1\
│   │   └── 6000.7.1f1\
│   └── Downloads\
│
├── UnityCache\
│   ├── Packages\
│   └── Assets\
│
└── du an\
    └── appandroi\
        ├── contexttree.md
        ├── Game\
        ├── Docs\
        ├── Tests\
        ├── Builds\
        ├── Tools\
        └── ArtSource\
```

| Thư mục | Mục đích |
|---|---|
| `Game` | Unity Project chính |
| `Docs` | Tài liệu kiến trúc và thiết kế |
| `Tests` | Kịch bản kiểm thử thiết bị, báo cáo bên ngoài Unity |
| `Builds` | APK và bản build Windows |
| `Tools` | Công cụ hỗ trợ phát triển |
| `ArtSource` | Model, texture, âm thanh gốc |
| `contexttree.md` | Tài liệu quyết định tổng thể |

Unity Test Framework sẽ có mã kiểm thử riêng nằm trong project Unity.

Nên dự trù khoảng 40–60 GB dung lượng trống trên ổ D cho giai đoạn đầu và tiếp tục theo dõi ổ C vì Windows, Gradle và các công cụ vẫn có thể tạo file tạm tại đây.

---

#### 6.1.8. Thiết lập Android ban đầu

| Thuộc tính | Giá trị đề xuất |
|---|---|
| Minimum Android API | Android 9 — API 28 |
| Target Android API | API 37 cho bản thử tương thích hiện hành |
| Scripting Backend | IL2CPP |
| Kiến trúc CPU | ARM64 và ARMv7 khi cần hỗ trợ thiết bị 32-bit |
| Graphics API | Ưu tiên thử OpenGL ES 3.1+, đối chiếu Vulkan |
| Texture Compression | ETC2 |
| Orientation | Landscape |
| Color Space | Linear, kiểm tra hiệu năng |
| HDR | Tắt ở cấu hình thấp |
| MSAA | Tắt hoặc 2x |
| Dynamic Shadows | Tắt |
| Post Processing | Tắt ở cấu hình thấp |
| Internet Access | Require |
| Development Build | Bật khi kiểm thử, tắt khi phát hành |

Unity 6.7 công bố yêu cầu Android tối thiểu API 26, hỗ trợ ARMv7/ARM64 và OpenGL ES 3.1+ hoặc Vulkan. Việc chọn API 28 ở đây là đề xuất phạm vi hỗ trợ của dự án. [Unity System Requirements](https://docs.unity.com/en-us/engine/6000.7/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements).

##### Quyền ứng dụng cần xem xét

| Quyền | Mục đích |
|---|---|
| INTERNET | Mở kết nối mạng LAN |
| ACCESS_NETWORK_STATE | Kiểm tra trạng thái mạng |
| ACCESS_WIFI_STATE | Đọc thông tin Wi-Fi khi cần |
| ACCESS_LOCAL_NETWORK | Truy cập LAN theo yêu cầu Android 17 |
| CAMERA | Quét QR khi người chơi chọn tính năng này |
| CHANGE_WIFI_MULTICAST_STATE | Chỉ bổ sung nếu áp dụng cơ chế multicast cần quyền này |

Android 17 áp dụng bảo vệ mạng nội bộ cho ứng dụng nhắm API 37 trở lên. Đây là nội dung phải kiểm thử ngay khi phát triển LAN. [Android Local Network Permission](https://developer.android.com/privacy-and-security/local-network-permission).

---

### 6.2. THIẾT KẾ BÀI KIỂM THỬ TRƯỚC KHI LẬP TRÌNH

Đây là nguyên tắc mình muốn áp dụng xuyên suốt dự án.

#### 6.2.1. Quy trình TDD

```text
      Xác định yêu cầu chức năng
                  │
                  ▼
        Xác định điều kiện đạt
                  │
                  ▼
            Viết bài test
                  │
                  ▼
        Chạy test lần đầu
                  │
             RED - Thất bại
                  │
                  ▼
         Viết code chức năng
                  │
                  ▼
            Chạy lại test
                  │
            GREEN - Thành công
                  │
                  ▼
       Tối ưu và làm sạch code
                  │
                  ▼
       Chạy toàn bộ test liên quan
                  │
                  ▼
              Hoàn thành
```

Mỗi chức năng sẽ được xác định trước:

- Mục đích.
- Dữ liệu đầu vào.
- Kết quả mong đợi.
- Trường hợp hợp lệ.
- Trường hợp không hợp lệ.
- Trường hợp giới hạn.
- Trường hợp mất kết nối.
- Trường hợp liên quan đến hiệu năng.

#### 6.2.2. Các loại kiểm thử

| Loại test | Mục đích |
|---|---|
| Unit Test | Kiểm tra từng phép tính và quy tắc |
| Integration Test | Kiểm tra nhiều module phối hợp |
| Edit Mode Test | Kiểm tra logic trong Unity Editor |
| Play Mode Test | Kiểm tra chức năng khi game chạy |
| Network Test | Kiểm tra đồng bộ giữa các máy |
| Performance Test | Kiểm tra FPS, CPU, RAM |
| Stress Test | Kiểm tra tình huống tải cao |
| Regression Test | Kiểm tra chức năng cũ sau khi cập nhật |
| Device Test | Kiểm tra điện thoại thật |
| Playtest | Đánh giá độ vui và cân bằng |

Unity Test Framework hỗ trợ tổ chức Edit Mode, Play Mode và chạy test qua Test Runner hoặc dòng lệnh. [Tài liệu Unity Test Framework](https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/test-framework-introduction).

#### 6.2.3. Mẫu tài liệu cho một chức năng

Ví dụ với chức năng thu thập EXP.

```text
TEST ID        EXP-001
Tên            Thu thập hạt EXP
Module         Gameplay/Experience
Ưu tiên        P0

Điều kiện ban đầu
- Người chơi có 10 EXP.
- Trên bản đồ có một hạt trị giá 5 EXP.

Thao tác
- Người chơi di chuyển tới phạm vi thu thập.

Kết quả mong đợi
- Người chơi nhận 5 EXP.
- Tổng EXP bằng 15.
- Hạt EXP biến mất.
- ID của hạt được đánh dấu đã thu thập.
- Tất cả máy nhận cùng kết quả.

Điều kiện thất bại
- Nhận EXP hai lần.
- Hạt không biến mất.
- Máy khách và Host lệch EXP.
- Hạt xuất hiện lại sau khi reconnect.
```

#### 6.2.4. Danh sách bài test chức năng trọng yếu

##### A. Hệ thống phòng và LAN

| ID | Tình huống | Kết quả yêu cầu |
|---|---|---|
| NET-001 | Host tạo phòng | Phòng được khởi tạo |
| NET-002 | Client tìm phòng | Hiển thị đúng thông tin |
| NET-003 | Hai máy không có Internet | Vẫn chơi được |
| NET-004 | Nhập sai mật khẩu | Từ chối tham gia |
| NET-005 | Nhập đúng mật khẩu | Vào phòng |
| NET-006 | Phòng đủ 7 người | Từ chối người thứ 8 |
| NET-007 | Phòng giới hạn 4 người | Từ chối người thứ 5 |
| NET-008 | Một Host và một Bot | Bắt đầu được |
| NET-009 | Một Host không có đối thủ | Chưa bắt đầu được |
| NET-010 | Hai người chọn trùng nhân vật | Cho phép bắt đầu |
| NET-011 | Mất mạng 5 giây | Có thể nối lại |
| NET-012 | Nối lại nhiều lần | Không tạo nhân vật trùng |
| NET-013 | Host đóng ứng dụng | Client được thông báo |
| NET-014 | Gửi trùng lệnh | Chỉ xử lý một lần |
| NET-015 | Hai bản game không tương thích | Hiện thông báo phù hợp |
| NET-016 | Nhập IP thay tìm phòng | Kết nối thành công |
| NET-017 | Quét QR phòng | Nhận đúng địa chỉ |
| NET-018 | Từ chối quyền LAN | Có hướng dẫn và nút thử lại |
| NET-019 | Tắt Wi-Fi giữa lúc loading | Không treo vô hạn |
| NET-020 | Tạo và đóng phòng 30 lần | Không lỗi cổng, không treo |

##### B. Nhân vật và điều khiển

| ID | Tình huống | Kết quả yêu cầu |
|---|---|---|
| CHAR-001 | Chọn nhân vật | Đúng chỉ số gốc |
| CHAR-002 | Hai nhân vật cùng loại | Trạng thái độc lập |
| CHAR-003 | Di chuyển chéo | Không nhanh hơn di chuyển thẳng |
| CHAR-004 | Chạy vào tường | Không xuyên tường |
| CHAR-005 | Chạy ra biên | Không ra ngoài bản đồ |
| CHAR-006 | Vừa di chuyển vừa ngắm | Hai joystick độc lập |
| CHAR-007 | Kéo joystick rồi chuyển ứng dụng | Không bị kẹt hướng |
| CHAR-008 | Dùng K1 | Đúng kỹ năng nhân vật |
| CHAR-009 | Hồi sinh | Giữ đòn đánh thường và K1 |
| CHAR-010 | Người chơi chết | Không tiếp tục tấn công |

##### C. EXP và thăng cấp

| ID | Tình huống | Kết quả yêu cầu |
|---|---|---|
| EXP-001 | Nhặt một hạt | Cộng đúng EXP |
| EXP-002 | Hai người nhặt cùng lúc | Chỉ một người nhận |
| EXP-003 | Nhận đủ EXP | Tăng cấp |
| EXP-004 | EXP vượt nhiều cấp | Nhận đủ lượt nâng cấp |
| EXP-005 | Không chọn bài ngay | Lưu lượt nâng cấp |
| EXP-006 | Nhặt hết EXP | Không tự sinh lại |
| EXP-007 | Boss xuất hiện | Bổ sung đúng phần còn thiếu |
| EXP-008 | Boss xuất hiện khi EXP đầy | Không tạo dư |
| EXP-009 | Hồi sinh sau khi hết EXP | Không được cấp bù |
| EXP-010 | Nối lại phòng | Không nhận lại EXP đã ăn |

##### D. Hệ thống kỹ năng K2

Đây là module có độ phức tạp cao và cần kiểm thử kỹ nhất.

| ID | Tình huống | Kết quả yêu cầu |
|---|---|---|
| K2-001 | Chuỗi rỗng | Không được sử dụng |
| K2-002 | Nhận kỹ năng đầu | Xác lập hệ chủ đạo |
| K2-003 | Nhận kỹ năng tương thích | Thêm vào chuỗi |
| K2-004 | Nhận kỹ năng tương khắc | Xóa chuỗi cũ |
| K2-005 | Tương khắc | Thêm đúng một kỹ năng ngẫu nhiên tương thích |
| K2-006 | Có 5 kỹ năng | Kích hoạt cả 5 |
| K2-007 | Sau khi kích hoạt 5 kỹ năng | Còn 4 kỹ năng |
| K2-008 | Chỉ còn một kỹ năng | Không bị mất |
| K2-009 | Chuỗi hồi 4s và 8s | Trung bình 6s trước hiệu ứng |
| K2-010 | Giảm hồi chiêu 100% | Có thể dùng lại ngay khi còn chuỗi |
| K2-011 | Giảm hồi chiêu 120% | Không phát sinh bộ đếm âm |
| K2-012 | Chỉ còn một kỹ năng | Áp dụng hình phạt |
| K2-013 | Mất kỹ năng chủ đạo | Áp dụng quy tắc đã thống nhất |
| K2-014 | Bấm liên tục | Không kích hoạt trùng cùng một thao tác |
| K2-015 | Mất mạng lúc tung K2 | Host xác định kết quả duy nhất |
| K2-016 | 7 người tung K2 đồng thời | Không sai lệch kết quả |
| K2-017 | Khôi phục kết nối | Đúng chuỗi và thời gian hồi còn lại |

##### E. Hệ thống thẻ bài

| ID | Tình huống | Kết quả yêu cầu |
|---|---|---|
| CARD-001 | Lên cấp | Nhận 1 lượt |
| CARD-002 | Mở lượt bình thường | Xuất hiện 3 lá |
| CARD-003 | Chọn một lá | Không nhận hai lá còn lại |
| CARD-004 | Tích 5 lượt | Được chọn đủ 5 lần |
| CARD-005 | Sáu lượt đầu thiếu K2 | Kích hoạt bảo hiểm |
| CARD-006 | Lượt 7–10 được bảo hiểm | Mỗi lượt có ít nhất 1 K2 |
| CARD-007 | Bỏ qua K2 đã xuất hiện | Không tính là thiếu K2 |
| CARD-008 | Cộng dồn 10 thẻ sát thương | Tính đúng hiệu ứng |
| CARD-009 | Có thẻ May mắn | Thay đổi đúng trọng số |
| CARD-010 | Người chơi chết | Xóa thẻ thông thường |
| CARD-011 | Có Người hồi quy | Giữ bị động sau hồi sinh |
| CARD-012 | Có Kẻ chuyển sinh | Nhận đúng buff hồi sinh |

Đối với xác suất, cần có test mô phỏng số lượng lớn, chẳng hạn 100.000 lần rút bài với dữ liệu ngẫu nhiên có thể tái tạo. Kiểm tra phân bố trong khoảng sai số thống kê phù hợp.

##### F. Hồi sinh và kết thúc trận

| ID | Tình huống | Kết quả yêu cầu |
|---|---|---|
| LIFE-001 | HP bằng 0 | Chuyển trạng thái đúng |
| LIFE-002 | Chết khi còn quyền hồi sinh | Biến thành ma |
| LIFE-003 | Ma nhặt EXP | Không được phép |
| LIFE-004 | Thu thập đủ tim | Hồi sinh |
| LIFE-005 | Kích hoạt tế đàn | Hồi sinh |
| LIFE-006 | Đã dùng tim | Không sử dụng lại |
| LIFE-007 | Đã dùng tế đàn | Không sử dụng lại |
| LIFE-008 | Đã dùng cả hai | Lần chết tiếp theo bị loại |
| LIFE-009 | Người chơi hồi sinh | Quay về cấp 1 |
| LIFE-010 | Còn 2 người sống | Hiện icon đối thủ ngay |
| LIFE-011 | Còn 2 người sống | Dừng sinh tim và tế đàn |
| LIFE-012 | Boss bị hạ | Người kết liễu nhận đúng 1 cấp |
| LIFE-013 | Boss đã chết | Không xuất hiện lần hai |
| LIFE-014 | Xác định người thắng | Tất cả máy cùng kết quả |
| LIFE-015 | Chơi lại | Reset trạng thái ván cũ |

Các test liên quan đến luật chưa chốt sẽ được đánh dấu chờ quyết định. Không tự ý viết một đáp án cố định rồi xem đó là luật chính thức.

---

### 6.3. XÂY DỰNG KHUNG KIẾN TRÚC CƠ BẢN

**Đây là phần code đầu tiên mình đề xuất triển khai.**

Chưa cần tạo nhân vật đẹp, hiệu ứng kỹ năng hay giao diện hoàn chỉnh.

#### 6.3.1. Cấu trúc thư mục dự kiến

```text
Game/
├── Assets/
│   ├── _Game/
│   │   ├── Core/
│   │   │   ├── Identifiers/
│   │   │   ├── Time/
│   │   │   ├── Random/
│   │   │   ├── Configuration/
│   │   │   └── Diagnostics/
│   │   │
│   │   ├── Session/
│   │   │   ├── Rooms/
│   │   │   ├── Players/
│   │   │   ├── Match/
│   │   │   └── Reconnection/
│   │   │
│   │   ├── Gameplay/
│   │   │   ├── Arena/
│   │   │   ├── Characters/
│   │   │   ├── Stats/
│   │   │   ├── Movement/
│   │   │   ├── Combat/
│   │   │   ├── Projectiles/
│   │   │   ├── Experience/
│   │   │   ├── Cards/
│   │   │   ├── Skills/
│   │   │   ├── Elements/
│   │   │   ├── Revival/
│   │   │   ├── Boss/
│   │   │   └── Bots/
│   │   │
│   │   ├── Networking/
│   │   │   ├── Transport/
│   │   │   ├── Discovery/
│   │   │   ├── Commands/
│   │   │   ├── Snapshots/
│   │   │   └── Synchronization/
│   │   │
│   │   ├── Presentation/
│   │   │   ├── Camera/
│   │   │   ├── Input/
│   │   │   ├── UI/
│   │   │   ├── Animation/
│   │   │   ├── VFX/
│   │   │   └── Audio/
│   │   │
│   │   ├── Bootstrap/
│   │   ├── Data/
│   │   ├── Prefabs/
│   │   ├── Scenes/
│   │   ├── Art/
│   │   ├── Audio/
│   │   ├── Editor/
│   │   ├── Developer/
│   │   └── Tests/
│   │       ├── EditMode/
│   │       ├── PlayMode/
│   │       ├── Integration/
│   │       └── Performance/
│   │
│   └── ThirdParty/
│
├── Packages/
└── ProjectSettings/
```

Đây là sơ đồ đích. Khi triển khai sẽ tạo từng thư mục theo nhu cầu thực tế để tránh phát sinh hàng loạt file và lớp trống.

#### 6.3.2. Luồng hoạt động kiến trúc

```text
                    BOOTSTRAP
                         │
                 Khởi tạo hệ thống
                         │
        ┌────────────────┼────────────────┐
        ▼                ▼                ▼
       CORE           SESSION        NETWORKING
        │                │                │
        └────────────────┼────────────────┘
                         ▼
                     GAMEPLAY
                         │
            ┌────────────┼────────────┐
            ▼            ▼            ▼
          INPUT          AI       NETWORK INPUT
            └────────────┼────────────┘
                         ▼
                 Xử lý hành động
                         │
                         ▼
                  Trạng thái chuẩn
                         │
            ┌────────────┴────────────┐
            ▼                         ▼
       Đồng bộ mạng             PRESENTATION
                                      │
                             ┌────────┼────────┐
                             UI      VFX     Audio
```

##### Nguyên tắc phụ thuộc

- `Core` không phụ thuộc gameplay, UI hoặc mạng.
- `Gameplay` sử dụng C# thuần cho những phép tính và luật có thể kiểm thử độc lập.
- `Networking` chịu trách nhiệm truyền dữ liệu và chuyển yêu cầu vào bộ xử lý chung.
- `Presentation` chịu trách nhiệm hiển thị.
- `Bootstrap` khởi tạo và kết nối các module.
- Bot và người thật dùng chung hệ thống xử lý hành động.

Sử dụng Assembly Definition (`.asmdef`) để kiểm soát phụ thuộc giữa các module và hạn chế việc biên dịch lại không cần thiết.

---

#### 6.3.3. Những thành phần nền cần viết đầu tiên

| Thành phần dự kiến | Trách nhiệm | Ưu tiên |
|---|---|---|
| `PlayerId` | Định danh người chơi | P0 |
| `MatchId` | Định danh trận đấu | P0 |
| `EntityId` | Định danh đối tượng | P0 |
| `GameClock` | Thời gian logic chung | P0 |
| `GameRandom` | Nguồn ngẫu nhiên có thể kiểm thử | P0 |
| `GameConfig` | Cấu hình game | P0 |
| `GameCommand` | Mô tả yêu cầu hành động | P0 |
| `GameState` | Trạng thái cần quản lý | P0 |
| `MatchStateMachine` | Điều khiển các giai đoạn trận đấu | P0 |
| `GameLogger` | Nhật ký sự kiện và lỗi | P0 |
| `ObjectPool` | Tái sử dụng vật thể Unity | P1 |
| `SaveSettings` | Lưu thiết lập người chơi | P1 |

Tên lớp ở đây mô tả trách nhiệm dự kiến, chưa phải quyết định bắt buộc phải tạo đủ từng lớp.

##### Tại sao GameRandom rất quan trọng?

Game chúng ta có nhiều yếu tố ngẫu nhiên:

- Rút bài.
- Phẩm chất thẻ.
- Chọn kỹ năng K2 bị mất.
- Vị trí EXP.
- Vị trí Boss.
- Thời gian Boss.
- Tim và tế đàn.
- Hành vi Bot.

Host sẽ quản lý các quyết định ngẫu nhiên ảnh hưởng đến gameplay.

```text
                      GameRandom
                           │
        ┌──────────┬───────┼────────┬──────────┐
        ▼          ▼       ▼        ▼          ▼
      Cards       K2      EXP      Boss       Bots
```

Nên tách các luồng ngẫu nhiên theo mục đích để việc thêm một hiệu ứng hoặc thay đổi hành vi Bot không vô tình làm thay đổi kết quả rút bài.

##### Tại sao GameClock quan trọng?

Tất cả các cơ chế thời gian cần có nguồn thời gian chuẩn:

- Cooldown K1, K2.
- Thời gian tồn tại đạn.
- Thời gian đếm ngược.
- Thời gian kích hoạt Boss.
- Tế đàn.
- Thời gian hồi sinh.
- Hiệu ứng trạng thái.

Điều này giúp chúng ta có thể tua nhanh game để test mà không phải thực sự chờ vài phút mỗi lần.

---

### 6.4. KIỂM CHỨNG KẾT NỐI LAN VÀ ANDROID SỚM

Ngay sau khi có khung tối thiểu, mình muốn làm một bản kiểm chứng kỹ thuật nhỏ.

Đây sẽ là cột mốc đầu tiên khi bạn cho phép bắt đầu code.

```text
Điện thoại A                  Điện thoại B
┌──────────────────┐         ┌──────────────────┐
│ HOST             │         │ CLIENT           │
│                  │         │                  │
│     ●       ■    │   LAN   │     ●       ■    │
│                  │ ←─────→ │                  │
│                  │         │                  │
│   (Joystick)     │         │   (Joystick)     │
└──────────────────┘         └──────────────────┘
```

##### Chức năng cần có

1. Build APK Android.
2. Tạo Host.
3. Nhập IP để tham gia.
4. Hiển thị hai nhân vật hình khối đơn giản.
5. Điều khiển từng nhân vật.
6. Đồng bộ vị trí.
7. Hiển thị Ping và FPS.
8. Ngắt kết nối và kết nối lại.

##### Tiêu chí nghiệm thu

- [ ] Hai máy kết nối được khi không có Internet.
- [ ] Máy A điều khiển đúng nhân vật A.
- [ ] Máy B điều khiển đúng nhân vật B.
- [ ] Hai máy nhìn thấy chuyển động của nhau.
- [ ] Không điều khiển được nhân vật của người khác.
- [ ] Không xuất hiện nhân vật trùng.
- [ ] Chạy thử liên tục 15 phút.
- [ ] Galaxy A12 có thể làm cả Host và Client.
- [ ] Thử được qua router và điểm phát Wi-Fi tương thích.

Đây là rủi ro kỹ thuật lớn nhất cần giải quyết sớm. Nếu để tới cuối mới thử LAN thì chi phí sửa kiến trúc có thể rất cao.

---

### 6.5. HỆ THỐNG PHÒNG VÀ MULTIPLAYER

#### 6.5.1. Vòng đời phòng chơi

```text
OFFLINE
   │
   ▼
MAIN MENU
   │
   ├── HOST ROOM
   │
   └── JOIN ROOM
          │
          ▼
        LOBBY
          │
          ▼
       COUNTDOWN
          │
          ▼
        LOADING
          │
          ▼
        PLAYING
          │
          ▼
       FINAL DUEL
          │
          ▼
        RESULTS
          │
          ▼
         LOBBY
```

Mỗi trạng thái chỉ cho phép một số hành động nhất định.

Ví dụ người chơi trong trạng thái `LOADING` không được di chuyển, nhặt EXP hoặc sử dụng kỹ năng.

#### 6.5.2. Thứ tự phát triển chức năng mạng

| Thứ tự | Chức năng |
|---:|---|
| 1 | Host và Client qua IP |
| 2 | Quản lý thành viên |
| 3 | Giới hạn phòng 2–7 người |
| 4 | Kiểm tra phiên bản game |
| 5 | UDP Broadcast tìm phòng |
| 6 | Tên phòng và mật khẩu |
| 7 | Chọn nhân vật |
| 8 | Ready và Start |
| 9 | Đồng bộ loading |
| 10 | Giữ chỗ khi mất kết nối |
| 11 | Khôi phục trạng thái |
| 12 | QR Code |
| 13 | Bot điều khiển thay người mất mạng |
| 14 | Chơi lại trong phòng cũ |

Mật khẩu phòng sẽ không được đưa vào gói Broadcast, nhật ký hoặc mã QR công khai. Trước khi dùng mật khẩu thật, cần kiểm tra phương thức xác thực và bảo vệ dữ liệu truyền qua mạng.

#### 6.5.3. Phân chia dữ liệu truyền qua mạng

| Dữ liệu | Phương thức |
|---|---|
| Di chuyển | Unreliable có thứ tự |
| Hướng ngắm | Unreliable có thứ tự |
| Trạng thái vị trí định kỳ | Unreliable |
| Chọn nhân vật | Reliable |
| Chọn thẻ bài | Reliable |
| Xác nhận EXP | Reliable |
| Xác nhận sử dụng kỹ năng | Reliable hoặc lệnh có xác nhận |
| Tử vong | Reliable |
| Hồi sinh | Reliable |
| Kết thúc trận | Reliable |
| Khôi phục toàn bộ trạng thái | Reliable, chia nhỏ khi cần |

##### Mô hình xử lý mạng đề xuất

```text
Client thao tác
      │
      ├── Phản hồi hình ảnh tại máy
      │
      └── Gửi yêu cầu Host
                  │
             Kiểm tra lệnh
                  │
             Xử lý gameplay
                  │
           Cập nhật trạng thái
                  │
           Đồng bộ cho Client
                  │
           Hiệu chỉnh sai lệch
```

Mình sẽ triển khai dự đoán và hiệu chỉnh chuyển động theo từng mức sau khi kiểm tra bản đồng bộ cơ bản. Chưa cần xây dựng một hệ thống rollback hoàn chỉnh ngay trong phiên bản đầu.

---

### 6.6. BẢN ĐỒ, CAMERA VÀ ĐIỀU KHIỂN

#### Thứ tự phát triển

1. Tạo mặt phẳng bản đồ.
2. Tạo tường và biên.
3. Định nghĩa vị trí xuất hiện hợp lệ.
4. Tạo camera theo nhân vật.
5. Tạo joystick trái.
6. Tạo joystick phải.
7. Tạo nút K1 và K2.
8. Hỗ trợ nhiều ngón tay cùng lúc.
9. Điều chỉnh giao diện theo tỷ lệ màn hình.

##### Bộ điều khiển chung

```text
Bàn phím + Chuột ───┐
                     │
Cảm ứng Android ─────┼──→ PlayerInput
                     │         │
Bot AI ──────────────┘         ▼
                        CharacterCommand
                               │
                               ▼
                        Gameplay System
```

Hỗ trợ bàn phím và chuột trên Editor sẽ giúp mình kiểm thử nhanh hơn rất nhiều.

##### Tiêu chí nghiệm thu

- Nhân vật di chuyển 360°.
- Di chuyển và ngắm độc lập.
- Không xuyên tường khi chạy nhanh.
- Có thể quan sát đối thủ sau tường.
- Camera luôn theo đúng nhân vật của máy.
- Camera không tự xoay.
- Không có minimap.
- Không có vòng bo.
- UI không bị che bởi camera trước hoặc vùng khuyết màn hình.

---

### 6.7. HỆ THỐNG NHÂN VẬT VÀ CHỈ SỐ

#### 6.7.1. Khung dữ liệu

```text
Character Definition
├── ID
├── Tên hiển thị
├── Hình đại diện
├── Model
├── Chỉ số cơ bản
├── Đòn đánh thường
├── K1
└── Animation
```

Mình đề xuất sử dụng **ScriptableObject** cho các định nghĩa nhân vật và kỹ năng trong Unity.

Dữ liệu đang thay đổi trong trận đấu sẽ được lưu riêng cho từng người chơi, tránh sửa nhầm dữ liệu gốc.

```text
CharacterDefinition
       │
       ├── Player A → Runtime Stats A
       ├── Player B → Runtime Stats B
       └── Bot C    → Runtime Stats C
```

Điều này đặc biệt quan trọng vì game cho phép mọi người chọn trùng nhân vật.

#### 6.7.2. Hệ thống 19 chỉ số

Xây dựng đầy đủ bộ chỉ số đã chốt tại bước 4.9.

```text
Chỉ số gốc
    │
    ▼
Cộng thuộc tính cố định
    │
    ▼
Cộng hiệu ứng phần trăm
    │
    ▼
Áp dụng hiệu ứng đặc biệt
    │
    ▼
Áp dụng lõi phá luật
    │
    ▼
Chỉ số cuối cùng
```

Thứ tự tính cụ thể phải quy định nhất quán cho từng loại chỉ số.

Ví dụ sát thương gốc 100, nhận 2 thẻ tăng 10% sát thương gốc thì kết quả là 120.

Chỉ cập nhật lại các chỉ số có thay đổi khi nhận thẻ, hết hiệu ứng hoặc hồi sinh để giảm tải CPU.

---

### 6.8. HỆ THỐNG CHIẾN ĐẤU

Chúng ta nên làm bộ xử lý chiến đấu chung trước khi viết từng kỹ năng.

```text
       Nguồn gây sát thương
                │
     ┌──────────┼───────────┐
     ▼          ▼           ▼
 Đánh thường    K1          K2
     └──────────┼───────────┘
                ▼
        Damage Calculator
                │
        Kiểm tra mục tiêu
                │
          Tính chí mạng
                │
          Tính phòng thủ
                │
        Áp dụng sát thương
                │
         Kiểm tra tử vong
```

#### Các module cần xây dựng

| Module | Chức năng |
|---|---|
| Health | Quản lý máu |
| Damage | Tính sát thương |
| Critical | Xử lý chí mạng |
| Defense | Giáp và giảm sát thương |
| LifeSteal | Hút máu |
| Projectile | Đạn bay |
| HitDetection | Phát hiện trúng đòn |
| AreaDamage | Sát thương diện rộng |
| StatusEffect | Hiệu ứng trạng thái |
| Cooldown | Thời gian hồi chiêu |
| Targeting | Xác định mục tiêu |

##### Các loại hành vi tấn công cần làm trước

- Projectile — Bắn đạn.
- Melee — Chém cận chiến.
- Area — Gây sát thương vùng.
- Dash — Lướt.
- Shield — Tạo khiên.
- Damage Over Time — Sát thương theo thời gian.
- Slow — Làm chậm.
- Stun — Làm choáng.

Sau này nhiều kỹ năng sẽ được tạo bằng cách kết hợp các hành vi nền này.

Ví dụ:

```text
Cầu lửa
├── Projectile
├── AreaDamage
└── DamageOverTime

Mũi tên băng
├── Projectile
└── Slow

Lướt sấm sét
├── Dash
├── AreaDamage
└── Stun
```

Đúng với triết lý tận dụng khung code đã chốt tại bước 3.

---

### 6.9. HỆ THỐNG EXP VÀ THĂNG CẤP

#### Trách nhiệm

- Tính lượng EXP nền.
- Sinh hạt tại vị trí hợp lệ.
- Quản lý ID của từng hạt.
- Kiểm tra phạm vi hút.
- Xử lý tranh chấp khi nhiều người nhặt cùng lúc.
- Tính hiệu ứng bị động.
- Cộng cấp.
- Lưu lượt chọn bài.
- Khôi phục trạng thái khi reconnect.

##### Giải pháp tối ưu đề xuất

```text
Host
├── Bảng dữ liệu EXP
│   ├── ID
│   ├── Vị trí
│   ├── Giá trị
│   └── Trạng thái
│
└── Đồng bộ sự kiện thu thập
             │
             ▼
Client
├── Hiển thị tinh thạch
├── Hiệu ứng hút
└── Hiệu ứng biến mất
```

Không cần tạo một NetworkObject độc lập cho từng hạt EXP nếu có thể quản lý bằng bảng dữ liệu chung và ID.

Ví dụ có 1.000 hạt EXP thì chúng ta tránh việc duy trì 1.000 đối tượng mạng liên tục cập nhật trạng thái riêng.

##### Tiêu chí nghiệm thu

- Không nhân đôi EXP.
- Không cộng sai khi có buff.
- Không sinh hạt trong tường.
- Không tự tái sinh tài nguyên.
- Làm mới đúng một lần khi Boss xuất hiện.
- Client kết nối lại nhận đúng danh sách hạt còn tồn tại.

---

### 6.10. HỆ THỐNG THẺ BÀI

Đây là nơi áp dụng thiết kế Data-Driven mạnh nhất.

```text
Card Database
├── Card ID
├── Tên
├── Mô tả
├── Icon
├── Phẩm chất
├── Loại thẻ
├── Trọng số
├── Hiệu ứng
├── Quy tắc cộng dồn
└── Quy tắc khi chết
```

#### Thứ tự triển khai

1. Kho dữ liệu thẻ.
2. Rút 3 lá ngẫu nhiên.
3. Chọn 1 lá.
4. Tích trữ lượt nâng cấp.
5. Bảng độ hiếm.
6. Kỹ năng bị động.
7. Cộng dồn chỉ số.
8. Thay đổi xác suất bằng thẻ May mắn.
9. Bảo hiểm K2.
10. Legendary phá luật.
11. Xử lý xóa hoặc giữ thẻ khi hồi sinh.
12. Đồng bộ kết quả với Host.

##### Quy mô thẻ bài cho từng phiên bản

| Nội dung | Bản kiểm chứng | Alpha | Beta |
|---|---:|---:|---:|
| Thẻ bị động | 5 | 20 | 40+ |
| Thẻ K2 | 3 | 12 | 24+ |
| Legendary | 1 | 3 | 8+ |
| Nhân vật | 2 | 4 | 7+ |

Đây là mục tiêu phát triển nội dung đề xuất, có thể điều chỉnh theo tốc độ sản xuất và cân bằng.

---

### 6.11. HỆ THỐNG KỸ NĂNG K1 VÀ K2

Đây là hệ thống đặc trưng của game. Mình sẽ dành riêng một giai đoạn phát triển.

**Phạm vi đã chốt:** K2 kích hoạt đồng thời danh sách kỹ năng độc lập. Mỗi kỹ năng thực thi hành vi và hiệu ứng riêng; không ghép các kỹ năng thành một kỹ năng mới. Ví dụ, cầu lửa + lốc xoáy tạo hai kỹ năng cùng xuất hiện, không tạo lốc lửa. Bộ quản lý chuỗi chỉ quản lý việc thêm/thay kỹ năng theo hệ, kích hoạt chung, hồi chiêu và tiêu hao theo luật K2.

#### 6.11.1. Cấu trúc kỹ năng

```text
Skill Definition
├── Skill ID
├── Tên
├── Icon
├── Element
├── Base Cooldown
├── Damage
├── Range
├── Duration
├── Targeting
├── Effect List
├── VFX
└── SFX
```

#### 6.11.2. Bộ quản lý chuỗi K2

```text
K2 Chain
├── Nguyên tố chủ đạo
├── Danh sách kỹ năng
├── Số lượng kỹ năng
├── Thời gian hồi
├── Tổng hiệu ứng giảm hồi
└── Trạng thái sẵn sàng
```

##### Luồng nhận kỹ năng

```text
            Nhận kỹ năng mới
                    │
              K2 đang trống?
               /          \
             Có           Không
              │              │
        Tạo chuỗi mới    So hệ chủ đạo
                           /       \
                    Tương thích   Xung khắc
                         │             │
                    Thêm skill     Xóa chuỗi
                                       │
                                 Thêm skill mới
                                       │
                                 Thêm 1 random
```

##### Luồng kích hoạt K2

```text
             Người chơi bấm K2
                      │
             Host kiểm tra lệnh
                      │
          Kiểm tra chuỗi và cooldown
                      │
             Chụp trạng thái chuỗi
                      │
           Kích hoạt các kỹ năng
                      │
           Tính cooldown áp dụng
                      │
             Tiêu hao ngẫu nhiên
                      │
             Đồng bộ kết quả
```

##### Nguyên tắc kỹ thuật

- Không giới hạn cứng số kỹ năng theo luật gameplay.
- Không tự kích hoạt vô hạn khi hồi chiêu bằng 0.
- Không xử lý hai lần cùng một lệnh.
- Host quyết định kỹ năng nào bị mất.
- Client nhận kết quả cuối cùng từ Host.
- Giới hạn hiệu ứng trang trí độc lập với sát thương.
- Tránh cấp phát bộ nhớ mới liên tục khi sử dụng chuỗi lớn.

---

### 6.12. HỆ THỐNG TỬ VONG VÀ HỒI SINH

```text
ALIVE
  │
 HP = 0
  │
  ├── Còn quyền hồi sinh phù hợp
  │             │
  │           GHOST
  │          /     \
  │       HEART    ALTAR
  │          \     /
  │           REVIVE
  │             │
  │           ALIVE
  │
  └── Hết quyền hồi sinh
                │
            ELIMINATED
                │
             SPECTATOR
```

##### Thành phần phải triển khai

- Quản lý trạng thái sống/chết.
- Giới hạn một lần hồi sinh mỗi phương thức.
- Chế độ linh hồn.
- Sinh tim.
- Sinh tế đàn.
- Điều kiện kích hoạt tế đàn.
- Reset chỉ số và kỹ năng.
- Áp dụng Legendary.
- Xem người chơi khác.
- Đồng bộ lại số mạng và quyền hồi sinh.

Đặc biệt cần kiểm thử tình huống người chơi bị hạ trong lúc đang nhặt EXP, chọn thẻ hoặc tung K2.

---

### 6.13. BOSS VÀ FINAL DUEL

#### Boss System

```text
Chưa xuất hiện
      │
Đến thời điểm ngẫu nhiên
      │
Sinh Boss tại vị trí hợp lệ
      │
      ├── Hiện icon toàn bản đồ
      ├── Bổ sung EXP
      └── Kích hoạt AI Boss
                  │
               Boss chết
                  │
        Người kết liễu +1 cấp
                  │
          Khóa sinh Boss lần 2
```

#### Final Duel System

- Liên tục cập nhật số người sống theo sự kiện thay đổi trạng thái.
- Tính cả Bot.
- Không tính Boss hoặc linh hồn.
- Khi chỉ còn hai người, hiển thị hướng đối thủ.
- Dừng sinh tim và tế đàn.
- Giữ nguyên diện tích bản đồ.
- Không tạo vòng bo.

##### Dùng chung hệ thống chỉ hướng

```text
Directional Indicator
├── Boss Indicator
└── Final Duel Indicator
```

Cả Boss và Final Duel sử dụng chung bộ tính hướng, vị trí giao với cạnh màn hình và quy tắc tránh che khuất UI.

---

### 6.14. HỆ THỐNG BOT AI

Mình đề xuất phát triển Bot theo từng cấp độ phức tạp.

| Phiên bản | Chức năng |
|---|---|
| Bot V0 | Đứng yên làm mục tiêu test |
| Bot V1 | Di chuyển ngẫu nhiên |
| Bot V2 | Tìm và thu thập EXP |
| Bot V3 | Tìm đường tránh tường |
| Bot V4 | Tấn công người chơi |
| Bot V5 | Sử dụng K1 và K2 |
| Bot V6 | Lựa chọn thẻ bài |
| Bot V7 | Né tránh và bỏ chạy |
| Bot V8 | Săn Boss |
| Bot V9 | Hồi sinh bằng tim và tế đàn |
| Bot V10 | Tính cách và chiến thuật riêng |

Bot V0 và V1 sẽ được làm sớm ngay sau phần điều khiển để phục vụ kiểm thử các module tiếp theo.

#### Kiến trúc Bot

```text
          Bot Brain
              │
       Thu thập thông tin
              │
       Đánh giá mục tiêu
              │
       Lựa chọn hành động
              │
        CharacterCommand
              │
     Bộ điều khiển dùng chung
```

##### Tối ưu AI

- Chỉ Host tính toán AI.
- Thử nghiệm quyết định khoảng 5–10 lần/giây.
- Chia thời điểm xử lý giữa các Bot.
- Chỉ tính lại đường đi khi cần thiết.
- Tránh để mọi Bot tìm đường đồng thời mỗi khung hình.
- Bot không được tự cấp EXP hoặc sử dụng kỹ năng miễn hồi chiêu ngoài luật.

---

### 6.15. DEVELOPER MODE — HỆ THỐNG TEST NỘI BỘ

Mình đánh giá đây là phần rất quan trọng vì chúng ta có thể kiểm thử game mà không cần liên tục gọi bạn bè.

Developer Mode sẽ được xây dựng dần cùng từng module.

```text
┌─────────────────────────────────────────────────┐
│             DEVELOPER CONSOLE                   │
├─────────────────────────────────────────────────┤
│ PLAYER                                          │
│ [Bất tử] [Hồi máu] [Tự hủy] [Tăng cấp]          │
│                                                 │
│ EXPERIENCE                                      │
│ [+100 EXP] [+1000 EXP] [Sinh EXP] [Xóa EXP]     │
│                                                 │
│ SKILLS                                          │
│ [Chọn K1] [Thêm K2] [Xóa K2] [Reset CD]         │
│                                                 │
│ CARDS                                           │
│ [Chọn thẻ] [Legendary] [Test xác suất]          │
│                                                 │
│ BOTS                                            │
│ [Thêm Bot] [Xóa Bot] [Đóng băng AI]             │
│                                                 │
│ MATCH                                           │
│ [Sinh Boss] [Tạo tim] [Tế đàn] [Final Duel]     │
│                                                 │
│ PERFORMANCE                                     │
│ FPS: 60     Ping: 12ms     RAM: 245 MB          │
│                                                 │
└─────────────────────────────────────────────────┘
```

Các số liệu trên chỉ là minh họa giao diện.

##### Nguyên tắc

- Chỉ xuất hiện trong bản phát triển.
- Chỉ Host được thay đổi trạng thái trận đấu qua công cụ test.
- Không đưa lệnh gian lận vào bản phát hành.
- Mọi thao tác thử nghiệm đi qua hệ thống gameplay chung khi phù hợp.

---

### 6.16. HOÀN THIỆN ĐỒ HỌA, ANIMATION VÀ ÂM THANH

Mình sẽ chia đồ họa thành ba đợt.

#### Đợt 1 — Graybox

Sử dụng hình khối đơn giản.

```text
Nhân vật      Capsule
Boss          Capsule lớn
Tường         Cube
EXP           Hình tinh thể đơn giản
Đạn           Sphere
Tế đàn        Cylinder
```

Mục đích là kiểm tra gameplay và hiệu năng nền.

#### Đợt 2 — Kiểm chứng phong cách

Nhập một phần nhỏ asset đã chọn ở bước 5:

- 1 nhân vật KayKit.
- 1 model Boss.
- 1 bộ animation.
- 1 hiệu ứng K2.
- 1 bộ UI.
- 1 bộ icon.

Đợt này nên chạy ngay khi có cơ chế điều khiển và đòn đánh đầu tiên, tránh đợi tới cuối mới phát hiện model không phù hợp camera 90°.

#### Đợt 3 — Hoàn thiện mỹ thuật

- Toàn bộ nhân vật.
- Animation riêng.
- K1 và K2.
- Thẻ bài.
- Hiệu ứng Legendary.
- Hiệu ứng thu thập EXP.
- Linh hồn.
- Boss.
- Màn hình chờ.
- Kết quả trận đấu.

#### Các scene chính

| Scene | Chức năng |
|---|---|
| Bootstrap | Khởi tạo hệ thống |
| MainMenu | Menu và cài đặt |
| Lobby | Host, Join, phòng chờ |
| Arena | Trận đấu |
| TestArena | Môi trường kiểm thử nội bộ |

Bảng kết quả có thể triển khai ngay trong Arena dưới dạng giao diện để hạn chế chuyển scene không cần thiết.

#### Âm thanh

| Nhóm | Nội dung |
|---|---|
| UI | Bấm nút, xác nhận, hủy |
| Combat | Đánh thường, trúng đòn |
| Skills | Âm thanh theo nguyên tố |
| EXP | Nhặt EXP, lên cấp |
| Legendary | Âm báo đặc trưng |
| Death | Tử vong, linh hồn |
| Revival | Hồi sinh |
| Boss | Xuất hiện, tấn công, bị hạ |
| Final Duel | Cảnh báo quyết chiến |
| Victory | Chiến thắng |

---

### 6.17. TỐI ƯU HIỆU NĂNG VÀ MẠNG

Đây là công việc xuyên suốt quá trình phát triển, sau đó có một giai đoạn đo tổng thể riêng.

#### 6.17.1. Ngân sách hiệu năng

| Chỉ số | Mục tiêu ban đầu |
|---|---:|
| FPS mục tiêu | 60 |
| Chế độ máy yếu | 30 FPS ổn định |
| Thời gian khung hình 60 FPS | 16,67 ms |
| Thời gian khung hình 30 FPS | 33,33 ms |
| Network Tick Rate | 20 Hz để thử nghiệm |
| Tần suất gửi điều khiển | 15–20 lần/giây khi cần |
| Trễ LAN RTT trong điều kiện tốt | Dưới 30 ms |
| Thời gian vào phòng | Dưới 5 giây |
| RAM ứng dụng | Hướng tới dưới 300 MB nếu khả thi |
| APK | Hướng tới dưới 100 MB |
| Thời gian chơi liên tục | 60 phút |

Những con số này cần đo đạc trên Galaxy A12 thật trước khi xem là tiêu chuẩn phát hành cuối cùng.

#### 6.17.2. Danh sách kỹ thuật tối ưu

##### CPU

- Hạn chế `Update()` riêng trên hàng nghìn đối tượng.
- Tách nhịp xử lý AI và nhịp hiển thị.
- Không tìm toàn bộ đối tượng trong scene mỗi frame.
- Giảm tính toán khoảng cách không cần thiết.
- Không tính lại chỉ số nhân vật nếu dữ liệu không thay đổi.

##### RAM

- Object Pooling.
- Tái sử dụng danh sách và bộ đệm.
- Tránh tạo chuỗi văn bản liên tục trong gameplay.
- Giải phóng tài nguyên khi đóng phòng.
- Kiểm tra rò rỉ bộ nhớ khi chơi nhiều trận liên tục.

##### GPU

- Texture Atlas.
- Dùng chung material.
- Hạn chế shader phức tạp.
- Hạn chế hiệu ứng trong suốt chồng nhiều lớp.
- Giảm particle trang trí.
- Sử dụng bóng giả.
- Culling đối tượng ngoài camera.

##### Network

- Không truyền dữ liệu trang trí có thể tự dựng tại Client.
- Đồng bộ ID thay vì toàn bộ dữ liệu asset.
- Gửi thay đổi cần thiết.
- Gộp bản tin nhỏ khi phù hợp.
- Loại bỏ lệnh cũ.
- Kiểm tra số thứ tự và mã trận.
- Giới hạn bộ đệm để một Client chậm không ảnh hưởng toàn bộ phòng.

---

### 6.18. KIỂM THỬ TỔNG THỂ

#### Ma trận kiểm thử thiết bị

| Trường hợp | Thiết bị |
|---|---|
| Test logic | Unity Editor |
| Test 2 người LAN | 2 điện thoại |
| Test máy yếu Host | Galaxy A12 + điện thoại khác |
| Test máy yếu Client | Galaxy A12 làm khách |
| Test AI tối đa | 1 điện thoại + 6 Bot |
| Test kết hợp | 3 điện thoại + 4 Bot |
| Test mạng tối đa | 7 điện thoại thật |
| Test hotspot | Một điện thoại phát mạng |
| Test mất Internet | Router không có WAN |

#### Các tình huống Stress Test quan trọng

| ID | Tình huống |
|---|---|
| ST-001 | 7 nhân vật tập trung cùng vị trí |
| ST-002 | 7 nhân vật đồng thời tung 5 kỹ năng K2 |
| ST-003 | Boss xuất hiện đúng lúc toàn bộ người chơi tung K2 |
| ST-004 | Sinh 1.000 hạt EXP |
| ST-005 | 6 Bot cùng tìm đường |
| ST-006 | 7 người cùng chọn một nhân vật |
| ST-007 | 7 người cùng có Legendary |
| ST-008 | Giảm hồi chiêu đạt 300% |
| ST-009 | Hai người cuối chết đồng thời |
| ST-010 | Mất 5% gói tin |
| ST-011 | Độ trễ dao động 20–200 ms |
| ST-012 | Mất Wi-Fi rồi kết nối lại |
| ST-013 | Host chuyển ứng dụng rồi quay lại |
| ST-014 | Chơi 20 trận liên tục |
| ST-015 | Tạo và đóng phòng 30 lần |

##### Điều kiện đạt

- Không crash.
- Không treo trận đấu.
- Không nhân đôi EXP.
- Không nhân đôi kỹ năng.
- Không tăng số mạng ngoài luật.
- Không có hai kết quả chiến thắng khác nhau giữa các máy.
- Không phát sinh bộ nhớ tăng liên tục sau mỗi ván.
- Khi điều kiện mạng vượt khả năng phục hồi, game phải thông báo và kết thúc phiên đúng cách.

---

### 6.19. ĐÓNG GÓI VÀ QUẢN LÝ PHIÊN BẢN

#### Các loại Build

| Bản build | Mục đích |
|---|---|
| Development | Debug, Developer Mode |
| Internal Test | Test nội bộ trên điện thoại |
| Alpha | Đầy đủ vòng chơi cơ bản |
| Beta | Test cân bằng và nhiều người thật |
| Release Candidate | Kiểm tra trước phát hành |
| Release | Bản hoàn chỉnh |

##### Cấu trúc lưu Build

```text
Builds/
├── Android/
│   ├── Development/
│   ├── Alpha/
│   ├── Beta/
│   └── Release/
│
├── Windows/
│   └── Development/
│
└── Reports/
    ├── TestResults/
    ├── Performance/
    └── Network/
```

##### Lộ trình phiên bản

| Phiên bản | Chức năng đạt được |
|---|---|
| 0.0.1 | Build Android thành công |
| 0.0.2 | Kết nối LAN hai máy |
| 0.0.3 | Di chuyển, joystick, camera |
| 0.0.4 | Phòng chờ và chọn nhân vật |
| 0.0.5 | Chiến đấu cơ bản |
| 0.0.6 | EXP và lên cấp |
| 0.0.7 | Thẻ bị động |
| 0.0.8 | Chuỗi K2 |
| 0.0.9 | Tử vong và hồi sinh |
| 0.1.0 | Chơi được một trận hoàn chỉnh |
| 0.2.0 | Bot AI |
| 0.3.0 | Boss và Final Duel hoàn chỉnh |
| 0.4.0 | Đồ họa và âm thanh chính |
| 0.5.0 | Mở rộng nhân vật và thẻ bài |
| 0.6.0 | Hoàn thiện reconnect, QR và kiểm thử LAN nhiều máy |
| 0.7.0 | Tối ưu Galaxy A12 |
| 0.8.0 | Beta kiểm thử cân bằng |
| 0.9.0 | Release Candidate |
| 1.0.0 | Bản phát hành đầu tiên |

Bản thử nội bộ sử dụng APK. Nếu sau này đưa lên Google Play thì chuẩn bị Android App Bundle và quy trình ký ứng dụng riêng. [Unity Android Build](https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/android/building-and-delivering/build-process).

---

### 6.20. QUY TẮC BẢO TRÌ VÀ PHÁT TRIỂN LÂU DÀI

#### Quản lý Git

```text
main
 │
 ├── feature/core-system
 ├── feature/lan-network
 ├── feature/character
 ├── feature/combat
 ├── feature/experience
 ├── feature/card-system
 ├── feature/k2-system
 ├── feature/bot-ai
 ├── feature/boss
 └── fix/reconnect
```

##### Những thứ đưa vào Git

- Assets và file `.meta`.
- Packages.
- ProjectSettings.
- Mã nguồn.
- Test.
- Tài liệu.
- File cấu hình cần thiết.

##### Những thứ không đưa vào Git

- Library.
- Temp.
- Logs.
- Obj.
- Build dung lượng lớn.
- Cache.
- Mật khẩu.
- Keystore và khóa bí mật.
- Asset bên thứ ba không được phép phân phối lại qua kho mã công khai.

#### Quy tắc hoàn thành chức năng

Mỗi chức năng chỉ được đánh dấu hoàn thành khi:

- [ ] Có mô tả yêu cầu.
- [ ] Có tiêu chí nghiệm thu.
- [ ] Có test tương ứng.
- [ ] Kiểm tra khả năng tái sử dụng code cũ.
- [ ] Không tạo logic trùng.
- [ ] Không tạo phụ thuộc vòng.
- [ ] Chạy đúng trên Editor.
- [ ] Kiểm tra Android với chức năng liên quan.
- [ ] Kiểm tra Host và Client với chức năng mạng.
- [ ] Không phát sinh lỗi mới.
- [ ] Có xử lý trường hợp bất thường.
- [ ] Cập nhật tài liệu khi thay đổi kiến trúc hoặc luật.
- [ ] Lưu phiên bản Git.

---

### 7. DỰ KIẾN THỜI GIAN TRIỂN KHAI

Nếu tính theo một lập trình viên làm toàn thời gian, có sự hỗ trợ của AI, sử dụng asset có sẵn và dành thời gian kiểm thử thiết bị thật, mình dự trù như sau.

| Giai đoạn | Ngày công dự kiến |
|---|---:|
| Chuẩn bị môi trường | 1–2 |
| Khung test và kiến trúc | 4–6 |
| LAN và phòng chơi | 6–10 |
| Camera, map và điều khiển | 3–5 |
| Nhân vật và chỉ số | 3–5 |
| Chiến đấu cơ bản | 4–7 |
| EXP, thăng cấp và thẻ bài | 5–8 |
| K1, K2 và nguyên tố | 7–12 |
| Hồi sinh và linh hồn | 3–5 |
| Boss và Final Duel | 3–5 |
| Bot AI | 5–10 |
| Developer Mode | 2–4 |
| Đồ họa, UI và âm thanh | 8–15 |
| Tối ưu mạng và hiệu năng | 5–10 |
| Kiểm thử và sửa lỗi | 7–15 |
| Đóng gói | 1–3 |
| **Tổng** | **67–122 ngày công** |

Ước tính này dành cho phiên bản tương đối hoàn chỉnh theo phạm vi hiện tại. Bản đầu chơi được với ít nhân vật và kỹ năng mẫu có thể đạt sớm hơn đáng kể.

---

### 8. KẾ HOẠCH 10 NGÀY ĐẦU TIÊN

Đây là thứ tự mình thực sự muốn triển khai sau khi bạn thông qua kế hoạch.

| Ngày | Công việc | Đầu ra |
|---|---|---|
| 1 | Kiểm tra Unity, Android SDK, IDE, Git | Môi trường sẵn sàng |
| 2 | Tạo project URP và build APK rỗng | APK chạy được trên điện thoại |
| 3 | Thiết lập cấu trúc project và Test Framework | Chạy được bộ test đầu tiên |
| 4 | Viết test và triển khai ID, Clock, Random, Config | Core hoạt động |
| 5 | Viết test phòng, thành viên, vòng đời trận | Session cơ bản |
| 6 | Tích hợp NGO và Unity Transport | Host/Client trong Editor |
| 7 | Kết nối IP trực tiếp hai điện thoại | LAN Android chạy được |
| 8 | Camera, joystick, nhân vật hình khối | Điều khiển được trên điện thoại |
| 9 | Đồng bộ chuyển động và hiển thị Ping | Hai người nhìn thấy nhau |
| 10 | Kiểm thử mất mạng, tạo lại phòng và hiệu năng | Báo cáo kỹ thuật đầu tiên |

Đây là mục tiêu tiến độ, có thể thay đổi nếu gặp lỗi tương thích Android hoặc mạng trên thiết bị thật.

---

### 9. NHỮNG QUYẾT ĐỊNH CẦN GIẢI QUYẾT TRƯỚC KHI CODE TỪNG MODULE

Trong lúc đọc `contexttree.md`, mình thấy vẫn còn một số luật cần hoàn thiện.

| Vấn đề | Cần chốt trước |
|---|---|
| Chọn phiên bản Unity và URP | Khởi tạo project |
| Quyền điều khiển khi mất mạng | Reconnect |
| Thả joystick phải có tự đánh không | Combat |
| Công thức tính giáp và sát thương | Combat |
| Kích thước bản đồ và camera | Arena |
| Bảng tăng EXP từng cấp | Experience |
| Bảng tương khắc nguyên tố | K2 |
| Mất nguyên tố chủ đạo xử lý thế nào | K2 |
| Thay đổi chuỗi khi đang cooldown | K2 |
| Bảo hiểm sau lượt thứ 10 | Cards |
| Bảo hiểm sau hồi sinh | Cards |
| Hai người chết cùng lúc | Match Result |
| Trận chỉ có hai người từ đầu | Revival |
| Thời điểm Boss xuất hiện | Boss |
| Người mất mạng quá 30 giây | Session |

Chúng ta có thể giải quyết lần lượt trước khi phát triển từng module. Không cần chờ hoàn thiện tất cả luật gameplay mới bắt đầu xây dựng nền tảng kỹ thuật.

---

### 10. KẾT LUẬN — NÊN BẮT ĐẦU TỪ ĐÂU?

Nếu mình trực tiếp phụ trách lập trình dự án này, mình sẽ ưu tiên theo thứ tự:

```text
01. Môi trường phát triển
             ↓
02. Git và quản lý phiên bản
             ↓
03. Test Framework
             ↓
04. Core Architecture
             ↓
05. Session và Game State
             ↓
06. Android Build
             ↓
07. LAN hai máy
             ↓
08. Camera và điều khiển
             ↓
09. Chiến đấu cơ bản
             ↓
10. EXP và thăng cấp
             ↓
11. Thẻ bài và K2
             ↓
12. Trận đấu hoàn chỉnh
             ↓
13. Bot và Developer Mode
             ↓
14. Đồ họa chính thức
             ↓
15. Tối ưu và phát hành
```

**Cột mốc quan trọng đầu tiên của dự án sẽ là hai chiếc điện thoại Android, không có Internet, cùng kết nối vào một bản đồ, mỗi máy điều khiển một nhân vật và nhìn thấy nhau di chuyển ổn định.**

Khi đạt cột mốc này, chúng ta đã kiểm chứng được nền móng kỹ thuật quan trọng nhất để tiếp tục phát triển toàn bộ ý tưởng gameplay.

## Các quyết định còn mở

- Bảng tương khắc giữa các hệ và cách xác định hệ chủ đạo khi kỹ năng chủ đạo bị tiêu hao ngẫu nhiên.
- Xác nhận mốc tính hồi chiêu K2 trước hay sau khi tiêu hao, công thức phạt kỹ năng cuối và cách xử lý khi chuỗi thay đổi trong lúc hồi.
- Quy tắc bảo hiểm K2 sau lượt 10, sau khi hồi sinh và khi dùng thẻ đổi bài.
- Chốt tỷ lệ phẩm chất, mức tăng may mắn, hiệu ứng của từng lõi và cách xử lý khi nhiều lõi cùng thay đổi một quy tắc.
- Danh sách nhân vật, chỉ số gốc, đòn đánh, K1 và cách áp dụng các thẻ liên quan đến đạn cho nhân vật cận chiến.
- Cách tấn công khi thả joystick phải, thông số EXP và biện pháp cân bằng.
- Số tim cần nhặt, thời gian kích hoạt tế đàn, giới hạn thời gian làm ma và bảo hộ sau hồi sinh.
- Nếu bắt đầu với đúng 2 người tham chiến, áp dụng chỉ hướng ngay. Cần bàn riêng thời điểm khóa hồi sinh, cách xử lý linh hồn, tim và tế đàn đã có, cùng trường hợp hai người cuối bị hạ đồng thời.
- Cách xử lý nếu một máy tải bản đồ quá lâu hoặc khách chưa quay lại khi hết thời gian Bot điều khiển thay.
- Kích thước bản đồ, tầm camera, cách xử lý ở biên và tương tác của đạn, kỹ năng, linh hồn với tường.
- Lượng EXP nền và phần cộng mỗi người, các kỹ năng bị động, thời điểm Boss có thể xuất hiện và cách giữ tiến độ EXP khi nhận thưởng một cấp.
- Chọn hệ kết xuất Unity, kiểm tra giấy phép và khả năng phối hợp của các gói cụ thể, đo mục tiêu FPS ở mục 5.9 và chốt thông số đồng bộ sau khi thử trên máy thật.
