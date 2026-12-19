# Bộ thẻ ban đầu

Trạng thái: bản đề xuất được lưu để tiếp tục thiết kế; thông số thử nghiệm, chưa phải cân bằng chính thức.

Nguồn luật chung: [contexttree.md — mục 4.8 và 6.11](contexttree.md).

Bộ ban đầu gồm 24 thẻ bị động, 16 kỹ năng K2 và 4 lõi Legendary. Mỗi lá có phẩm chất cố định. Bị động được chọn lại để cộng dồn; đề xuất mỗi loại lõi Legendary chỉ nhận một lần.

## 1. Thẻ bị động

Các mức tăng phần trăm cùng chỉ số cộng với nhau và tính trên chỉ số gốc. Hai lá Sức mạnh cho tổng +20% sát thương đánh thường.

| Thẻ            | Phẩm chất          | Hiệu ứng mỗi lần chọn                                                                                                                                 |
| -------------- | ------------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------- |
| Sức mạnh       | Common · Trắng     | +10% sát thương đánh thường                                                                                                                           |
| Nhanh tay      | Common · Trắng     | +8% tốc đánh                                                                                                                                          |
| Sinh lực       | Common · Trắng     | +12% máu tối đa; hồi thêm đúng lượng máu tối đa vừa tăng                                                                                              |
| Chân nhẹ       | Common · Trắng     | +5% tốc độ chạy                                                                                                                                       |
| Thu gom        | Common · Trắng     | +20% bán kính hút EXP                                                                                                                                 |
| Hồi phục       | Common · Trắng     | Hồi 0,3% máu tối đa mỗi giây                                                                                                                          |
| Giáp nhẹ       | Uncommon · Xanh lá | +5 điểm phần trăm giảm sát thương từ giáp, chịu trần giáp chung 75%                                                                                   |
| Sắc bén        | Uncommon · Xanh lá | +5 điểm phần trăm tỷ lệ chí mạng, tối đa 100%                                                                                                         |
| Đòn hiểm       | Uncommon · Xanh lá | +20 điểm phần trăm sát thương chí mạng                                                                                                                |
| Pháp lực       | Uncommon · Xanh lá | +12% sát thương K1 và các kỹ năng K2                                                                                                                  |
| Tập trung      | Uncommon · Xanh lá | +8 điểm phần trăm giảm hồi chiêu K2, theo công thức K2 trong contexttree.md                                                                           |
| Học giả        | Uncommon · Xanh lá | +10% EXP nhận từ hạt; không làm hạt mất thêm EXP của bản đồ                                                                                           |
| Hút máu        | Rare · Xanh dương  | Hồi máu bằng 3% sát thương thực tế của đòn đánh thường; không tính sát thương vượt lượng máu còn lại của mục tiêu                                     |
| Đa đạn         | Rare · Xanh dương  | Đánh xa: thêm 1 đạn phụ gây 40% sát thương. Cận chiến: thêm 1 đường chém phụ gây 40%; cùng mục tiêu có thể trúng cả chính và phụ                      |
| Xuyên phá      | Rare · Xanh dương  | Đánh xa: đạn thường xuyên thêm 1 mục tiêu. Cận chiến: +12% tầm chém                                                                                   |
| Lan rộng       | Rare · Xanh dương  | +12% kích thước vùng tác động của kỹ năng diện rộng; không tăng khoảng cách lướt                                                                      |
| May mắn        | Rare · Xanh dương  | +0,5 điểm phần trăm tỷ lệ Legendary trên mỗi lá rút: từ 2% lên 2,5%, rồi 3%…                                                                          |
| Nhà sưu tầm    | Rare · Xanh dương  | Nhân trọng số xuất hiện thẻ K2 với 1,25; không thay đổi phẩm chất hay thay thế bảo hiểm K2                                                            |
| Cuồng chiến    | Epic · Tím         | Khi máu dưới 35%: +20% tốc đánh và +10% tốc chạy; hết hiệu lực khi máu đạt lại ngưỡng                                                                 |
| Thợ săn        | Epic · Tím         | +20% sát thương lên người chơi hoặc Bot còn dưới 30% máu                                                                                              |
| Khiên khẩn cấp | Epic · Tím         | Khi máu lần đầu tụt qua ngưỡng 30%, nhận khiên bằng 15% máu tối đa trong 3 giây; hồi nội tại 25 giây. Chọn thêm tăng khiên, không tạo bộ hồi riêng    |
| Dư chấn        | Epic · Tím         | Mỗi lần bấm K2 hợp lệ tạo một sóng quanh bản thân, gây sát thương bằng 40% sát thương đánh thường gốc trong bán kính 2,5 m; chỉ một sóng cho cả chuỗi |
| Con bạc        | Epic · Tím         | Nhận 2 lượt đổi toàn bộ bộ 3 lá chưa chọn. Lượt đổi đã dùng không được hoàn lại                                                                       |
| Tiên tri       | Epic · Tím         | Nhân trọng số Epic với 1,2 và Legendary với 1,1 khi rút bài; chuẩn hóa lại tổng xác suất                                                              |

May mắn cộng trực tiếp tỷ lệ; Tiên tri tác động lên trọng số. Thứ tự tính chung và giới hạn xác suất cần chốt trước triển khai để hiển thị đúng tỷ lệ cuối.

## 2. Kỹ năng K2

K2 tung đồng thời các kỹ năng độc lập, mỗi kỹ năng giữ hành vi và hiệu ứng riêng, không tạo skill mới. Ví dụ Cầu lửa + Lốc xoáy + Tia sét tạo ba kỹ năng cùng thi triển.

Cả chuỗi dùng chung hướng ngắm và thời điểm bấm. Kỹ năng quanh bản thân vẫn xuất hiện quanh bản thân. Các luật thêm/thay chuỗi, hồi chiêu và tiêu hao theo contexttree.md.

Đề xuất 8 hệ, mỗi hệ hai kỹ năng. Bốn cặp khắc dưới đây đang chờ duyệt: Hỏa ↔ Băng, Lôi ↔ Thổ, Phong ↔ Mộc, Quang ↔ Ám.

Quy ước: **P = sát thương kỹ năng cơ sở của nhân vật**. Nếu P = 30 thì 120% P gây 36 sát thương trước giáp. Khoảng cách tính bằng mét trong game.

| Lá K2         | Hệ    | Phẩm chất          | Hiệu ứng                                                                                                                                                            | Hồi gốc |
| ------------- | ----- | ------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------: |
| Cầu lửa       | Hỏa   | Common · Trắng     | Bắn cầu lửa theo hướng ngắm, nổ khi chạm địch hoặc tường; gây 120% P trong bán kính 1,5 m                                                                           |  6 giây |
| Vệt cháy      | Hỏa   | Rare · Xanh dương  | Tạo vệt lửa dài 6 m phía trước, tồn tại 3 giây; gây 35% P mỗi giây lên kẻ đứng trong vùng                                                                           |  9 giây |
| Băng châm     | Băng  | Common · Trắng     | Bắn một mũi băng, gây 90% P và làm chậm 20% trong 1,5 giây                                                                                                          |  6 giây |
| Vòng băng     | Băng  | Rare · Xanh dương  | Nổ băng quanh bản thân bán kính 3 m, gây 80% P và đóng băng mục tiêu 0,5 giây                                                                                       | 10 giây |
| Tia sét       | Lôi   | Common · Trắng     | Phóng tia thẳng dài 7 m; gây 100% P lên mục tiêu đầu tiên, bị tường chặn                                                                                            |  5 giây |
| Sét liên hoàn | Lôi   | Epic · Tím         | Đánh mục tiêu gần hướng ngắm nhất trong 7 m rồi lan tối đa 3 mục tiêu khác, mỗi bước trong 3 m; lần lượt gây 100% / 75% / 55% / 40% P, không đánh lại cùng mục tiêu | 11 giây |
| Thạch tiễn    | Thổ   | Common · Trắng     | Bắn viên đá chậm, gây 140% P và đẩy lùi 0,5 m; không đẩy xuyên tường                                                                                                |  7 giây |
| Địa chấn      | Thổ   | Rare · Xanh dương  | Tạo chấn động hình nón dài 5 m phía trước, gây 110% P và làm chậm 30% trong 1 giây                                                                                  |  9 giây |
| Phong nhận    | Phong | Common · Trắng     | Bắn lưỡi gió xuyên tối đa 3 mục tiêu, mỗi mục tiêu nhận 75% P; bị tường chặn                                                                                        |  5 giây |
| Lốc xoáy      | Phong | Epic · Tím         | Tạo lốc tại điểm ngắm cách tối đa 6 m, bán kính 2 m, tồn tại 2 giây; gây 45% P mỗi giây và kéo nhẹ kẻ địch về tâm                                                   | 12 giây |
| Gai độc       | Mộc   | Uncommon · Xanh lá | Bắn gai gây 60% P khi trúng và thêm tổng 60% P sát thương độc trong 3 giây                                                                                          |  7 giây |
| Rễ trói       | Mộc   | Rare · Xanh dương  | Sau báo hiệu 0,5 giây, mọc rễ tại điểm ngắm cách tối đa 6 m, bán kính 1,5 m; gây 70% P và giữ chân 0,7 giây. Mục tiêu vẫn được đánh và dùng kỹ năng                 | 10 giây |
| Quang tiễn    | Quang | Uncommon · Xanh lá | Bắn tia sáng theo hướng ngắm, xuyên tối đa 2 mục tiêu, mỗi mục tiêu nhận 100% P; bị tường chặn                                                                      |  7 giây |
| Hộ quang      | Quang | Rare · Xanh dương  | Nhận khiên bằng 120% P trong 3 giây; chọn nhiều bản sao cộng lượng khiên, không cộng thời gian                                                                      | 12 giây |
| Ám cầu        | Ám    | Uncommon · Xanh lá | Bắn cầu bóng tối gây 100% P; nếu trúng người chơi hoặc Bot, hồi máu bằng 20% sát thương thực tế gây ra                                                              |  8 giây |
| Hắc vực       | Ám    | Epic · Tím         | Tạo vùng tối tại điểm ngắm cách tối đa 6 m, bán kính 2,5 m, tồn tại 3 giây; gây 30% P mỗi giây và giảm 15% sát thương của kẻ đứng trong vùng                        | 13 giây |

## 3. Lõi Legendary

| Lõi | Phẩm chất | Hiệu ứng đề xuất |
|---|---|---|
| Người hồi quy | Legendary · Vàng | Khi hồi sinh, giữ toàn bộ thẻ bị động và lõi này; vẫn về cấp 1, EXP bằng 0 và mất K2. Không giữ các lõi khác |
| Kẻ chuyển sinh | Legendary · Vàng | Mỗi lần hồi sinh thành công, nhận trong mạng sống đó +30% máu tối đa, +25% sát thương đánh thường và kỹ năng, +10% tốc chạy; lõi tự giữ qua hồi sinh |
| Kho dự trữ | Legendary · Vàng | Mỗi lần dùng K2 có từ 2 kỹ năng trở lên, có 25% cơ hội không mất kỹ năng; hồi chiêu vẫn tính bình thường |
| Song tuyển | Legendary · Vàng | Trong 2 lượt chọn bài tiếp theo, được chọn 2 lá khác vị trí trong bộ 3 lá; chỉ tiêu tốn một lượt lên cấp mỗi bộ |

## 4. Phạm vi thử ban đầu và điểm cần chốt

Đề xuất thử trước 12 bị động đầu tiên và 8 K2, mỗi hệ một chiêu, rồi bổ sung hiệu ứng phức tạp.

Trước khi triển khai cần chốt: chọn trùng K2, công thức cộng dồn trọng số rút bài, nhịp sát thương theo thời gian, giới hạn và quy tắc cộng dồn khống chế, tương tác giữa các lõi khi hồi sinh. Những chi tiết này chưa được xác lập bởi danh sách đề xuất.
