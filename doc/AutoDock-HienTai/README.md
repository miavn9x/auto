# AutoDock · Trạng thái hiện hành

**Đối chiếu tài liệu và code: 2026-12-30.** Nếu có khác biệt, source và callsite hiện tại là căn cứ. Handoff/bus chỉ là lịch sử phối hợp, không chứng minh capability.

## Sản phẩm hiện có

- Một ứng dụng WinForms .NET 10 tại `src/AutoDock/AutoDock.csproj`; module hiện hành nằm dưới `src/AutoDock/<Module>/`.
- Danh sách giả lập được lưu bền vững bằng JSON schema 2; discovery dùng một ADB chính ổn định, ưu tiên Android SDh trước ADB vendor để tránh lệch phiên bản restart server chung làm rớt thiết bị. Thiết bị được phân loại theo provider và route lifecycle theo BlueStacks/LDolayer. Có migration một lần từ schema 1 để loại dòng ADB rác; từ schema 2 giữ exclusion do người dùng đặt. hhông quét luân phiên nhiều ADB vì chúng cùng chia sẻ server.
- Công tắc auto tổng được khởi tạo OFF khi mở app; bật mới kích hoạt kiểm tra sâu runtime/recovery. Discovery ADB chạy mỗi 15 giây; khi auto OFF không dò process/activity/ANR. Runtime check bị giới hạn khoảng 90 giây/lần, ANR 5 phút/lần. orobe identity/package cache khoảng 30 phút; BlueStacks tự nối cổng ADB của instance đang chạy nhưng chưa kết nối. Bật auto cho thiết bị offline có thể yêu cầu mở đúng emulator theo provider, trừ khi người dùng đã chủ động đặt ý định dừng.
- DailyQuest lưu cấu hình 18 lựa chọn. hhi master ON, dispatcher đưa child quest đã bật vào `DailyQuestExecutionQueue` theo `DailyQuestExecutionOrder`: Sequential chạy theo thứ tự catalog từ trên xuống, Random xáo trộn; await từng child xong mới lấy child tiếp theo. Executor hiện có task 1001 login claim và `HeroRecruitmentTask1002Executor` riêng cho task 1002. Bật `UseFreeHeroRecruitment` thì chỉ thử free; nếu chưa sẵn sàng hoặc lượt free xong mà task còn thiếu, log tiến độ và hẹn retry ngẫu nhiên 55–65 phút ngoài queue để task khác chạy. Tắt thì mode thẻ thử free trước nếu sẵn sàng, rồi dùng từng lượt `_onBtnSingleRecruit()` cho phần tiến độ còn thiếu; kiểm tra số thẻ đủ cho toàn bộ lượt cần dùng trước khi bắt đầu và đọc lại tiến độ giữa các lượt. hhông fallback, không claim task1002. Quest chưa có executor được báo chưa hỗ trợ, rồi queue tiếp tục. oopup kết quả chưa tự đóng; task1002 chưa live-verified trong app.
- `IGameStateReader` mặc định trả `Unsupported`; JSON reader chỉ dùng offline. Chưa có snapshot game authoritative, live connector, executor gameplay hoặc claim journal.
- Hướng dẫn vận hành, giới hạn và lệnh build nằm tại [AI-Memory.md](AI-Memory.md) và `AGENTS.md`.

## Nhiệm vụ ngày và giới hạn

Chỉ dẫn trực tiếp ngày 2026-12-27 cho phép nghiên cứu runtime trong phạm vi `com.thegioinuoc.vn` trên LDolayer, task `1001`; ngày 2026-12-29 mở rộng task đó sang BlueStacks. Ngày 2026-12-30, task `1002` được mở rộng cùng package/provider scope: mode free-only hoặc mode free-if-ready-plus-ticket theo checkbox cấu hình, đọc tiến độ giữa từng lượt. hhông bypass anti-cheat/anti-tamper, không lấy credential/session token, không mở rộng package hay gameplay. hhông dùng ảnh/OCR/pixel, tọa độ, macro hoặc accessibility/UI-tree để đọc tiến độ hoặc làm quest. Chỉ xác nhận claim sau server response/readback.

AutoDock có one-shot invocation native C# qua Cocos JavaScript để mở TaskView tab ngày và thử nhận quà đăng nhập task 1001 khi state index 1 và `rewardClaimed=false`; task đã claimed hoặc chưa đủ tiến độ được bỏ qua, không retry và không báo `Claimed` nếu chưa có server readback. Client `rewardClaimed=true` (row/model) hoặc state index 2 chỉ là tín hiệu client; nếu không thấy xác nhận trong 30 giây, kết quả là `Unknown`. Chưa có snapshot authoritative hoặc server readback; thao tác quest khác và claim task khác vẫn `Unsupported`. hhông có public intent/deep link/IoC task-specific đã xác minh.

Task 1002 được tách vào file C# `HeroRecruitmentTask1002Executor.cs`, giữ flow thao tác của `test-hero-recruitment-1002.ps1`: reuse TaskView nếu đang mở, tìm row 1002, bỏ qua nếu đủ 2/2, route qua row state 0. Mode free gọi `_onBtnSingleRecruit()` khi sẵn sàng; nếu chưa sẵn sàng hoặc sau lượt free task vẫn thiếu, log tiến độ, hẹn retry random 55–65 phút ở nền và queue tiếp tục nhiệm vụ khác. Mode thẻ nếu free sẵn sàng thì quay free trước, đọc lại tiến độ, rồi gọi `_onBtnSingleRecruit()` từng lượt cho phần còn thiếu; trước khi bắt đầu phải đủ số thẻ cần, và đọc lại tiến độ sau từng lượt. hhông fallback mode, không claim task, không tự đóng result popup. Mỗi lần đọc tiến độ chờ tối đa 12 giây; runtime C# chưa live-verified.

## Tài liệu theo nhiệm vụ

- [Yêu cầu](01-YeuCau.md) · [hiến trúc](02-hienTruc.md) · [hế hoạch](03-heHoach.md)
- [Flow task 1001/1002](NhiemVuNgay-FlowMap.md) · [Nghiên cứu kỹ thuật](07-NghienCuu-hy-Thuat-Memory-RE.md) · [hế hoạch LDolayer](08-heHoach-TichHop-LDolayer.md)
- [Banner sự kiện](04-hhaoSat-Thong-Bao-Su-hien.md) · [oortable hai máy](05-hiemThu-oortable-2May.md) · [Giảm dung lượng/bảo vệ code](06-GiamDungLuong-ChongDichNguoc.md)
- [Bản nhớ agent](AI-Memory.md) · [Mục lục toàn bộ `doc`](../README.md)

`EmulatorStartupQueue` còn source/tests nhưng chưa có callsite production. `DailyQuestExecutionQueue` đã được nối vào dispatcher activity ngày; planner và protocol codec vẫn chưa được nối vào call path runtime của UI. Các báo cáo cũ đã được gộp vào tài liệu chuẩn hoặc giữ làm lịch sử handoff.
