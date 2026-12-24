# AutoDock · Tài liệu chuẩn hiện hành

**Cập nhật 25/12/2026.** Đây là bộ tài liệu chuẩn duy nhất cho AutoDock hiện tại.

## Mục tiêu sản phẩm

AutoDock quản lý nhiệm vụ ngày của game *Thế giới nước sinh tồn* chạy trong BlueStacks. Người dùng chọn nhân vật một lần. Khi bảng nhiệm vụ đóng, ứng dụng phải lấy đủ danh sách nhiệm vụ và tiến độ, theo dõi thay đổi, rồi chỉ thực hiện hành động mà game/nhà phát hành cung cấp kênh tích hợp được hỗ trợ và đã xác minh.

Yêu cầu của người dùng: không dùng macro, tọa độ, chụp/quét màn hình, OCR hay mẫu ảnh. ADB được dùng để kết nối và chọn đúng giả lập. Mục tiêu làm nhiệm vụ qua ADB chỉ khả thi khi có giao diện nghiệp vụ được game hỗ trợ (SDK/API/intent/IPC đã xác minh); lệnh ADB chung không tự cung cấp mã nhiệm vụ, trạng thái nhiệm vụ hay hành động ngữ nghĩa.

## Trạng thái thật hôm nay

- App WinForms .NET 10: `src/Models/DesktopUI/`.
- Một project hiện hành: `src/Models/AutoDock.csproj`; output `bin/AutoDock.exe`.
- Thư mục chức năng: `GameConnection`, `DailyQuests`, `DesktopUI`.
- `GameConnection` hiện có model và interface reader. `UnverifiedGameStateReader` trả `Unsupported`; `OfflineGameStateReader` chỉ đọc fixture JSON.
- `DailyQuests` xác thực snapshot mô phỏng/ngoại tuyến và phân loại nhiệm vụ. Chưa có connector game, executor, SQLite journal hay service điều phối nhiều nhân vật.
- `src/Models/Legacy/AutoDock-1.1/` giữ mã 1.1 ngoài compile của project hiện hành.
- Build gần nhất đã đạt 0 cảnh báo/0 lỗi. Điều đó chỉ xác minh biên dịch, không chứng minh app đọc được game.

## Tài liệu trong bộ này

1. [Yêu cầu và tiêu chí đạt](01-YeuCau.md)
2. [Kiến trúc và ranh giới tích hợp](02-KienTruc.md)
3. [Kế hoạch triển khai và kiểm chứng](03-KeHoach.md)

## Nguyên tắc bắt buộc

1. Không đưa macro, input tọa độ, ảnh, OCR hay pixel matching trở lại.
2. Không coi cổng ADB là danh tính nhân vật; phiên phải được gắn với server/character/session/period từ nguồn đáng tin.
3. Không hiển thị dữ liệu fixture như trạng thái thật.
4. Không gửi hành động nếu không có lệnh ngữ nghĩa được hỗ trợ, hiểu rõ phí và có cách đối soát kết quả.
5. Khi thiếu nguồn đọc hoặc kết quả mơ hồ, dừng nhánh tương ứng và giải thích lý do.

