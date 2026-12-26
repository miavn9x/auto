# Phân tích ý định dừng giả lập (intent stop) — OpenCode

- **Mã việc:** `AD-HANG-INTENT-OPENCODE-20261226-03`
- **Ngày:** 2026-12-26
- **Người thực hiện:** OpenCode (read-only review)
- **Phạm vi:** chỉ đọc code và tài liệu; **không sửa source, không build/test, không thao tác emulator live** (không chạy BlueStacks/ADB live).
- **Tính chất:** báo cáo đánh giá hiện trạng + đề xuất API/policy; chưa triển khai gì.
- **Lưu ý snapshot:** số dòng bên dưới ứng với cây mã tại thời điểm đọc. Claude có thể đang sửa `MainForm.*` song song, nên số dòng các file UI có thể xê dịch; phần `BlueStacksInstanceService.cs` là bản sau task 02 + bản sửa CA1416 của Codex.

---

## 1. Tóm tắt kết luận

1. **Dừng qua menu AutoDock có signal xác định trong bộ nhớ/UI**, nhưng signal đó là `row.Selected = false` (tức `Profile.AutoRequested = false`) được đặt **trước** khi gọi `StopAsync`, cộng với việc xóa key khỏi `startRequestedKeys`. Bản thân `BlueStacksInstanceService.StopAsync` **không** biết ý định người dùng và không đụng công tắc/UI. Signal này **không bền**: mở lại app luôn reset `AutoRequested = false`, log chỉ nằm trong RAM, record/store không có trường lý do/PID/thời điểm dừng.
2. **Không có signal đáng tin nào trong source hiện tại để phân biệt người dùng đóng BlueStacks từ giao diện BlueStacks (external graceful close) với crash/lag.** Không có process exit event, không lưu PID của HD-Player do `Start` tạo, không đọc ExitCode/ExitTime của HD-Player, không có Windows Event Log/WMI/log BlueStacks/file journal bền vững. ADB offline/unresponsive/không thấy serial hay timeout đều có thể do nhiều nguyên nhân khác nhau.
3. **Không được suy diễn ý định từ trạng thái ADB hay exit code.** Ngay cả nếu sau này có đọc ExitCode/ExitTime của HD-Player thì đó cũng chỉ là bằng chứng kỹ thuật mức tiến trình, không đủ kết luận chắc chắn "người dùng chủ động đóng" so với crash.
4. **Crash/kill hiện chỉ phân biệt được ở mức quan sát thô:** AutoDock có gọi stop/restart trong cùng phiên hay không (qua `Selected`/callsite, chỉ trong RAM), trạng thái ADB thô (`device`/`offline`/`unresponsive`/không thấy), HD-Player process còn sống hay không + command line có khớp instance (chỉ dùng trong `StopAsync`), và tầng game Android (PID/foreground/ANR).
5. **Hành vi hiện tại khi `Selected` ON + giả lập OFFLINE:** `RefreshDevicesAsync` gọi `EnsureRequestedEmulatorStartedAsync`, hàm này gọi `Start` ngay ở lần quét OFFLINE kế tiếp (chu kỳ quét 5 giây). Nghĩa là nếu người dùng đóng BlueStacks bên ngoài trong khi checkbox auto đang ON, AutoDock sẽ tự mở lại và không biết đó là đóng có chủ ý hay crash. Nếu người dùng tắt bằng menu "Tắt giả lập" của AutoDock, `Selected=false` trước nên nhánh auto-start không chạy.
6. **Đề xuất:** giữ service không phụ thuộc UI; bổ sung contract kết quả stop có cấu trúc (outcome/PID/probe status); thêm state ý định thuộc về lớp UI/controller (suppress auto-start sau khi người dùng dừng qua AutoDock), serialize các thao tác trên cùng instance/row (kể cả khi serial null), và policy failure-safe cho `Selected ON + OFFLINE/UNRESPONSIVE/timeout`: **không tự bỏ chọn**, không coi là intentional stop/crash, recovery có ngưỡng/cooldown/bounded, log trung thực "không xác định nguyên nhân". Không dựng detector giả cho external close.

---

## 2. Bằng chứng chi tiết

### 2.1. Dừng qua menu AutoDock có signal gì?

- **`src/AutoDock/DesktopUI/MainForm.DeviceListActions.cs` dòng 167-185 — `StopEmulatorAsync`:**
  - Dòng 169-175: nếu `row.Selected` thì đặt `row.Selected = false` (dòng 171), `MarkListDirty` (172), `UpdateCount` (173), `startRequestedKeys.Remove(row.Key)` (174). Đây là signal ý định duy nhất ngay trước thao tác dừng.
  - Dòng 176-178: resolve tên instance, invalidate, lấy `CurrentSerial`.
  - Dòng 179-182: nếu `CurrentSerial` null gọi `blueStacksInstances.StopAsync(...)` **trực tiếp**; nếu có serial thì enqueue qua `deviceOperations` theo serial.
  - Dòng 183-184: `AddLog(result.Message, row)`; nếu thành công thì `RefreshDevicesAsync`.
  - Không có marker "intentional stop" riêng, không gọi `CancelAccountConflictRestart(row)`, không xóa `gameRecoveryStates`. Nếu `StopAsync` thất bại thì `row.Selected` vẫn đã false.
- **`src/AutoDock/DesktopUI/Models/DeviceRow.cs` dòng 10:** `Selected { get => Profile.AutoRequested; set => Profile.AutoRequested = value; }` → tắt checkbox tổng chính là đổi `AutoRequested`.
- **`src/AutoDock/DesktopUI/MainForm.DeviceListActions.cs` dòng 89-114 — `HandleAutoRequestChangedAsync`:** khi `!row.Selected` chỉ gỡ `startRequestedKeys`, `unsupportedAutoLoggedKeys`, `gameRecoveryStates`, `CancelAccountConflictRestart(row)`, xóa `RuntimeStatus` và log dừng auto; **không gọi `StopAsync`**. Tức tắt checkbox chỉ dừng auto, không tắt giả lập. `StopEmulatorAsync` đặt `Selected=false` trực tiếp mà không đi qua hàm này, nên không hủy ngay token account-conflict và không xóa `gameRecoveryStates` (chỉ `startRequestedKeys` bị gỡ); tuy nhiên pending account-conflict tự kiểm tra `!row.Selected` trước khi bấm (xem 2.3), và recovery game nhận `recovery = row.Selected ? ... : null` nên không tự phục hồi khi Selected OFF.
- **`src/AutoDock/DesktopUI/MainForm.DeviceListActions.cs` dòng 116-146 — `OpenDeviceMenu`:** menu "Bật giả lập" → `StartEmulatorAsync`; "Bỏ chọn/Chọn giả lập" → đảo `row.Selected` rồi gọi `HandleAutoRequestChangedAsync`; "Khởi động lại giả lập" → `RestartEmulatorAsync` (137-139); "Tắt giả lập" → `StopEmulatorAsync` (140-142).
- **`src/AutoDock/DesktopUI/MainForm.DeviceListActions.cs` dòng 148-165 — `StartEmulatorAsync`:** resolve instance; serial null → `Start` trực tiếp (155), ngược lại enqueue (159-160); nếu thành công và `row.Selected` thì thêm `startRequestedKeys` (163); nếu thành công thì refresh (164).
- **`src/AutoDock/DesktopUI/MainForm.DeviceListActions.cs` dòng 187-199 — `RestartEmulatorAsync`:** resolve instance; nếu `row.Selected` thì thêm lại `startRequestedKeys` (190, giữ Selected ON); serial null → `RestartAsync` trực tiếp (193), ngược lại enqueue (194-195); nếu thất bại thì gỡ `startRequestedKeys` (197); nếu thành công refresh (198). Không đổi `Selected`.
- **`src/AutoDock/DesktopUI/MainForm.DeviceListView.cs` dòng 44-56:** click phần checkbox (x <= 32) đảo `row.Selected` và gọi `HandleAutoRequestChangedAsync`; không tắt giả lập.
- **Không bền:** `LoadSavedEmulators` (`MainForm.DeviceListActions.cs` dòng 53-79) luôn đặt `profile.AutoRequested = false` (dòng 63) khi mở app; `DeviceResearchRecord` (`DeviceResearchRecord.cs` dòng 7-27) chỉ có `AutoRequested`, `LastKnownState`, ... không có `StopReason`/`StopRequestedByUser`/PID/thời điểm dừng; `DeviceResearchStore` (`DeviceResearchStore.cs` dòng 63-86) chỉ ghi document; `ActivityLogView` (`ActivityLogView.cs` dòng 7, 24-41) lưu log trong `List<string>` RAM; `MainForm.ActivityLog.cs` dòng 1-12 chỉ append/refresh UI; `MainForm.BackgroundMode.cs` dòng 43-48 khi đóng app chỉ dừng timer, hủy account-conflict, không gọi StopAsync và không persist state. Mở lại app mất toàn bộ log/ý định.
- **`BlueStacksInstanceService.StopAsync` không có side effect lên công tắc:** `src/AutoDock/EmulatorControl/Services/BlueStacksInstanceService.cs` dòng 94-195 chỉ nhận `instanceName`, `serials`, `CancellationToken`; không tham chiếu `DeviceRow`/`DeviceResearchRecord`/`AutoRequested`/UI; chỉ trả `EmulatorCommandResult(bool Succeeded, string Message)` (`EmulatorCommandResult.cs` dòng 1-8). `RestartAsync` dòng 197-209 gọi `StopAsync`, nếu stop thành công mới `Start(instanceName)`; không có flag ý định riêng, không đổi `Selected`.

### 2.2. Đóng BlueStacks graceful từ bên ngoài AutoDock có signal đáng tin không?

**Không.** Các lý do từ code:

- **`Start` không theo dõi tiến trình:** `BlueStacksInstanceService.cs` dòng 65-92 tạo `ProcessStartInfo(playerPath, "--instance <name>")`, `using var process = Process.Start(startInfo)` (dòng 84), chỉ kiểm tra null rồi dispose handle ngay. Không lưu PID, không bật `EnableRaisingEvents`, không đăng ký `Exited`, không đọc `ExitCode`/`ExitTime`.
- **`FindRunningPlayerProcessIds` chỉ thấy tiến trình đang sống:** dòng 323-344 dùng `Process.GetProcessesByName` và đọc command line qua `NativeProcessCommandLine` để lọc đúng instance (dòng 346-360); không truy vấn lịch sử tiến trình đã thoát/lý do thoát.
- **`TerminatePlayerProcessAsync` (dòng 275-280)** chỉ `Kill()` + `WaitForExitAsync` khi AutoDock chủ động dừng; không đọc ExitCode/ExitTime, không ghi log. `TerminateChildProcess` (282-300) chỉ dọn tiến trình `HD-Adb` con.
- **ADB probe chỉ có serial + state:** `ReadAdbStatesAsync` (dòng 211-261) chạy `HD-Adb devices` với timeout 5 giây, kết quả `AdbProbeResult(Status, States, Diagnostic)` (dòng 517-535); `ParseAdbStates` (263-273) chỉ map serial → state (`device`, `offline`, ...), bỏ header và dòng `*`. Không có lý do dừng/exit event/lịch sử boot.
- **Discovery và runtime cũng chỉ nhìn trạng thái hiện tại:** `AdbDeviceService.cs` dòng 22-76 (`DiscoverAsync`) lấy `adb devices`, nếu state không phải `device` trả nguyên state; với `device` mới đọc android_id/getprop/dumpsys (35-39), timeout → `unresponsive` (40-43), IOException → `offline` (44-49); `ParseConnections` (78-85) chỉ serial+state; `RunAsync` (87-92) chỉ kiểm tra ExitCode của lệnh ADB. `GameRuntimeMonitor.cs` dòng 30-98 chỉ đọc PID game (`pidof com.thegioinuoc.vn`), `dumpsys activity activities`, `dumpsys activity lastanr`; timeout → `AdbUnresponsive` với `Serial=null, ProcessId=null` (81-85); `IsDeviceTransportError` (107-115) nhận chuỗi lỗi transport như "device offline"/"not found"/"no devices"/"unauthorized" - không nói ai đóng.
- **`RefreshDevicesAsync` không lưu lịch sử/nguyên nhân:** `MainForm.DeviceRuntime.cs` dòng 414-525 quét 5 giây/lần (`MainForm.cs` dòng 22, 126-129); map state sang `ONLINE`/`OFFLINE`/`UNRESPONSIVE` (425-437); `DeviceResearchService.ApplySuccessfulDiscovery` (`DeviceResearchService.cs` dòng 15-65) chỉ cập nhật `LastKnownState`, `LastSeenUtc`, `IsPresent` (57-61), không lưu lịch sử chuyển trạng thái. Khi scan lỗi toàn cục (IOException/Timeout/...) dòng 510-520 chỉ báo badge "ADB không phản hồi" và giữ nguyên trạng thái gần nhất, không đánh dấu offline hàng loạt.
- **Không có cơ chế OS/event log/journal:** grep toàn `src/AutoDock` không thấy `FileSystemWatcher`, `EventLog`, `ManagementEventWatcher`, WMI, `ProcessExit`/`Exited +=`, `EnableRaisingEvents`, `ExitTime`, `StartTime`, `StopReason`, `Intentional`, `External`, `File.Append`/`WriteAllText` cho log. Các chỗ dùng `ExitCode` chỉ là exit code lệnh ADB (`AdbCommandRunner.cs` dòng 40, `GameRuntimeMonitor.cs` dòng 109, `GameLaunchService.cs` dòng 51/83/100, `BlueStacksInstanceService.cs` dòng 240), không phải exit code HD-Player.
- **Kết luận:** external graceful close, crash, lag/treo, mất kết nối ADB hay bị kill đều có thể dẫn tới cùng quan sát `OFFLINE`/`UNRESPONSIVE`/serial vắng/process vắng/timeout. Không có signal nào trong source hiện tại phân biệt được người dùng đóng BlueStacks từ bên ngoài với crash. Exit code (nếu bổ sung sau) cũng không đủ và không nên dùng làm căn cứ duy nhất.

### 2.3. Crash/kill phân biệt được ở mức nào?

Hiện chỉ phân biệt được:

1. **Trong cùng phiên AutoDock, có chủ động dừng/restart qua menu hay không** — nhờ `Selected=false` trước `StopAsync` hoặc `startRequestedKeys` (chỉ trong bộ nhớ, không bền, không phải bộ phát hiện).
2. **Trạng thái ADB thô** — serial còn ở `device` không, hay `offline`/`unresponsive`/không xuất hiện.
3. **HD-Player process còn sống hay không + command line đúng instance** — chỉ trong `StopAsync` qua `BlueStacksStopPolicy.DecideBeforeStop` (`BlueStacksInstanceService.cs` dòng 560-603): >1 PID → reject ambiguous; 1 PID → terminate verified; 0 PID + ADB probe không thành công → reject vì không xác minh được; 0 PID + probe thành công + serial vắng → `AlreadyStopped`; 0 PID + serial còn hiện → reject. `EvaluateConfirmation` (605-632) chỉ kiểm tra serial vắng (confirmed), còn chờ (chưa deadline), còn serial (failed), hoặc probe timeout/fail (failed ADB unavailable). Policy chỉ đánh giá hiện diện PID/serial/ADB, không phân loại ai/cách dừng.
4. **Tầng game Android:** PID game còn/không, foreground qua `mResumedActivity`, ANR khớp package + PID qua `lastanr` (`GameRuntimeMonitor.cs` dòng 53-79); `lastanr` chỉ là game-level, không nói về đóng emulator. Recovery game (`RecoverStoppedGameAsync` dòng 296-349, `RecoverAnrGameAsync` 351-372, `RecoverAfterAnrAsync` trong `GameLaunchService.cs` dòng 30-63) chỉ thao tác `am start`/`am force-stop` trên serial, không điều khiển HD-Player.

**Không phân biệt được:** người dùng chủ động đóng cửa sổ BlueStacks (external graceful close) vs crash/lag của HD-Player vs mất kết nối ADB vs bị kill. Không có PID lịch sử, thời điểm thoát, lý do thoát, exit code, hay bất kỳ chuỗi quan sát nhiều lần có timestamp nào được lưu.

### 2.4. Hành vi hiện tại khi Selected ON + OFFLINE/UNRESPONSIVE

- **`MainForm.DeviceRuntime.cs` dòng 15-23 — `EnsureRequestedEmulatorStartedAsync`:** `if (!row.Selected || row.State != "OFFLINE" || !startRequestedKeys.Add(row.Key)) return;` → resolve instance → `blueStacksInstances.Start(...)` (dòng 20) → `AddLog` (21). Đây là đường tự mở lại BlueStacks duy nhất hiện tại; không phân biệt external close/crash; chỉ chạy khi `Selected` ON và state đúng `OFFLINE`. Nếu `Start` thất bại, key vẫn nằm trong `startRequestedKeys` nên không tự thử lại cho tới khi ONLINE hoặc bị bỏ chọn.
- **`MainForm.DeviceRuntime.cs` dòng 441-475 — nhánh theo trạng thái row trong `RefreshDevicesAsync`:**
  - `ONLINE`: `startRequestedKeys.Remove(row.Key)` (454) rồi `QueueRuntimeCheckAsync` (455).
  - `OFFLINE`: `SetRuntimeStatus` Disconnected "Giả lập đang offline hoặc mất ADB." (459-460), sau đó `await EnsureRequestedEmulatorStartedAsync(row)` (461). Vì key đã bị gỡ khi ONLINE trước đó, lần quét OFFLINE đầu tiên sau khi mất kết nối sẽ gọi `Start` ngay (chu kỳ quét 5 giây). **Không có cooldown/ngưỡng số lần/backoff cho emulator.**
  - `UNRESPONSIVE`: chỉ set trạng thái AdbUnresponsive "ADB không phản hồi; giả lập có thể đang treo. Tạm dừng lệnh game." (465-467); **không Start/Restart** hiện tại.
  - State khác: Disconnected "ADB chưa sẵn sàng..." (471-472).
- **Tắt checkbox/Selected OFF:** `HandleAutoRequestChangedAsync` dòng 92-100 gỡ `startRequestedKeys` ngay khi tắt; `EnsureRequestedEmulatorStartedAsync` return sớm vì `!row.Selected`. Trong `CheckGameRuntimeAsync` dòng 72, `recovery = row.Selected ? GetGameRecoveryState(row.Key) : null`; recovery game chỉ chạy khi `recovery != null` (Selected ON). Account-conflict restart (`ObserveAccountConflictAsync` dòng 164-193, `RunAccountConflictRestartAsync` dòng 195-248) và banner (`CloseEventBanner` chỉ khi Selected ON) kiểm tra `row.Selected` (166, 180-186; 208 kiểm tra lại trước khi bấm) nên pending conflict sẽ tự bỏ qua nếu Selected bị tắt.
- **Hệ quả với yêu cầu của đại lão:**
  - Dừng qua menu AutoDock: `row.Selected=false` trước, nên AutoDock không tự mở lại (đúng ý định).
  - Người dùng đóng BlueStacks từ ngoài trong lúc checkbox auto đang ON: AutoDock chỉ thấy OFFLINE, giữ Selected ON và **tự mở lại ở lần quét kế tiếp**, không phát hiện được đóng có chủ ý; không log rõ "không rõ nguyên nhân".
  - Crash/lag thật trong khi Selected ON: cũng đi nhánh OFFLINE (hoặc UNRESPONSIVE) tương tự; với OFFLINE sẽ tự mở lại ngay, với UNRESPONSIVE thì chưa làm gì.
  - Thoát app: `OnMainFormClosing` (`MainForm.BackgroundMode.cs` dòng 43-48) không gọi `StopAsync`, chỉ dừng timer và hủy account-conflict; lần mở sau `AutoRequested` reset về false.

### 2.5. Điểm yếu/race đáng lưu ý trong source hiện tại

- **Không serialize khi serial null:** `StartEmulatorAsync` (153-160), `StopEmulatorAsync` (179-182), `RestartEmulatorAsync` (192-195) chỉ đi qua `DeviceOperationCoordinator` khi có `CurrentSerial`; nếu serial null thì gọi service trực tiếp. Trong khi đó `RefreshDevicesAsync`/`EnsureRequestedEmulatorStartedAsync` (khi OFFLINE) và các thao tác khác cũng có thể gọi `Start`/`StopAsync`/`RestartAsync` mà không qua chung một khóa theo instance/row, nên có thể chồng lệnh menu với scan/recovery. `DeviceOperationCoordinator` (`DeviceOperationCoordinator.cs` dòng 1-100) chỉ nhận serial không rỗng (ném `ArgumentException` nếu blank), xếp chuỗi Task theo serial, serial khác chạy song song.
- **`StopEmulatorAsync` không hủy account-conflict ngay và không xóa `gameRecoveryStates`:** chỉ remove `startRequestedKeys` (174) khi đặt `Selected=false`; các token/hẹn giờ cũ còn trong bộ nhớ. Hiện chúng tự thoát nhờ kiểm tra `row.Selected`/`recovery == null`, nhưng dễ rối nếu thêm cơ chế mới. Tương tự `RestartEmulatorAsync` không tạm chặn recovery quét OFFLINE trong lúc restart.
- **StopAsync thất bại/không xác nhận:** sau khi đã kill PID (dòng 145-147), nếu ADB probe không xác nhận được trước deadline, trả `Failed` (dòng 160-163, policy 605-632). Kết quả chỉ có bool + message; caller nên coi là trạng thái không chắc chắn, không tự Start lại. `RestartAsync` (197-209) chỉ Start khi stop `Succeeded`.
- **Ghi chú về `CheckAsync`/`RefreshDevicesAsync` không có timestamp chuyển trạng thái** hay bộ đếm timeout liên tiếp; mọi thứ chỉ là snapshot hiện tại.

---

## 3. Giới hạn kết luận (quan trọng cho quyết định sản phẩm)

- **Không thể** biến quan sát `OFFLINE`/`UNRESPONSIVE`/timeout/ADB lỗi/exit code thành kết luận "người dùng chủ động đóng BlueStacks" hay "giả lập crash". Source hiện tại không có nguồn sự kiện nào đủ tin cậy cho việc đó.
- Chỉ khi người dùng thao tác **qua menu AutoDock** ("Tắt giả lập") thì AutoDock mới chắc chắn biết đó là dừng có chủ ý, thông qua `row.Selected=false` đặt trước `StopAsync`.
- Trong lúc checkbox auto ON, đóng BlueStacks từ bên ngoài hiện sẽ bị AutoDock tự mở lại như một lần mất kết nối/crash. Đây là giới hạn hành vi thực tế, không phải bug suy luận sai.
- Nếu cần bền vững lịch sử/ý định, phải thiết kế lưu trữ riêng có version; không nên nhồi trường mơ hồ vào `DeviceResearchRecord` hiện tại và không nên lưu log dài hạn vào file JSON thiết bị.
- Muốn thu thập thêm bằng chứng kỹ thuật sau này (không thuộc phạm vi task này): lưu PID/StartTime của HD-Player do AutoDock khởi chạy, subscribe `Exited` để ghi ExitCode/ExitTime, hoặc đọc Windows Event Log/WMI (cần quyền, dễ brittle). Tất cả chỉ là chẩn đoán, không được tự động kết luận ý định người dùng.

---

## 4. Đề xuất API/contract thực tế (chưa triển khai)

1. **Giữ `BlueStacksInstanceService` thuần thao tác, không phụ thuộc UI/DeviceRow/Selected.** Thêm contract kết quả có cấu trúc thay vì chỉ bool + message, ví dụ:
   - `enum EmulatorOperationOrigin { UserMenuStop, UserMenuRestart, AutoRecovery }`
   - `enum EmulatorStopOutcome { Unsupported, AlreadyStoppedConfirmed, TerminatedConfirmed, TerminatedNotConfirmed, TerminatedSerialStillPresent, RejectedAmbiguous, RejectedNoProcessAdbUnavailable, Failed }`
   - `record EmulatorStopResult(bool Succeeded, EmulatorStopOutcome Outcome, string? ProcessId, AdbProbeStatus ProbeStatus, string Message)`
   - Có thể thêm `StopWithDetailAsync`/`RestartWithIntentAsync` và giữ wrapper public hiện tại (`StopAsync`/`RestartAsync` trả `EmulatorCommandResult`) để không phá chữ ký/test đang có. Service vẫn không đọc/ghi `Selected`/`AutoRequested`, không tự đoán external intent.
2. **State ý định do ứng dụng/UI sở hữu:** thêm cờ theo row/instance trong bộ nhớ (ví dụ `StopRequestedByUser`/`AutoStartSuppressed`) hoặc một `EmulatorLifecycleIntent` rõ ràng. Trước khi menu AutoDock gọi stop:
   - đặt `row.Selected=false`, gỡ `startRequestedKeys`, **hủy ngay** account-conflict CTS, clear/disable recovery state, bật cờ suppress auto-start;
   - cờ chỉ gỡ khi người dùng chủ động bật lại/chọn lại/khởi động lại.
   - Menu Restart giữ `Selected` theo hiện trạng, tạm chặn recovery chồng trong lúc restart; nếu stop fail/không xác nhận thì **không Start**, đúng như `RestartAsync` hiện tại.
3. **Serialize thao tác theo instance/row:** không chỉ theo serial, vì lúc OFFLINE serial có thể null. Có thể mở rộng `DeviceOperationCoordinator` thêm khóa theo key ổn định (instance name/row key) hoặc tuần tự hóa trong MainForm trước khi dispatch, tránh chồng lệnh menu Start/Stop/Restart với scan/recovery/account-conflict.
4. **Không thêm detector giả cho external close.** Không suy diễn từ ADB status/exit code. Có thể đề xuất UX rõ ràng: muốn giữ tắt thì dùng menu "Tắt giả lập" (hoặc tắt checkbox auto) trước; nếu đóng BlueStacks từ bên ngoài trong lúc auto ON, app không biết ý định và có thể tự mở lại theo chính sách.

---

## 5. Policy failure-safe đề xuất cho Selected ON + mất kết nối

1. **Không tự bỏ chọn `row.Selected`/`AutoRequested`** chỉ vì ADB/giả lập `OFFLINE`/`UNRESPONSIVE`/timeout; không đổi cấu hình con. `Selected` chỉ đổi do thao tác người dùng (checkbox, menu AutoDock) hoặc quy ước mở app OFF.
2. **Không coi OFFLINE/ADB timeout là bằng chứng người dùng đóng BlueStacks/crash.** Log trung thực dạng: "mất kết nối/không thấy phản hồi; không xác định được người dùng đóng hay crash/lag; thử phục hồi theo công tắc auto".
3. **Không kill/start ngay trong cùng tick quét:** ghi nhận chuỗi quan sát liên tiếp (số lần hoặc timestamp chuyển trạng thái), chỉ thử recovery sau ngưỡng/cooldown (ví dụ >=3 quan sát timeout/offline liên tiếp, cooldown >=2 phút — đây là đề xuất tham khảo, không phải hằng số đang có trong code), thử có giới hạn/bounded, reset khi ONLINE ổn định; có thể xác minh HD-Player process còn sống đúng instance trước khi quyết định kill/stop (tận dụng policy PID hiện có của `StopAsync`) để tránh kill mù.
4. **Khi Selected OFF:** không auto start/recovery; chỉ thao tác khi người dùng gọi menu. Thoát app không auto stop emulator; mất state/log trong RAM; lần mở sau `AutoRequested` OFF.
5. **Log/journal có cấu trúc trong bộ nhớ** (ví dụ `UserStopRequested`, `StopOutcome` kèm PID/ProbeStatus, `PresenceLostObserved`, `RecoveryAttempt/Result`) để điều tra; nếu cần bền vững phải thiết kế store riêng có version.

---

## 6. Test cần thêm khi triển khai (chưa chạy vì task read-only)

- `StopAsync` không đổi `Selected`/`AutoRequested`.
- Menu stop đặt `Selected=false` trước khi await và suppress recovery dù `StopAsync` `Failed`/không xác nhận.
- External OFFLINE khi `Selected ON` không bị tự uncheck; recovery bounded/cooldown/không lặp vô hạn.
- `Selected OFF` không `Start`; Restart fail không `Start`.
- Start/Stop/scan/restart được serialize kể cả khi serial null.
- Log ghi "không xác định nguyên nhân" khi chỉ thấy offline, không ghi crash.
- ADB timeout không biến thành intentional stop.
- Mở lại app: `AutoRequested` OFF.

---

## 7. File đã đọc (snapshot)

- `src/AutoDock/EmulatorControl/Services/BlueStacksInstanceService.cs` (633 dòng, gồm thay đổi task 02 + guard CA1416)
- `src/AutoDock/EmulatorControl/Models/EmulatorCommandResult.cs`
- `src/AutoDock/DesktopUI/MainForm.cs`, `MainForm.DeviceRuntime.cs`, `MainForm.DeviceListActions.cs`, `MainForm.DeviceListView.cs`, `MainForm.ActivityLog.cs`, `MainForm.ActivityPanel.cs`, `MainForm.BackgroundMode.cs`, `MainForm.WindowChrome.cs`
- `src/AutoDock/DesktopUI/Models/DeviceRow.cs`, `Models/GameRecoveryState.cs`
- `src/AutoDock/DesktopUI/Controls/ActivityLogView.cs`
- `src/AutoDock/DeviceResearch/Models/DeviceResearchRecord.cs`
- `src/AutoDock/DeviceResearch/Services/DeviceResearchService.cs`
- `src/AutoDock/DeviceResearch/Persistence/DeviceResearchStore.cs`
- `src/AutoDock/GameConnection/Services/{AdbDeviceService,GameRuntimeMonitor,GameLaunchService,AdbCommandRunner,DeviceOperationCoordinator,GameEventBannerService,GameAccountConflictService,IGameStateReader}.cs`
- Tài liệu: `AGENTS.md`, `src/AutoDock/AGENTS.md`, `doc/AutoDock-HienTai/README.md`, `AI-Memory.md`, `doc/Agent-Handoff.md`, `doc/AutoDock-HienTai/agent-bus.jsonl`, báo cáo lỗi treo trước đó.

**Chưa chạy:** `build.cmd`, `build.cmd test`, bất kỳ lệnh ADB/BlueStacks live nào. **Không sửa:** source/build/test của app.
