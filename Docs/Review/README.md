# Kiểm tra ván đấu trước bản 1.0 nội bộ

[Lộ trình thực thi](../../theCompany/ROADMAP_TO_V1.md) · [Tiến độ BA](../../theBA/readmetree.md) · [Kế hoạch BA](../../theBA/readmeplan.md)

Mỗi mốc có thể tiếp tục sau khi các kiểm thử khả thi đạt. Nếu gặp lỗi, sửa và chạy lại đúng tình huống đó. Giữ nguyên kết quả chưa đo trên điện thoại ở trạng thái chờ. Khi có phản hồi mới, ghi phiên bản APK, vai trò Host hoặc Client, trạng thái phòng và thao tác ngay trước khi lỗi xảy ra.

## Những gì đã quan sát trên điện thoại

| Bản | Đã xác nhận | Còn cần kiểm tra |
|---|---|---|
| 2.6 | Hai điện thoại vào cùng phòng, hiển thị đúng hai người, di chuyển mượt theo người thử | Kết nối lại sau gián đoạn và tải 7 máy |
| 3.0 | Vào trận được sau READY và START. Chủ dự án báo Host di chuyển giật mạnh | So với 3.1 trên cùng hai máy. Hai ảnh 201909 và 201912 là Lobby, không dùng đo hiệu năng khi chiến đấu |
| 3.1 | EditMode 77/77 và PlayMode 7/7, gồm cập nhật vị trí Host giữa hai lần gửi mạng | Độ mượt trên Android, đặc biệt khi vừa di chuyển vừa ngắm |

## Đường kiểm tra ưu tiên

1. **Host bị khựng.** Trên cùng một sân và cùng cặp máy, chọn hai Xạ thủ. Sau khi hiện Playing, đi ngang sát tường, vừa chạy vừa đổi hướng ngắm, rồi bắn liên tục. Lặp lại khi đổi máy làm Host. Ghi FPS, khung hình lâu nhất, số khung chậm, lúc khựng và việc tường có nhảy trên màn hình hay không. Phân biệt khựng khi đứng một mình với khựng khi Client kết nối.
2. **Hai người trên PC.** Hai tiến trình có ID khác nhau vào cùng phòng qua UDP. Thử trùng nhân vật, Ready, Start, chặn đạn bằng tường, sát thương theo cả hai chiều, chuyển cửa sổ và kiểm tra không kẹt hướng. Mất kết nối rồi quay lại đúng slot. Rematch và khởi động lại sau khi dừng cả hai. Kiểm tra port còn dùng được.
3. **Tranh EXP.** Hai người chạm cùng hạt trong cùng tick. Một người nhận EXP, cả hai thấy hạt biến mất. Học giả tăng phần thưởng cá nhân, không trừ thêm EXP trên sân. Với 7 người, sân đầu có 4.100 EXP. Nếu còn 600 khi Boss xuất hiện thì bổ sung 3.500 một lần. Nếu sân còn đủ thì bổ sung 0. Người kết liễu được một cấp và giữ phần trăm tiến độ.
4. **K2 trong trận thật.** Dùng Hỏa 6 giây, Lôi 4 giây, Phong 8 giây. Một lần bấm tung cả ba, hồi cơ sở 6 giây. Ép mất Hỏa bằng RNG kiểm thử, Lôi làm chủ đạo và Phong vẫn còn. Gửi lại cùng số thứ tự, không mất thêm chiêu. Thử Hỏa + Phong rồi chọn Băng để kiểm tra thay cả chuỗi. Thử hai bản sao cùng lá và xác minh chỉ một bản bị tiêu hao.
5. **Mạng sống và kết thúc.** Trong phòng có ít nhất 4 người, thử hồi sinh một lần bằng tim và một lần bằng tế đàn. Kiểm tra reset cấp, bài, K2 và ngoại lệ của lõi. Khi còn hai người, cả hai thấy chỉ hướng, không còn hồi sinh. Trận bắt đầu từ hai người vào quyết đấu ngay. Kiểm tra chết cùng tick theo BA 5.2, kể cả đồng hạng.
6. **Chơi một mình và chơi lại.** Host thêm 6 bot, hoàn thành ván, xem kết quả, chơi lại. Không giữ nhầm EXP, số mạng, đạn, kỹ năng, quyền hồi sinh hay Boss của trận trước. Lặp lại với 2 người thật và 5 bot. Kết quả này không thay thế kiểm thử 7 máy.
7. **Khả năng nhận diện.** Trên màn hình nhỏ, hai người chọn cùng nhân vật. Trong pha K2 nhiều hiệu ứng, người thử vẫn chỉ ra được mình ở đâu, vùng nào nguy hiểm và đòn nào đã bị tường chặn. Ghi ảnh trước khi chỉnh sát thương.

## Các lựa chọn tạm thời có thể chỉnh

Ưu tiên BA khi ví dụ cũ khác cấu hình. Xuyên phá tăng góc quét cận chiến, tầm đánh tăng bán kính. Bốn cặp khắc là Hỏa–Băng, Lôi–Phong, Độc–Thổ, Ánh sáng–Bóng tối. Tên Mộc trong bộ thẻ nháp được quy về Độc, Quang và Ám tương ứng với Ánh sáng và Bóng tối.

| Nội dung | Mặc định thử nghiệm | Điều cần quan sát |
|---|---|---|
| Bản sao K2 | Mỗi lần chọn có một ID riêng, cơ hội bị tiêu hao ngang nhau | Hai bản sao và một lá khác tạo ba phần tử, xác suất mất một trong hai bản sao là 2/3 |
| May mắn và Tiên tri | Nhân trọng số Tiên tri, chuẩn hóa, cộng điểm phần trăm May mắn cho Legendary, co các hạng còn lại theo tỷ lệ | Tổng luôn bằng 100%, không sinh trọng số âm, xử lý riêng khi không còn lá hợp lệ |
| Sát thương theo thời gian | Mỗi 0,5 giây theo đồng hồ Host, tính cả phần lẻ | Độc tổng 60% trong 3 giây gây 6 lần 10% trước giảm trừ |
| Khống chế | Cùng loại lấy mức mạnh nhất còn hiệu lực. Thử tối đa 1,5 giây khóa cứng liên tục rồi miễn khóa cứng 0,5 giây | Trói chân vẫn cho đánh và dùng kỹ năng. Thử nhiều hiệu ứng nối đuôi, tránh bị khóa suốt trận |
| Quy mô bộ bài | Thử 12 bị động và 8 K2, sau đó mở rộng theo BA, hướng tới 24 bị động, 16 K2 và 4 lõi | Không coi một lá chỉ có tên và biểu tượng là đã có hiệu ứng |

## Xem tiến độ đóng gói

Chạy từ thư mục dự án trên Windows với Python 3.10 trở lên.

```powershell
python -B Tools/build_status.py --watch --verify
```

Công cụ đọc log Android mới nhất tại thời điểm mở, theo dõi đúng lượt đó mỗi 15 giây và kiểm tra CRC cùng hai thư viện IL2CPP khi build thành công. Có thể truyền đường dẫn log cũ để đối chiếu. Số file .o là số file vừa được ghi, không quy thành phần trăm. Nếu Unity bị dừng trước khi ghi kết quả, dùng Ctrl+C để ngừng theo dõi. Công cụ không khởi động Unity và không kiểm tra chữ ký hay khả năng chơi trên thiết bị.
