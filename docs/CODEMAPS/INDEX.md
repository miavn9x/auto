# AutoDock Codemap — Index

**Last Updated:** 2026-12-26
**Nguồn sự thật:** `src/AutoDock/**` (49 file `.cs`, ~4.967 dòng) và `tests/AutoDock.Tests/**` (19 file `.cs`/dữ liệu, 50 test case).

## Các codemap

| File | Nội dung |
|------|----------|
| [ARCHITECTURE.md](ARCHITECTURE.md) | Tổng quan hệ thống, ranh giới module, luồng dữ liệu, mô hình đồng thời, trạng thái capability thật |
| [MODULES.md](MODULES.md) | Từng module: mục đích, vị trí, file chính, phụ thuộc, API công khai, ví dụ dùng |
| [FILES.md](FILES.md) | Cây thư mục, bảng nhiệm vụ từng file, test/fixture, file dự án và tài liệu |

## Ảnh chụp nhanh

- **Ứng dụng:** WinForms .NET 10 (`net10.0-windows`), một project duy nhất `src/AutoDock/AutoDock.csproj`, output `bin/AutoDock.exe`.
- **Entry point:** `src/AutoDock/DesktopUI/Program.cs` → `MainForm` (`DesktopUI/MainForm*.cs`).
- **Namespace gốc:** `AutoDock`; mỗi module dùng `AutoDock.<Module>.<Lớp>`.
- **Không có NuGet package ngoài:** chỉ dùng BCL, WinForms, `Microsoft.Win32`, P/Invoke (`user32.dll`, `kernel32.dll`, `ntdll.dll`, `shell32.dll`).
- **Lưu trữ bền vững duy nhất:** JSON `device-research.json` (schema 1) tại `%LOCALAPPDATA%\AutoDock\`, ghi nguyên tử qua file tạm + flush + replace; có migrate từ `emulators.json`.
- **Kiểm thử:** console runner tự viết trong `tests/AutoDock.Tests/Program.cs`, test đánh dấu bằng `[TestCase("id")]`; tổng 50 test (`C01–C05`, `R01–R14`, `S01–S53`).
- **Build/test:** `build.cmd`, `build.cmd test`, `build.cmd portable` (xem `build.cmd`).

## Sơ đồ module

```text
+------------------------ DesktopUI (WinForms) ------------------------+
|  Program -> MainForm (partials)                                     |
|    +-- MainForm.Layout / DeviceListView / DeviceListActions         |
|    +-- MainForm.ActivityPanel / ActivityLog / BackgroundMode        |
|    +-- MainForm.DeviceRuntime / WindowChrome                        |
|    +-- Controls: DeviceListView, ActivityListView,                  |
|        ActivityConfigurationPanel, ActivityLogView,                 |
|        TitleBarControl, TabButtonControl, TrayIconHost,             |
|        DarkMenu, DoubleBufferedPanel, MouseWheelFilter              |
|    +-- Models: DeviceRow, ActivityItem, GameRecoveryState           |
+----+------------------+---------------------+-----------------------+
     |                  |                     |
     v                  v                     v
 DeviceResearch    EmulatorControl        GameConnection
 Models            Models                Models (GameState...)
 Services          Services              Services (ADB, runtime,
 Persistence       (BlueStacksInstance   launch, banner, account
                    Service)              conflict, coordinator,
                                          IGameStateReader)
     ^                                        ^
     |                                        |
     +---- DailyQuest.DesktopUI ---- DailyQuest.Services
                    |                      (QuestStateMachine,
                    v                       ExecutionQueue,
              DailyQuest.Models             PresenceTracker)
              (Catalog, FlowCatalog,
               ProtocolContract, QuestState)
```

> Chiều phụ thuộc thực tế trong code: `DesktopUI → {DeviceResearch, EmulatorControl, GameConnection.Services, DailyQuest}`; `DailyQuest.DesktopUI → {DailyQuest.Models, DailyQuest.Services, DeviceResearch.Models}`; `DailyQuest.Services.QuestStateMachine → {DailyQuest.Models, GameConnection.Models, GameConnection.Services}`; `GameConnection.*.{Models,Services} → {GameConnection.Models, DailyQuest.Models}`; `DeviceResearch → nội bộ`; `EmulatorControl → nội bộ`. Không có phụ thuộc vòng giữa module.

## Trạng thái capability (đối chiếu code)

| Tính năng | Trạng thái thật |
|-----------|-----------------|
| Lưu/khôi phục danh sách giả lập + thứ tự | Có (`DeviceResearchStore` ↔ `DeviceResearchService` ↔ `MainForm`) |
| Quét ADB, trạng thái online/offline, package/version | Có (`AdbDeviceService.DiscoverAsync`) |
| Bật/tắt/khởi động lại đúng instance BlueStacks | Có (`BlueStacksInstanceService`; cần instance resolve được từ serial) |
| Giám sát process game, foreground, ANR, mất ADB | Có (`GameRuntimeMonitor`) |
| Tự mở lại game khi tắt / phục hồi ANR / đưa game lên trước | Có, chỉ khi công tắc tổng bật và tối đa 3 lần (`GameLaunchService`, `MainForm.DeviceRuntime`) |
| Đóng banner sự kiện | Ngoại lệ hẹp, chỉ khi `Profile.CloseEventBanner` + tổng ON (`GameEventBannerService`) |
| Restart sau popup tài khoản đăng nhập thiết bị khác | Ngoại lệ hẹp, chỉ khi `Profile.RestartAfterOtherDeviceLogin` + tổng ON, chờ N phút (`GameAccountConflictService`) |
| Cấu hình 18 nhiệm vụ ngày + thứ tự chạy | Chỉ lưu cấu hình (`DailyQuestConfigurationPanel`, `DailyQuestCatalog`) |
| Đọc trạng thái quest từ game | **Chưa có connector**: `UnverifiedGameStateReader` trả `Unsupported` |
| Thực thi nhiệm vụ / nhận thưởng | **Chưa có executor**: `MainForm` chỉ ghi log "CHƯA CHẠY" |
| `QuestStateMachine`, `DailyQuestExecutionQueue`, `DailyQuestPresenceTracker` | Có code + test cho state machine; **chưa có callsite trong app** |
| `IGameStateReader` trong app | **Chưa được gọi** từ `MainForm`/worker nào |

## Điểm cần lưu ý / lệch tài liệu

- `src/AutoDock/AGENTS.md` nhắc `DesktopUI/MainForm.SharedControls.cs` nhưng **file không tồn tại**; các helper vẽ dùng chung nằm trong `MainForm.WindowChrome.cs` và các control.
- `src/AutoDock/AGENTS.md` nhắc `archive/AutoDock-1.1/` nhưng thư mục `archive/` **không có trong repo hiện tại**; `AutoDock.csproj` vẫn giữ `<Compile Remove="..\..\archive\**\*.cs" />` (vô hại).
- `DesktopUI/Controls/ActivityConfigurationPanel.cs` có `Rebuild()` và các provider nhưng **không được gọi**; `MainForm.ActivityPanel.cs` tự dựng panel tương đương. Coi đây là code trùng lặp/legacy cần dọn khi sửa UI.
- `Models/GameRecoveryState.cs` (namespace `AutoDock.DesktopUI`, internal) **không được dùng**; `MainForm.DeviceRuntime.cs` có lớp lồng `private sealed class GameRecoveryState` riêng.
- `MainForm.Layout.cs` gán `configurationPanel` kiểu `ActivityConfigurationPanel` nhưng các thuộc tính `DeviceProvider`, `Rebuild()`… không được nối dây.

## Điều hướng theo tác vụ

| Muốn sửa... | Đọc trước |
|--------------|-----------|
| Danh sách giả lập, lưu/xóa/sắp xếp | `DeviceResearchService`, `DeviceResearchStore`, `MainForm.DeviceListActions.cs`, `MainForm.DeviceListView.cs` |
| Quét ADB, nhận diện thiết bị | `AdbDeviceService`, `AdbCommandRunner`, `AdbExecutableLocator`, `MainForm.DeviceRuntime.RefreshDevicesAsync` |
| Bật/tắt/restart BlueStacks | `BlueStacksInstanceService`, `MainForm.DeviceListActions.cs` |
| Giám sát game, recovery, ANR | `GameRuntimeMonitor`, `GameLaunchService`, `MainForm.DeviceRuntime.cs` |
| Banner sự kiện / popup tài khoản khác | `GameEventBannerService`, `GameAccountConflictService`, `GameConnection/Resources/*.png` |
| Cấu hình nhiệm vụ ngày | `DailyQuestConfigurationPanel`, `DailyQuestCatalog`, `DailyQuestFlowCatalog`, `MainForm.ActivityPanel.cs` |
| State machine quest / model dữ liệu | `QuestStateMachine`, `IGameStateReader`, `GameState.cs`, `QuestState.cs` |
| Giao diện, theme, khay hệ thống | `MainForm.Layout.cs`, `Controls/*`, `Theme/DarkPalette.cs`, `MainForm.BackgroundMode.cs` |
| Kiểm thử | `tests/AutoDock.Tests/Program.cs`, `TestData.cs`, fixtures |

## Tài liệu liên quan

- [AGENTS.md](../../AGENTS.md) — quy ước chung cho mọi agent.
- [src/AutoDock/AGENTS.md](../../src/AutoDock/AGENTS.md) — bản đồ kỹ thuật chi tiết của mã nguồn.
- [doc/AutoDock-HienTai/README.md](../../doc/AutoDock-HienTai/README.md) — mục tiêu sản phẩm và trạng thái thật.
- [doc/Agent-Handoff.md](../../doc/Agent-Handoff.md) — sổ bàn giao giữa các agent.
