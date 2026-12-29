# AutoDock · Bản nhớ nhanh cho agent

**Đối chiếu: 2026-12-29.** Đây là bản tóm tắt và định tuyến; source cùng tài liệu chuẩn hiện hành có quyền ưu tiên. Handoff cũ chỉ là lịch sử.

## Sự thật cần giữ

- App duy nhất: `src/AutoDock/AutoDock.csproj`; source nằm dưới `src/AutoDock/<Module>/`.
- Danh sách giả lập lưu JSON schema 2; discovery dùng một ADB chính ổn định, ưu tiên Android SDK trước ADB vendor để tránh client cũ restart server chung làm mất serial; phân loại provider từng dòng và route lifecycle theo provider. Công tắc auto tổng khởi tạo OFF; bật chưa đồng nghĩa quest chạy.
- Nhịp discovery là 15 giây; runtime process/activity kiểm tra theo chu kỳ 90 giây, ANR tối đa mỗi 5 phút và chỉ cho giả lập có công tắc tổng ON. Identity/package probe được cache khoảng 30 phút (có jitter), tối đa 2 probe đồng thời. BlueStacks đang chạy nhưng thiếu ADB connection được tự connect từ `bluestacks.conf` (tối đa 2 luồng, timeout 4 giây, cooldown lỗi 60 giây).
- DailyQuest có 18 lựa chọn cấu hình. Task 1001 login vẫn one-shot. Task 1002 `summon-heroes` có executor C#; checkbox free ON là free-only, OFF là free-if-ready rồi dùng thẻ cho phần còn thiếu. Mỗi lượt bật popup kết quả; mode dùng thẻ tiếp tục bằng CTA x1 khi task dưới 2/2 và đủ thẻ, đọc lại progress sau từng lượt, dừng ở 2/2/thiếu thẻ/readback không xác nhận. Không x10/claim task. Nếu đã 2/2 nhưng màn Chiêu Mộ còn mở, executor kiểm tra rồi back tối đa hai lần với readback để quay về TaskView mà không quay thêm. Mode free-only chưa đủ thì retry random 55–65 phút ngoài queue.
- Ngoại lệ runtime áp dụng hẹp cho `com.thegioinuoc.vn`, task `1001` và `1002` trên LDPlayer/BlueStacks theo yêu cầu trực tiếp. Không mở rộng package/gameplay. Claim task 1001 cần server response/readback.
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
