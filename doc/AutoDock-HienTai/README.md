# AutoDock · Trạng thái hiện hành

**Đối chiếu tài liệu và code: 2026-12-29.** Nếu có khác biệt, source và callsite hiện tại là căn cứ. Handoff/bus chỉ là lịch sử phối hợp, không chứng minh capability.

## Sản phẩm hiện có

- Một ứng dụng WinForms .NET 10 tại `src/AutoDock/AutoDock.csproj`; module hiện hành nằm dưới `src/AutoDock/<Module>/`.
- Danh sách giả lập được lưu bền vững bằng JSON schema 2; discovery dùng một ADB chính ổn định, phân loại từng thiết bị theo provider và route lifecycle theo BlueStacks/LDPlayer. Có migration một lần từ schema 1 để loại dòng ADB rác; từ schema 2 giữ exclusion do người dùng đặt. Không khẳng định hai ADB vendor có thể quét đồng thời vì cùng chia sẻ server ADB.
- Công tắc auto tổng được khởi tạo OFF khi mở app; bật chỉ kích hoạt kiểm tra runtime/recovery và ghi rõ nhiệm vụ chưa chạy nếu thiếu connector. Bật auto cho thiết bị offline có thể yêu cầu mở đúng emulator theo provider, trừ khi người dùng đã chủ động đặt ý định dừng.
- DailyQuest lưu cấu hình 18 lựa chọn. Catalog, validator/state machine, planner/queue và protobuf codec có phần logic offline; chúng chưa tạo thành connector hoặc executor game live.
- `IGameStateReader` mặc định trả `Unsupported`; JSON reader chỉ dùng offline. Chưa có snapshot game authoritative, live connector, executor gameplay hoặc claim journal.
- Hướng dẫn vận hành, giới hạn và lệnh build nằm tại [AI-Memory.md](AI-Memory.md) và `AGENTS.md`.

## Nhiệm vụ ngày và giới hạn

Chỉ dẫn trực tiếp ngày 2026-12-27 cho phép nghiên cứu runtime trong phạm vi `com.thegioinuoc.vn` trên LDPlayer, task `1001`. Không bypass anti-cheat/anti-tamper, không lấy credential/session token, không mở rộng package hay gameplay. Không dùng ảnh/OCR/pixel, tọa độ, macro hoặc accessibility/UI-tree để đọc tiến độ hoặc làm quest. Chỉ xác nhận claim sau server response/readback.

Hiện chưa xác minh được snapshot authoritative, invocation an toàn hay claim có server readback; AutoDock phải giữ `Unsupported`. Nghiên cứu feasibility mở TaskView qua ADB đã kết luận không có public intent/deep link/IPC đã xác minh. Handoff gần nhất ghi nhận lựa chọn tiếp theo còn chờ người dùng: giữ nút `Unsupported`, cho phép ngoại lệ UI hẹp để mở màn, hoặc tiếp tục nghiên cứu instrumentation task 1001. Không tự chọn thay người dùng.

## Tài liệu theo nhiệm vụ

- [Yêu cầu](01-YeuCau.md) · [Kiến trúc](02-KienTruc.md) · [Kế hoạch](03-KeHoach.md)
- [Flow task 1001](NhiemVuNgay-FlowMap.md) · [Nghiên cứu kỹ thuật](07-NghienCuu-KyThuat-Memory-RE.md) · [Kế hoạch LDPlayer](08-KeHoach-TichHop-LDPlayer.md)
- [Banner sự kiện](04-KhaoSat-Thong-Bao-Su-Kien.md) · [Portable hai máy](05-KiemThu-Portable-2May.md) · [Giảm dung lượng/bảo vệ code](06-GiamDungLuong-ChongDichNguoc.md)
- [Bản nhớ agent](AI-Memory.md) · [Mục lục toàn bộ `doc`](../README.md)

`EmulatorStartupQueue` còn source/tests nhưng chưa có callsite production. `DailyQuestExecutionQueue`, planner và protocol codec cũng chưa được nối vào call path runtime của UI. Các báo cáo cũ đã được gộp vào tài liệu chuẩn hoặc giữ làm lịch sử handoff.
