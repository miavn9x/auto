# Sửa lỗi treo BlueStacks khi ADB không phản hồi (OpenCode)

- Mã việc: `AD-HANG-EMULATOR-OPENCODE-20261226-02`
- Ngày: 2026-12-26
- Nền tảng: OpenCode
- Trạng thái: đã triển khai, build và test offline pass; **chưa thao tác emulator live** theo yêu cầu.

## Phạm vi

- Sửa: `src/AutoDock/EmulatorControl/Services/BlueStacksInstanceService.cs`
- Test mới: `tests/AutoDock.Tests/BlueStacksInstanceServiceTests.cs`
- Báo cáo: `doc/AutoDock-HienTai/FixTreEmulator-OpenCode.md`
- Không sửa `MainForm`, `GameRuntimeMonitor`, danh sách test chung hay source ngoài phạm vi.
- Giữ nguyên chữ ký public của `Start`, `StopAsync`, `RestartAsync`.

## Vấn đề trước khi sửa

`StopAsync` gọi `HD-Adb.exe devices` trước khi tìm tiến trình `HD-Player.exe`:

- Nếu lệnh ADB timeout thì `StopAsync` trả `Failed` và không bao giờ dừng được PID đã xác minh duy nhất.
- Khi ADB bị treo do emulator treo, đây là đúng tình huống cần dừng/khởi động lại instance.
- Nhánh timeout cũ chỉ kill tiến trình con HD-Adb khi lỗi timeout nội bộ; khi token bên ngoài bị hủy, tiến trình con có thể chưa được dọn dứt khoát.
- Việc phân loại quyết định nằm trực tiếp trong `StopAsync`, khó kiểm thử offline.

## Thay đổi đã triển khai

### 1. `StopAsync` không còn phụ thuộc ADB thành công để dừng PID đã xác minh

Thứ tự xử lý mới:

1. Giữ nguyên các kiểm tra an toàn:
   - `instanceName` hợp lệ;
   - danh sách serial không rỗng;
   - `HD-Player.exe` tồn tại;
   - instance có trong `bluestacks.conf`;
   - serial ánh xạ **duy nhất** tới đúng instance.
2. Tìm các tiến trình `HD-Player.exe` có đúng đường dẫn player và cặp `--instance <tên>`.
3. Đọc trạng thái ADB qua `HD-Adb.exe devices` dưới dạng kết quả có phân loại (`Succeeded` / `TimedOut` / `Failed`), không còn ném ngoại lệ timeout ra ngoài.
4. Quyết định bằng `BlueStacksStopPolicy.DecideBeforeStop`:
   - nhiều hơn một PID khớp instance: từ chối, không kill;
   - đúng một PID duy nhất: cho phép dừng PID đó **kể cả khi ADB timeout/lỗi**;
   - không có PID khớp:
     - ADB đọc được và không còn serial: trả `Success` (instance đã tắt);
     - ADB đọc được nhưng vẫn còn serial: trả `Failed`, không kill;
     - ADB timeout/lỗi: trả `Failed` kèm chẩn đoán, không kill và không mạo nhận đã tắt.
5. Nếu được phép dừng: chỉ gọi `Kill()` trên đúng PID đã xác minh, chờ tiến trình thoát, rồi polling ADB để xác nhận toàn bộ serial của instance đã biến mất.

Không kill theo tên hàng loạt, không dùng `reboot`, không tác động emulator live khi test.

### 2. Không báo thành công giả sau khi đã dừng PID

`BlueStacksStopPolicy.EvaluateConfirmation` kiểm tra kết quả polling sau khi dừng:

- ADB thành công và không còn serial: `ConfirmedStopped` → `Success`.
- Chưa hết thời gian chờ: `WaitForConfirmation` → tiếp tục chờ.
- Hết thời gian chờ, ADB đọc được nhưng vẫn còn serial: `FailedStillPresent` → `Failed` có PID và thông tin serial còn.
- Hết thời gian chờ, ADB vẫn timeout/lỗi: `FailedAdbUnavailable` → `Failed` nêu rõ đã dừng PID nào nhưng **chưa xác nhận được** serial đã ngắt, kèm chẩn đoán ADB.

`RestartAsync` vẫn chỉ gọi `Start` khi `StopAsync` trả `Succeeded`; nếu dừng thất bại hoặc chưa xác nhận được thì không mở lại để tránh báo trạng thái sai.

### 3. Xử lý timeout / `OperationCanceledException` và dọn tiến trình HD-Adb con

- `ReadAdbStatesAsync` trả `AdbProbeResult` thay vì ném `TimeoutException` ra ngoài:
  - timeout nội bộ 5 giây → `TimedOut("ADB không phản hồi trong 5 giây.")`;
  - lỗi khởi chạy, exit code khác 0, lỗi đọc stream → `Failed` có mô tả.
- Dùng khối `finally` gọi `TerminateChildProcess(process)`: nếu tiến trình HD-Adb còn sống thì kill toàn bộ cây tiến trình, chờ thoát ngắn và `Dispose` — áp dụng cho cả timeout nội bộ, hủy bên ngoài và lỗi bất thường.
- `StopAsync` bắt `OperationCanceledException` và các ngoại lệ khác một cách nhất quán, trả `Failed` có thông tin:
  - chưa dừng PID: thông báo đã hủy chờ xác nhận;
  - đang dừng PID: nêu rõ đang hủy khi dừng PID;
  - đã dừng PID nhưng bị hủy trước khi ADB xác nhận: nêu PID đã dừng và chưa xác nhận serial.

### 4. Tách logic quyết định để kiểm thử offline

Thêm các kiểu nội bộ trong cùng file:

- `AdbProbeStatus`, `AdbProbeResult`
- `StopAction`, `StopDecision`
- `StopConfirmationOutcome`, `StopConfirmationResult`
- `BlueStacksStopPolicy` với `DecideBeforeStop` và `EvaluateConfirmation`
- Hàm `ParseAdbStates` nội bộ
- Constructor nội bộ nhận delegate đọc ADB, tìm PID, dừng PID và timeout/poll để test không cần emulator thật
- `[assembly: InternalsVisibleTo("AutoDock.Tests")]` để test truy cập logic nội bộ

## Kiểm thử đã thêm

File `tests/AutoDock.Tests/BlueStacksInstanceServiceTests.cs` có 17 test `B01`–`B17`:

- Quyết định trước khi dừng:
  - nhiều PID → từ chối;
  - một PID duy nhất + ADB timeout → vẫn cho phép dừng đúng PID;
  - không có PID + ADB timeout → `Failed`, không kill;
  - không có PID + ADB xác nhận đã tắt → `Success`;
  - không có PID + ADB vẫn thấy serial → `Failed`.
- Quyết định xác nhận sau khi dừng:
  - serial biến mất → `Success`;
  - ADB timeout đến hạn → `Failed` có PID và chẩn đoán;
  - còn serial đến hạn → `Failed`.
- Chạy `StopAsync` với delegate giả trên thư mục tạm:
  - ADB timeout ban đầu nhưng PID duy nhất xác minh được → kill đúng PID một lần, ADB sau đó xác nhận đã ngắt → `Success`;
  - ADB không bao giờ xác nhận sau khi kill → `Failed`, không báo thành công giả;
  - không có PID + ADB timeout → không kill;
  - hủy token trước khi dừng → `Failed`, không kill;
  - hủy sau khi đã dừng PID → `Failed` nhắc PID và chưa xác nhận;
  - serial không ánh xạ tới instance → `Unsupported`, không kill;
  - `RestartAsync` không gọi `Start` khi `StopAsync` thất bại.
- `ParseAdbStates` bỏ header/daemon; `ResolveInstanceName` chỉ nhận ánh xạ duy nhất.

## Kết quả build và test

Đã chạy trong workspace ngày 2026-12-26:

- `build.cmd`:
  - `Build succeeded.`
  - `0 Warning(s)`
  - `0 Error(s)`
- `build.cmd test`:
  - build Release thành công, `0 Warning(s)`, `0 Error(s)`;
  - `SUMMARY passed=67 failed=0 total=67` (toàn bộ test hiện có, gồm `B01`–`B17`).
- `git diff --check` cho hai file đã sửa/tạo: không có lỗi khoảng trắng.

## Giới hạn và việc còn lại

- Chưa kiểm thử live trên emulator/ADB thật theo yêu cầu; chỉ kiểm chứng bằng build, test offline và delegate giả.
- Việc dừng PID và polling ADB thực tế vẫn cần được đại lão/Codex nghiệm thu trong một ca cho phép thao tác emulator live.
- Không thay đổi `Start`, không sửa `MainForm`/`GameRuntimeMonitor`/source ngoài phạm vi.
- Báo cáo rà soát trước đó: `doc/AutoDock-HienTai/KiemTraTreEmulator-OpenCode.md`.

## Kiểm tra lại sau bổ sung chất lượng

- Đã rà lại code/test/diff theo bổ sung tại `agent-bus.jsonl` dòng 23: giữ nguyên phạm vi, chữ ký public `Start/StopAsync/RestartAsync` không đổi, không có TODO/pragma/NoWarn, không sửa file của Claude.
- Dọn test `B07` bỏ `async/await` thừa; sửa ngắt dòng giữa mục bàn giao OpenCode/Codex và chuẩn hóa line ending cuối `doc/Agent-Handoff.md`.
- Chạy lại `build.cmd`: Build succeeded, 0 Warning(s), 0 Error(s).
- Chạy lại `build.cmd test`: SUMMARY passed=67 failed=0 total=67 (B01–B17 đều PASS).
- Không thao tác emulator/ADB live.
