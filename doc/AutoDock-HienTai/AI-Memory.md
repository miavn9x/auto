# AutoDock · Bản nhớ nhanh cho agent

**Đối chiếu: 2026-12-29.** Đây là bản tóm tắt và định tuyến; source cùng tài liệu chuẩn hiện hành có quyền ưu tiên. Handoff cũ chỉ là lịch sử.

## Sự thật cần giữ

- App duy nhất: `src/AutoDock/AutoDock.csproj`; source nằm dưới `src/AutoDock/<Module>/`.
- Danh sách giả lập lưu JSON schema 2; discovery dùng một ADB chính ổn định, ưu tiên Android SDK trước ADB vendor để tránh client cũ restart server chung làm mất serial; phân loại provider từng dòng và route lifecycle theo provider. Công tắc auto tổng khởi tạo OFF; bật chưa đồng nghĩa quest chạy.
- Nhịp discovery là 15 giây; runtime process/activity kiểm tra theo chu kỳ 90 giây, ANR tối đa mỗi 5 phút và chỉ cho giả lập có công tắc tổng ON. Identity/package probe được cache khoảng 30 phút (có jitter), tối đa 2 probe đồng thời. BlueStacks đang chạy nhưng thiếu ADB connection được tự connect từ `bluestacks.conf` (tối đa 2 luồng, timeout 4 giây, cooldown lỗi 60 giây).
- DailyQuest có 18 lựa chọn cấu hình và model/planner/codec offline. Khi master ON, dispatcher xét activity ON theo thứ tự hiển thị; `Làm nhiệm vụ ngày` chỉ được claim khi lựa chọn con `login` cũng ON. Tắt master/activity/login, xóa giả lập hoặc đóng app sẽ hủy claim đang chờ; log kết quả chỉ hiện nếu các công tắc vẫn bật. `CocosTaskPanelOpener` native C# + helper JDI nhúng mở TaskView, chọn tab ngày, rồi bỏ qua task 1001 nếu đã claimed hoặc chưa đủ tiến độ; chỉ gọi `_onBtnOperate()` một lần khi state index 1 và chưa claimed. `progress==targetProgress` không đồng nghĩa đã nhận. Tối đa 30 giây chờ tín hiệu client `rewardClaimed=true`; thiếu tín hiệu trả `Unknown`, không retry, không báo đã nhận từ client flag. Activity khác chưa có executor. Reader game live, quest executor tổng quát và server readback vẫn chưa có.
- Ngoại lệ runtime chỉ áp dụng cho `com.thegioinuoc.vn`, task `1001` trên LDPlayer; chỉ dẫn trực tiếp ngày 2026-12-29 cũng cho phép đúng task này trên BlueStacks. Không mở rộng package/gameplay. Claim cần server response/readback.
- Mở TaskView và thử claim task 1001 đã được tích hợp bằng native C# + Java JDI helper nhúng (`CocosGameThreadInvoke.java`); không có public IPC/deep link. Client callback không chứng minh server đã ghi nhận; không báo `Claimed` khi thiếu server readback, không suy rộng thành hỗ trợ đọc hoặc thực thi quest khác.

## Nguồn nào dùng cho việc gì

| Nơi | Vai trò | Cách dùng |
|---|---|---|
| `AGENTS.md`, `src/AutoDock/AGENTS.md` | Quy tắc và bản đồ code | Đọc trước khi làm; file trong source trước mọi sửa source |
| `doc/AutoDock-HienTai/README.md` và tài liệu liên kết | Nguồn chuẩn dự án | Xác nhận trạng thái/giới hạn; mở tài liệu sâu theo việc |
| `doc/Agent-Handoff.md` | Lịch sử bàn giao | Đọc mục cuối; chỉ append mục mới, giữ nguyên cũ |
| `doc/AutoDock-HienTai/agent-bus.jsonl` | Nhật ký phối hợp | Tìm task liên quan; chỉ append JSONL hợp lệ |
| `.ecc/` | Memory cục bộ giữa agent | Giữ ngữ cảnh bền ngắn và liên kết về `doc`; không sao chép tài liệu chuẩn |
| `.kilo/` | Metadata Kilo và worktree riêng | Để Kilo quản lý; không gộp checkout vào source/doc chính |

## Quy trình ngắn

1. Đọc `AGENTS.md`, tài liệu này, mục handoff mới nhất và bus liên quan.
2. Trước khi sửa source, đọc `src/AutoDock/AGENTS.md`, xem cây hiện hành và callsite.
3. Giữ các thay đổi có sẵn; sau mọi nhiệm vụ append handoff. Ghi rõ build/test chạy hay chưa.
4. Khi tài liệu và code lệch nhau, kiểm tra code; không nâng `Unsupported` thành capability đã chạy.

## Build

- `build.cmd verify` — build cô lập tại `bin/build-test/`.
- `build.cmd verify test` — build và test cô lập.
- `build.cmd` — cập nhật bản dùng thật `bin/AutoDock.exe`; chỉ chạy khi app đã đóng.
- `build.cmd portable` — `bin/portable/AutoDock.exe`.

Đọc thêm: [trạng thái chuẩn](README.md), [yêu cầu](01-YeuCau.md), [kiến trúc](02-KienTruc.md), [flow task 1001](NhiemVuNgay-FlowMap.md), [nghiên cứu](07-NghienCuu-KyThuat-Memory-RE.md).
