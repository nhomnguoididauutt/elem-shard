# Đo hiệu năng Arena trên Android

Mở đúng phiên bản game, để game ở tiền cảnh. Dùng Python 3.10 trở lên và ADB trong PATH hoặc SDK đi kèm Unity. Công cụ chỉ đọc dữ liệu, không cài APK hay đổi cài đặt điện thoại.

```powershell
adb devices
python -B Tools/measure_android.py --seconds 60
python -B Tools/measure_android.py --serial SERIAL_MAY --seconds 3600
```

Thay SERIAL_MAY bằng mã máy trong adb devices. Nếu chỉ kết nối một máy có thể bỏ --serial. Dùng --package nếu mã gói khác com.UnityTechnologies.URPBlank, dùng --adb để chọn đường dẫn adb.exe.

## Kịch bản Galaxy A12

1. Chọn đồ họa thấp, ghi lại phiên bản APK, mẫu máy, mức FPS đã chọn, vai trò và số người thật. Chạy thử 60 giây để kiểm tra khả năng lấy dữ liệu.
2. Chạy Host cùng 6 bot và đo riêng đoạn giao tranh quanh Boss. Ghi lại thời điểm dùng chuỗi K2. Đánh dấu chưa kiểm chứng nếu chưa tái hiện đồng thời 7 chuỗi. Chạy thêm vai trò Client với Host khác qua Wi-Fi.
3. Đo phiên 3600 giây cho độ bền. Theo dõi crash, mất kết nối và khoảng giữa các ván riêng. Nếu đổi scene làm mất SurfaceView, giữ báo cáo partial và đo lại từng đoạn. Không gộp các đoạn để tuyên bố 60 phút liên tục.

## Đọc báo cáo

Builds/Reports/Android-*/ chứa samples.csv và summary.json. Mỗi lần đọc lấy thời điểm hiển thị thực tế từ SurfaceFlinger, bỏ mẫu trùng và chưa hiển thị. Mỗi 10 giây đọc TOTAL PSS từ dumpsys meminfo. Đây là chỉ số bộ nhớ tiến trình theo KiB lấy mẫu, có thể bỏ sót đỉnh ngắn. Quy đổi sang MB thập phân bằng cách nhân 1024 rồi chia 1.000.000.

Đối chiếu mục tiêu BA 30 FPS, 33,33 ms mỗi khung, dưới 300 MB và không crash trong 60 phút. Xem cả p95_ms, max_ms và observed_s. collected chỉ xác nhận thu thập dữ liệu, không tự kết luận đạt. partial (mã thoát 2) báo thiếu khung hình hoặc PSS. Một số máy không cung cấp --latency. Không coi FPS trống là 0 FPS. Không suy ra RTT hay thời gian GPU từ số này.

Kiểm thử dữ liệu mẫu bằng python -B Tools/test_measure_android.py.
