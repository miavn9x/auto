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
4. `doc/Agent-Handoff.md` — sổ bàn giao giữa các nền tảng. Mỗi lượt **append một mục mới** (nền tảng, ngày, mục tiêu, file đọc/sửa, hành vi hoàn tất, build/test đã chạy hay chưa, việc còn lại); **giữ lại mục cũ**, không viết lại báo cáo của agent khác, không ghi "xong" nếu chưa kiểm tra. Luôn ưu tiên code/tài liệu hiện hành hơn lịch sử cũ.

## Quy tắc code và vận hành

- Source mới và chức năng mới đặt trong `src/AutoDock/<Module>/`; một project WinForms duy nhất `src/AutoDock/AutoDock.csproj`. Không sửa `archive/`, không đặt mã nguồn vào `bin/` hoặc `obj/`, không tạo project ứng dụng thứ hai.
- Cấu trúc module chuẩn: `DeviceResearch`, `EmulatorControl`, `GameConnection`, `DailyQuest`, `DesktopUI`; namespace = `AutoDock.<Module>` (khớp 1-1 với thư mục), mỗi module chia `Models/` (dữ liệu) — `Services/` (logic) — `Persistence/` (nếu cần) — `DesktopUI/` (control). `tests/AutoDock.Tests/AutoDock.Tests.csproj` (namespace `AutoDock.Tests`). Không dùng lại namespace cũ `AutoDock.V2.*`, `AutoDock.App`, `NhiemVuNgay`.
- Ưu tiên số 1: lưu danh sách giả lập ADB bền vững (`DeviceResearch`), giữ nguyên layout UI hiện tại.
- Checkbox tổng (`AutoRequested`/`row.Selected`) của mọi giả lập **mặc định OFF khi mở app**; không khôi phục từ file. Tắt tổng thì dừng/hủy auto đang chờ nhưng giữ cấu hình con. Nút X/đóng thoát hẳn; thu nhỏ xuống khay mới chạy nền.
- Không dùng macro, tọa độ, chụp/quét màn hình, OCR, pixel matching, accessibility/UI-tree hay đọc RAM để suy ra tiến độ nhiệm vụ hoặc thực hiện gameplay. Ngoại lệ hẹp do người dùng yêu cầu: `CloseEventBanner`, `RestartAfterOtherDeviceLogin` và điều hướng thủ công để chép tên quest vào catalog; không mở rộng sang đọc quest state.
- ADB chỉ là transport/discovery. Chưa có game connector/executor đã xác minh → trả `Unsupported`, không gọi "đang chạy" khi mới bật checkbox, không tạo worker giả báo completed.
- Mọi thao tác ADB/game trên cùng serial đi qua `DeviceOperationCoordinator` (tuần tự); serial khác chạy song song.
- Hoãn Obfuscation tới khi code hoàn chỉnh; chưa thêm công cụ/bước obfuscation vào build. Không bật `PublishTrimmed`/NativeAOT cho WinForms.
- Build dev/test: `build.cmd`, `build.cmd test`. Bản portable 1 file: `build.cmd portable` → `dist/AutoDock-win-x64/AutoDock.exe`.
- Nếu code và tài liệu khác nhau, ghi rõ điểm lệch; không tự tuyên bố capability chưa có là đã hoạt động. Khi rà bug "bật không chạy", trace hết call path và xác nhận có callsite thực tế.

## Phân biệt file hướng dẫn

- `AGENTS.md` (gốc): entry point chung cho mọi agent, được git theo dõi.
- `CLAUDE.md` (gốc): bản trỏ tới `AGENTS.md` cho Claude Code, được git theo dõi.
- `src/AutoDock/AGENTS.md`: bản đồ kỹ thuật chi tiết của mã nguồn.
