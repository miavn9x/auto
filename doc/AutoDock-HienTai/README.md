# AutoDock · Trạng thái hiện hành

**Đối chiếu tài liệu và code: 2026-12-29.** Nếu có khác biệt, source và callsite hiện tại là căn cứ. Handoff/bus chỉ là lịch sử phối hợp, không chứng minh capability.

## Sản phẩm hiện có

- Một ứng dụng WinForms .NET 10 tại `src/AutoDock/AutoDock.csproj`; module hiện hành nằm dưới `src/AutoDock/<Module>/`.
- Danh sách giả lập được lưu bền vững bằng JSON schema 2; discovery dùng một ADB chính ổn định, ưu tiên Android SDK trước ADB vendor để tránh lệch phiên bản restart server chung làm rớt thiết bị. Thiết bị được phân loại theo provider và route lifecycle theo BlueStacks/LDPlayer. Có migration một lần từ schema 1 để loại dòng ADB rác; từ schema 2 giữ exclusion do người dùng đặt. Không quét luân phiên nhiều ADB vì chúng cùng chia sẻ server.
- Công tắc auto tổng được khởi tạo OFF khi mở app; bật mới kích hoạt kiểm tra sâu runtime/recovery và ghi rõ nhiệm vụ chưa chạy nếu thiếu connector. Discovery ADB chạy mỗi 15 giây; khi auto OFF không dò process/activity/ANR. Bật auto cho thiết bị offline có thể yêu cầu mở đúng emulator theo provider, trừ khi người dùng đã chủ động đặt ý định dừng.
- DailyQuest lưu cấu hình 18 lựa chọn. Khi master giả lập ON, dispatcher xét activity checkbox ON theo thứ tự hiển thị; `Làm nhiệm vụ ngày` gọi Cocos opener mở TaskView, gọi handler `btn_daily` rồi xác nhận tab ngày index 1. Master OFF chỉ lưu cấu hình; catalog, validator/state machine, planner/queue và protobuf codec vẫn chưa tạo thành reader hoặc executor quest live.
- `IGameStateReader` mặc định trả `Unsupported`; JSON reader chỉ dùng offline. Chưa có snapshot game authoritative, live connector, executor gameplay hoặc claim journal.
- Hướng dẫn vận hành, giới hạn và lệnh build nằm tại [AI-Memory.md](AI-Memory.md) và `AGENTS.md`.

## Nhiệm vụ ngày và giới hạn

Chỉ dẫn trực tiếp ngày 2026-12-27 cho phép nghiên cứu runtime trong phạm vi `com.thegioinuoc.vn` trên LDPlayer, task `1001`; chỉ dẫn mới nhất ngày 2026-12-29 mở rộng đúng task `1001` sang BlueStacks. Không bypass anti-cheat/anti-tamper, không lấy credential/session token, không mở rộng package hay gameplay. Không dùng ảnh/OCR/pixel, tọa độ, macro hoặc accessibility/UI-tree để đọc tiến độ hoặc làm quest. Chỉ xác nhận claim sau server response/readback.

AutoDock đã xác minh one-shot invocation mở TaskView trên BlueStacks qua Cocos JavaScript; thao tác chỉ mở UI, không đọc tiến độ và không claim. Chưa có snapshot authoritative hoặc server readback; toàn bộ đọc tiến độ, thao tác quest và claim vẫn `Unsupported`. Không có public intent/deep link/IPC task-specific đã xác minh.

## Tài liệu theo nhiệm vụ

- [Yêu cầu](01-YeuCau.md) · [Kiến trúc](02-KienTruc.md) · [Kế hoạch](03-KeHoach.md)
- [Flow task 1001](NhiemVuNgay-FlowMap.md) · [Nghiên cứu kỹ thuật](07-NghienCuu-KyThuat-Memory-RE.md) · [Kế hoạch LDPlayer](08-KeHoach-TichHop-LDPlayer.md)
- [Banner sự kiện](04-KhaoSat-Thong-Bao-Su-Kien.md) · [Portable hai máy](05-KiemThu-Portable-2May.md) · [Giảm dung lượng/bảo vệ code](06-GiamDungLuong-ChongDichNguoc.md)
- [Bản nhớ agent](AI-Memory.md) · [Mục lục toàn bộ `doc`](../README.md)

`EmulatorStartupQueue` còn source/tests nhưng chưa có callsite production. `DailyQuestExecutionQueue`, planner và protocol codec cũng chưa được nối vào call path runtime của UI. Các báo cáo cũ đã được gộp vào tài liệu chuẩn hoặc giữ làm lịch sử handoff.
