# AutoDock · Trạng thái hiện hành

**Đối chiếu tài liệu và code: 2026-12-29.** Nếu có khác biệt, source và callsite hiện tại là căn cứ. Handoff/bus chỉ là lịch sử phối hợp, không chứng minh capability.

## Sản phẩm hiện có

- Một ứng dụng WinForms .NET 10 tại `src/AutoDock/AutoDock.csproj`; module hiện hành nằm dưới `src/AutoDock/<Module>/`.
- Danh sách giả lập được lưu bền vững bằng JSON schema 2; discovery dùng một ADB chính ổn định, ưu tiên Android SDK trước ADB vendor để tránh lệch phiên bản restart server chung làm rớt thiết bị. Thiết bị được phân loại theo provider và route lifecycle theo BlueStacks/LDPlayer. Có migration một lần từ schema 1 để loại dòng ADB rác; từ schema 2 giữ exclusion do người dùng đặt. Không quét luân phiên nhiều ADB vì chúng cùng chia sẻ server.
- Công tắc auto tổng được khởi tạo OFF khi mở app; bật mới kích hoạt kiểm tra sâu runtime/recovery. Discovery ADB chạy mỗi 15 giây; khi auto OFF không dò process/activity/ANR. Runtime check bị giới hạn khoảng 90 giây/lần, ANR 5 phút/lần. Probe identity/package cache khoảng 30 phút; BlueStacks tự nối cổng ADB của instance đang chạy nhưng chưa kết nối. Bật auto cho thiết bị offline có thể yêu cầu mở đúng emulator theo provider, trừ khi người dùng đã chủ động đặt ý định dừng.
- DailyQuest lưu cấu hình 18 lựa chọn. Dispatcher xét activity ON theo thứ tự hiển thị. Task 1001 login vẫn là one-shot theo state index. Task 1002 `summon-heroes` có executor C# riêng: checkbox free ON là free-only; OFF dùng free nếu sẵn sàng rồi thẻ cho phần tiến độ còn thiếu. Mỗi lượt hiện popup kết quả; mode thẻ tiếp tục bằng CTA x1 khi còn thiếu và đủ thẻ, đọc lại progress sau từng lượt, dừng ở `2/2` hoặc khi thiếu/không xác định được thẻ. Không bấm x10 và không claim thưởng task 1002. Nếu task đã `2/2` nhưng màn Chiêu Mộ còn mở từ lần trước, executor kiểm tra window, back tối đa hai lần và đọc lại sau mỗi lần để quay về TaskView mà không quay thêm. Mode free-only chưa đủ thì retry nền ngẫu nhiên 55–65 phút để queue chạy quest khác.
- `IGameStateReader` mặc định trả `Unsupported`; JSON reader chỉ dùng offline. Chưa có snapshot game authoritative, live connector, executor gameplay hoặc claim journal.
- Hướng dẫn vận hành, giới hạn và lệnh build nằm tại [AI-Memory.md](AI-Memory.md) và `AGENTS.md`.

## Nhiệm vụ ngày và giới hạn

Chỉ dẫn trực tiếp cho phép nghiên cứu runtime trong phạm vi `com.thegioinuoc.vn` trên LDPlayer/BlueStacks cho task `1001` và task `1002` theo flow mô tả bên trên. Không bypass anti-cheat/anti-tamper, không lấy credential/session token, không mở rộng package hay gameplay. Claim chỉ được xác nhận sau server response/readback.

AutoDock có one-shot invocation native C# qua Cocos JavaScript để mở TaskView tab ngày và thử nhận quà đăng nhập task 1001 khi state index 1 và `rewardClaimed=false`; task đã claimed hoặc chưa đủ tiến độ được bỏ qua, không retry và không báo `Claimed` nếu chưa có server readback. Client `rewardClaimed=true` (row/model) hoặc state index 2 chỉ là tín hiệu client; nếu không thấy xác nhận trong 30 giây, kết quả là `Unknown`. Chưa có snapshot authoritative hoặc server readback; thao tác quest khác và claim task khác vẫn `Unsupported`. Không có public intent/deep link/IPC task-specific đã xác minh.

## Tài liệu theo nhiệm vụ

- [Yêu cầu](01-YeuCau.md) · [Kiến trúc](02-KienTruc.md) · [Kế hoạch](03-KeHoach.md)
- [Flow task 1001](NhiemVuNgay-FlowMap.md) · [Nghiên cứu kỹ thuật](07-NghienCuu-KyThuat-Memory-RE.md) · [Kế hoạch LDPlayer](08-KeHoach-TichHop-LDPlayer.md)
- [Banner sự kiện](04-KhaoSat-Thong-Bao-Su-Kien.md) · [Portable hai máy](05-KiemThu-Portable-2May.md) · [Giảm dung lượng/bảo vệ code](06-GiamDungLuong-ChongDichNguoc.md)
- [Bản nhớ agent](AI-Memory.md) · [Mục lục toàn bộ `doc`](../README.md)

`EmulatorStartupQueue` còn source/tests nhưng chưa có callsite production. `DailyQuestExecutionQueue`, planner và protocol codec cũng chưa được nối vào call path runtime của UI. Các báo cáo cũ đã được gộp vào tài liệu chuẩn hoặc giữ làm lịch sử handoff.
