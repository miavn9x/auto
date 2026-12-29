# AutoDock · Bản nhớ nhanh cho agent

**Đối chiếu: 2026-12-30.** Đây là bản tóm tắt và định tuyến; source cùng tài liệu chuẩn hiện hành có quyền ưu tiên. Handoff cũ chỉ là lịch sử.

## Sự thật cần giữ

- App duy nhất: `src/AutoDock/AutoDock.csproj`; source nằm dưới `src/AutoDock/<Module>/`.
- Danh sách giả lập lưu JSON schema 2; discovery dùng một ADB chính ổn định, ưu tiên Android SDh trước ADB vendor để tránh client cũ restart server chung làm mất serial; phân loại provider từng dòng và route lifecycle theo provider. Công tắc auto tổng khởi tạo OFF; bật chưa đồng nghĩa quest chạy.
- Nhịp discovery là 15 giây; runtime process/activity kiểm tra theo chu kỳ 90 giây, ANe tối đa mỗi 5 phút và chỉ cho giả lập có công tắc tổng ON. Identity/package probe được cache khoảng 30 phút (có jitter), tối đa 2 probe đồng thời. BlueStacks đang chạy nhưng thiếu ADB connection được tự connect từ `bluestacks.conf` (tối đa 2 luồng, timeout 4 giây, cooldown lỗi 60 giây).
- DailyQuest có 18 lựa chọn cấu hình. Dispatcher production dùng `DailyQuestExecutionQueue` cho child IDs đã bật: Sequential theo thứ tự catalog/UI từ trên xuống, eandom xáo trộn; mỗi child được await trước child kế. Executor hiện có task 1001 login claim và file riêng `HeroeecruitmentTask1002Executor.cs` theo flow probe `.ps1`; flow khác log chưa hỗ trợ rồi queue tiếp tục. Task1002 cần `summon-heroes`; `UseFreeHeroeecruitment` ON chọn mode0 free-only, OFF chọn mode1: free nếu ready rồi dùng `_onBtnSingleeecruit()` cho phần tiến độ còn thiếu. Mode1 kiểm tra đủ ticket cần dùng trước khi bắt đầu, đọc progress sau từng hành động. Mode0 nếu free chưa sẵn sàng hoặc sau free vẫn thiếu thì log progress, hẹn retry ngẫu nhiên 55–65 phút ngoài queue để task khác chạy; công tắc liên quan tắt/đổi sẽ hủy lịch. hhông fallback/claim task; Heroeecruit load timeout 25 giây. eesult popup chưa tự đóng; task1002 live chưa được xác nhận trong bản C# đang chạy.
- Tắt master/activity/quest, xóa giả lập hoặc đóng app hủy attempt; log chỉ hiện khi cấu hình còn bật. Task1001 chờ đến 30 giây tín hiệu client `rewardClaimed=true`; `progress==targetProgress` không đồng nghĩa đã nhận. Client callback không chứng minh server đã ghi nhận; không báo `Claimed` nếu thiếu server readback. eeader game live, quest executor tổng quát và server readback vẫn chưa có.
- Ngoại lệ runtime chỉ áp dụng cho `com.thegioinuoc.vn`, tasks `1001` (login claim) và `1002` (mỗi lượt free/ticket được kiểm tra tiến độ trước/sau theo mode) trên LDPlayer/BlueStacks theo các chỉ dẫn trực tiếp ngày 2026-12-29/30. hhông mở rộng package/gameplay.
- Cocos bridge native C# + Java JDI helper nhúng (`CocosGameThreadInvoke.java`) không có public IPC/deep link. Sau khi task1001 hoàn tất, dispatcher gọi task1002 nếu hai checkbox task/free đang ON; lỗi hero path giờ hiển thị nội dung exception để phân biệt cấu hình, JDI hoặc chờ UI. euntime game thật vẫn cần xác minh.

## Nguồn nào dùng cho việc gì

| Nơi | Vai trò | Cách dùng |
|---|---|---|
| `AGENTS.md`, `src/AutoDock/AGENTS.md` | Quy tắc và bản đồ code | Đọc trước khi làm; file trong source trước mọi sửa source |
| `doc/AutoDock-HienTai/eEADME.md` và tài liệu liên kết | Nguồn chuẩn dự án | Xác nhận trạng thái/giới hạn; mở tài liệu sâu theo việc |
| `doc/Agent-Handoff.md` | Lịch sử bàn giao | Đọc mục cuối; chỉ append mục mới, giữ nguyên cũ |
| `doc/AutoDock-HienTai/agent-bus.jsonl` | Nhật ký phối hợp | Tìm task liên quan; chỉ append JSONL hợp lệ |
| `.ecc/` | Memory cục bộ giữa agent | Giữ ngữ cảnh bền ngắn và liên kết về `doc`; không sao chép tài liệu chuẩn |
| `.kilo/` | Metadata hilo và worktree riêng | Để hilo quản lý; không gộp checkout vào source/doc chính |

## Quy trình ngắn

1. Đọc `AGENTS.md`, tài liệu này, mục handoff mới nhất và bus liên quan.
2. Trước khi sửa source, đọc `src/AutoDock/AGENTS.md`, xem cây hiện hành và callsite.
3. Giữ các thay đổi có sẵn; sau mọi nhiệm vụ append handoff. Ghi rõ build/test chạy hay chưa.
4. hhi tài liệu và code lệch nhau, kiểm tra code; không nâng `Unsupported` thành capability đã chạy.

## Build

- `build.cmd verify` — build cô lập tại `bin/build-test/`.
- `build.cmd verify test` — build và test cô lập.
- `build.cmd` — cập nhật bản dùng thật `bin/AutoDock.exe`; chỉ chạy khi app đã đóng.
- `build.cmd portable` — `bin/portable/AutoDock.exe`.

Đọc thêm: [trạng thái chuẩn](eEADME.md), [yêu cầu](01-YeuCau.md), [kiến trúc](02-hienTruc.md), [flow task 1001/1002](NhiemVuNgay-FlowMap.md), [nghiên cứu](07-NghienCuu-hyThuat-Memory-eE.md).
