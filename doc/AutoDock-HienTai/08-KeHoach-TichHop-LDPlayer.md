# Kế hoạch tích hợp LDPlayer vào AutoDock

Ngày lập: 2026-12-27

## Mục tiêu

Cho AutoDock phát hiện và quản lý được LDPlayer theo đúng instance, đồng thời giữ hành vi BlueStacks hiện có. Việc nhìn thấy thiết bị qua ADB chỉ xác nhận kết nối; không tự chứng minh khả năng mở/tắt/restart instance.

## Phạm vi theo giai đoạn

### Giai đoạn 1 — ADB discovery

- Tìm `adb.exe` của LDPlayer theo cài đặt thực tế, không phụ thuộc ổ đĩa `E:`.
- Giữ nguyên `AUTODOCK_ADB_PATH`, Android SDK và đường dò BlueStacks.
- Dùng ADB để đọc danh sách thiết bị/trạng thái/package như luồng hiện tại.
- Hiện tên trung tính theo nguồn đã xác định; không gắn nhãn mọi thiết bị là BlueStacks.
- Không suy ra nhà giả lập từ serial đơn lẻ vì `emulator-5554` có thể trùng giữa các nhà giả lập.

### Giai đoạn 2 — Cô lập điều khiển BlueStacks

- Chỉ gọi `BlueStacksInstanceService` khi ánh xạ được một instance BlueStacks duy nhất.
- Khi dùng ADB LDPlayer, không chuyển serial LDPlayer vào bộ ánh xạ BlueStacks.
- Xóa mapping BlueStacks cũ nếu discovery hiện tại không xác nhận lại mapping đó.
- Nếu thiếu adapter điều khiển đúng nhà giả lập, báo rõ chưa hỗ trợ thay vì gửi lệnh có thể nhắm nhầm.

### Giai đoạn 3 — Xác minh lifecycle LDPlayer

- Xác minh lệnh được hỗ trợ để liệt kê, mở, tắt và restart instance.
- Xác minh cách ánh xạ instance ID/name với ADB serial hiện hành và xử lý nhiều instance.
- Chỉ dùng nguồn tài liệu/hành vi có thể kiểm chứng; không suy ra CLI từ chuỗi nội bộ trong binary.
- Nếu không xác minh được một thao tác hoặc ánh xạ không duy nhất, thao tác đó tiếp tục trả `Unsupported`.

### Giai đoạn 4 — Tích hợp lifecycle

- Tách adapter LDPlayer trong `EmulatorControl`; không nhét lệnh shell vào UI.
- Mỗi lệnh phải nhắm một instance duy nhất và xác minh kết quả qua ADB.
- Thao tác trên cùng serial đi qua `DeviceOperationCoordinator`.
- BlueStacks và LDPlayer dùng adapter riêng; không thay đổi nghĩa checkbox tổng.
- Không gọi auto nhiệm vụ là đang chạy; quest live vẫn `Unsupported` cho đến khi có game connector/executor đã xác minh.

## Phân công

| Người nhận | Phạm vi sở hữu | Kết quả cần bàn giao |
|---|---|---|
| Gemini · `AD-LDPLAYER-LIFECYCLE-RESEARCH-GEMINI-20261227-01` | Chỉ nghiên cứu; không sửa source | Báo cáo nguồn xác thực về CLI, serial mapping, đường cài đặt/registry và các điểm chưa xác minh tại `LDPlayer-Lifecycle-Gemini.md` |
| OpenCode · `AD-LDPLAYER-ADB-LOCATOR-OPENCODE-20261227-01` | Chỉ `src/AutoDock/GameConnection/Services/AdbExecutableLocator.cs` | Tìm LDPlayer ADB qua cài đặt thực tế, không hardcode ổ E; giữ các nguồn ADB hiện có |
| Codex · `AD-LDPLAYER-UPGRADE-CODEX-20261227-01` | `DeviceResearchService.cs`, `MainForm.DeviceRuntime.cs`, `MainForm.DeviceListActions.cs` | Tách discovery khỏi lifecycle, bỏ nhãn BlueStacks mặc định, chặn gọi BlueStacks khi không ánh xạ duy nhất |

Mọi agent phải `ack` task trên bus trước khi sửa file được giao. Nếu phát sinh nhu cầu đụng file ngoài phạm vi, gửi `ask` và chờ điều phối lại.

## Tiêu chí hoàn tất

1. Khi LDPlayer đang chạy, AutoDock dùng ADB đã tìm được để thấy đúng serial và trạng thái thiết bị.
2. Thiết bị LDPlayer không bị ghi nhãn BlueStacks chỉ vì serial có dạng `emulator-*`.
3. Không có lệnh BlueStacks nào được gửi nếu không resolve duy nhất instance BlueStacks.
4. Lifecycle LDPlayer chỉ bật sau khi lệnh và instance/serial mapping được xác minh; timeout/ambiguous phải báo lỗi hoặc `Unsupported`.
5. Build kiểm tra dùng `build.cmd verify` trong vùng `bin/build-test/`; không thay bản đang dùng. Test chỉ chạy khi được yêu cầu.
6. Không thêm đọc RAM, root, debugger, `/proc/[pid]/mem` hay memory scan để suy ra quest/gameplay. Hướng nghiên cứu memory vẫn ở tiến trình mẫu được phép.

## Trạng thái hiện tại

- LDPlayer tại `E:\LDPlayer\LDPlayer9` đang hiện `emulator-5554` trạng thái `device` khi chạy ADB riêng của LDPlayer.
- Source trước thay đổi chưa dò LDPlayer ADB; UI gắn nhãn mọi thiết bị là BlueStacks; lifecycle chỉ có BlueStacks.
- Codex đã chỉnh discovery/lifecycle: nhãn theo provider, mapping cũ được xóa nếu discovery hiện tại không xác nhận; khi ADB client là LDPlayer thì không gọi resolver BlueStacks. Thêm `LdPlayerInstanceService`: map tên instance duy nhất qua `ldconsole list` + `adb --name ... get-serialno`, `launch/quit` theo tên, xác nhận trạng thái qua ADB. `build.cmd verify` sau tích hợp đạt 0 warning/0 error; chưa chạy test và chưa gửi lệnh mở/tắt thật trên instance.
- OpenCode đã hoàn tất riêng `AdbExecutableLocator.cs`: registry XuanZhi/HKLM+HKCU và thư mục chuẩn trên ổ cố định; LDPlayer được ưu tiên trước BlueStacks/SDK/PATH sau override và ADB cạnh app. Chưa chạy build task-side; Codex đang verify tích hợp.
- Task Gemini bị hủy theo chỉ đạo đại lão; Codex tiếp quản và tự xác minh bằng tài liệu chính thức cùng CLI cục bộ.
- OpenCode đã hoàn tất audit read-only tại `LDPlayer-Local-CLI-OpenCode.md`: ở 16:21–16:22, `list2`/`isrunning` báo running, PID khớp tiến trình và `adb --index 0 get-serialno` khớp serial ADB. Lượt trước báo stop; chưa đủ bằng chứng giải thích chuyển trạng thái.

## Bằng chứng CLI và điểm cần làm rõ

- Tài liệu hỗ trợ chính thức LDPlayer xác nhận `ldconsole.exe`/`dnconsole.exe` có `launch --name|--index`, `quit --name|--index`, và `list2` trả index, title, trạng thái Android, PID cùng thông tin cửa sổ: [Introduction to LDPlayer Command Line Interface](https://www.ldplayer.net/support/introduction-to-ldplayer-command-line-interface.html).
- Trên máy hiện tại, `E:\LDPlayer\LDPlayer9\ldconsole.exe adb --index 0 --command get-serialno` trả `emulator-5554`; truy vấn `getprop`/Android ID qua cùng index cũng trả dữ liệu của thiết bị đang thấy qua ADB.
- Lượt đo đầu `list2`/`isrunning` báo stopped nhưng ADB online; audit OpenCode 18 phút sau thấy running và PID khớp. Chưa có log liên tục để giải thích vì sao trạng thái đổi. Implementation không dựa vào cờ đó làm nguồn duy nhất; nó xác minh name↔serial qua CLI và xác nhận ADB sau lifecycle.
- Lifecycle đã được build-verify, chưa chạy launch/quit trên instance thật vì thao tác sẽ tác động phiên giả lập đang dùng. Cần kiểm chứng runtime có chủ đích trước khi tuyên bố đã xác nhận vận hành trên máy này.
