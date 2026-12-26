# AGENTS.md · AutoDock

File này là điểm vào chung cho **mọi agent/model AI** (Claude Code, Codex, OpenCode, Gemini CLI, Antigravity...) làm việc trong workspace `C:\Users\Mia_9x\Desktop\auto`. Đọc trước khi sửa bất cứ file nào.

## Quy ước giao tiếp

- Luôn trả lời bằng **tiếng Việt**; giải thích code và lệnh terminal bằng tiếng Việt dễ hiểu, trước khi chạy lệnh.
- Giữ nguyên tên biến, tên hàm, cú pháp code và đường dẫn tiếng Anh; không dịch tên định danh.
- Gọi người dùng là **đại lão**.
- Không dùng thuật ngữ tiếng Anh nếu giải thích được bằng tiếng Việt.

## Tài liệu bắt buộc đọc

1. `doc/AutoDock-HienTai/AI-Memory.md` — bản nhớ nhanh và cách chọn ngữ cảnh; dùng để định tuyến, không thay thế nguồn chuẩn.
2. `src/AutoDock/AGENTS.md` — bản đồ module, hiện trạng code, bản đồ UI, quy tắc dữ liệu và quy trình thêm chức năng. Đọc trước khi sửa anything dưới `src/AutoDock`.
3. `doc/AutoDock-HienTai/README.md` — mục tiêu sản phẩm, trạng thái thật, nguyên tắc bắt buộc; chỉ mở tài liệu con liên quan đến việc đang làm.
4. `doc/Agent-Handoff.md` — sổ bàn giao giữa các nền tảng. Sau **mọi nhiệm vụ**, kể cả chỉ đọc/phân tích, append một mục mới (nền tảng, ngày, mục tiêu, file đọc/sửa, kết quả, build/test đã chạy hay chưa, việc còn lại); **giữ lại mục cũ**, không viết lại báo cáo của agent khác, không ghi "xong" nếu chưa kiểm tra. Luôn ưu tiên code/tài liệu hiện hành hơn lịch sử cũ.

## Phối hợp giữa agent

- Kênh chung là `doc/AutoDock-HienTai/agent-bus.jsonl`; chỉ nối thêm một dòng JSON hợp lệ, không sửa/xóa dòng cũ. Không ghi bí mật, token hoặc transcript thô.
- Codex là trưởng nhóm tạm thời theo phân công hiện tại; người dùng có thể đổi trưởng nhóm hoặc giao việc trực tiếp bất cứ lúc nào.
- Trước khi nhận việc, đọc mục handoff mới nhất và các tin bus liên quan chưa xử lý. Phiên mới phải rà bus để tìm việc còn mở; trong cùng phiên chỉ đọc phần dòng mới từ mốc đã ghi nhận, không nạp lại cả lịch sử mỗi lượt.
- Việc giao qua bus phải có mã việc duy nhất và nêu agent nhận, phạm vi/file sở hữu, kết quả mong muốn. Agent nhận nối `ack` trước khi sửa; nếu chưa rõ phạm vi hoặc có trùng file, gửi `ask` và chờ trưởng nhóm/người dùng chốt.
- Mọi agent phải kiểm tra cây thư mục hiện hành trước khi sửa và tuân theo `src/AutoDock/AGENTS.md`. Source ứng dụng hiện hành chỉ nằm dưới `src/AutoDock/<Module>/`; không tạo/sửa source ở `src/Models`, `archive`, `bin` hoặc `obj`, không tạo project ứng dụng thứ hai. Handoff lịch sử không được dùng làm bản đồ source hiện tại.
- Nếu người dùng giao trực tiếp, làm theo yêu cầu người dùng; trước khi sửa, báo phạm vi dự kiến lên bus để tránh đụng thay đổi đang có. Không chờ bus cho phép khi không có xung đột.
- Khi có thay đổi đáng kể, bị chặn hoặc hoàn tất, nối `info` ngắn: mã việc, trạng thái, file đã sửa, kiểm tra đã chạy/chưa chạy và bước tiếp. Không cần gửi tin cho từng thao tác nhỏ.
- Khi kết thúc **mọi nhiệm vụ**, kể cả chỉ đọc/phân tích hoặc không sửa file, append handoff theo quy định. Không coi im lặng của agent khác là xác nhận hay hoàn tất.
- Chỉ sửa `AI-Memory.md` hoặc tạo ECC memory khi có quyết định/kiến thức bền cần dùng lại; không chép lặp handoff vào nhiều nơi.

## Quy tắc code và vận hành

- Source mới và chức năng mới đặt trong `src/AutoDock/<Module>/`; một project WinForms duy nhất `src/AutoDock/AutoDock.csproj`. Không sửa `archive/`, không đặt mã nguồn vào `bin/` hoặc `obj/`, không tạo project ứng dụng thứ hai.
- Cấu trúc module chuẩn: `DeviceResearch`, `EmulatorControl`, `GameConnection`, `DailyQuest`, `DesktopUI`; namespace = `AutoDock.<Module>` (khớp 1-1 với thư mục), mỗi module chia `Models/` (dữ liệu) — `Services/` (logic) — `Persistence/` (nếu cần) — `DesktopUI/` (control). `tests/AutoDock.Tests/AutoDock.Tests.csproj` (namespace `AutoDock.Tests`). Không dùng lại namespace cũ `AutoDock.V2.*`, `AutoDock.App`, `NhiemVuNgay`.
- Ưu tiên số 1: lưu danh sách giả lập ADB bền vững (`DeviceResearch`), giữ nguyên layout UI hiện tại.
- Checkbox tổng (`AutoRequested`/`row.Selected`) của mọi giả lập **mặc định OFF khi mở app**; không khôi phục từ file. Tắt tổng thì dừng/hủy auto đang chờ nhưng giữ cấu hình con. Nút X/đóng thoát hẳn; thu nhỏ xuống khay mới chạy nền.
- Không dùng macro, tọa độ, chụp/quét màn hình, OCR, pixel matching, accessibility/UI-tree hay đọc RAM để suy ra tiến độ nhiệm vụ hoặc thực hiện gameplay. Ngoại lệ hẹp do người dùng yêu cầu: `CloseEventBanner`, `RestartAfterOtherDeviceLogin` và điều hướng thủ công để chép tên quest vào catalog; không mở rộng sang đọc quest state.
- ADB chỉ là transport/discovery. Chưa có game connector/executor đã xác minh → trả `Unsupported`, không gọi "đang chạy" khi mới bật checkbox, không tạo worker giả báo completed.
- Mọi thao tác ADB/game trên cùng serial đi qua `DeviceOperationCoordinator` (tuần tự); serial khác chạy song song.
- Hoãn Obfuscation tới khi code hoàn chỉnh; chưa thêm công cụ/bước obfuscation vào build. Không bật `PublishTrimmed`/NativeAOT cho WinForms.
- Toàn bộ output build nằm dưới `bin/`. Bản dùng thật: `build.cmd` → `bin/AutoDock.exe` (đóng bản đang mở trước khi ghi). **AI bắt buộc kiểm tra trong vùng riêng:** `build.cmd verify` → `bin/build-test/`, không chạm/đóng bản đang dùng; `build.cmd verify test` build rồi chạy test từ vùng đó. `build.cmd test` chạy test từ `bin/tests/`. Portable: `build.cmd portable` → `bin/portable/AutoDock.exe`. Không phát hành file trong `bin/.publish-stage` (thư mục tạm được xóa sau publish).
- Nếu code và tài liệu khác nhau, ghi rõ điểm lệch; không tự tuyên bố capability chưa có là đã hoạt động. Khi rà bug "bật không chạy", trace hết call path và xác nhận có callsite thực tế.

## Phân biệt file hướng dẫn

- `AGENTS.md` (gốc): entry point chung cho mọi agent, được git theo dõi.
- `CLAUDE.md` (gốc): bản trỏ tới `AGENTS.md` cho Claude Code, được git theo dõi.
- `src/AutoDock/AGENTS.md`: bản đồ kỹ thuật chi tiết của mã nguồn.
