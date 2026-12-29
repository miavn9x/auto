# 01 · Yêu cầu sản phẩm và tiêu chí đạt

## Mục tiêu

AutoDock hướng tới tự theo dõi và thực hiện nhiệm vụ ngày khi bảng quest đóng, không cần người dùng điều hướng game. Mọi thao tác phải gắn đúng giả lập/nhân vật/kỳ, dựa trên dữ liệu và action có căn cứ; UI không được giả vờ đã chạy khi thiếu connector.

## Phạm vi mục tiêu

### P0 · Thiết bị và phiên
- Phát hiện BlueStacks/LDPlayer, ánh xạ đúng instance sang serial và tuần tự hóa thao tác cùng thiết bị.
- Connector quest cần nhận diện server/character/session generation/period từ nguồn tin cậy. Không lấy credential hoặc session token để tạo danh tính.
- Mất kết nối, sai phiên/kỳ hoặc thiếu dữ liệu thì dừng với trạng thái phù hợp (`Unsupported`, `Unavailable`, `Unknown`).

### P1 · Snapshot quest
Snapshot cần task ID, progress/target, trạng thái claim, kỳ, thời điểm và sequence/version. Dữ liệu thiếu/cũ phải giữ `Unknown`; không suy luận từ tên, thứ tự dòng, biểu tượng hoặc cache chưa xác minh.

### P2 · Hành động
Mỗi loại quest cần policy riêng về điều kiện, chi phí và hậu quả. Chỉ gửi action đã xác minh trên snapshot authoritative còn mới. Bản hiện tại chưa có executor gameplay; checkbox hoặc queue không có nghĩa quest đang chạy.

### P3 · Claim
Chỉ claim khi server state xác nhận đủ điều kiện, chưa nhận và miễn phí. Phải đối soát server/readback; cờ client tự đổi không phải bằng chứng. Mất response thành `UnknownOutcome`, không gửi lặp mù.

## Phạm vi runtime được cho phép

Theo chỉ dẫn trực tiếp ngày 2026-12-27, `com.thegioinuoc.vn`/LDPlayer/task `1001` được nghiên cứu trong phạm vi hẹp; chỉ dẫn mới nhất ngày 2026-12-29 cho phép đúng task `1001` trên BlueStacks nữa. Source hiện có một one-shot C# + Cocos/JDI claim path, chỉ khi master, activity `Làm nhiệm vụ ngày` và child `login` đều ON; tắt điều kiện sẽ hủy attempt. Đây chưa đáp ứng yêu cầu authoritative snapshot/server readback. Cấm bypass anti-cheat/anti-tamper, lấy credential/session token, đụng package khác hoặc mở rộng sang gameplay/task khác. Không được báo claim thành công từ cờ client.

Không dùng macro, ảnh/pixel matching, OCR, tọa độ hoặc accessibility/UI-tree để đọc trạng thái hoặc làm quest. Ngoại lệ popup sự kiện chỉ áp dụng cho banner khởi động, không mở rộng sang gameplay.

## Dữ liệu tham chiếu

Catalog UI có 18 lựa chọn được chép thủ công; client 1.2.4 có 17 task ID (1001–1017). Mục tiêu hao thể lực trong Hợp Nhất chưa có ID tương ứng. Fixture cũ không đại diện trạng thái hiện tại. Xem [Flow map](NhiemVuNgay-FlowMap.md).

## Tiêu chí nghiệm thu

- **Thiết bị:** lifecycle action resolve đúng một instance và được ADB xác nhận; ambiguous thì không gửi lệnh.
- **Đọc quest:** ba cold start đọc đủ snapshot khi bảng đóng; đúng nhân vật/kỳ; phát hiện thay đổi thật; không dùng UI scan, fixture hoặc dữ liệu cũ thay live state.
- **Claim task 1001:** chỉ trong scope đã nêu; chứng minh precondition, gửi tối đa một request, xác nhận response/readback, xử lý mất response không retry trước đối soát.
- Chưa đạt điều kiện đọc/kiểm chứng thì UI/log nêu rõ capability chưa hỗ trợ và lý do.

## Cấu hình hiện có

`Làm nhiệm vụ ngày` có 18 checkbox lưu theo hồ sơ qua `EnabledDailyQuestIds`; quest Chiêu Mộ có chọn lượt miễn phí/thẻ. Đây là cấu hình, không phải nguồn tiến độ hay lệnh thực thi.

Tùy chọn restart sau popup đăng nhập ở thiết bị khác có delay riêng, mặc định tắt; trước khi thao tác sẽ kiểm tra lại thiết bị/game/popup.
