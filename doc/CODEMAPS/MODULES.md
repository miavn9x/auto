# AutoDock — Module Map

**Đối chiếu source:** 2026-12-29. Namespace module khớp thư mục: `AutoDock.<Module>`. Chỉ liệt kê trách nhiệm đang thấy trong source/callsite.

## `DesktopUI`

WinForms tự vẽ và điểm ghép các service. `Program.cs` chạy `MainForm`; state/khởi tạo ở `MainForm.cs`, còn layout, danh sách, activity, log, runtime và tray được chia thành partial. UI gọi service; ADB/game operations được đưa qua `DeviceOperationCoordinator` theo serial hoặc stable device key.

| File | Vai trò hiện hành |
|---|---|
| `MainForm.DeviceRuntime.cs` | Discovery 15 giây, sync row, auto-connect BlueStacks, gate runtime 90 giây/ANR 5 phút, dispatcher và recovery |
| `MainForm.ActivityPanel.cs` | Toggle activity, cấu hình con quest, login task 1001 và cancellation/log gate |
| `MainForm.DeviceListActions.cs` | Lưu/xóa/sắp xếp device, master toggle, start/stop/restart menu |
| `MainForm.BackgroundMode.cs` | Thu nhỏ xuống tray; X thoát hẳn |
| `Controls/` | Custom controls cho danh sách, activity, log, title bar và menu |
| `Models/DeviceRow.cs` | View model nối `DeviceResearchRecord` với trạng thái UI/runtime |

`Controls/ActivityConfigurationPanel.cs` và `Models/GameRecoveryState.cs` vẫn còn trong cây nhưng không phải implementation được MainForm dùng hiện thời.

## `DeviceResearch`

Quản lý hồ sơ và ghép observation từ ADB; giữ record offline và thứ tự, không tự xóa thiết bị đã lưu.

- `DeviceResearchStore`: `%LOCALAPPDATA%\AutoDock\device-research.json`, schema 2; đọc schema 1 và legacy `emulators.json`; ghi temp, flush và replace.
- Schema 1 khi migrate sẽ clear `ExcludedKeys` và bỏ record rác `adb`/`SERVER`. Schema 2 giữ `ExcludedKeys` và `Save()` serialize chúng xuống file. Đây là hành vi hiện tại của code.
- `DeviceResearchService`: apply discovery, remove/move/save và match identity/provider/serial aliases.

## `EmulatorControl`

- `EmulatorProviderClassifier`: xác định LDPlayer/BlueStacks/Unknown dựa trên mapping instance.
- `BlueStacksInstanceService`: đọc registry + `bluestacks.conf`, ánh xạ serial/port sang instance, start/stop/restart đúng instance khi mapping đủ duy nhất. Discovery tự nối các instance đang chạy chưa xuất hiện trong ADB: tối đa hai kết nối đồng thời, timeout 4 giây, cooldown 60 giây khi lỗi.
- `LdPlayerInstanceService`: resolve và điều khiển LDPlayer bằng `ldconsole`/`dnconsole`, rồi xác nhận lifecycle qua ADB.
- `EmulatorStartupQueue`: có source/test nhưng không có production callsite hiện hành. UI dùng `DeviceOperationCoordinator` cho các operation theo thiết bị.

## `GameConnection`

- `AdbExecutableLocator` chọn một ADB chính; không xoay nhiều vendor ADB trên cùng server.
- `AdbDeviceService` parse `adb devices`, chuẩn hóa alias endpoint, lấy identity/package metadata. Probe có cache khoảng 30 phút (jitter), tối đa 2 chạy song song và có stale-cache fallback khi probe lỗi.
- `DeviceOperationCoordinator` tuần tự operation cùng serial/device key; key khác có thể chạy song song.
- `GameRuntimeMonitor`, `GameLaunchService`: quan sát runtime và recovery/launch trong call path UI khi master ON.
- `GameEventBannerService`, `GameAccountConflictService`: hai tính năng UI/runtime riêng theo cấu hình; không phải quest reader.
- `CocosTaskPanelOpener` + `Resources/CocosGameThreadInvoke.java`: native C# + JDI helper cho một task 1001 login claim. UI chỉ gọi khi master, activity ngày và child `login` đều ON; cancellation được truyền vào helper. Đã claimed/chưa đủ tiến độ thì skip; state index 1 chưa claimed thì gọi handler một lần; tối đa 30 giây chờ client marker. Không có server readback độc lập.
- `IGameStateReader`: default reader `Unsupported`; `OfflineGameStateReader` đọc fixture/offline JSON. Không có reader game live.

Các ngoại lệ runtime/quest chỉ trong package `com.thegioinuoc.vn`, task 1001 trên LDPlayer và BlueStacks theo yêu cầu ngày 2026-12-29. Không mở rộng sang quest/package khác.

## `DailyQuest`

- Models: catalog 18 lựa chọn, flow catalog, protocol contract/messages và state.
- `DailyQuestConfigurationPanel`: tạo UI checkbox cấu hình theo profile.
- Services: `QuestStateMachine`, `DailyQuestExecutionQueue`, `DailyQuestPresenceTracker`, `LoginQuestPlanner`, `HeroRecruitmentPlanner`, `DailyTaskProtocolCodec`.
- Các service/model này xử lý input/fixture/offline hoặc lập kế hoạch; chưa nối thành live reader hay executor tổng quát. Runtime login task 1001 đi qua `CocosTaskPanelOpener`, không qua queue/planner/protocol codec.

## Dependencies và dữ liệu

`DesktopUI` ghép `DeviceResearch`, `EmulatorControl`, `GameConnection` và `DailyQuest`. `DeviceResearch` lưu thiết bị; `GameConnection` cung cấp transport/runtime; `DailyQuest` giữ model/config/planning. Không đưa game execution logic vào UI event handler ngoài việc điều phối service đã có. Persistent store là JSON; chưa có SQLite claim journal hay server receipt adapter.

## Tests

`tests/AutoDock.Tests` là console runner riêng, không dùng test framework ngoài. Các nhóm file hiện có:

- `EmulatorDiscoveryTests`, `BlueStacksInstanceServiceTests`: parsing, provider, endpoint, multi-instance/config behavior.
- `CocosTaskPanelOpenerTests`: script/marker parsing, skip/gate và kết quả claim.
- `DeviceOperationCoordinatorTests`: serialization theo key và lỗi/hủy queue.
- `GameStateReaderTests`, `QuestStateMachineTests`: contract/offline reader và state reduction.
- `DailyTaskProtocolCodecTests`, planner tests, `EmulatorStartupQueueTests`: codec/logic thuần và queue chưa được nối vào production call path.

Lệnh build/test được mô tả trong `doc/AutoDock-HienTai/AI-Memory.md`; chỉ chạy test khi người dùng yêu cầu hoặc thay đổi cần kiểm chứng.
