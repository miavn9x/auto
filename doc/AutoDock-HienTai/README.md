# AutoDock · Tài liệu chuẩn hiện hành

**Cập nhật 27/12/2026.** Đây là bộ tài liệu chuẩn duy nhất cho AutoDock hiện tại.

## Mục tiêu sản phẩm

AutoDock quản lý hồ sơ giả lập BlueStacks hoặc LDPlayer để hướng tới nhiệm vụ ngày của game *Thế giới nước sinh tồn*. Người dùng chọn nhân vật một lần. Khi bảng nhiệm vụ đóng, ứng dụng phải lấy đủ danh sách nhiệm vụ và tiến độ, theo dõi thay đổi, rồi chỉ thực hiện hành động mà game/nhà phát hành cung cấp kênh tích hợp được hỗ trợ và đã xác minh.

Yêu cầu của người dùng: không dùng macro, tọa độ, chụp/quét màn hình, OCR hay mẫu ảnh. ADB được dùng để kết nối và chọn đúng giả lập. Mục tiêu làm nhiệm vụ qua ADB chỉ khả thi khi có giao diện nghiệp vụ được game hỗ trợ (SDK/API/intent/IPC đã xác minh); lệnh ADB chung không tự cung cấp mã nhiệm vụ, trạng thái nhiệm vụ hay hành động ngữ nghĩa.

## Trạng thái thật hôm nay

- App WinForms .NET 10: `src/AutoDock/DesktopUI/`.
- Một project ứng dụng hiện hành: `src/AutoDock/AutoDock.csproj`; output build tập trung dưới `bin/` (`bin/AutoDock.exe` dùng thật, `bin/build-test/` cho AI kiểm tra, `bin/tests/`, `bin/portable/AutoDock.exe`).
- Thư mục chức năng: `DeviceResearch`, `EmulatorControl`, `GameConnection`, `DailyQuest`, `DesktopUI`.
- `EmulatorControl` có adapter BlueStacks và LDPlayer. LDPlayer được tìm qua ADB; lifecycle dùng `ldconsole` theo instance name map duy nhất sang serial rồi xác nhận bằng ADB. Chưa kiểm thử thao tác mở/tắt thật trên instance người dùng.
- `GameConnection` hiện có model và interface reader. `UnverifiedGameStateReader` trả `Unsupported`; `OfflineGameStateReader` chỉ đọc fixture JSON.
- `DailyQuest` xác thực snapshot mô phỏng/ngoại tuyến và phân loại nhiệm vụ. Chưa có connector game, executor, SQLite journal hay service điều phối nhiều nhân vật.
- `archive/AutoDock-1.1/` giữ mã 1.1 ngoài compile của project hiện hành.
- Build gần nhất đã đạt 0 cảnh báo/0 lỗi. Điều đó chỉ xác minh biên dịch, không chứng minh app đọc được game.

## Tài liệu trong bộ này

1. [Yêu cầu và tiêu chí đạt](01-YeuCau.md)
2. [Kiến trúc và ranh giới tích hợp](02-KienTruc.md)
3. [Kế hoạch triển khai và kiểm chứng](03-KeHoach.md)
4. [Kiểm thử bản portable trên 2 máy](05-KiemThu-Portable-2May.md)
5. [Giảm dung lượng file portable và chống dịch ngược](06-GiamDungLuong-ChongDichNguoc.md)

## Nguyên tắc bắt buộc

1. Không dùng macro, input tọa độ, ảnh, OCR hay pixel matching để đọc trạng thái hoặc thực hiện nhiệm vụ. Ngoại lệ theo yêu cầu người dùng: dò mẫu banner sự kiện lúc vào game và đóng nó bằng checkbox/nút điều hướng đã quan sát.
2. Không coi cổng ADB là danh tính nhân vật; phiên phải được gắn với server/character/session/period từ nguồn đáng tin.
3. Không hiển thị dữ liệu fixture như trạng thái thật.
4. Không gửi hành động nếu không có lệnh ngữ nghĩa được hỗ trợ, hiểu rõ phí và có cách đối soát kết quả.
5. Khi thiếu nguồn đọc hoặc kết quả mơ hồ, dừng nhánh tương ứng và giải thích lý do.


## Tính năng vừa thêm

Tab CẤU HÌNH có lựa chọn đóng banner và lựa chọn restart khi popup báo tài khoản đăng nhập ở thiết bị khác, mỗi lựa chọn gói trên một hàng. Tính năng restart nhận diện riêng popup test đã quan sát, chờ delay cài đặt rồi xếp nút Khởi Động Lại vào hàng đợi theo serial; setting mặc định tắt.

Tab ACTIVITIES có gear theo từng hoạt động. Gear mở cài đặt hoạt động trong CẤU HÌNH. Mục `Làm nhiệm vụ ngày` có checkbox cho 18 tên quest đã chép từ bảng Daily Quests; lựa chọn lưu riêng theo hồ sơ giả lập. Việc lưu lựa chọn này chưa tự đọc tiến độ hoặc chạy thao tác trong game.

Gear của `Làm nhiệm vụ ngày` mở danh sách checkbox 18 quest bên trong tab `CẤU HÌNH`; phần activity được chọn ẩn tạm nội dung cấu hình giả lập. Queue hiện có tuần tự hóa runtime/game ADB; chưa chạy quest được tick vì chưa có executor từng nhiệm vụ.


Đã rà bundle Cocos client 1.2.4: DailyTaskCfg có 17 taskId; DailyTaskItem ánh xạ chúng tới JumpModuleId và route nội bộ. Xem [bản đồ luồng nhiệm vụ ngày](NhiemVuNgay-FlowMap.md). Đây chưa phải live data connector; AutoDock hiện chưa có API/IPC để đọc response hoặc gọi route nội bộ.
