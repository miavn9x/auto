# AutoDock — Module Map

**Last Updated:** 2026-12-26
**Namespace gốc:** `AutoDock` (mỗi module `AutoDock.<Module>.*`, khớp thư mục 1-1).

Quy ước đọc bảng: "Phụ thuộc" chỉ liệt kê phụ thuộc **giữa các module** (bỏ qua BCL/WinForms).

---

## 1. DeviceResearch (`AutoDock.DeviceResearch.*`)

**Purpose:** Quản lý danh sách giả lập nghiên cứu bền vững: nạp/lưu JSON, migrate dữ liệu cũ, khớp quan sát ADB với bản ghi đã lưu mà không tự xóa/đổi thứ tự.

**Location:** `src/AutoDock/DeviceResearch/`

**Key Files:**
- `Models/DeviceResearchRecord.cs` — bản ghi một giả lập + cấu hình con.
- `Models/DeviceResearchDocument.cs` — file gốc schema 1 (`Devices`, `ExcludedKeys`).
- `Services/DeviceResearchObservation.cs` — snapshot một lần discovery.
- `Services/DeviceResearchService.cs` — hợp nhất observation vào document, xóa/sắp xếp/lưu.
- `Persistence/DeviceResearchStore.cs` — đọc/ghi file an toàn, migrate `emulators.json`.

**Dependencies:** không phụ thuộc module khác.

**Exports:**

| Kiểu | Thành viên / ý nghĩa |
|------|----------------------|
| `DeviceResearchRecord` | `Key`, `IdentityKind`, `IdentityValue`, `DisplayName`, `Serials[]`, `LastKnownState`, `Game`, `EnabledActivities[]`, `EnabledDailyQuestIds[]`, `DailyQuestExecutionOrder`, `CloseEventBanner`, `RestartAfterOtherDeviceLogin`, `OtherDeviceLoginRestartDelayMinutes`, `BlueStacksInstanceName?`, `AutoRequested`, `Order`, `FirstSeenUtc`, `LastSeenUtc?`, `[JsonIgnore] IsPresent` |
| `DeviceResearchDocument` | `SchemaVersion = 1`, `List<DeviceResearchRecord> Devices`, `HashSet<string> ExcludedKeys` |
| `DeviceResearchObservation` (record) | `Key, IdentityKind, IdentityValue, DisplayName, Serials[], State, Game, BlueStacksInstanceName?` |
| `DeviceResearchService(DeviceResearchStore store)` | `Load()`, `IReadOnlyList<DeviceResearchRecord> Devices`, `WasExcluded(key)`, `ApplySuccessfulDiscovery(observations)`, `Remove(key)`, `Move(key, direction)`, `Save()` |
| `DeviceResearchStore(path? = null, legacyPath? = null)` | `DeviceResearchDocument Load()`, `Save(document)`. Mặc định `%LOCALAPPDATA%\AutoDock\device-research.json`, legacy `emulators.json` |

**Hành vi chính:**
- `ApplySuccessfulDiscovery`: reset `IsPresent=false`; bỏ key bị loại trừ; khớp `IdentityKind`+`IdentityValue` (hoặc `LegacyKey`), fallback serial match duy nhất; tạo record mới nếu chưa có; chỉ ghi đè danh tính khi đã xác nhận; cập nhật `Game` chỉ khi `ONLINE`; sort theo `Order`.
- `Remove`: xóa khỏi danh sách và thêm vào `ExcludedKeys` (chỉ có hiệu lực sau khi `Save()`).
- `Save`: đánh lại `Order` 0..n-1, ghi schema 1.
- `Load`: parse JSON, bỏ record key rỗng, sort theo `Order`, đặt `IsPresent=false`; nếu chưa có file chính và có `emulators.json` thì migrate thành `IdentityKind="LegacyKey"`.

**Usage Example:**
```csharp
var store = new DeviceResearchStore();
var service = new DeviceResearchService(store);
service.Load();
service.ApplySuccessfulDiscovery([
    new DeviceResearchObservation("android-1", "AndroidId", "android-1",
        "BlueStacks · emulator-5554", ["emulator-5554"], "ONLINE", "1.2.4", "Pie64")
]);
service.Save();
```

---

## 2. EmulatorControl (`AutoDock.EmulatorControl.*`)

**Purpose:** Điều khiển đúng instance BlueStacks (`HD-Player.exe`) tương ứng serial đã lưu: resolve instance từ `bluestacks.conf`, start/stop/restart, chờ ADB xác nhận.

**Location:** `src/AutoDock/EmulatorControl/`

**Key Files:**
- `Models/EmulatorCommandResult.cs` — kết quả thao tác giả lập.
- `Services/BlueStacksInstanceService.cs` — đọc registry/config, map serial→instance, start/stop/restart, kill đúng process qua command line P/Invoke.

**Dependencies:** không phụ thuộc module khác (chỉ Windows registry + P/Invoke `kernel32.dll`, `ntdll.dll`, `shell32.dll`).

**Exports:**

| Kiểu | Thành viên / ý nghĩa |
|------|----------------------|
| `EmulatorCommandResult(bool Succeeded, string Message)` | `Unsupported(msg)`, `Failed(msg)`, `Success(msg)` |
| `BlueStacksInstanceService()` | `string? ResolveInstanceName(IEnumerable<string> serials)`, `EmulatorCommandResult Start(string? instanceName)`, `Task<EmulatorCommandResult> StopAsync(instanceName, serials, ct = default)`, `Task<EmulatorCommandResult> RestartAsync(instanceName, serials, ct = default)` |

**Hành vi chính:**
- Đọc `InstallDir`/`DataDir` từ `SOFTWARE\BlueStacks_nxt` và `SOFTWARE\WOW6432Node\BlueStacks_nxt`; mặc định `C:\Program Files\BlueStacks_nxt\`.
- `ResolveInstanceName`: chỉ trả tên khi tất cả serial khớp **duy nhất một** instance; `emulator-<port>` / `<host>:<port>` khớp `adb_port` hoặc `port+1` cho serial emulator.
- `StopAsync`: đọc ADB bằng `HD-Adb.exe devices`; tìm process `HD-Player.exe` khớp full path + `--instance <name>`; từ chối khi >1 process; kill đúng process rồi chờ tối đa 25 giây để serial biến mất khỏi ADB.
- `RestartAsync` = `StopAsync` rồi `Start`.

**Usage Example:**
```csharp
var emulators = new BlueStacksInstanceService();
var instance = emulators.ResolveInstanceName(["emulator-5554"]);
EmulatorCommandResult started = emulators.Start(instance);
EmulatorCommandResult stopped = await emulators.StopAsync(instance, ["emulator-5554"]);
```

---

## 3. GameConnection (`AutoDock.GameConnection.*`)

**Purpose:** Transport ADB (chạy lệnh có timeout, tìm `adb.exe`, discovery thiết bị/package), tuần tự hóa thao tác theo serial, giám sát runtime game + phục hồi, hai ngoại lệ UI được phép (banner sự kiện, popup account conflict), và model/reader cho snapshot game.

**Location:** `src/AutoDock/GameConnection/`

**Key Files:**
- `Models/GameState.cs` — `GameSession`, `GameSource`, `ActivityTrack`, `ActivityState`, `GameState` (snapshot đầy đủ, tham chiếu `DailyQuest.Models.QuestState`).
- `Services/AdbCommandRunner.cs` — chạy 1 lệnh ADB bounded, kill process tree khi timeout/hủy.
- `Services/AdbExecutableLocator.cs` — tìm ADB theo thứ tự ưu tiên.
- `Services/AdbDeviceService.cs` — `DiscoverAsync`, `FindKnownConnectionsAsync`, parse `adb devices`, identity AndroidId/BootSerial/AdbSerial, package/version.
- `Services/DeviceOperationCoordinator.cs` — hàng đợi tuần tự theo serial.
- `Services/GameRuntimeMonitor.cs` — kiểm tra pidof, foreground activity, ANR, mất ADB.
- `Services/GameLaunchService.cs` — mở/khôi phục đúng game component trên serial duy nhất.
- `Services/GameEventBannerService.cs` — ngoại lệ đóng banner sự kiện.
- `Services/GameAccountConflictService.cs` — ngoại lệ bấm Khởi Động Lại khi popup tài khoản đăng nhập nơi khác.
- `Services/IGameStateReader.cs` — interface + `UnverifiedGameStateReader` + `OfflineGameStateReader`.
- `Resources/*.png` — 5 ảnh mẫu nhúng (banner + account conflict).

**Dependencies:** `GameConnection.Models`; `DailyQuest.Models` (cho `QuestState` trong `GameState` và `IGameStateReader`). Không phụ thuộc `DesktopUI`, `DeviceResearch`, `EmulatorControl`, `DailyQuest.Services`.

**Exports chính:**

| Kiểu | API |
|------|-----|
| `AdbCommandRunner(string adbPath)` | `Task<AdbCommandResult> RunAsync(IReadOnlyList<string> args, TimeSpan timeout, CancellationToken ct = default)`; record `AdbCommandResult(ExitCode, Output, Error)` |
| `AdbExecutableLocator` (static) | `const string DefaultBlueStacksAdbPath`; `string Resolve(string? baseDirectory = null)` — thứ tự: `AUTODOCK_ADB_PATH`, cạnh exe (`adb.exe`, `HD-Adb.exe`, `platform-tools\adb.exe`), registry BlueStacks, `C:\Program Files\BlueStacks_nxt` & x86, `%LOCALAPPDATA%\Android\Sdk`, `ANDROID_HOME`/`ANDROID_SDK_ROOT`, `PATH`; fallback mặc định |
| `AdbDeviceService(string adbPath)` | `const string GamePackage = "com.thegioinuoc.vn"`; record `AdbDevice(Key, IdentityKind, Serial, Aliases, State, GameVersion?, GameInstalled)`; `AdbDeviceConnection(Serial, State)`; `DiscoverAsync(ct)`, `FindKnownConnectionsAsync(knownSerials, ct)` |
| `DeviceOperationCoordinator` | `bool IsBusy(serial)`, `Task EnqueueAsync(serial, Func<Task>, ct)`, `Task<T> EnqueueAsync<T>(serial, Func<Task<T>>, ct)` |
| `GameRuntimeMonitor(string adbPath)` | `enum GameRuntimeState { Running, Launching, Stopped, NotInstalled, Disconnected, AdbUnresponsive, AmbiguousSerial, AnrRecorded, Unknown }`; record `GameRuntimeSnapshot(State, Serial?, ProcessId?, IsForeground, Message)`; `CheckAsync(serial, gameInstalled, ct)` |
| `GameLaunchService(string adbPath)` | record `GameLaunchResult(Succeeded, Message, Serial?)`; `OpenInstalledGameAsync(knownSerials, ct)`, `RecoverAfterAnrAsync(knownSerials, expectedProcessId, ct)` |
| `GameEventBannerService(string adbPath)` | `enum EventBannerStatus { NotFound, Closed, CouldNotConfirm, Failed }`; record `EventBannerResult(Status, Message)`; `TryCloseAsync(serial, ct)` |
| `GameAccountConflictService(string adbPath)` | `enum AccountConflictStatus { NotFound, RestartPressed, Failed }`; record `AccountConflictResult(Status, Message)`; `IsRestartDialogVisibleAsync(serial, ct)`, `TryPressRestartAsync(serial, ct)` |
| `IGameStateReader` | `ValueTask<GameReadResult> ReadAsync(ct = default)`; `enum ReadStatus { Unsupported, Unavailable, Invalid, Read }`; record `GameReadResult(Status, State?, Reason?)` |
| `UnverifiedGameStateReader` | Luôn trả `Unsupported`. Reader mặc định khi chưa có connector |
| `OfflineGameStateReader(string json)` | Parse fixture JSON offline: nhận `kind="manual_daily_observation"` (schema 1, `sourceIsLive=false`, đủ 18 dòng `localRef`/`label`) hoặc `GameState` có `source="mock"`; từ chối nguồn live/không hợp lệ |
| `GameSession(ServerId, CharacterId, SessionId, Generation)` | `IsIdentified` |
| `ActivityTrack(Score?, Thresholds, Checked, ClaimConfirmed? = null)` | `ReachedLastThreshold` (chỉ từ score+thresholds, không suy từ checked) |
| `GameState` | `Source`, `ObservedAt`, `ServerTime?`, `Session?`, `PeriodKey?`, `Sequence?`, `GameVersion?`, `Activity?`, `[JsonRequired] Quests` |

**Usage Example:**
```csharp
var adbPath = AdbExecutableLocator.Resolve();
var devices = new AdbDeviceService(adbPath);
var found = await devices.DiscoverAsync();

var coordinator = new DeviceOperationCoordinator();
var runtime = await coordinator.EnqueueAsync(
    found[0].Serial,
    () => new GameRuntimeMonitor(adbPath).CheckAsync(found[0].Serial, found[0].GameInstalled));

var reader = new UnverifiedGameStateReader();
GameReadResult read = await reader.ReadAsync(); // ReadStatus.Unsupported
```

**Lưu ý:** `GameEventBannerService` và `GameAccountConflictService` chỉ dò trên màn hình dọc 9:16, dùng mẫu nhúng + tọa độ tham chiếu 1080×1920 scale theo màn hình thật; không khớp mẫu thì dừng, không chạm.

---

## 4. DailyQuest (`AutoDock.DailyQuest.*`)

**Purpose:** Catalog tên quest quan sát thủ công, ánh xạ `taskId`/`JumpModuleId` từ client 1.2.4, contract tên protocol, model `QuestState`, state machine đọc snapshot, queue một consumer, presence tracker, và panel checkbox cấu hình theo profile.

**Location:** `src/AutoDock/DailyQuest/`

**Key Files:**
- `Models/DailyQuestCatalog.cs` — 18 `DailyQuestOption(Id, Title)`.
- `Models/DailyQuestFlowCatalog.cs` — `DailyQuestJumpModule`, `DailyQuestFlow`, map 18 quest (1 unresolved: `shelter-merge-stamina` không có taskId/module).
- `Models/DailyQuestProtocolContract.cs` — tên request/response/event + field live đã quan sát.
- `Models/QuestState.cs` — `QuestCategory`, `QuestStatus`, `ClaimState`, `ActionCost`, `QuestProgress`, `QuestTimeWindow`, `QuestAction`, `QuestReward`, `QuestState`.
- `Services/QuestStateMachine.cs` — reducer thuần, phân loại snapshot/quest.
- `Services/DailyQuestExecutionQueue.cs` — tạo queue một consumer.
- `Services/DailyQuestPresenceTracker.cs` — phát hiện task biến mất sau khi đã thấy.
- `DesktopUI/DailyQuestConfigurationPanel.cs` — builder WinForms control.

**Dependencies:**
- `DailyQuest.Models`: không phụ thuộc module khác.
- `DailyQuest.Services.QuestStateMachine`: `DailyQuest.Models`, `GameConnection.Models`, `GameConnection.Services`.
- `DailyQuest.Services.DailyQuestExecutionQueue` / `DailyQuestPresenceTracker`: chỉ `DailyQuest.Models`.
- `DailyQuest.DesktopUI.DailyQuestConfigurationPanel`: `DailyQuest.Models`, `DailyQuest.Services`, `DeviceResearch.Models`, WinForms.

**Exports:**

| Kiểu | API |
|------|-----|
| `DailyQuestCatalog` | `IReadOnlyList<DailyQuestOption> All` (18 mục, id ổn định như `login`, `arena-battle`…) |
| `DailyQuestFlowCatalog` | `const string ClientVersion = "1.2.4"`; `DailyTaskPanelModule`, `DailyTaskPanelTabIndex = 1`; `IReadOnlyList<DailyQuestFlow> All`; `FindByQuestId(id)`, `FindByGameTaskId(taskId)` |
| `DailyQuestProtocolContract` | `InitialStateRequest = "DailyTaskInfoRequest"`, `InitialStateResponse`, `RewardRequest = "DrawDailyTaskRewardRequest"`, `TaskUpdatedEvent = "SCDailyTaskUpdate"`, `DailyResetEvent`, `WeeklyResetEvent`; `TaskFields`, `SnapshotFields` |
| `QuestStateMachine` | `QuestStateMachine()`, `QuestStateMachine(GameSession session, string periodKey)`, `Stop()`, `QuestReport Apply(GameReadResult input, DateTimeOffset now)`; enums `SnapshotStatus`, `QuestPhase`; records `QuestAssessment`, `QuestReport` (`DailyCount`, `DailyCompleted`, `AllDailyCompleted`, `DailyThresholdReached`) |
| `DailyQuestExecutionQueue` | `enum DailyQuestExecutionOrder { Sequential, Random }`; `int Count`; `bool TryDequeue(out DailyQuestFlow?)`; `static Create(masterEnabled, enabledQuestIds, completedQuestIds, order)` — master off → queue rỗng; chỉ lấy flow có `GameTaskId` + `JumpModule`; Random xáo trộn Fisher–Yates |
| `DailyQuestPresenceTracker` | `enum DailyQuestPresenceStatus { Unknown, Present, Done, Ignored }`; `Observe(flow, periodKey, taskIds, isAuthoritative, isEnabled)` |
| `DailyQuestConfigurationPanel` (static) | `Create(DeviceResearchRecord profile, Action save, ToolTip toolTip, Color background, Color foreground) : Control` |

**Hành vi state machine:**
- Validate toàn bộ batch trước khi ghi lịch sử (atomic): thiếu/trùng `QuestId`+`OccurrenceId`, tiến độ lùi, status/category/reward đảo ngược → `NeedsSync`/`Invalid`.
- `ManualObservation` chỉ đánh giá offline (`SnapshotStatus.Offline`), cần `LocalRef` riêng, không tham gia sequence.
- `Mock` yêu cầu đúng `Session`, `PeriodKey`, `Sequence` không lùi, `ServerTime` không lùi, `ObservedAt` trong khoảng `<= now` và không quá 60 giây, `GameVersion` không đổi.
- Phân loại `QuestPhase`: `Unclassified`, `Expired`, `AwaitingEvidence`, `NeedsReview`, `InProgress`, `CompletedRewardUnknown`, `RewardAvailable`, `RewardConfirmed`, `CompletedUnclaimed`. `Claimable` chỉ để hiển thị, không xác nhận đã nhận.

**Usage Example:**
```csharp
// Nạp cấu hình quest đã tick và tạo queue (chưa có consumer thật)
var queue = DailyQuestExecutionQueue.Create(
    masterEnabled: row.Selected,
    enabledQuestIds: row.Profile.EnabledDailyQuestIds,
    completedQuestIds: null,
    order: Enum.TryParse<DailyQuestExecutionOrder>(row.Profile.DailyQuestExecutionOrder, out var parsed)
        ? parsed : DailyQuestExecutionOrder.Random);

// Áp snapshot đã đọc vào state machine
var report = new QuestStateMachine(session, periodKey).Apply(readResult, DateTimeOffset.UtcNow);
```

**Trạng thái:** `QuestStateMachine`, queue, presence tracker, `DailyQuestProtocolContract`, `DailyQuestFlowCatalog` hiện chỉ được test; `MainForm` chỉ dùng `DailyQuestCatalog` + `DailyQuestConfigurationPanel` để lưu cấu hình.

---

## 5. DesktopUI (`AutoDock.DesktopUI`, internal)

**Purpose:** Toàn bộ giao diện WinForms tự vẽ: form chính, partial điều phối luồng, control tùy biến, theme tối, khay hệ thống.

**Location:** `src/AutoDock/DesktopUI/`

**Key Files (partial `MainForm`):**
- `Program.cs` — `Main()` chạy `MainForm`.
- `MainForm.cs` — state, khởi tạo control/service, timer 5 giây, log khởi động.
- `MainForm.Layout.cs` — dựng title bar, danh sách giả lập, work area, tab.
- `MainForm.DeviceListView.cs` — tạo 4 activity mặc định, chọn dòng active, xử lý click checkbox/menu/xóa.
- `MainForm.DeviceListActions.cs` — xóa row, lưu danh sách, nạp dữ liệu, bật/tắt công tắc tổng, menu row, start/stop/restart emulator, move.
- `MainForm.DeviceRuntime.cs` — quét ADB, đồng bộ row, runtime check, recovery stopped/ANR/foreground, banner, account conflict.
- `MainForm.ActivityPanel.cs` — toggle activity, panel cấu hình profile và panel quest.
- `MainForm.ActivityLog.cs` — `AddLog`, `RenderActiveLogs`, `UpdateCount`.
- `MainForm.BackgroundMode.cs` — khay hệ thống, ẩn/khôi phục/thoát, `FormClosing`.
- `MainForm.WindowChrome.cs` — kéo cửa sổ, maximize, resize border WndProc, helper vẽ.
- `Models/DeviceRow.cs` — view-model một profile + trạng thái runtime.
- `Models/ActivityItem.cs`, `Models/GameRecoveryState.cs` (lớp sau hiện không dùng).
- `Controls/` — `DeviceListView`, `ActivityListView`, `ActivityConfigurationPanel` (code trùng không gọi), `ActivityLogView`, `TitleBarControl`, `TabButtonControl`, `TrayIconHost`, `DarkMenu`, `DoubleBufferedPanel`, `MouseWheelFilter`.
- `Theme/DarkPalette.cs` — 12 màu dùng chung.

**Dependencies:** `DeviceResearch.{Models,Services,Persistence}`, `EmulatorControl.{Models,Services}`, `GameConnection.Services`, `DailyQuest.{DesktopUI,Models,Services}`.

**Exports:** tất cả `internal`; điểm vào duy nhất `Program.Main`. `MainForm` giữ:
- `internal readonly DeviceListView deviceListPanel`, `ActivityListView leftListPanel`, `ActivityConfigurationPanel configurationPanel`, `ActivityLogView activityLogView`.
- `internal const int WmMouseWheel`.

**Usage Example (luồng UI điển hình):**
```csharp
// Người dùng tick công tắc tổng của một dòng
// MainForm.DeviceListView.OnDeviceRowClicked
row.Selected = !row.Selected;              // -> Profile.AutoRequested
await HandleAutoRequestChangedAsync(row);  // ONLINE: runtime check; OFFLINE: mở emulator
```

**Panel cấu hình profile:** `RebuildConfigurationPanel()` vẽ:
- checkbox "Đóng banner sự kiện khi vào game" → `Profile.CloseEventBanner`
- checkbox "Khởi động lại khi tài khoản đăng nhập nơi khác" → `Profile.RestartAfterOtherDeviceLogin`
- NumericUpDown 1–120 phút → `Profile.OtherDeviceLoginRestartDelayMinutes`
- mọi thay đổi gọi `MarkListDirty()` + `SaveDeviceList()`.

**Log:** `MainForm.AddLog(message, DeviceRow? target)` → `ActivityLogView.Append`; log chung lưu `globalLogs`, log riêng lưu `row.Logs`.

---

## 6. Tests (`AutoDock.Tests`)

**Purpose:** Kiểm chứng logic thuần không cần WinForms/ADB thật.

**Location:** `tests/AutoDock.Tests/`

**Key Files:**
- `Program.cs` — runner phản chiếu qua method có `[TestCase("id")]`; hỗ trợ `--filter <text>`; in `PASS/FAIL` và `SUMMARY passed= failed= total=`.
- `TestData.cs` — helper JSON mutate (`Fixtures.Mutate*`) + builder envelope/quest (`Mock.*`).
- `DeviceOperationCoordinatorTests.cs` — `C01–C05`: thứ tự cùng serial, song song khác serial, lỗi không chặn, hủy operation chờ, chuẩn hóa serial.
- `GameStateReaderTests.cs` — `R01–R14`: `UnverifiedGameStateReader`, `OfflineGameStateReader` (fixture mock/manual, guard, enum snake_case, activity thresholds…).
- `QuestStateMachineTests.cs` — `S01–S53`: trạng thái snapshot, sequence/freshness, reward transitions, score threshold, session/period/generation, atomic batch, occurrence, manual report; test `S03` kiểm tra bề mặt public của `QuestStateMachine` chỉ đọc và không gọi method cấm/không được phép (ngoại lệ `BlueStacksInstanceService.Start`).
- `Fixtures/MockGameState.json`, `Fixtures/NhiemVuNgay-2026-12-24.json`, `Fixtures/OpenCode-Envelope.json`.

**Dependencies:** `AutoDock.csproj` (project reference); không có framework test ngoài.

**Chạy:**
```powershell
.\build.cmd test
# hoặc
dotnet run --project tests\AutoDock.Tests\AutoDock.Tests.csproj -c Release --no-build -- --filter S50
```
