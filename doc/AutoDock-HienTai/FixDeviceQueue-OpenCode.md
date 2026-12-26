# Hàng đợi theo khóa thiết bị ổn định — OpenCode

- **Mã việc:** `AD-HANG-QUEUE-OPENCODE-20261226-04`
- **Ngày:** 2026-12-26
- **Người thực hiện:** OpenCode
- **Phạm vi:** chỉ sửa `src/AutoDock/GameConnection/Services/DeviceOperationCoordinator.cs` và bổ sung test trong `tests/AutoDock.Tests/DeviceOperationCoordinatorTests.cs`. **Không sửa `MainForm`**, không sửa file của Claude, không thao tác emulator live.

## 1. API mới cho Claude tích hợp

```csharp
public bool IsBusyByDeviceKey(string deviceKey);

public Task EnqueueByDeviceKeyAsync(
    string deviceKey,
    Func<Task> operation,
    CancellationToken cancellationToken = default);

public Task<T> EnqueueByDeviceKeyAsync<T>(
    string deviceKey,
    Func<Task<T>> operation,
    CancellationToken cancellationToken = default);
```

- `deviceKey` là khóa thiết bị ổn định (ví dụ `row.Key`), dùng cho các thao tác Start/Stop/Restart khi `CurrentSerial` null.
- Khóa được `Trim()` và so sánh `OrdinalIgnoreCase` (giống serial).
- Truyền key rỗng/whitespace ném `ArgumentException`; `operation` null ném `ArgumentNullException`.
- Hỗ trợ action async đúng kiểu `Func<Task<T>>`/`Func<Task>`, không bọc UI, giữ nguyên ngữ cảnh đồng bộ của caller như hàng đợi serial.

## 2. Ngữ nghĩa hàng đợi

- **Hàng đợi serial giữ nguyên:** `IsBusy(string serial)`, `EnqueueAsync(string serial, Func<Task>, CancellationToken)` và `EnqueueAsync<T>(string serial, Func<Task<T>>, CancellationToken)` hoạt động như cũ (trim/case-insensitive, tuần tự theo serial, serial khác chạy song song).
- **Hàng đợi device-key tách riêng** (`deviceKeyTails`) khỏi hàng đợi serial (`serialTails`): cùng một chuỗi vừa là serial vừa là device key sẽ không chặn chéo nhau; `IsBusy("x")` không phản ánh hàng đợi device-key và ngược lại. Điều này tránh đụng tên giữa hai loại khóa và giữ đúng semantics `IsBusy`/`EnqueueAsync` theo serial.
- Trong cùng một khóa device-key: các operation chạy tuần tự đúng thứ tự enqueue; operation sau chờ operation trước.
- Khóa khác nhau (kể cả device-key khác nhau, hoặc device-key với serial) chạy song song.
- **Lỗi/hủy không chặn operation kế:** operation trước fail hoặc bị cancel vẫn được bỏ qua khi operation sau chờ; nếu `CancellationToken` của operation đã bị hủy trước khi tới lượt thì operation đó không chạy, task trả về bị canceled và operation sau vẫn tiếp tục.
- Task hoàn tất sẽ được gỡ khỏi map khi không còn là tail hiện tại (`RemoveTail`), nên `IsBusy`/`IsBusyByDeviceKey` trở về false sau khi xong.

## 3. Hướng dẫn tích hợp cho Claude (không nằm trong phạm vi OpenCode)

- Khi `row.CurrentSerial` khác null: tiếp tục dùng `deviceOperations.EnqueueAsync(serial, ...)` như hiện tại.
- Khi `CurrentSerial` null (giả lập OFFLINE/UNRESPONSIVE): dùng `deviceOperations.EnqueueByDeviceKeyAsync(row.Key, ...)` cho Start/Stop/Restart để không gọi service trực tiếp và tránh chồng thao tác theo cùng một thiết bị.
- Lưu ý: vì hai map tách biệt, nếu một thao tác queued theo device-key và một thao tác khác queued theo serial cùng thời điểm cho cùng thiết bị thì chúng không tự chặn nhau. Claude cần đảm bảo chọn nhất quán một khóa tại thời điểm action và/hoặc recheck trạng thái/identity ngay trước khi thực hiện; khi serial có sẵn thì ưu tiên đường serial theo phân công task `AD-HANG-LIFECYCLE-CLAUDE-20261226-04`.
- Có thể dùng `IsBusyByDeviceKey(row.Key)` để hiển thị/kiểm tra trạng thái hàng đợi theo khóa thiết bị nếu cần.

## 4. Test đã bổ sung (chưa chạy theo phạm vi task)

Thêm vào `tests/AutoDock.Tests/DeviceOperationCoordinatorTests.cs`:

- `C06_SameDeviceKeyRunsInOrder`: cùng device-key chạy tuần tự (generic + non-generic), kết quả đúng thứ tự, `IsBusyByDeviceKey` đúng trong lúc chạy, idle gỡ map.
- `C07_DeviceKeyIsTrimmedCaseInsensitiveAndIndependentFromSerialQueue`: trim/case-insensitive; device-key khác chạy song song; hàng đợi serial cùng chuỗi độc lập với hàng đợi device-key.
- `C08_DeviceKeyFailureAndCancellationDoNotBlockNextOperation`: lỗi và hủy không chặn operation sau, operation bị hủy không chạy.
- `C09_DeviceKeyApiRejectsInvalidArguments`: từ chối key rỗng/whitespace và operation null.

## 5. Kiểm tra đã chạy

- `build.cmd`: **thành công**, 0 cảnh báo, 0 lỗi (Release, gồm cả project test biên dịch).
- **Không chạy** `build.cmd test` / bộ test (đúng phân công "không chạy test nếu không được yêu cầu").
- Không chạy ADB/BlueStacks live.

## 6. Việc còn lại

- Claude tích hợp API vào `MainForm.DeviceListActions.cs` / `MainForm.DeviceRuntime.cs` theo task `AD-HANG-LIFECYCLE-CLAUDE-20261226-04`.
- Codex/người kiểm tra chạy bộ test khi cần xác minh hành vi đầy đủ.
