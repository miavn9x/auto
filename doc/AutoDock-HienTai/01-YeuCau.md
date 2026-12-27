# 01 · Yêu cầu sản phẩm và tiêu chí đạt

## Mục tiêu

Khi game đang chạy trong BlueStacks hoặc LDPlayer và người dùng đóng bảng nhiệm vụ, AutoDock phải đọc được toàn bộ nhiệm vụ ngày của đúng nhân vật/kỳ, theo dõi tiến độ thay đổi mà không điều hướng giao diện, và thực hiện mục tiêu miễn phí/nhận thưởng chỉ qua lệnh nghiệp vụ được game hỗ trợ.

“Chạy nền” ở phiên bản đầu nghĩa là bảng nhiệm vụ game đóng, người dùng có thể dùng màn hình khác trong game, còn game và giả lập vẫn chạy. Không cam kết game đã tắt, giả lập đã đóng, Android treo app, hoặc cửa sổ bị hệ điều hành dừng nếu chưa đo và chứng minh riêng.

## Phạm vi chức năng

### P0 · Kết nối và danh tính

- Phát hiện/chọn BlueStacks hoặc LDPlayer qua ADB; ánh xạ đúng emulator instance tới serial và gắn mọi yêu cầu với serial thiết bị tường minh.
- Xác định trạng thái online, package/version và lỗi kết nối.
- Lấy server ID, character ID, session generation và period key từ kênh game được hỗ trợ. Nếu không lấy được đủ, không bật theo dõi nghiệp vụ.

### P1 · Đọc nhiệm vụ nền

Nguồn phải trả danh sách đủ mọi nhiệm vụ, bao gồm ID ổn định, occurrence ID nếu có, loại, tiêu đề/mục tiêu, tiến độ hiện tại/đích, trạng thái, điều kiện/chi phí, trạng thái thưởng, kỳ, thời điểm cập nhật và thứ tự/version snapshot. Dữ liệu không đủ phải giữ là `unknown`, không tự suy diễn.

### P2 · Thực hiện mục tiêu

- Mỗi loại nhiệm vụ có policy riêng, mặc định tắt.
- Chỉ cho phép hành động có ID nghiệp vụ ổn định, đã xác minh tác dụng và phí, được game/nhà phát hành hỗ trợ.
- Tối đa một action đang chờ trên một character/session; sau gửi phải đọc lại xác nhận tiến độ trước action tiếp.
- Cấm mua, dùng tiền premium, tiêu vật phẩm giới hạn, tăng tốc hoặc chọn quà trong bản đầu.

### P3 · Nhận thưởng

- Phân biệt hoàn thành, có thể nhận, đã nhận, tự trao và chưa rõ.
- Chỉ gửi claim khi nguồn xác nhận claim key, quyền, phí bằng 0 và trạng thái hiện hành.
- Ghi ý định bền vững trước khi gửi; mất phản hồi phải thành `UnknownOutcome` và đối soát, không tự gửi lặp.

## Không nằm trong phạm vi

- Macro, script chạm hoặc ảnh/OCR để đọc trạng thái nhiệm vụ hay thực hiện nhiệm vụ. Ngoại lệ riêng theo yêu cầu người dùng: dò mẫu popup thông báo sự kiện lúc vào game và chạm checkbox/nút điều hướng để đóng popup; không dùng ngoại lệ này cho nhiệm vụ.
- Đọc RAM, root, Frida/hook, patch/repack game, giải mã hoặc giả mạo giao thức riêng.
- Đoán nhiệm vụ bằng tiêu đề, thứ tự dòng, ký hiệu `D01`–`D18` hoặc số cổng.
- Tự thao tác có phí hay có hậu quả tài khoản khi chưa có xác nhận chính sách.

## Dữ liệu tham chiếu hiện có

Khảo sát thủ công ngày 24/12/2026 ở game 1.2.4, một nhân vật cấp 56: 18 dòng, 14 `DONE`, 4 chưa xong; điểm ngày 160, tuần 960. Mẫu chỉ là fixture ngoại tuyến. `D01`–`D18` là nhãn tài liệu, không phải ID từ game. Không dùng các con số này làm tiến độ chạy hiện tại.

## Tiêu chí nghiệm thu

Chỉ gọi là đọc nền đạt khi ba lần khởi động lạnh đều đọc đúng đủ nhiệm vụ khi bảng chưa mở, xác định đúng nhân vật/kỳ, không chụp/quét/điều hướng UI, và phát hiện được một thay đổi tiến độ mới do người chơi thực hiện bình thường. Đọc dữ liệu cũ hoặc chỉ thành công sau khi mở bảng là trượt.

Chỉ gọi là thực thi đạt khi một action miễn phí trong môi trường được phép có ID/chi phí rõ, có phản hồi/đối soát mới, dừng an toàn khi sai session hoặc mất kết nối, và không tạo gửi lặp khi phản hồi bị mất. Chưa đạt cổng đọc thì không triển khai cổng ghi.


## Tính năng restart sau đăng nhập ở thiết bị khác

- Cài đặt theo từng hồ sơ giả lập, mặc định tắt. Checkbox và số phút chờ nằm trên cùng một hàng; delay giới hạn 1–120 phút, mặc định 5 phút.
- Trigger là popup đã quan sát có dòng `Tài khoản của bạn đã đăng nhập trên thiết bị khác` và nút `Khởi Động Lại`. Chỉ khi cả hai mẫu giao diện đúng vị trí cùng khớp mới lên lịch.
- Hết delay thì enqueue theo serial; kiểm tra setting, serial duy nhất, game còn foreground với cùng PID và popup vẫn khớp lần nữa rồi mới chạm nút restart. Nếu popup biến mất, PID/serial đổi hoặc setting tắt thì bỏ qua/hủy.
- Không thêm ngẫu nhiên nhằm giả thao tác người dùng.

## Cài đặt chức năng Làm nhiệm vụ ngày

- Trong ACTIVITIES, mục `Đọc nhiệm vụ ngày` được đổi thành `Làm nhiệm vụ ngày`. Gear của mỗi dòng mở tab CẤU HÌNH tại cài đặt riêng của hoạt động.
- Catalog được chép thủ công từ toàn bộ bảng Nhiệm Vụ Hàng Ngày đang hiện trong game ngày 25/12/2026, gồm 18 tên: Tham gia Tranh Đoạt Thành Trì; Đăng nhập; Chiêu Mộ Anh Hùng; Chiến đấu trong Thử Thách; Nhận thưởng Vắng Mặt Thử Thách; Hoàn thành trận đấu Đấu Trường; Đổi; Mua hàng tại Cửa Hàng Giảm Giá; Bắt đầu Giao Dịch; Thử Thách Boss AI; Quét đội quân Cướp Biển; Hoàn Thành Tình Báo Liên Minh; Chiêu Mộ quân cho thành phố Liên Minh; Trợ Giúp đồng minh; Yêu Cầu Trợ Giúp từ đồng minh; Săn Kho Báu Phiêu Lưu; thử thách Đấu Điểm; tiêu hao Thể Lực trong Hợp Nhất Nơi Trú Ẩn.
- CẤU HÌNH hiển thị checkbox cho từng quest. Lựa chọn được lưu theo hồ sơ thiết bị trong `EnabledDailyQuestIds`. Checkbox lọc/cấu hình nhiệm vụ; chưa phải connector đọc tiến độ hay executor thao tác game.
