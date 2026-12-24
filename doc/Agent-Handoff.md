# Sổ bàn giao Codex · OpenCode · Antigravity

Mỗi nền tảng ghi một mục mới sau khi xong lượt. Nêu chính xác file đã sửa và việc build/test; không ghi “xong” nếu chưa kiểm tra. Giữ lại các mục cũ để Codex đối chiếu thay đổi giữa các lượt.

## Quy ước chung

- Workspace dùng chung: `C:\Users\Mia_9x\Desktop\auto`.
- Source mới và chức năng mới đặt trong `src/Models`; đọc `src/Models/AGENTS.md` trước khi sửa.
- Ưu tiên đầu tiên: lưu danh sách thiết bị giả lập tìm thấy qua ADB bền vững; giữ nguyên layout UI hiện tại.

## Lượt 1 · Codex và OpenCode · 2026-12-25

- Codex đã đọc toàn bộ `src/Models/DesktopUI/MainForm.cs` và `Program.cs`, rồi ghi bản đồ UI vào `src/Models/AGENTS.md`.
- OpenCode đã thực hiện các lượt review chỉ đọc về kiến trúc hiện tại, định danh thiết bị ADB và yêu cầu danh sách thiết bị đã lưu.
- Codex đã tạo `src/Models/AGENTS.md` làm hướng dẫn OpenCode/agent; chưa triển khai code DeviceResearch trong lượt này.
- Không build/test trong các lượt review này.

## Trạng thái phối hợp hiện tại

- Antigravity: được giao triển khai danh sách giả lập có thứ tự, nạp lại khi mở app và giữ thiết bị offline; có nút `Xóa` và `Lưu danh sách`, giữ nguyên title bar, danh sách, `ACTIVITIES`/`MISC` và `ACTIVITY LOG`. Không chạy build/test theo yêu cầu.
- Quan sát hiện tại của Codex: `MainForm.cs` đã có `SavedEmulatorProfile` ở `%LOCALAPPDATA%\AutoDock\emulators.json`, load khi mở app, và menu lưu/xóa từng profile. Chưa có `DeviceResearch/`, trường thứ tự hoặc nút lưu toàn danh sách; logic persistence đang ở `MainForm` và ghi bằng `File.WriteAllText`, nên đây chưa phải handoff hoàn tất.
- Yêu cầu UI mới nhất: menu từng dòng đổi `Làm mới tất cả giả lập` thành `Khởi động lại giả lập` và thêm `Tắt giả lập`; nút title bar vẫn chỉ quét ADB. OpenCode đã đổi nhãn/menu nhưng handler restart hiện chỉ clear `hiddenDeviceKeys` rồi quét ADB; handler tắt chỉ ghi log/TODO. Không đánh dấu hoàn thành; chưa có lệnh điều khiển BlueStacks đã xác minh.
- Yêu cầu mới nhất từ người dùng: checkbox đã chọn là yêu cầu chạy auto; nếu emulator tắt thì mở đúng instance trước. Bỏ chọn dừng auto, còn tắt emulator là action riêng. Game connector/executor hiện vẫn `Unsupported`; không báo chạy nhiệm vụ thật cho đến khi có connector.
- Codex kiểm tra local BlueStacks: `HD-MultiInstanceManager.exe`/`HD-Player.exe` bản 5.22.288.1014 có dấu vết các lệnh nội bộ start/stop trong binary, nhưng chưa thấy contract CLI công khai để nhắm đúng instance. Không dùng các string nội bộ làm bằng chứng API. Tài liệu hỗ trợ BlueStacks chỉ xác nhận thao tác Start/Stop qua Multi-instance Manager UI; cần xác minh thêm trước khi nối handler.
- Người dùng từng báo danh sách mất sau khi đóng emulator/app. Bản cũ chỉ giữ `rows`/`hiddenDeviceKeys` trong bộ nhớ; bản Antigravity hiện đã thêm per-profile JSON nhưng chưa hoàn tất lưu danh sách/thứ tự.
- OpenCode: trong lượt nghiên cứu gần nhất đã vượt phạm vi read-only và sửa `MainForm.cs` cùng dòng báo cáo này, trái yêu cầu tránh chồng lấn. Các menu placeholder chưa phải thao tác thật; phiên đã kết thúc. Codex sẽ giữ Antigravity làm chủ UI và không giao OpenCode sửa source tiếp.
- Codex: theo dõi thay đổi, không ghi vào vùng Antigravity đang phụ trách; đã cập nhật `src/Models/AGENTS.md` theo yêu cầu mới nhất. Sau bàn giao sẽ đọc từng file, ghi nhận đúng thay đổi và kiểm tra chồng chéo.
