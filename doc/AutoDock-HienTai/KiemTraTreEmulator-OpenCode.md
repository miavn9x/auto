# Kiểm tra treo giả lập · nhánh ADB / BlueStacks

- **Agent:** OpenCode
- **Ngày:** 2026-12-26
- **Mã việc:** `AD-HANG-EMULATOR-OPENCODE-20261226-01`
- **Phạm vi:** rà soát chỉ đọc luồng ADB discovery, trạng thái dòng/UI, ánh xạ BlueStacks và đường Start/Stop/Restart.
- **Ranh giới đã giữ:** không chạy reset/start/stop trên giả lập live; không gọi ADB; không sửa source/build/test; không dùng hook/RAM/OCR/ảnh/UI-tree. Theo phối hợp tại Lượt 64 trên bus, báo cáo này không sửa `doc/Agent-Handoff.md`; Codex tổng hợp và append handoff chung.

## 1. Kết luận ngắn

1. **Không có đường tự động reset/restart giả lập khi bị treo.** `RestartEmulatorAsync` chỉ được gọi từ menu chuột phải của từng dòng (`MainForm.DeviceListActions.cs:137-139`, `:187-199`); không có timer, monitor hay nhánh auto nào gọi nó. Auto chỉ gọi `Start` (không phải `Restart`) khi công tắc tổng đang bật và dòng đang `OFFLINE`.
2. **Trạng thái `UNRESPONSIVE` chỉ được hiển thị và tạm dừng lệnh game, không kích hoạt phục hồi.** `AdbDeviceService` trả state `unresponsive` khi một lệnh chi tiết bị timeout; `RefreshDevicesAsync` đổi thành `UNRESPONSIVE` rồi đặt runtime `AdbUnresponsive`, nhưng không gọi Start/Restart (`MainForm.DeviceRuntime.cs:463-468`). Bật công tắc tổng khi dòng ở `UNRESPONSIVE` cũng chỉ ghi log và không gửi lệnh (`MainForm.DeviceListActions.cs:113`).
3. **Timeout ở `adb devices` (toàn cục) không đổi trạng thái dòng, chỉ đổi badge/log.** Danh sách, `Profile.Serials`, `CurrentSerial` cũ được giữ nguyên (`MainForm.DeviceRuntime.cs:510-520`), nên UI có thể còn hiển thị trạng thái cũ trong khi ADB đã treo.
4. **Khi timeout ở lệnh con theo serial, vẫn còn đủ serial để chọn giả lập.** `AdbDeviceService` trả lại đúng `Serial` đã đọc từ `adb devices`; hồ sơ được khớp lại bằng serial và `Profile.Serials` được giữ/cập nhật (`AdbDeviceService.cs:24,40-49`; `DeviceResearchService.cs:31-33,55-59`). Tuy nhiên `row.CurrentSerial` bị đặt `null` (`MainForm.DeviceRuntime.cs:448-451`), nên thao tác menu không đi qua hàng đợi `DeviceOperationCoordinator`.
5. **Đường Stop/Restart thủ công phụ thuộc chính `adb devices`.** `StopAsync` gọi `ReadAdbStatesAsync` bằng `HD-Adb.exe` cạnh `HD-Player.exe` với timeout 5 giây trước khi tìm/kill tiến trình (`BlueStacksInstanceService.cs:95,146-185`). Nếu `adb devices` treo quá 5 giây, `StopAsync` trả `Failed` và `RestartAsync` dừng luôn, không kill/khởi động lại (`:126-129,137-143`). Vì vậy trường hợp giả lập treo làm ADB treo hẳn thì menu “Khởi động lại giả lập” không cứu được.
6. **Game ANR khác hoàn toàn giả lập treo/ADB timeout.** `AnrRecorded` chỉ xuất hiện khi `dumpsys activity lastanr` có tên package và PID trùng tiến trình game đang chạy (`GameRuntimeMonitor.cs:63-75`). Phục hồi ANR chỉ `am force-stop` game rồi `am start` lại activity game (`GameLaunchService.cs:30-62`), không đụng tới BlueStacks.
7. **Khi mở app với công tắc tổng OFF, không có reset/start/restart nào tự chạy.** App vẫn quét ADB và kiểm tra trạng thái game (đọc `pidof`, `dumpsys activity activities`, `dumpsys activity lastanr`) cho dòng `ONLINE`, nhưng không phục hồi game, không mở/khởi động lại giả lập, không quan sát popup/đóng banner vì mọi nhánh đó đều nằm sau `row.Selected` (`MainForm.DeviceListActions.cs:61-63`; `MainForm.DeviceRuntime.cs:72,96-105`).
8. **Test hiện có không phủ nhánh này.** Bộ test chỉ có kiểm tra `DeviceOperationCoordinator` (C01–C05), đọc trạng thái game ngoại tuyến/Unsupported (R01–R14) và state machine nhiệm vụ (S01–S53). Không có test cho `AdbDeviceService`, `GameRuntimeMonitor`, `BlueStacksInstanceService` hay `RefreshDevicesAsync`. Lượt này không chạy build/test (theo yêu cầu chỉ đọc, không sửa).

## 2. Luồng ADB: discovery → trạng thái dòng → UI

### 2.1. Phân loại lỗi trong `AdbDeviceService` và `AdbCommandRunner`

- `AdbCommandRunner.RunAsync` đặt `CancelAfter(timeout)`, khi hết giờ thì kill cây tiến trình và ném `TimeoutException` (`GameConnection/Services/AdbCommandRunner.cs:33-51`). Lệnh timeout không trả exit code.
- `AdbDeviceService.DiscoverAsync` (`GameConnection/Services/AdbDeviceService.cs:22-75`):
  - Bước 1: chạy `adb devices` với timeout 12 giây qua `RunAsync` (`:24,87-92`). Nếu chính lệnh này timeout hoặc lỗi, exception lan ra ngoài `DiscoverAsync`.
  - `ParseConnections` chỉ đọc các dòng sau `List of devices` có ít nhất 2 cột, bỏ dòng bắt đầu bằng `*` (`:78-85`).
  - Thiết bị có state khác `device` (ví dụ `offline`, `unauthorized`) được trả nguyên state, `Key = Serial`, `IdentityKind = "AdbSerial"`, `Aliases = Serial` (`:29-30`).
  - Thiết bị `device` được chạy song song 3 lệnh shell: `android_id`, `ro.boot.serialno`, `dumpsys package com.thegioinuoc.vn`, mỗi lệnh timeout 12 giây (`:32-39`):
    - `TimeoutException` → trả `AdbDevice` với state **`unresponsive`**, identity `AdbSerial`, `Key = Serial`, `Aliases = Serial`, không có version/game (`:40-43`).
    - `IOException` (lệnh trả exit code khác 0 qua `RunAsync` ở `:90`, hoặc lỗi IO) → trả state **`offline`**, vẫn giữ serial (`:44-49`).
    - Thành công → Key/Identity ưu tiên `AndroidId`, rồi `BootSerial`, rồi `AdbSerial` (`:50-65`); nhóm theo Key và gộp aliases (`:68-75`).

### 2.2. Ánh xạ sang hồ sơ/dòng và nhãn UI

- `RefreshDevicesAsync` (`DesktopUI/MainForm.DeviceRuntime.cs:414-525`):
  - Gọi `DiscoverAsync` (:423).
  - Đổi state quan sát: `device.State == "device" ? "ONLINE" : device.State.ToUpperInvariant()` (:425-437). Vì vậy `unresponsive` thành `UNRESPONSIVE`, `offline` thành `OFFLINE`, `unauthorized` thành `UNAUTHORIZED`.
  - Gọi `deviceResearchService.ApplySuccessfulDiscovery(observations)` (:438) rồi `SyncDeviceRows()` (:439).
- `ApplySuccessfulDiscovery` (`DeviceResearch/Services/DeviceResearchService.cs:15-65`):
  - Đặt mọi hồ sơ cũ `IsPresent = false` trước (:17).
  - Khớp theo identity chính xác; nếu không khớp thì tìm hồ sơ duy nhất có serial giao nhau (`:23-34`). Nhờ vậy khi timeout làm identity rơi về `AdbSerial`, hồ sơ `AndroidId` cũ vẫn được nhận ra qua serial nếu chỉ có một hồ sơ chứa serial đó.
  - Luôn cập nhật `Serials`, `LastKnownState`, `BlueStacksInstanceName` (nếu resolve được), `LastSeenUtc`, `IsPresent = true` (:55-61). Nếu chỉ khớp qua serial mà identity khác loại thì **không ghi đè** `Key`/`IdentityKind` cũ (:49-54).
- `DeviceRow.State` (`DesktopUI/Models/DeviceRow.cs:14`): `!Profile.IsPresent ? "OFFLINE" : Profile.LastKnownState`.
- `RefreshDevicesAsync` tính serial hiện tại cho từng dòng (`MainForm.DeviceRuntime.cs:441-451`):
  - `matchingDevices` là các observation có alias giao với `Profile.Serials`.
  - `CurrentSerialAmbiguous = matchingDevices.Length > 1`.
  - `CurrentSerial` chỉ được gán khi có đúng 1 observation và state của nó là `device`; mọi state khác (kể cả `unresponsive`) làm `CurrentSerial = null`.
- Vẽ UI (`DesktopUI/Controls/DeviceListView.cs`):
  - Cột trạng thái dùng `row.State`: `ONLINE` → “Online” màu xanh; `UNRESPONSIVE` → **“ADB treo”** màu đỏ; còn lại hiển thị nguyên chuỗi, màu xám (:94-108).
  - Cột game dùng `row.RuntimeStatus?.State`: `AdbUnresponsive` → **“ADB không phản hồi”** màu đỏ; `Disconnected` → “Mất kết nối ADB”; `AnrRecorded` → “Game báo ANR”; `Stopped` → “Game đã thoát”; `Running`/`Launching` màu xanh (:116-124,242-253).

### 2.3. Bảng trạng thái → hiển thị → hành động

| Nguồn/kết quả ADB | `Profile.LastKnownState` / `row.State` | `RuntimeStatus` / cột game | Hành động tự động |
|---|---|---|---|
| Thiết bị `device`, shell chi tiết thành công | `ONLINE` | Monitor cập nhật `Running`/`Stopped`/`AnrRecorded`… | Nếu `Selected`: phục hồi game theo trạng thái; nếu OFF: chỉ đọc trạng thái |
| Thiết bị `device`, một lệnh chi tiết timeout | `UNRESPONSIVE` (cột trạng thái “ADB treo”) | `AdbUnresponsive` (“ADB không phản hồi”) | Không start/restart; chỉ log `N online · M không phản hồi` (:499-508) |
| Thiết bị `device`, lệnh chi tiết lỗi exit code/IO | `OFFLINE` | `Disconnected` (“Mất kết nối ADB”) | Nếu `Selected` và chưa có trong `startRequestedKeys`: gọi `Start` BlueStacks một lần (`:457-462`; `:15-23`) |
| `adb devices` trả `offline` | `OFFLINE` | `Disconnected` | Như trên |
| `adb devices` trả `unauthorized` hoặc state lạ | `UNAUTHORIZED`/state lạ | `Disconnected` với message `ADB chưa sẵn sàng: …` (:469-473) | Không start/restart |
| `adb devices` timeout/lỗi toàn cục | Giữ nguyên `Profile`/`row.State` cũ (kể cả `ONLINE`) | Giữ nguyên `RuntimeStatus` cũ; badge title bar “ADB không phản hồi” và log (:510-520) | Không reset/start; `CurrentSerial` cũ không bị xóa |
| Thiết bị biến mất khỏi `adb devices` | `OFFLINE` (IsPresent=false) | `Disconnected` | Nếu `Selected`: `Start` một lần qua OFFLINE branch |
| Runtime monitor gọi ADB timeout | `row.State` có thể vẫn `ONLINE` tới lần quét kế tiếp | `AdbUnresponsive` với snapshot `Serial=null`, `ProcessId=null` (`GameRuntimeMonitor.cs:81-84`) | Không reset; Recovery chỉ xử lý `Stopped`/`AnrRecorded` nên bỏ qua trạng thái này |
| Runtime monitor ghi nhận ANR khớp PID | `ONLINE` (nếu discovery vẫn thấy thiết bị) | `AnrRecorded` | Nếu `Selected`: force-stop game + mở lại game, không đụng emulator |

## 3. Timeout còn giữ serial/ánh xạ gì?

### 3.1. Giữ được

- **Serial:** khi timeout lệnh con, `AdbDeviceService` trả `Serial` và `Aliases = Serial` lấy từ dòng `adb devices` (`AdbDeviceService.cs:40-43`). `ApplySuccessfulDiscovery` khớp hồ sơ cũ qua serial và gán lại `record.Serials` (`DeviceResearchService.cs:31-34,56`).
- **Tên instance BlueStacks:** `ResolveInstanceName` đọc `bluestacks.conf` và so khớp cổng ADB từ serial (`BlueStacksInstanceService.cs:23-33,188-207,248-268`), không cần thiết bị đang online. Trong `RefreshDevicesAsync`, observation truyền `BlueStacksInstanceName` đã resolve (:436); `ApplySuccessfulDiscovery` chỉ thay khi observation khác null (:59), nên tên instance đã lưu vẫn còn.
- **Menu Stop/Restart:** dùng `row.Profile.Serials` và `row.Profile.BlueStacksInstanceName`, không dùng `row.CurrentSerial` để ánh xạ (`MainForm.DeviceListActions.cs:176-195`). Vì vậy về mặt dữ liệu, vẫn đủ serial + tên instance để gọi `StopAsync`/`RestartAsync`.

### 3.2. Mất hoặc suy giảm

- **Hàng đợi theo serial:** khi state khác `device`, `row.CurrentSerial = null` (`MainForm.DeviceRuntime.cs:448-451`). Khi người dùng bấm Stop/Restart, nhánh `serial is null` gọi trực tiếp service, bỏ qua `DeviceOperationCoordinator` (`MainForm.DeviceListActions.cs:178-182,191-195`). Nếu trước đó còn thao tác runtime đang chạy trên cùng serial, thao tác menu có thể chạy song song với nó.
- **Snapshot timeout mất serial/PID:** `GameRuntimeMonitor.CheckAsync` bắt `TimeoutException` và trả `Serial = null`, `ProcessId = null` (`GameRuntimeMonitor.cs:81-84`). `row.CurrentSerial` không bị xóa bởi nhánh này, nhưng thông tin để đối chiếu tiến trình trong snapshot bị mất.
- **Timeout toàn cục `adb devices`:** `RefreshDevicesAsync` nhảy vào `catch` (:510-520), không chạy `ApplySuccessfulDiscovery`, không cập nhật `row.State`, không xóa `row.RuntimeStatus` hay `row.CurrentSerial`. UI có thể hiển thị trạng thái cũ (thậm chí “Online”) trong khi badge đỏ báo ADB không phản hồi.
- **Nhận danh yếu đi nếu lần đầu gặp đúng lúc timeout:** record mới tạo từ observation `AdbSerial` sẽ có `IdentityKind = AdbSerial`, `Key = Serial`; khi thiết bị online trở lại, `ApplySuccessfulDiscovery` chỉ cập nhật identity nếu trước đó là `LegacyKey` hoặc đã khớp identity chính xác (`DeviceResearchService.cs:49-54`), nên record có thể giữ identity `AdbSerial` lâu dài. Việc chọn dòng vẫn hoạt động qua serial, nhưng định danh Android ID không được nâng cấp.

### 3.3. Những điểm có thể làm menu Restart thất bại dù còn serial

- `StopAsync` (`BlueStacksInstanceService.cs:64-130`) kiểm tra theo thứ tự:
  1. Có `instanceName` và `serials` không rỗng (:69-75).
  2. Tìm `HD-Player.exe` và instance trong `bluestacks.conf` (:79-85).
  3. Lọc `mappedSerials` phải ánh xạ duy nhất tới instance (:87-93).
  4. Gọi `ReadAdbStatesAsync` bằng `HD-Adb.exe` cạnh `playerPath` (không dùng `AdbPath` đã resolve theo registry/env) với timeout 5 giây (:95,146-185). Nếu timeout → `TimeoutException` → `Failed` ở `:126-129`.
  5. Tìm PID `HD-Player.exe` khớp chính xác đường dẫn executable + `--instance <name>` (:96,209-246). Nhiều hơn 1 PID → `Failed` (:97-98).
  6. Nếu không có PID và ADB không còn serial → coi như đã tắt, trả `Success` (:99-100); nếu ADB còn serial mà không có PID → `Failed` (:101-102).
  7. Kill PID duy nhất, chờ thoát, rồi poll lại ADB tối đa 25 giây cho tới khi serial biến mất (:104-120). Nếu ADB vẫn còn serial sau 25 giây → `Failed`; nếu poll bị timeout giữa chừng → exception `TimeoutException` ra `catch` ngoài → `Failed` dù tiến trình đã bị kill.
- `RestartAsync` dừng ngay nếu `StopAsync` không thành công, không gọi `Start` (:137-143). Nếu `StopAsync` thành công thì `Start` chỉ kiểm tra file/existence trong config rồi chạy `HD-Player.exe --instance <name>` (:35-62), không xác minh instance có đang chạy hay không.
- Hệ quả cho ca “giả lập treo làm ADB treo”:
  - Nếu `adb devices` (5 giây trong `ReadAdbStatesAsync`) treo → `StopAsync` fail ở bước 4; menu restart không làm gì thêm.
  - Nếu `adb devices` vẫn trả lời được nhưng treo ở lệnh khác (ví dụ shell chi tiết timeout 12 giây) → discovery đánh dấu `UNRESPONSIVE`; menu restart có thể đi tiếp tới bước 5-7 nếu `adb devices` 5 giây trả lời; nếu serial vẫn còn trong `adb devices` suốt 25 giây sau khi kill thì `StopAsync` báo `Failed` và không mở lại.
- Nếu `row.State == OFFLINE` và `Selected` đang bật, `EnsureRequestedEmulatorStartedAsync` gọi `Start` (không phải Restart). `Start` không kiểm tra process đã chạy chưa; trường hợp ADB báo lỗi tạm thời (`IOException` → `OFFLINE`) nhưng HD-Player vẫn sống có thể dẫn tới gửi thêm lệnh mở trùng instance. Đây là rủi ro suy ra từ code, chưa kiểm chứng runtime.

## 4. Callsite Start/Stop/Restart và công tắc tổng

### 4.1. Các callsite thực tế

| Hành động | Callsite | Điều kiện |
|---|---|---|
| `Start` tự động | `MainForm.DeviceRuntime.cs:15-23` (`EnsureRequestedEmulatorStartedAsync`), gọi từ `:457-462` (nhánh OFFLINE) và `MainForm.DeviceListActions.cs:108-112` (bật công tắc khi OFFLINE) | `row.Selected == true`, `row.State == "OFFLINE"`, `row.Key` chưa có trong `startRequestedKeys` |
| `Start` thủ công | Menu “Bật giả lập” `MainForm.DeviceListActions.cs:125`, method `:148-165` | Luôn mở menu; không chặn theo trạng thái |
| `Stop` thủ công | Menu “Tắt giả lập” `:140-141`, method `:167-185` | Nếu dòng đang `Selected` thì tự bỏ chọn, xóa `startRequestedKeys`; sau đó gọi `StopAsync` |
| `Restart` thủ công | Menu “Khởi động lại giả lập” `:137-139`, method `:187-199` | **Chỉ có callsite này.** Nếu đang `Selected` thì thêm lại `startRequestedKeys`; lỗi thì xóa khỏi tập này |
| `Restart` giả lập tự động | Không có | `rg` toàn bộ `src/AutoDock` không thấy callsite nào khác gọi `RestartEmulatorAsync`/`RestartAsync` |
| “Restart” do popup tài khoản khác | `MainForm.DeviceRuntime.cs:164-248` (`ObserveAccountConflictAsync` → `RunAccountConflictRestartAsync`) | Cấu hình `RestartAfterOtherDeviceLogin`, `Selected`, game `Running` + foreground, đúng PID/mẫu; đây là chạm nút “Khởi Động Lại” trong game (`GameAccountConflictService.TryPressRestartAsync`), **không phải restart giả lập** |
| Phục hồi game `Stopped` | `MainForm.DeviceRuntime.cs:296-349` (`RecoverStoppedGameAsync`) → `GameLaunchService.OpenInstalledGameAsync` (`GameLaunchService.cs:14-28,65-108`) | `Selected` (vì `recovery is null` khi OFF ở `DeviceRuntime.cs:72,105`), tối đa 3 lần, có delay |
| Phục hồi game `ANR` | `MainForm.DeviceRuntime.cs:351-372` → `GameLaunchService.RecoverAfterAnrAsync` (`GameLaunchService.cs:30-63`) | `Selected`, PID ANR khớp PID game hiện tại; `am force-stop` game rồi `am start` lại game |
| Đưa game lên foreground | `MainForm.DeviceRuntime.cs:258-294` | `Selected`, game `Running` nhưng không foreground, tối đa 3 lần |

- `RestartEmulatorAsync` không tự được gọi bởi timer quét 5 giây, không được gọi khi `row.State == "UNRESPONSIVE"`, không được gọi khi runtime status `AdbUnresponsive`.
- Ngay cả khi người dùng đã bật công tắc tổng (`Selected = true`) và giả lập chuyển sang `UNRESPONSIVE`, luồng quét chỉ đặt runtime status (`MainForm.DeviceRuntime.cs:463-468`); không có nhánh nào gọi `RestartEmulatorAsync` hay `blueStacksInstances.RestartAsync`.

### 4.2. Mở app khi công tắc tổng OFF

- `LoadSavedEmulators` (`MainForm.DeviceListActions.cs:53-79`) gán `profile.AutoRequested = false` cho **mọi** hồ sơ khi nạp (:61-63), giữ nguyên cấu hình checkbox con; sau đó `DeviceRow.Selected` đọc `Profile.AutoRequested` (`DeviceRow.cs:10`) nên mặc định OFF.
- `Shown` gọi `RefreshDevicesAsync` một lần rồi khởi động timer 5 giây (`MainForm.cs:117-129`).
- Trong `RefreshDevicesAsync`:
  - Luôn quét ADB và cập nhật danh sách/trạng thái dòng kể cả khi tất cả công tắc tổng OFF.
  - Với dòng `ONLINE`: vẫn gọi `QueueRuntimeCheckAsync(row)` (:452-455), nên `GameRuntimeMonitor.CheckAsync` vẫn chạy đọc trạng thái (`pidof`, `dumpsys activity activities`, `dumpsys activity lastanr`) để hiển thị cột game.
  - Trong `CheckGameRuntimeAsync`, `recovery` chỉ được lấy khi `row.Selected` (`:72`), và mọi nhánh phục hồi/auto đều nằm sau `if (recovery is null) return;` (`:105`). Không chạy `RecoverStoppedGameAsync`, `RecoverAnrGameAsync`, `BringGameToForegroundAsync`, `ObserveAccountConflictAsync`, `HandleEventBannerAsync`.
  - Với dòng `OFFLINE`: có gọi `EnsureRequestedEmulatorStartedAsync` (:457-462) nhưng hàm này thoát ngay vì `!row.Selected` (:17). **Không gửi lệnh mở BlueStacks.**
  - Với dòng `UNRESPONSIVE`: chỉ đặt `AdbUnresponsive` (:463-468). **Không reset.**
  - Nếu `DiscoverAsync` ném lỗi: dừng ở `catch`, chỉ cập nhật badge/log (:510-520). **Không reset.**
- Tắt công tắc tổng (`HandleAutoRequestChangedAsync` nhánh `!row.Selected`, `MainForm.DeviceListActions.cs:91-100`) xóa `startRequestedKeys`, `unsupportedAutoLoggedKeys`, `gameRecoveryStates`, hủy hẹn account-conflict, đặt `RuntimeStatus = null`, ghi log; không gọi Stop/Restart giả lập.

## 5. Phân biệt game treo, giả lập treo và ADB transport timeout

### 5.1. Game ANR / game treo

- `GameRuntimeMonitor.CheckAsync` chạy `pidof com.thegioinuoc.vn` (timeout 5s), sau đó `dumpsys activity activities` (8s) để kiểm tra `mResumedActivity`, rồi `dumpsys activity lastanr` (5s) (`GameRuntimeMonitor.cs:41-75`).
- `AnrRecorded` chỉ khi output `lastanr` chứa package game **và** dòng `PID:` trùng đúng PID từ `pidof` (:66-75). Đây là “Android đã ghi nhận ANR cho tiến trình game”, không phải phép đo khả năng phản hồi trực tiếp; game treo nhưng chưa có bản ghi `lastanr` khớp PID vẫn có thể báo `Running` (nếu `mResumedActivity` còn là game) hoặc `Running` chạy nền.
- `AnrRecorded` với PID hợp lệ chỉ được phục hồi khi `Selected` (`MainForm.DeviceRuntime.cs:135-136,351-372`), bằng `am force-stop` đúng package game và `am start -W -n com.thegioinuoc.vn/com.cocos.game.AppActivity` (`GameLaunchService.cs:30-62,92-108`). Không có lệnh nào đụng tới BlueStacks.
- Nếu `lastanr` trả exit code khác 0 (không phải timeout) thì code không kiểm tra `ExitCode`/lỗi của lệnh này (`GameRuntimeMonitor.cs:63-75`): output thường rỗng → không nhận ANR → rơi về `Running`/`Stopped` như bình thường.

### 5.2. Giả lập treo / ADB chậm ở discovery

- Nếu `adb devices` liệt kê serial là `device` nhưng shell chi tiết bị treo quá 12 giây: `AdbDeviceService` trả `unresponsive` → dòng `UNRESPONSIVE` (“ADB treo”) + runtime `AdbUnresponsive` (“ADB không phản hồi”). Không tự reset/restart.
- Nếu `adb devices` treo quá 12 giây: exception lên `RefreshDevicesAsync` → badge title bar đỏ “ADB không phản hồi”, log lỗi một lần cho tới khi message đổi; các dòng giữ nguyên trạng thái cũ; không reset/restart.
- Nếu chỉ một lệnh shell bị treo và các lệnh còn lại lỗi/IO: tùy exception nào của `Task.WhenAll`; `TimeoutException` ưu tiên trả `unresponsive`, còn lỗi exit code trả `offline`.

### 5.3. ADB transport timeout khi runtime monitor

- Timeout bất kỳ trong `pidof`, `dumpsys activity activities` hay `dumpsys activity lastanr` bị bắt chung ở `GameRuntimeMonitor.cs:81-84` → `GameRuntimeState.AdbUnresponsive` với `Serial = null`, `ProcessId = null`, message “ADB không phản hồi; emulator có thể đang treo”.
- `CheckGameRuntimeAsync` đặt runtime status này lên dòng nhưng không có nhánh reset vì `Stopped`/`AnrRecorded` mới được xử lý (`MainForm.DeviceRuntime.cs:132-136`), và nhánh phục hồi chỉ chạy khi `Selected`.
- Với lỗi transport dạng chuỗi (`device offline`, `device not found`, `no devices/emulators found`, `unauthorized`), monitor trả `Disconnected` và giữ `Serial` trong snapshot (`GameRuntimeMonitor.cs:44-46,56-58,107-115`); UI hiện “Mất kết nối ADB”, không phục hồi. Tuy nhiên danh sách chuỗi này là whitelist hẹp: lỗi transport khác (ví dụ lỗi ADB khác không nằm trong 4 chuỗi) có thể rơi xuống nhánh “không có PID” → `Stopped` và nếu `Selected` sẽ kích hoạt `RecoverStoppedGameAsync` thử mở game (tối đa 3 lần) dù vấn đề là transport; nếu `pidof` vẫn ra PID nhưng lệnh activity lỗi exit code không khớp whitelist thì có thể trả `Running` chạy nền và kích hoạt đưa game lên foreground. Đây là rủi ro suy ra từ code, chưa kiểm chứng live.

## 6. Điểm lệch giữa tài liệu và code / khoảng trống test

- `src/AutoDock/AGENTS.md:129-130` mô tả `StopAsync` kiểm tra ánh xạ, tìm tiến trình khớp rồi chờ ADB xác nhận; đúng với code. Tuy nhiên tài liệu chưa nêu rõ việc `ReadAdbStatesAsync` phụ thuộc `HD-Adb.exe` cạnh `HD-Player.exe` và timeout 5 giây có thể chặn toàn bộ Stop/Restart trước khi tới bước kill.
- Không có test nào cho:
  - `AdbDeviceService.ParseConnections`/`DiscoverAsync` (timeout, offline, nhóm aliases);
  - `DeviceResearchService.ApplySuccessfulDiscovery` khi identity đổi do timeout;
  - `BlueStacksInstanceService` (ánh xạ cổng, lọc PID, timeout `ReadAdbStatesAsync`);
  - `GameRuntimeMonitor` (ANR khớp PID, timeout từng lệnh, lỗi transport);
  - `MainForm.RefreshDevicesAsync` (trạng thái dòng, callsite auto Start/Restart).
- Vì vậy kết luận trên là phân tích tĩnh từ code hiện hành; chưa có bằng chứng chạy thực tế trên giả lập treo.

## 7. Gợi ý hướng xử lý (chưa sửa code)

1. Tách rõ trạng thái “nghi giả lập treo” (discovery shell timeout/`UNRESPONSIVE`) và đề xuất hành động; nếu muốn tự phục hồi giả lập treo thì cần chính sách riêng có xác nhận người dùng, giới hạn số lần và chống gọi trùng; hiện chưa có đường nào như vậy.
2. Cho `RestartEmulatorAsync`/`StopAsync` có đường xử lý khi `adb devices` treo: hoặc timeout ngắn hơn có thông báo rõ, hoặc dùng cơ chế xác định instance/PID không phụ thuộc ADB trước khi quyết định kill, có kiểm tra an toàn; tránh trả `Failed` sau khi đã kill PID mà không mở lại.
3. Khi timeout/không gọi được ADB, xem xét có nên giữ hay xóa `CurrentSerial` để tránh thao tác menu dùng serial cũ không còn hợp lệ; đưa ra quy tắc rõ cho việc xếp hàng thao tác khi `CurrentSerial` null.
4. Bổ sung test cho các nhánh trên, đặc biệt mapping serial → instance khi `UNRESPONSIVE` và error/timeout từng bước của Stop/Restart.
