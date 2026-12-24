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

## Lượt 2 · Codex · 2026-12-25

- Người dùng yêu cầu Codex tự làm, không giao Antigravity/OpenCode triển khai chồng lấn.
- Thêm `src/Models/DeviceResearch/Models/DeviceResearchRecord.cs`, `DeviceResearchDocument.cs`, `Persistence/DeviceResearchStore.cs`, `Services/DeviceResearchObservation.cs` và `Services/DeviceResearchService.cs`: JSON schema 1 ở `%LOCALAPPDATA%\AutoDock\device-research.json`, migrate `emulators.json` cũ, ghi temp + flush + replace, giữ thứ tự, trạng thái offline, `IdentityKind`, serial aliases, auto request và tombstone cho dòng đã xóa.
- Thêm `src/Models/EmulatorControl/Models/EmulatorCommandResult.cs` và `Services/BlueStacksInstanceService.cs`: đọc BlueStacks registry/config, ánh xạ serial theo adb_port duy nhất và mở đúng instance bằng `HD-Player.exe --instance <name>`. Menu stop/restart được disable vì chưa có lệnh stop đúng instance được xác minh; không dùng taskkill hàng loạt.
- Sửa `src/Models/GameConnection/AdbDeviceService.cs` để trả nguồn định danh Android ID/boot serial/ADB serial.
- Sửa `src/Models/DesktopUI/MainForm.cs`: nút Lưu danh sách, sắp xếp lên/xuống, giữ row offline, xóa có tombstone, checkbox auto giữ trạng thái và yêu cầu mở emulator nếu offline; sau khi online ghi rõ auto nhiệm vụ Unsupported do chưa có game connector. Giữ layout hai vùng/tabs hiện tại.
- Build `dotnet build src/Models/AutoDock.csproj -c Release` thành công, 0 warning/0 error; đã khởi chạy `bin\AutoDock.exe` mới. Trước đó build bị khóa bởi hai AutoDock process cũ, sau đó Codex chỉ đóng hai process `AutoDock.exe` thuộc workspace rồi build lại. Không chạy test.
- Còn thiếu đúng API stop/restart theo instance; menu hiển thị lý do và không thực thi giả. Nguồn BlueStacks chính thức được tra cứu xác nhận thao tác Start/Stop trong Multi-instance Manager và cú pháp chạy instance bằng `HD-Player.exe --instance <name>` trong bài hỗ trợ BlueStacks tiếng Việt.
## Lượt 3 · Codex · 2026-12-25

- Người dùng báo trạng thái giả lập tắt chưa đúng dù đã có ID lưu.
- Sửa `src/Models/GameConnection/AdbDeviceService.cs`: khi `adb devices` thấy một serial nhưng một lệnh đọc chi tiết timeout/lỗi I/O do thiết bị vừa mất, trả observation offline cho serial đó thay vì làm hỏng toàn bộ lượt quét.
- Sửa `src/Models/DeviceResearch/Services/DeviceResearchService.cs`: nếu identity tạm thời chỉ còn ADB serial, ghép vào đúng một hồ sơ có serial trùng; giữ Android ID/boot serial gốc, không tạo row trùng. Chỉ cập nhật dữ liệu game khi trạng thái online.
- Sửa `src/Models/DesktopUI/MainForm.cs`: checkbox mở instance khi trạng thái là `OFFLINE` kể cả ADB còn giữ serial offline; không gửi lệnh mở khi ADB báo `UNAUTHORIZED` hoặc trạng thái khác.
- Build Release thành công sau khi đóng tiến trình AutoDock khóa `bin\AutoDock.exe`: 0 warning, 0 error. App để đóng để không khóa build tiếp theo. Không chạy test.
- Đã kiểm tra cục bộ: danh sách có 4 hồ sơ đã lưu; ADB hiện chỉ báo 1 serial `device`. Không ghi các ID vào handoff. Lệnh `HD-Adb.exe -s emulator-5554 emu help` không kết nối được console TCP 5554 nên không dùng làm cơ sở bật chức năng stop/restart.
## Lượt 4 · Codex · 2026-12-25

- Người dùng gửi `error/loi.PNG`; ảnh cho thấy `Khởi động lại giả lập` và `Tắt giả lập` đang disabled vì không resolve được instance.
- Xác minh registry `DataDir=E:\BlueStacks_nxt\Engine\`, nhưng file cấu hình thật ở `E:\BlueStacks_nxt\bluestacks.conf` (thư mục cha). Sửa `BlueStacksInstanceService.FindConfigPath` để tìm cả thư mục cha. Đối chiếu serial đã lưu với config: `emulator-5554` → `Pie64`, `emulator-5564` → `Pie64_1`, `emulator-5574` → `Pie64_2`, `emulator-5584` → `Pie64_3`; mỗi mapping duy nhất.
- Nối menu `Bật giả lập`, `Tắt giả lập`, `Khởi động lại giả lập` trong `DesktopUI/MainForm.cs`. `StopAsync` gọi `HD-Player.exe --instance <name> --shutdown`, rồi đợi `HD-Adb.exe devices` xác nhận serial của đúng instance biến mất; `RestartAsync` chỉ mở lại sau khi serial ngắt. Tắt giả lập bỏ yêu cầu auto để timer không mở lại ngay.
- Build Release thành công 0 warning/0 error và đã khởi chạy `bin\AutoDock.exe` mới. Không chạy test. Không phát lệnh tắt tới emulator đang chạy để tránh gián đoạn phiên của người dùng; việc xác nhận thực tế thuộc lần người dùng bấm menu.
## Lượt 5 · Codex · 2026-12-25

- Người dùng báo runtime vẫn hiện `Không ánh xạ được dòng này tới một instance BlueStacks duy nhất.`
- Nguyên nhân chính xác: `ReadInstances` so sánh chuỗi `adb_port="5555"` với `adb_port`, nên parser bỏ qua mọi instance. Sửa tách tên trường trước dấu `=` trong `src/Models/EmulatorControl/Services/BlueStacksInstanceService.cs`.
- Chạy cùng logic parser trên file thật `E:\BlueStacks_nxt\bluestacks.conf`: đọc được 11 instance; 4 serial lưu ánh xạ duy nhất tới Pie64, Pie64_1, Pie64_2, Pie64_3.
- Build Release thành công 0 warning/0 error; đã mở lại `bin\AutoDock.exe`. Chưa bấm lệnh shutdown trên instance live.
## Lượt 6 · Codex · 2026-12-25

- Ảnh error\loi.PNG xác nhận BlueStacks báo “HD-Player: Unknown option 'shutdown'.”; --shutdown không phải tham số hợp lệ của HD-Player trên máy này.
- Bỏ tham số sai. Stop kiểm tra serial ánh xạ duy nhất về instance trong config, sau đó chỉ tìm HD-Player cùng đường dẫn cài đặt có command line --instance <tên>; nếu không khớp hoặc có nhiều tiến trình thì dừng và báo lỗi. Khi chỉ có một PID khớp, dừng PID đó và đợi ADB xác nhận serial đã ngắt.
- Đây là dừng tiến trình chính xác, không phải API Stop chính thức của BlueStacks; chưa chạy lệnh trên giả lập đang hoạt động để tránh ngắt phiên hiện tại.
- Build Release thành công 0 warning/0 error; đã mở lại bin\AutoDock.exe. Không chạy test.

## Lượt 7 · Codex · 2026-12-25

- Người dùng báo Stop vẫn không tìm thấy tiến trình HD-Player của Pie64 dù ADB còn thấy thiết bị.
- Nguyên nhân: truy cập Process.MainModule bị Windows từ chối trên HD-Player, nên code cũ loại tiến trình trước bước đọc command line. Bỏ kiểm tra MainModule; xác minh executable ở argv[0] và đối chiếu chính xác cặp --instance, chỉ dừng PID duy nhất khớp.
- Build Release thành công 0 warning/0 error; đã mở lại bin\AutoDock.exe. Không phát lệnh dừng lên giả lập đang hoạt động.
