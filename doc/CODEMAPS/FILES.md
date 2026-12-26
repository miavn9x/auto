# AutoDock — File Map

**Last Updated:** 2026-12-26
**Phạm vi:** 49 file `.cs` trong `src/AutoDock` (~4.967 dòng), 5 file `.cs` test (1.860 dòng), fixture, file dự án và tài liệu. Không liệt kê `bin/`, `obj/`, `dist/`, `.vs/`, `.git/`.

## 1. Cây thư mục

```text
auto/
├─ AGENTS.md                       quy ước chung cho mọi agent
├─ CLAUDE.md                       bản trỏ tới AGENTS.md cho Claude Code
├─ AutoDock.slnx                   solution chứa AutoDock.csproj + AutoDock.Tests.csproj
├─ build.cmd                       build / test / portable
├─ bin/                            mọi output build cuối (dev, tests, portable)
│  ├─ AutoDock.exe                 bản dev
│  ├─ build-test/                  vùng build riêng để AI kiểm tra
│  ├─ tests/                       test runner
│  └─ portable/AutoDock.exe        bản portable một file
├─ doc/                            tài liệu sản phẩm, bàn giao, flow map
│  ├─ README.md
│  ├─ Agent-Handoff.md
│  ├─ CODEMAPS/                    codemap hiện hành
│  │  ├─ INDEX.md
│  │  ├─ ARCHITECTURE.md
│  │  ├─ MODULES.md
│  │  └─ FILES.md
│  └─ AutoDock-HienTai/
│     ├─ README.md
│     ├─ 01-YeuCau.md
│     ├─ 02-KienTruc.md
│     ├─ 03-KeHoach.md
│     ├─ 04-KhaoSat-Thong-Bao-Su-Kien.md
│     ├─ 05-KiemThu-Portable-2May.md
│     ├─ 06-GiamDungLuong-ChongDichNguoc.md
│     └─ NhiemVuNgay-FlowMap.md
├─ src/
│  └─ AutoDock/
│     ├─ AutoDock.csproj
│     ├─ AGENTS.md
│     ├─ DesktopUI/
│     │  ├─ Program.cs
│     │  ├─ MainForm.cs
│     │  ├─ MainForm.Layout.cs
│     │  ├─ MainForm.DeviceListView.cs
│     │  ├─ MainForm.DeviceListActions.cs
│     │  ├─ MainForm.DeviceRuntime.cs
│     │  ├─ MainForm.ActivityPanel.cs
│     │  ├─ MainForm.ActivityLog.cs
│     │  ├─ MainForm.BackgroundMode.cs
│     │  ├─ MainForm.WindowChrome.cs
│     │  ├─ Controls/
│     │  │  ├─ ActivityConfigurationPanel.cs
│     │  │  ├─ ActivityListView.cs
│     │  │  ├─ ActivityLogView.cs
│     │  │  ├─ DarkMenu.cs
│     │  │  ├─ DeviceListView.cs
│     │  │  ├─ DoubleBufferedPanel.cs
│     │  │  ├─ MouseWheelFilter.cs
│     │  │  ├─ TabButtonControl.cs
│     │  │  ├─ TitleBarControl.cs
│     │  │  └─ TrayIconHost.cs
│     │  ├─ Models/
│     │  │  ├─ ActivityItem.cs
│     │  │  ├─ DeviceRow.cs
│     │  │  └─ GameRecoveryState.cs
│     │  └─ Theme/DarkPalette.cs
│     ├─ DeviceResearch/
│     │  ├─ Models/{DeviceResearchDocument,DeviceResearchRecord}.cs
│     │  ├─ Services/{DeviceResearchObservation,DeviceResearchService}.cs
│     │  └─ Persistence/DeviceResearchStore.cs
│     ├─ EmulatorControl/
│     │  ├─ Models/EmulatorCommandResult.cs
│     │  └─ Services/BlueStacksInstanceService.cs
│     ├─ GameConnection/
│     │  ├─ Models/GameState.cs
│     │  ├─ Services/{AdbCommandRunner,AdbDeviceService,AdbExecutableLocator,
│     │  │            DeviceOperationCoordinator,GameAccountConflictService,
│     │  │            GameEventBannerService,GameLaunchService,GameRuntimeMonitor,
│     │  │            IGameStateReader}.cs
│     │  └─ Resources/{AccountConflictMessage,AccountConflictRestartButton,
│     │                 EventBannerCta,EventBannerNoShowLabel,EventPageBackButton}.png
│     └─ DailyQuest/
│        ├─ Models/{DailyQuestCatalog,DailyQuestFlowCatalog,
│        │           DailyQuestProtocolContract,QuestState}.cs
│        ├─ Services/{QuestStateMachine,DailyQuestExecutionQueue,
│        │            DailyQuestPresenceTracker}.cs
│        └─ DesktopUI/DailyQuestConfigurationPanel.cs
└─ tests/
   └─ AutoDock.Tests/
      ├─ AutoDock.Tests.csproj
      ├─ Program.cs
      ├─ TestData.cs
      ├─ DeviceOperationCoordinatorTests.cs
      ├─ GameStateReaderTests.cs
      ├─ QuestStateMachineTests.cs
      └─ Fixtures/{MockGameState,NhiemVuNgay-2026-12-24,OpenCode-Envelope}.json
```

Không có thư mục `archive/` trong repo hiện tại (dù `src/AutoDock/AGENTS.md` nhắc `archive/AutoDock-1.1/`). Không có `MainForm.SharedControls.cs`.

## 2. `src/AutoDock` — root project

| File | Dòng | Mục đích |
|------|------|----------|
| `src/AutoDock/AutoDock.csproj` | 19 | Project WinForms duy nhất: `net10.0-windows`, `OutputType=WinExe`, `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, output `..\..\bin\`, loại `archive/**/*.cs`, nhúng `GameConnection\Resources\*.png` |
| `src/AutoDock/AGENTS.md` | 168 | Bản đồ kỹ thuật chi tiết của mã nguồn, quy tắc dữ liệu/UI/quy trình thêm chức năng |

## 3. `DesktopUI` — 32 file `.cs`

### 3.1 Entry & MainForm partials

| File | Dòng | Mục đích |
|------|------|----------|
| `DesktopUI/Program.cs` | 11 | `Main()` STA thread: `ApplicationConfiguration.Initialize()`, `Application.Run(new MainForm())` |
| `DesktopUI/MainForm.cs` | 137 | State trung tâm (rows, keys, recovery states, log, timer), khởi tạo control/service, dựng root layout, chạy `RefreshDevicesAsync` lần đầu, log khởi động, đăng ký `MouseWheelFilter` |
| `DesktopUI/MainForm.Layout.cs` | 185 | `BuildTitleBar`, `BuildDeviceSection`, `BuildWorkArea`, `SwitchLeftTab`; tạo tab ACTIVITIES/CẤU HÌNH |
| `DesktopUI/MainForm.DeviceListView.cs` | 70 | `CreateDefaultActivities` (4 mục), `GetActiveDevice`, `ActiveActivities`, `UpdateActiveDeviceBadge`, `SelectActiveDevice`, `OnDeviceRowClicked`, `OnDeviceMenuRequested`, `OnDeviceDeleteRequested` |
| `DesktopUI/MainForm.DeviceListActions.cs` | 214 | `RemoveDeviceRow`, `SaveDeviceList`, `LoadSavedEmulators`, `MarkListDirty`, `UpdateSaveButton`, `HandleAutoRequestChangedAsync`, `OpenDeviceMenu`, `StartEmulatorAsync`, `StopEmulatorAsync`, `RestartEmulatorAsync`, `MoveDevice` |
| `DesktopUI/MainForm.DeviceRuntime.cs` | 540 | `EnsureRequestedEmulatorStartedAsync`, `ReportAutoUnsupported`, `QueueRuntimeCheckAsync`, `CheckGameRuntimeAsync`, `HandleEventBannerAsync`, `ObserveAccountConflictAsync`, `RunAccountConflictRestartAsync`, `CancelAccountConflictRestart`, `BringGameToForegroundAsync`, `RecoverStoppedGameAsync`, `RecoverAnrGameAsync`, `GetGameRecoveryState`, `SetRuntimeStatus`, `SyncDeviceRows`, `RefreshDevicesAsync`; lớp lồng `GameRecoveryState` |
| `DesktopUI/MainForm.ActivityPanel.cs` | 228 | `OnActivityToggled`, `OnActivitySettingsClicked`, `RebuildConfigurationPanel`, `RebuildSelectedActivityConfigurationPanel` |
| `DesktopUI/MainForm.ActivityLog.cs` | 12 | `AddLog`, `RenderActiveLogs`, `UpdateCount` |
| `DesktopUI/MainForm.BackgroundMode.cs` | 49 | `InitializeBackgroundMode`, `HideToBackground`, `RestoreFromBackground`, `ExitFromBackground`, `OnMainFormClosing` |
| `DesktopUI/MainForm.WindowChrome.cs` | 79 | `DrawCheckbox`, `DrawEmulatorIcon`, `DragWindow`, `ToggleMaximize`, `WndProc` (resize border 6px) |

### 3.2 Controls

| File | Dòng | Mục đích |
|------|------|----------|
| `DesktopUI/Controls/ActivityConfigurationPanel.cs` | 231 | Panel cấu hình có property `DeviceProvider`, `SettingsTitleProvider`, `SaveRequested`, `AccountConflictCancelled`, `LogRequested`, `MarkDirty`, `ToolTip`, method `Rebuild()`. **Lưu ý: hiện không được gọi; logic tương đương nằm trong `MainForm.ActivityPanel.cs`** |
| `DesktopUI/Controls/ActivityListView.cs` | 178 | Panel vẽ danh sách activity, checkbox + gear; event `ActivityToggled`, `ActivitySettingsClicked`; `ClearHover` |
| `DesktopUI/Controls/ActivityLogView.cs` | 54 | `RichTextBox` read-only; `Append(message, target, activeDeviceKey)`, `Render(active)`, `GlobalLogs` |
| `DesktopUI/Controls/DarkMenu.cs` | 35 | `DarkMenuRenderer` + `DarkMenuColorTable` cho context menu tối |
| `DesktopUI/Controls/DeviceListView.cs` | 255 | Panel vẽ danh sách giả lập (dòng 28px): checkbox, icon, tên, trạng thái, serial, trạng thái game, nút xóa/menu; event `RowClicked`, `MenuRequested`, `DeleteRequested`, `HoverCleared`; `ClearHover`; ánh xạ `GameRuntimeState` → nhãn |
| `DesktopUI/Controls/DoubleBufferedPanel.cs` | 48 | Panel double-buffer cuộn mượt; `ScrollByDelta`, `ComputeNextScrollY` |
| `DesktopUI/Controls/MouseWheelFilter.cs` | 38 | `IMessageFilter` định tuyến bánh xe chuột tới `deviceListPanel`, `leftListPanel`, `configurationPanel` |
| `DesktopUI/Controls/TabButtonControl.cs` | 50 | Nút tab tự vẽ, `IsActive` |
| `DesktopUI/Controls/TitleBarControl.cs` | 145 | Thanh tiêu đề: tiêu đề, badge ADB, đếm thiết bị, nút refresh/lưu/min/max/close; event `RefreshRequested`, `SaveRequested`, `MinimizeRequested`, `CloseRequested`; `SetAdbBadge`, `SetDeviceCount`, `SetSaveDirty` |
| `DesktopUI/Controls/TrayIconHost.cs` | 54 | `NotifyIcon` + menu "Mở AutoDock"/"Thoát hẳn AutoDock"; event `RestoreRequested`, `ExitRequested`; `ShowHiddenHint`, `Dispose` |

### 3.3 Models & Theme

| File | Dòng | Mục đích |
|------|------|----------|
| `DesktopUI/Models/ActivityItem.cs` | 9 | `ActivityItem(title, statusBadge, note)` + `Enabled` |
| `DesktopUI/Models/DeviceRow.cs` | 29 | View-model một `DeviceResearchRecord`: `Profile`, `Selected` (map `Profile.AutoRequested`), `Key`, `Name`, `Serials`, `State`, `Game`, `CurrentSerial`, `CurrentSerialAmbiguous`, `GameInstalled`, `RuntimeStatus`, trạng thái banner/account-conflict, `Activities`, `Logs` |
| `DesktopUI/Models/GameRecoveryState.cs` | 16 | Lớp recovery state cấp namespace. **Lưu ý: hiện không được dùng; bản đang chạy là lớp lồng trong `MainForm.DeviceRuntime.cs`** |
| `DesktopUI/Theme/DarkPalette.cs` | 18 | 12 màu tĩnh dùng chung (WindowBg, TitleBarBg, PanelBg, RowHoverBg, RowSelectedBg, PillBg, BorderColor, CheckboxBorder, TextPrimary, TextMuted, AccentRed, OnlineBlue) |

## 4. `DeviceResearch` — 5 file `.cs`

| File | Dòng | Mục đích |
|------|------|----------|
| `DeviceResearch/Models/DeviceResearchDocument.cs` | 8 | Document JSON: `SchemaVersion = 1`, `Devices`, `ExcludedKeys` |
| `DeviceResearch/Models/DeviceResearchRecord.cs` | 28 | Record giả lập: identity, serials, trạng thái, cấu hình activity/quest/banner/account-conflict, auto, order, timestamps, `[JsonIgnore] IsPresent` |
| `DeviceResearch/Services/DeviceResearchObservation.cs` | 11 | Record snapshot discovery (`Key, IdentityKind, IdentityValue, DisplayName, Serials, State, Game, BlueStacksInstanceName`) |
| `DeviceResearch/Services/DeviceResearchService.cs` | 98 | Load/Devices/WasExcluded, `ApplySuccessfulDiscovery`, `Remove`, `Move`, `Save`; khớp identity/serial, giữ record offline |
| `DeviceResearch/Persistence/DeviceResearchStore.cs` | 94 | `Load` (parse schema 1 + migrate `emulators.json`), `Save` (temp file + flush + replace); đường dẫn `%LOCALAPPDATA%\AutoDock\` |

## 5. `EmulatorControl` — 2 file `.cs`

| File | Dòng | Mục đích |
|------|------|----------|
| `EmulatorControl/Models/EmulatorCommandResult.cs` | 8 | Record kết quả + helper `Unsupported`/`Failed`/`Success` |
| `EmulatorControl/Services/BlueStacksInstanceService.cs` | 392 | Đọc registry + `bluestacks.conf`, map serial→instance, `Start`, `StopAsync` (kill đúng `HD-Player.exe` qua command line P/Invoke, chờ ADB 25s), `RestartAsync` |

## 6. `GameConnection` — 10 file `.cs` + 5 PNG

| File | Dòng | Mục đích |
|------|------|----------|
| `GameConnection/Models/GameState.cs` | 45 | `GameSession`, `GameSource`, `ActivityTrack`, `ActivityState`, `GameState` (snapshot chuẩn hóa) |
| `GameConnection/Services/AdbCommandRunner.cs` | 53 | Chạy 1 lệnh ADB, timeout, kill process tree khi timeout/hủy |
| `GameConnection/Services/AdbDeviceService.cs` | 93 | `DiscoverAsync`, `FindKnownConnectionsAsync`, parse `adb devices`, lấy Android ID/boot serial/package version, gộp alias, `GamePackage = "com.thegioinuoc.vn"` |
| `GameConnection/Services/AdbExecutableLocator.cs` | 98 | Resolve đường dẫn ADB theo chuỗi ưu tiên (env, cạnh exe, registry, BlueStacks, Android SDK, PATH) |
| `GameConnection/Services/DeviceOperationCoordinator.cs` | 100 | Serialize operation theo serial ADB, độc lập giữa các serial; `IsBusy`, `EnqueueAsync` |
| `GameConnection/Services/GameAccountConflictService.cs` | 148 | Ngoại lệ popup đăng nhập thiết bị khác: `IsRestartDialogVisibleAsync`, `TryPressRestartAsync`; dùng mẫu `AccountConflict*.png`, tap (540,1275) |
| `GameConnection/Services/GameEventBannerService.cs` | 196 | Ngoại lệ banner sự kiện: `TryCloseAsync`; dùng mẫu `EventBannerCta.png`, `EventBannerNoShowLabel.png`, `EventPageBackButton.png`; tap checkbox/CTA/back |
| `GameConnection/Services/GameLaunchService.cs` | 111 | `OpenInstalledGameAsync`, `RecoverAfterAnrAsync`; chỉ mở khi duy nhất 1 serial online + package tồn tại; xác nhận PID trước khi force-stop |
| `GameConnection/Services/GameRuntimeMonitor.cs` | 116 | `CheckAsync` → `GameRuntimeSnapshot`; pidof, foreground, lastanr, lỗi transport |
| `GameConnection/Services/IGameStateReader.cs` | 138 | `IGameStateReader`, `ReadStatus`, `GameReadResult`, `UnverifiedGameStateReader`, `OfflineGameStateReader` (parse fixture manual/mock) |
| `GameConnection/Resources/AccountConflictMessage.png` | — | Mẫu text popup "Tài khoản … thiết bị khác" |
| `GameConnection/Resources/AccountConflictRestartButton.png` | — | Mẫu nút "Khởi Động Lại" |
| `GameConnection/Resources/EventBannerCta.png` | — | Mẫu nút CTA banner sự kiện |
| `GameConnection/Resources/EventBannerNoShowLabel.png` | — | Mẫu nhãn "Không hiện hôm nay" |
| `GameConnection/Resources/EventPageBackButton.png` | — | Mẫu nút quay lại trang sự kiện |

## 7. `DailyQuest` — 8 file `.cs`

| File | Dòng | Mục đích |
|------|------|----------|
| `DailyQuest/Models/DailyQuestCatalog.cs` | 29 | `DailyQuestOption(Id, Title)` + danh sách 18 quest quan sát thủ công (2026-12-25) |
| `DailyQuest/Models/DailyQuestFlowCatalog.cs` | 78 | `DailyQuestJumpModule`, `DailyQuestFlow`, map 18 quest → `GameTaskId` + jump module (client 1.2.4); `FindByQuestId`, `FindByGameTaskId` |
| `DailyQuest/Models/DailyQuestProtocolContract.cs` | 18 | Tên request/response/event và field live của protocol nhiệm vụ |
| `DailyQuest/Models/QuestState.cs` | 45 | Enum + record trạng thái quest (`QuestProgress`, `QuestReward`, `QuestAction`, `QuestTimeWindow`, `QuestState`) |
| `DailyQuest/Services/QuestStateMachine.cs` | 155 | Read-only reducer snapshot → `QuestReport`; validate session/period/sequence/freshness/atomic batch; phân loại `QuestPhase` |
| `DailyQuest/Services/DailyQuestExecutionQueue.cs` | 63 | Tạo queue một consumer từ setting master/enabled/completed/order; `TryDequeue` |
| `DailyQuest/Services/DailyQuestPresenceTracker.cs` | 54 | Theo dõi task presence theo period; chỉ `Done` khi authoritative + flow cho phép |
| `DailyQuest/DesktopUI/DailyQuestConfigurationPanel.cs` | 103 | `Create(profile, save, toolTip, background, foreground)` → FlowLayoutPanel: combobox thứ tự + 18 checkbox quest |

## 8. Tests — `tests/AutoDock.Tests`

| File | Dòng | Mục đích |
|------|------|----------|
| `AutoDock.Tests.csproj` | 17 | Console exe `net10.0-windows`, tham chiếu `AutoDock.csproj`, copy `Fixtures\**\*.json` |
| `Program.cs` | 142 | Runner `[TestCase]` qua reflection, `--filter`, `Check` assertions (`True/Equal/Sequence/Null/NotNull/Throws/ThrowsAsync`), tổng kết PASS/FAIL |
| `TestData.cs` | 123 | `Fixtures` đọc/mutate JSON; `Mock` builder envelope/quest/reward |
| `DeviceOperationCoordinatorTests.cs` | 153 | `C01–C05` cho `DeviceOperationCoordinator` |
| `GameStateReaderTests.cs` | 555 | `R01–R14` cho `UnverifiedGameStateReader` + `OfflineGameStateReader` |
| `QuestStateMachineTests.cs` | 887 | `S01–S53` cho `QuestStateMachine` + kiểm tra bề mặt public/không gọi method cấm |
| `Fixtures/MockGameState.json` | 71 | Envelope mock hợp lệ (`source=mock`) |
| `Fixtures/NhiemVuNgay-2026-12-24.json` | 315 | Mẫu quan sát thủ công 18 nhiệm vụ ngày (offline) |
| `Fixtures/OpenCode-Envelope.json` | 37 | Envelope mẫu từ nghiên cứu OpenCode |

Chạy: `build.cmd test` hoặc `dotnet run --project tests\AutoDock.Tests\AutoDock.Tests.csproj -c Release --no-build -- --filter <id/tên>`.

## 9. File dự án & tài liệu ngoài `src`

| File | Mục đích |
|------|----------|
| `AGENTS.md` | Entry point chung cho mọi agent: quy ước giao tiếp, tài liệu bắt buộc đọc, quy tắc code/vận hành, build |
| `CLAUDE.md` | Bản trỏ tới `AGENTS.md` cho Claude Code |
| `AutoDock.slnx` | Solution XML gồm `src/AutoDock/AutoDock.csproj` và `tests/AutoDock.Tests/AutoDock.Tests.csproj` |
| `build.cmd` | `build.cmd` (build bản dùng thật), `build.cmd verify` (AI build riêng vào `bin/build-test`), `build.cmd verify test` (build + chạy test riêng), `build.cmd test` (test trong `bin/tests`), `build.cmd portable` (1 file `bin/portable/AutoDock.exe`); mọi output nằm dưới `bin/` |
| `doc/README.md` | Trỏ tới tài liệu chuẩn trong `doc/AutoDock-HienTai/` |
| `doc/Agent-Handoff.md` | Sổ bàn giao append-only giữa các agent |
| `doc/AutoDock-HienTai/README.md` | Mục tiêu sản phẩm, trạng thái thật, nguyên tắc bắt buộc |
| `doc/AutoDock-HienTai/01-YeuCau.md` | Yêu cầu và tiêu chí đạt |
| `doc/AutoDock-HienTai/02-KienTruc.md` | Kiến trúc và ranh giới tách lớp |
| `doc/AutoDock-HienTai/03-KeHoach.md` | Kế hoạch triển khai và kiểm chứng |
| `doc/AutoDock-HienTai/04-KhaoSat-Thong-Bao-Su-Kien.md` | Khảo sát thông báo sự kiện (banner) |
| `doc/AutoDock-HienTai/05-KiemThu-Portable-2May.md` | Kiểm thử portable trên 2 máy |
| `doc/AutoDock-HienTai/06-GiamDungLuong-ChongDichNguoc.md` | Giảm dung lượng portable, chống dịch ngược |
| `doc/AutoDock-HienTai/NhiemVuNgay-FlowMap.md` | Bản đồ luồng nhiệm vụ ngày từ client 1.2.4 |
| `doc/CODEMAPS/INDEX.md` | Mục lục codemap + trạng thái capability + điểm lệch |
| `doc/CODEMAPS/ARCHITECTURE.md` | Kiến trúc, luồng dữ liệu, đồng thời, giới hạn |
| `doc/CODEMAPS/MODULES.md` | API công khai từng module + ví dụ |
| `doc/CODEMAPS/FILES.md` | File map này |

## 10. File không nên chạm / không tồn tại

- `bin/`, `obj/`, `dist/`, `.vs/`, `.git/`: sản phẩm build/hệ thống.
- `archive/`: **không tồn tại** trong repo; `AutoDock.csproj` vẫn loại `..\..\archive\**\*.cs` (không ảnh hưởng).
- `src/AutoDock/DesktopUI/MainForm.SharedControls.cs`: không tồn tại dù được nhắc trong `src/AutoDock/AGENTS.md`.
- `src/Models/**`, `AutoDock.sln`, `error/**`: đã bị xóa trong working tree (theo `git status`), không dùng nữa.
