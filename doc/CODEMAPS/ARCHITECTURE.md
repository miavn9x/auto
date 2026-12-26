# AutoDock — Architecture Map

**Last Updated:** 2026-12-26
**Entry points:** `src/AutoDock/DesktopUI/Program.cs` → `DesktopUI.MainForm`; test entry `tests/AutoDock.Tests/Program.cs`.

## 1. Tổng quan

AutoDock là ứng dụng WinForms một process, dùng ADB làm transport/discovery để:

1. Quản lý danh sách giả lập BlueStacks đã lưu (`DeviceResearch`), giữ ổn định qua các lần mở app.
2. Điều khiển đúng instance BlueStacks start/stop/restart (`EmulatorControl`).
3. Quan sát trạng thái giả lập, process game, foreground activity, ANR và phục hồi game (`GameConnection`).
4. Đóng banner sự kiện và bấm "Khởi Động Lại" sau popup tài khoản đăng nhập nơi khác — hai ngoại lệ hẹp người dùng yêu cầu (`GameConnection`).
5. Lưu cấu hình nhiệm vụ ngày (chưa đọc/không thực thi quest) (`DailyQuest`).
6. Cung cấp model + state machine + queue cho dữ liệu quest tương lai (`GameConnection.Models`, `DailyQuest.Services`), hiện **chưa nối vào worker/connector nào**.

Luồng nhiệm vụ thật (đọc state → thực thi → nhận thưởng) chưa tồn tại vì chưa có connector game đã xác minh.

## 2. Sơ đồ tầng và quan hệ

```text
┌───────────────────────────────────────────────────────────────────────────┐
│ DesktopUI (WinForms, namespace AutoDock.DesktopUI)                        │
│                                                                           │
│ Program.Main ──> MainForm                                                 │
│   ├─ Layout / WindowChrome / BackgroundMode / ActivityLog                 │
│   ├─ DeviceListView + DeviceListActions  (danh sách + menu thao tác)      │
│   ├─ ActivityPanel                        (cấu hình + tab)                │
│   ├─ DeviceRuntime                        (quét ADB, runtime, recovery)   │
│   ├─ Controls/* (vẽ custom, theme DarkPalette)                            │
│   └─ Models: DeviceRow, ActivityItem                                      │
└───────┬────────────────────┬─────────────────────┬────────────────────────┘
        │                    │                     │
        │ DeviceResearch     │ EmulatorControl     │ GameConnection / DailyQuest
        v                    v                     v
┌──────────────────┐  ┌──────────────────┐  ┌──────────────────────────────────┐
│ DeviceResearch   │  │ EmulatorControl  │  │ GameConnection                   │
│ Models           │  │ Models           │  │ Models: GameState, GameSession,   │
│ Services  ──────>│  │ Services         │  │   ActivityTrack/State, GameSource │
│ Persistence      │  │  BlueStacks      │  │ Services:                         │
│  DeviceResearch  │  │  InstanceService │  │  AdbCommandRunner/Locator/Device  │
│  Store (JSON)    │  │  (registry, conf,│  │  DeviceOperationCoordinator       │
│                  │  │   WMI/PInvoke)   │  │  GameLaunchService/RuntimeMonitor │
└────────┬─────────┘  └──────────────────┘  │  GameEventBannerService           │
         │                                   │  GameAccountConflictService       │
         │ %LOCALAPPDATA%\AutoDock\          │  IGameStateReader (+2 impls)      │
         │ device-research.json              └───────────┬──────────────────────┘
         │                                               │ dùng DailyQuest.Models
         │                                               v
         │                                   ┌──────────────────────────────────┐
         │                                   │ DailyQuest                       │
         │                                   │ Models: Catalog, FlowCatalog,     │
         │                                   │   ProtocolContract, QuestState    │
         │                                   │ Services: QuestStateMachine,      │
         │                                   │   ExecutionQueue, PresenceTracker │
         │                                   │ DesktopUI: ConfigurationPanel     │
         │                                   └──────────────────────────────────┘
         │
         └──────── DailyQuest.DesktopUI đọc/ghi DeviceResearch.Models.DeviceResearchRecord
```

### Quy tắc phụ thuộc (theo code)

- `DeviceResearch.*`, `EmulatorControl.*`, `DailyQuest.Models` không phụ thuộc WinForms/module khác (trừ `DailyQuest.DesktopUI` được phép dùng WinForms + `DeviceResearch.Models`).
- `GameConnection.Models` và `GameConnection.Services.IGameStateReader` dùng `DailyQuest.Models` (`QuestState`).
- `DailyQuest.Services.QuestStateMachine` dùng `GameConnection.Models` + `GameConnection.Services` (`ReadStatus`, `GameReadResult`).
- `GameConnection` không phụ thuộc `DesktopUI`, `DeviceResearch`, `EmulatorControl`, `DailyQuest.Services`.
- `DesktopUI` là nơi duy nhất ghép các module lại; business logic nằm ở service/model, `MainForm` chỉ điều phối hiển thị.

## 3. Luồng dữ liệu chính

### 3.1 Khởi động và nạp danh sách đã lưu

```text
Program.Main
  -> new MainForm()
       -> LoadSavedEmulators()
            DeviceResearchStore.Load()
              file device-research.json?  -> parse schema 1, sort Order, IsPresent=false
              else emulators.json?        -> migrate LegacyProfile -> IdentityKind="LegacyKey"
              else                        -> document rỗng
            DeviceResearchService.Load()
            với mỗi record: AutoRequested=false, resolve BlueStacksInstanceName, dựng DeviceRow + 4 ActivityItem
       -> InitializeBackgroundMode() (TrayIconHost)
  -> Shown -> RefreshDevicesAsync() -> refreshTimer.Start() (mỗi 5 giây)
```

### 3.2 Quét ADB định kỳ

```text
MainForm.RefreshDevicesAsync()
  -> AdbDeviceService(AdbPath).DiscoverAsync()
       -> adb devices -> ParseConnections
       -> mỗi serial state=="device": song song chạy
            settings get secure android_id
            getprop ro.boot.serialno
            dumpsys package com.thegioinuoc.vn
          IdentityKind: AndroidId > BootSerial > AdbSerial
          timeout/IOException -> state "unresponsive"/"offline" cho riêng serial đó
       -> group theo Key, ghép Aliases = các serial
  -> map sang DeviceResearchObservation (State: device->"ONLINE", còn lại ToUpperInvariant)
  -> DeviceResearchService.ApplySuccessfulDiscovery(observations)
       - reset IsPresent=false
       - bỏ qua key nằm trong ExcludedKeys
       - khớp record theo IdentityKind+IdentityValue (hoặc LegacyKey), fallback 1 serial match duy nhất
       - tạo record mới nếu chưa có (Order = max+1, FirstSeenUtc=now)
       - cập nhật DisplayName, Serials, LastKnownState, Game (khi ONLINE), BlueStacksInstanceName, LastSeenUtc, IsPresent=true
       - sort theo Order
  -> MainForm.SyncDeviceRows(): dựng row mới cho profile mới, giữ row cũ theo reference Profile
  -> với từng row: cập nhật CurrentSerial / CurrentSerialAmbiguous
       ONLINE  -> QueueRuntimeCheckAsync(row)
       OFFLINE -> RuntimeStatus=Disconnected + EnsureRequestedEmulatorStartedAsync(row)
       UNRESPONSIVE -> RuntimeStatus=AdbUnresponsive
       khác -> RuntimeStatus=Disconnected ("ADB chưa sẵn sàng")
  -> lỗi toàn cục: giữ nguyên danh sách + log lỗi, badge ADB đỏ
```

### 3.3 Bật/tắt công tắc tổng và điều phối theo serial

```text
Click checkbox dòng (OnDeviceRowClicked -> row.Selected = !Selected)
hoặc menu "Chọn/Bỏ chọn giả lập"
  -> HandleAutoRequestChangedAsync(row)
       tắt: xóa startRequestedKeys/unsupportedAutoLoggedKeys/gameRecoveryStates,
            hủy delayed account-conflict, xóa RuntimeStatus, log
       bật + ONLINE  -> QueueRuntimeCheckAsync(row)
       bật + OFFLINE -> EnsureRequestedEmulatorStartedAsync(row)  (chỉ gửi Start 1 lần / khóa key)
       bật + trạng thái khác -> log, không gửi lệnh mở
```

`DeviceOperationCoordinator` xếp hàng tuần tự mọi thao tác ADB/game **trên cùng một serial**:

- Cùng serial: chạy nối tiếp theo thứ tự enqueue, lỗi/hủy operation trước không chặn operation sau; hủy operation đang chờ thì không chạy.
- Khác serial: chạy song song.
- `IsBusy(serial)` kiểm tra theo key đã trim, so sánh không phân biệt hoa thường.

Các thao tác đi qua coordinator trong `MainForm`:

- Start/Stop/Restart BlueStacks khi đã có `CurrentSerial`.
- Runtime check (`QueueRuntimeCheckAsync`, có chống trùng bằng `runtimeCheckQueuedKeys`).
- Delayed press "Khởi Động Lại" sau popup account-conflict.

### 3.4 Giám sát runtime, tự phục hồi game

```text
QueueRuntimeCheckAsync(row)
  -> deviceOperations.EnqueueAsync(serial, () => CheckGameRuntimeAsync(row, serial))
       -> GameRuntimeMonitor.CheckAsync(serial, row.GameInstalled)
            kiểm tra lần lượt: package installed? -> pidof -> dumpsys activity activities
            -> mResumedActivity -> dumpsys activity lastanr (PID khớp)
            trả GameRuntimeSnapshot(State, Serial, ProcessId, IsForeground, Message)
       -> SetRuntimeStatus(row, snapshot) (log khi State/IsForeground đổi)
       -> nếu Row.Selected:
            RestartAfterOtherDeviceLogin? -> ObserveAccountConflictAsync
            CloseEventBanner?             -> HandleEventBannerAsync
       -> recovery (chỉ khi Selected):
            Running: reset LaunchAttempts sau >=1 phút; nếu !IsForeground -> BringGameToForegroundAsync (tối đa 3)
            Stopped: RecoverStoppedGameAsync (tối đa 3 lần, backoff 12/5/15/30s)
            AnrRecorded + PID khớp: RecoverAnrGameAsync (chỉ khi PID còn đúng)
            Launching/Disconnected/AdbUnresponsive/AmbiguousSerial: chỉ hiển thị, không hành động
```

`GameLaunchService`:

- `OpenInstalledGameAsync(knownSerials)`: chỉ mở khi đúng **một** serial online thuộc danh sách đã lưu và `pm path com.thegioinuoc.vn` xác nhận package tồn tại; chạy `am start -W -n com.thegioinuoc.vn/com.cocos.game.AppActivity`; kiểm tra output có `Status: ok` + component.
- `RecoverAfterAnrAsync(knownSerials, expectedProcessId)`: chỉ `force-stop` + start lại nếu `pidof` hiện tại vẫn bằng `expectedProcessId`.

### 3.5 Đóng banner sự kiện (ngoại lệ hẹp)

Điều kiện: `Row.Selected` + `Snapshot.IsForeground` + `Profile.CloseEventBanner` + có `ProcessId/Serial`.
Cửa sổ theo dõi 30 giây cho mỗi PID; mỗi PID xử lý tối đa 1 lần (trừ khi `NotFound` thì lần sau thử lại).

```text
HandleEventBannerAsync -> GameEventBannerService.TryCloseAsync(serial)
  -> screencap (9:16) -> IsBanner (mẫu CTA + nhãn "Không hiện hôm nay")
     không khớp -> NotFound
  -> nếu checkbox chưa tick (đo vùng xanh) -> tap checkbox (335,1835)
  -> tap "Đi Đến Sự Kiện" (550,1665) -> chụp lại, phải khớp EventPageBackButton
     không khớp -> CouldNotConfirm (dừng, không chạm thêm)
  -> tap nút quay lại (77,1790) -> chụp lại, phải không còn banner/nút back
  -> Closed | CouldNotConfirm | Failed
```

Toạ độ tham chiếu 1080×1920 được scale theo kích thước màn hình thật. Ảnh mẫu nhúng trong `GameConnection/Resources/*.png`.

### 3.6 Restart sau popup tài khoản đăng nhập thiết bị khác (ngoại lệ hẹp)

Điều kiện: `Row.Selected` + `Running` + `IsForeground` + `Profile.RestartAfterOtherDeviceLogin` + có `ProcessId/Serial`.

```text
ObserveAccountConflictAsync
  -> GameAccountConflictService.IsRestartDialogVisibleAsync(serial)
     (mẫu AccountConflictMessage + AccountConflictRestartButton, 9:16)
  -> nếu khớp: tạo CTS + ghi nhớ ProcessId, chờ N phút (1..120)
  -> RunAccountConflictRestartAsync
       -> deviceOperations.EnqueueAsync(serial, ...)
            - kiểm tra lại: Selected, setting còn bật, CurrentSerial khớp, không ambiguous, PID chưa đổi
            - GameRuntimeMonitor.CheckAsync lại: Running + Foreground + PID khớp
            - GameAccountConflictService.TryPressRestartAsync(serial) -> tap (540,1275) nếu mẫu còn khớp
       -> RestartPressed -> đánh dấu HandledProcessId
       -> NotFound -> log bỏ qua
```

Mọi thay đổi setting/tắt tổng/tắt checkbox/đổi serial đều `CancelAccountConflictRestart(row)`.

### 3.7 Điều khiển giả lập BlueStacks

```text
BlueStacksInstanceService
  - đọc registry HKLM SOFTWARE\BlueStacks_nxt (và WOW6432Node) lấy InstallDir/DataDir
  - tìm bluestacks.conf; đọc bst.instance.<name>.adb_port
  - ResolveInstanceName(serials): serial "emulator-<p>" hoặc "<host>:<p>" khớp AdbPort == p hoặc p+1
  - Start(name): xác nhận HD-Player.exe + instance tồn tại -> chạy "--instance <name>"
  - StopAsync(name, serials):
       - xác nhận serial map duy nhất tới instance
       - đọc trạng thái ADB bằng HD-Adb.exe devices (timeout 5s)
       - tìm tiến trình HD-Player.exe có command line đúng đường dẫn + "--instance <name>"
         (đọc command line qua NtQueryInformationProcess + CommandLineToArgvW)
       - từ chối nếu >1 process; thành công ngay nếu process không còn và ADB hết serial
       - kill đúng process, chờ tối đa 25s cho ADB ngắt serial
  - RestartAsync = StopAsync + Start
```

### 3.8 Cấu hình nhiệm vụ ngày

```text
ActivityListView (gear trên mục "Làm nhiệm vụ ngày")
 -> OnActivitySettingsClicked -> tab CẤU HÌNH
 -> MainForm.ActivityPanel.RebuildSelectedActivityConfigurationPanel()
 -> DailyQuestConfigurationPanel.Create(profile, save, tooltip, colors)
      - ComboBox thứ tự: "Ngẫu nhiên" (Random, mặc định) | "Tuần tự" (Sequential)
      - 18 CheckBox từ DailyQuestCatalog.All
      - thay đổi -> cập nhật Profile.EnabledDailyQuestIds / DailyQuestExecutionOrder -> save()
 -> MainForm cập nhật MarkListDirty + SaveDeviceList() (ghi file ngay)
```

Lưu ý: các object `DailyQuestFlowCatalog`, `DailyQuestExecutionQueue`, `DailyQuestPresenceTracker`, `QuestStateMachine`, `IGameStateReader` **chưa được nối** vào cấu hình này hay bất kỳ worker nào.

### 3.9 Pipeline quest dự kiến (mới có model/logic, chưa có runtime)

```text
(Chưa có connector)
IGameStateReader.ReadAsync() -> GameReadResult(ReadStatus, GameState?)
        │
        ├─ UnverifiedGameStateReader -> luôn Unsupported
        └─ OfflineGameStateReader(json) -> chỉ nhận fixture offline/mock hợp lệ
        v
QuestStateMachine.Apply(result, now) -> QuestReport(SnapshotStatus, rows, phases)
        │ (ràng buộc session/period/generation/sequence/thời điểm/source)
        v
QuestReport -> hiển thị/log (chưa có UI dùng)

DailyQuestFlowCatalog + Profile.EnabledDailyQuestIds + DailyQuestExecutionOrder
        v
DailyQuestExecutionQueue.Create(masterEnabled, enabledIds, completedIds, order)
        v
TryDequeue() từng flow một (chưa có consumer)

DailyQuestPresenceTracker.Observe(flow, periodKey, taskIds, isAuthoritative, isEnabled)
        -> Present/Done/Unknown/Ignored (chưa có callsite)
```

### 3.10 Lưu trữ

- Đường dẫn mặc định: `%LOCALAPPDATA%\AutoDock\device-research.json` (có thể override qua constructor `DeviceResearchStore(path, legacyPath)` để test).
- `DeviceResearchDocument`: `SchemaVersion=1`, `Devices`, `ExcludedKeys`.
- `DeviceResearchRecord`: `Key`, `IdentityKind`, `IdentityValue`, `DisplayName`, `Serials[]`, `LastKnownState`, `Game`, `EnabledActivities[]`, `EnabledDailyQuestIds[]`, `DailyQuestExecutionOrder`, `CloseEventBanner`, `RestartAfterOtherDeviceLogin`, `OtherDeviceLoginRestartDelayMinutes`, `BlueStacksInstanceName?`, `AutoRequested`, `Order`, `FirstSeenUtc`, `LastSeenUtc?`; `IsPresent` là `[JsonIgnore]`.
- Ghi an toàn: serialize ra `*.tmp` cùng thư mục → `Flush(flushToDisk: true)` → `File.Replace` (hoặc `File.Move` nếu chưa có) → xóa tmp trong `finally`.
- `AutoRequested` bị ép `false` khi nạp trong `MainForm.LoadSavedEmulators`, dù file có `true`.
- `Remove(key)` thêm key vào `ExcludedKeys` để discovery không tự thêm lại cho tới khi người dùng thao tác lưu rõ ràng.
- Không ghi file mỗi tick quét; chỉ ghi khi người dùng bấm "Lưu", đổi cấu hình activity/quest, xóa, hoặc menu thao tác row.

## 4. Giao diện

```text
MainForm (FormBorderStyle=None, tự vẽ, 800x560, min 640x480)
├─ Root TableLayout 3 hàng: 34px title / phần trăm device list / 340px work area
├─ TitleBarControl
│   ├─ "AutoDock 1.0.0.0"
│   ├─ badge ADB ("ADB · Đang quét" / giờ / "ADB không phản hồi")
│   ├─ đếm "X online · Y auto"
│   ├─ nút ↻ Làm mới (chỉ quét lại ADB)
│   ├─ nút Lưu (dirty -> "Lưu *")
│   ├─ — (ẩn xuống khay) / □ (max/restore) / ✕ (thoát hẳn)
├─ DeviceListView (tự vẽ, mỗi dòng 28px)
│   ├─ checkbox tổng (chuột trái ở x <= 32)
│   ├─ icon, tên, trạng thái ADB, serials, trạng thái runtime game
│   ├─ nút X xóa khỏi danh sách, nút ⋮ hoặc chuột phải mở menu
│   └─ menu: Bật giả lập / Chọn-Bỏ chọn / Đưa lên-xuống / Khởi động lại / Tắt / Xóa
└─ Work area (2 cột 50/50)
    ├─ Trái: tab ACTIVITIES | CẤU HÌNH (TabButtonControl)
    │   ├─ ACTIVITIES: ActivityListView (4 activity, checkbox + gear)
    │   └─ CẤU HÌNH: ActivityConfigurationPanel
    │       ├─ mặc định: cấu hình profile (banner sự kiện + restart account conflict + phút chờ)
    │       └─ gear "Làm nhiệm vụ ngày": DailyQuestConfigurationPanel
    └─ Phải: ACTIVITY LOG -> ActivityLogView (RichTextBox, log chung + log theo thiết bị)
```

- Quyền ưu tiên của log: `AddLog(message, target)` ghi `globalLogs` nếu `target == null`, ngược lại `target.Logs`; chỉ append vào hộp log nếu target đang active.
- `TrayIconHost`: thu nhỏ/đóng form → `Hide()` + `ShowInTaskbar=false` (auto vẫn chạy vì `refreshTimer` và các task vẫn sống trong tiến trình). Menu khay "Mở AutoDock" / "Thoát hẳn AutoDock"; `MainForm.WindowChrome` xử lý resize không viền; `MouseWheelFilter` cuộn mượt các panel.

## 5. Đồng thời và vòng đời

- Timer quét ADB: `System.Windows.Forms.Timer` 5 giây trên UI thread; `RefreshDevicesAsync` có cờ `scanning` chống chồng lấn và `shuttingDown` để dừng sạch.
- Mỗi row có `CancellationTokenSource` riêng cho delayed account-conflict.
- `DeviceOperationCoordinator` giữ `Dictionary<string, Task>` tail theo serial, khóa bằng `lock`; continuation chạy `ExecuteSynchronously` để dọn tail.
- Lỗi I/O/ADB được bắt hẹp theo loại exception trong từng service (`IOException`, `TimeoutException`, `UnauthorizedAccessException`, `Win32Exception`, `InvalidOperationException`, `ArgumentException`, `JsonException`) và chuyển thành message/status thay vì ném lên UI.
- `MainForm.OnMainFormClosing` đặt `shuttingDown=true`, dừng timer, hủy mọi delayed account-conflict.
- `AutoDockExecutionQueue`/state machine là logic thuần, không dùng `async`/timer; caller chịu trách nhiệm gọi tuần tự.

## 6. Ngoại lệ được phép (theo yêu cầu người dùng) và giới hạn

Được phép (chỉ trong phạm vi hẹp, điều kiện hóa bởi cấu hình profile + công tắc tổng):

- Dò mẫu ảnh banner sự kiện và tap checkbox / Đi Đến Sự Kiện / nút quay lại (`GameEventBannerService`).
- Dò mẫu popup tài khoản đăng nhập nơi khác và tap Khởi Động Lại sau thời gian chờ (`GameAccountConflictService`).
- Ghi tay tên quest vào `DailyQuestCatalog` (danh sách tĩnh 18 mục).

Không được phép (và hiện không có trong code):

- Dùng ảnh/OCR/toạ độ/UI-tree để suy ra quest state, hoàn thành quest, hoặc thực hiện gameplay/nhận thưởng.
- Coi ADB serial là danh tính nhân vật.
- Tuyên bố `QuestStateMachine`/queue/reader là đã chạy khi chưa có call path và connector đã xác minh.

## 7. Điểm lệch cần biết khi bảo trì

- `ActivityConfigurationPanel` có code trùng với logic trong `MainForm.ActivityPanel.cs` và không được gọi.
- `Models/GameRecoveryState.cs` không được dùng (bản lồng trong `MainForm.DeviceRuntime.cs` mới là bản chạy).
- `MainForm.SharedControls.cs` được nhắc trong tài liệu nhưng không tồn tại.
- `archive/` không tồn tại dù tài liệu nhắc tới; `<Compile Remove="..\..\archive\**\*.cs" />` vẫn còn.
- `AutoDock.csproj` nhúng mọi `GameConnection\Resources\*.png` (5 ảnh mẫu); không có resource khác.
- Chưa có test cho `DeviceResearchStore/Service`, `BlueStacksInstanceService`, `GameRuntimeMonitor`, `GameLaunchService`, banner/account-conflict (cần ADB/BlueStacks thật hoặc mock I/O).
