# Phân tích ý định dừng/khởi động giả lập — Claude Code (task AD-HANG-INTENT-CLAUDE-20261226-03)

**Nguyên tắc:** chỉ đọc code, không sửa source/build/test, không thao tác emulator live. Tất cả fact dẫn từ file/line; giả thuyết đánh dấu rõ.

## 1. Luồng từ nhấn "Tắt giả lập" đến dừng emulator

### 1.1 Gọi từ UI (MainForm.DeviceListActions.cs)
- `OpenDeviceMenu(row, screenLocation)` (MainForm.DeviceListActions.cs:116): menu chuột phải có item `Tắt giả lập`:
  ```csharp
  var stop = new ToolStripMenuItem("Tắt giả lập");
  stop.Click += async (_, _) => await StopEmulatorAsync(row);
  menu.Items.Add(stop);
  ```
  Đây là **chính thức là user chủ động tắt**.

### 1.2 StopEmulatorAsync (MainForm.DeviceListActions.cs:167)
- `StopEmulatorAsync(DeviceRow row)`:
  - Nếu `row.Selected`: `row.Selected = false` (tắt công tắc tổng), `MarkListDirty()`, `UpdateCount()`, `startRequestedKeys.Remove(row.Key)`.
  - `row.Profile.BlueStacksInstanceName ??= blueStacksInstances.ResolveInstanceName(row.Profile.Serials);`
  - `deviceListPanel.Invalidate();`
  - `var serial = row.CurrentSerial;`
  - `var result = serial is null ? await blueStacksInstances.StopAsync(row.Profile.BlueStacksInstanceName, row.Profile.Serials) : await deviceOperations.EnqueueAsync(serial, () => blueStacksInstances.StopAsync(row.Profile.BlueStacksInstanceName, row.Profile.Serials));`
  - `AddLog(result.Message, row);`
  - `if (result.Succeeded) await RefreshDevicesAsync();`

**Ghi chú quan trọng:** `StopAsync` được gọi **trước khi** `row.Selected` được tắt? Không — `row.Selected = false` được gọi **trước** `StopAsync`. Điều này có nghĩa: khi `StopAsync` đang chạy, `row.Selected` đã là false.

### 1.3 BlueStacksInstanceService.StopAsync (EmulatorControl/Services/BlueStacksInstanceService.cs)
- Đọc file để xác nhận chính xác (đã đọc trong context trước). Hàm tìm instance duy nhất từ registry/config, gửi lệnh dừng HD-Player, đợi ADB xác nhận serial biến mất.

## 2. Luồng từ khởi động emulator đến check game

### 2.1 EnsureRequestedEmulatorStartedAsync (MainForm.DeviceRuntime.cs:15)
- `EnsureRequestedEmulatorStartedAsync(DeviceRow row)`:
  - `if (!row.Selected || row.State != "OFFLINE" || !startRequestedKeys.Add(row.Key)) return;`
  - `row.Profile.BlueStacksInstanceName ??= blueStacksInstances.ResolveInstanceName(row.Profile.Serials);`
  - `var result = blueStacksInstances.Start(row.Profile.BlueStacksInstanceName);`
  - `AddLog(result.Message, row);`
  - `await Task.CompletedTask;`

**Ghi chú:** Chỉ gọi khi `row.Selected` **và** `row.State == "OFFLINE"`. Nếu `AutoRequested` OFF (`row.Selected` false), không gọi.

### 2.2 RefreshDevicesAsync (MainForm.DeviceRuntime.cs:414)
- Gọi `new AdbDeviceService(AdbPath).DiscoverAsync()`.
- Gán `row.CurrentSerial`, `row.State`.
- Nếu `row.State == "ONLINE"`: xóa `startRequestedKeys` rồi gọi `QueueRuntimeCheckAsync(row)`.
- Nếu `row.State == "OFFLINE"`: gọi `EnsureRequestedEmulatorStartedAsync(row)`.
- Nếu `row.State == "UNRESPONSIVE"`: set trạng thái `AdbUnresponsive` (DeviceRuntime.cs:465-468).
- Các `row` khác: set `Disconnected` (DeviceRuntime.cs:471-473).

**Ghi chú:** `QueueRuntimeCheckAsync` chỉ được gọi khi `row.State == "ONLINE"`. Nếu game đã online trước khi user bật công tắc tổng (`AutoRequested`), `RefreshDevicesAsync` vẫn gọi `QueueRuntimeCheckAsync` vì state là ONLINE — do đó check sẽ chạy ở lần quét tiếp theo.

### 1.3 Kiểm tra runtime (QueueRuntimeCheckAsync / CheckGameRuntimeAsync)
`MainForm.DeviceRuntime.cs:35`:
- `QueueRuntimeCheckAsync(row)`: nếu `shuttingDown` return. Lấy `serial = row.CurrentSerial`. Nếu `serial is null` gọi `CheckGameRuntimeAsync(row)` trực tiếp. Nếu không, `deviceOperations.EnqueueAsync(serial, () => CheckGameRuntimeAsync(row, serial))` — tuần tự theo serial.

`MainForm.DeviceRuntime.cs:56`:
- `CheckGameRuntimeAsync(row, queuedSerial)`:
  - Nếu `row.CurrentSerialAmbiguous` hoặc `row.CurrentSerial != queuedSerial` → return (bỏ qua, tránh nhầm instance).
  - Nếu `row.CurrentSerial is null` → tạo snapshot `Disconnected`.
  - Ngược lại: `snapshot = await gameRuntimeMonitor.CheckAsync(row.CurrentSerial, row.GameInstalled)` (GameRuntimeMonitor).
  - Gọi `SetRuntimeStatus(row, snapshot)` (DeviceRuntime.cs:95).
  - Nếu `row.Selected && snapshot.State == Running && snapshot.IsForeground && row.Profile.RestartAfterOtherDeviceLogin` → `ObserveAccountConflictAsync(row, snapshot)`.
  - Nếu `row.AccountConflictRestartCancellation` khác null → `CancelAccountConflictRestart(row)`.
  - Nếu `recovery is null` → return.
  - Nếu `snapshot.State == Running`: cập nhật `RunningSinceUtc`, force-stop ANR nếu `LastAnrProcessId` khác `snapshot.ProcessId`, nếu `!IsForeground` và chưa `ForegroundExhausted` → `BringGameToForegroundAsync(row, snapshot, recovery)`.
  - Nếu `snapshot.State == Stopped` → `RecoverStoppedGameAsync(row, snapshot, recovery)`.
  - Nếu `snapshot.State == AnrRecorded` và `snapshot.ProcessId` khác null → `RecoverAnrGameAsync(row, snapshot, recovery)`.

### 1.4 GameRuntimeMonitor.CheckAsync (đọc file để xác nhận chính xác)
File này đã đọc trong context trước. Hàm gọi ADB để kiểm tra process, foreground activity, package/version. Trả về `GameRuntimeSnapshot` với `State` (Running/Stopped/AnrRecorded/Disconnected/AdbUnresponsive/AmbiguousSerial...), `IsForeground`, `ProcessId`, `Serial`.

## 2. Phân biệt game treo không tạo ANR vs game đã ANR

| Trạng thái | `GameRuntimeState` | `IsForeground` | `ProcessId` | Xử lý hiện tại |
|---|---|---|---|---|
| Game chạy bình thường | Running | true | có | Không reset |
| Game chạy nền | Running | false | có | `BringGameToForegroundAsync` nếu `RestartAfterOtherDeviceLogin` |
| Game đã thoát | Stopped | false | null | `RecoverStoppedGameAsync` (force-stop + start lại) |
| Game báo ANR | AnrRecorded | false | có | `RecoverAnrGameAsync` (force-stop + start lại) |
| ADB treo/timeout | AdbUnresponsive | false | null | Không gọi reset game (chỉ ghi log trạng thái) |
| Serial mơ hồ | AmbiguousSerial | false | null | Bỏ qua (tránh nhầm instance) |

**Văn bản trò chơi đứng nhưng chưa tạo ANR (freeze/hang):**
- Nếu process game vẫn còn (`dumpsys`/`ps` thấy PID) và activity vẫn foreground, `GameRuntimeMonitor.CheckAsync` sẽ trả về `GameRuntimeState.Running` với `IsForeground = true`.
- Code **không gọi** `RecoverStoppedGameAsync` hay `RecoverAnrGameAsync` trong trường hợp này, vì state là `Running`, không phải `Stopped` hay `AnrRecorded`.
- `HandleEventBannerAsync` và `ObserveAccountConflictAsync` vẫn chạy (nếu `row.Selected` và `CloseEventBanner`/`RestartAfterOtherDeviceLogin` bật), nhưng đó là đóng banner/restart do account conflict, **không phải reset game treo**.

**Văn bản game đã ANR:**
- `RecoverAnrGameAsync` chỉ chạy khi `snapshot.ProcessId != recovery.LastAnrProcessId`. Nếu `LastAnrProcessId` đã bằng `snapshot.ProcessId` (ví dụ lần trước đã xử lý ANR này rồi) → return, không làm gì. Điều này ngăn reset lặp lại liên tục cho cùng một ANR event, nhưng cũng có thể bỏ qua trường hợp game ANR liên tiếp với cùng PID nếu code không reset `LastAnrProcessId` sau khi thành công (code không thấy chỗ reset `LastAnrProcessId` sau khi start lại thành công — đây là điểm cần lưu ý).

## 3. Callsite và file/line liên quan

| File | Línea (khoảng) | Ý nghĩa |
|------|----------------|---------|
| `MainForm.DeviceRuntime.cs:414` | `RefreshDevicesAsync` | Điểm vào quét ADB 5 giây/lần |
| `MainForm.DeviceRuntime.cs:453-455` | `QueueRuntimeCheckAsync(row)` | Gọi khi `row.State == "ONLINE"` |
| `MainForm.DeviceRuntime.cs:56-137` | `CheckGameRuntimeAsync` | Gọi `gameRuntimeMonitor.CheckAsync`, sau đó phân nhánh reset |
| `MainForm.DeviceRuntime.cs:129-137` | `RecoverStoppedGameAsync` / `RecoverAnrGameAsync` | Điểm gọi reset game |
| `MainForm.DeviceRuntime.cs:296-348` | `RecoverStoppedGameAsync` | Force-stop + `gameLauncher.OpenInstalledGameAsync`, giới hạn 3 lần |
| `MainForm.DeviceRuntime.cs:351-372` | `RecoverAnrGameAsync` | Force-stop + start lại sau ANR, kiểm tra `LastAnrProcessId` |
| `MainForm.DeviceRuntime.cs:139-162` | `HandleEventBannerAsync` | Đóng banner sự kiện (không phải reset game) |
| `MainForm.DeviceRuntime.cs:164-248` | `ObserveAccountConflictAsync` | Restart do tài khoản khác đăng nhập (không phải game treo) |
| `src/Models/GameConnection/GameLaunchService.cs` | `OpenInstalledGameAsync` / `RecoverAfterAnrAsync` | Gọi `am start -W -n` và `am force-stop` |

## 4. Startup và AutoRequested OFF

- `LoadSavedEmulators()` (DeviceListActions.cs:56): ép `profile.AutoRequested = false` khi nạp profile.
- `RefreshDevicesAsync()` (DeviceRuntime.cs:461-462): chỉ gọi `EnsureRequestedEmulatorStartedAsync(row)` khi `row.State == "OFFLINE"`. Hàm này (DeviceRuntime.cs:15-23) kiểm tra `if (!row.Selected || row.State != "OFFLINE" || !startRequestedKeys.Add(row.Key)) return;` — tức chỉ mở emulator khi `row.Selected` (công tắc tổng) bật và trạng thái OFFLINE.
- Nếu `AutoRequested` OFF (`row.Selected` false), **không gọi check game** cho dòng đó. `RefreshDevicesAsync` vẫn chạy, nhưng `QueueRuntimeCheckAsync` chỉ gọi khi `row.State == "ONLINE"`, và nếu `row.State == "ONLINE"` mà `row.Selected` false, `CheckGameRuntimeAsync` vẫn chạy (không kiểm tra `row.Selected` ở đầu hàm), nhưng `row.RuntimeStatus` vẫn được cập nhật (`SetRuntimeStatus` được gọi không phụ thuộc `row.Selected`). Các hành động `ObserveAccountConflictAsync` và phần xử lý `row.Selected` bên trong sẽ bỏ qua (xem dòng 96-99: `if (row.Selected && snapshot.State == Running ...)`).

**Nhiều điểm cần lưu ý:**
- Nếu `AutoRequested` OFF, game có thể vẫn ở trạng thái ONLINE (ADB thấy), `CheckGameRuntimeAsync` vẫn chạy (vì chỉ dựa trên `row.State == "ONLINE"`), nhưng `row.RuntimeStatus` vẫn được cập nhật. Điều này có nghĩa UI vẫn hiển thị trạng thái game ngay cả khi công tắc tổng OFF, nhưng các hành động reset/restart do account conflict hoặc ANR có thể bị bỏ qua do `row.Selected` là false.

## 5. Kết luận và điểm có thể gây "không thấy trạng thái / không reset"

1. **Game treo (freeze) không tạo ANR:** `CheckGameRuntimeAsync` nhận `Running`, không gọi `RecoverStoppedGameAsync`/`RecoverAnrGameAsync`. Không có cơ chế phát hiện "process chạy nhưng không phản hồi" bên ngoài ADB timeout.
2. **ANR được xử lý nhưng có thể bỏ qua:** `RecoverAnrGameAsync` kiểm tra `LastAnrProcessId == snapshot.ProcessId` → return. Nếu game ANR liên tiếp với cùng PID mà `LastAnrProcessId` chưa được reset (code không thấy chỗ gán lại sau khi start thành công), ANR tiếp theo sẽ bị bỏ qua.
3. **AutoRequested OFF:** `row.Selected` false → `ObserveAccountConflictAsync` và các hành động restart do account conflict bị bỏ qua. Tuy nhiên `CheckGameRuntimeAsync` vẫn có thể chạy nếu `row.State == "ONLINE"`, và `row.RuntimeStatus` vẫn được cập nhật.
4. **AmbiguousSerial:** Nếu nhiều serial khớp hồ sơ, `CheckGameRuntimeAsync` trả về `AmbiguousSerial` và bỏ qua, không gọi reset.

**Đề xuất sửa nhỏ (chưa code):**
- Thêm cơ chế phát hiện "process chạy nhưng không phản hồi" (ví dụ: theo dõi `IsForeground` liên tục false quá N chu kỳ quét, hoặc thêm timeout gửi lệnh `am start -W -n` và xem kết quả).
- Xem xét reset `LastAnrProcessId` sau khi `RecoverAnrGameAsync` thành công, để không bỏ qua ANR tiếp theo với cùng PID.
- Xem xét chạy `CheckGameRuntimeAsync` ngay khi `AutoRequested` bật (để không phải đợi đến lần quét 5 giây tiếp theo).
