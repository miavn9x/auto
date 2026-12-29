# AutoDock · Bản đồ source hiện hành

**Đối chiếu:** 2026-12-29. Source/callsite là căn cứ; handoff là lịch sử.

## Entry và module

- App: `src/AutoDock/AutoDock.csproj`, WinForms .NET 10; entry `DesktopUI/Program.cs` → `MainForm`.
- `DesktopUI`: UI tự vẽ và điều phối; partial chính gồm `MainForm.Layout`, `DeviceListView`, `DeviceListActions`, `ActivityPanel`, `ActivityLog`, `DeviceRuntime`, `BackgroundMode`, `WindowChrome`.
- `DeviceResearch`: identity/profile, ghép discovery và JSON store.
- `EmulatorControl`: provider classification cùng start/stop/restart BlueStacks, LDPlayer; BlueStacks tự nối cổng đang chạy từ `bluestacks.conf`.
- `GameConnection`: ADB, operation coordinator, game runtime/recovery, banner/account conflict, Cocos task 1001 opener và reader contract.
- `DailyQuest`: catalog, flow/protocol models, configuration UI, planner, queue, presence tracker và state machine.
- Test project: `tests/AutoDock.Tests/AutoDock.Tests.csproj`.

## Trạng thái capability theo callsite

| Capability | Trạng thái hiện hành |
|---|---|
| Lưu danh sách và thứ tự thiết bị | Có; `%LOCALAPPDATA%\AutoDock\device-research.json`, schema 2; đọc/migrate schema 1 và `emulators.json` |
| ADB discovery | Có; một ADB chính, endpoint aliases, identity/package cache ~30 phút, tối đa 2 probes |
| Tự nối BlueStacks instance đang chạy | Có; đọc `bluestacks.conf`, `adb connect`, tối đa 2 connect song song |
| Auto tổng | Mặc định OFF khi mở; OFF không chạy deep runtime inspection |
| Runtime/recovery | Có khi master ON; runtime check 90 giây/lần, ANR 5 phút/lần |
| Daily task 1001 login reward | Có one-shot native C# + JDI helper, chỉ khi master + activity ngày + child `login` ON; có cancellation |
| Xác nhận server đã nhận task 1001 | Chưa có server readback độc lập; tín hiệu client không được coi là receipt |
| Đọc quest live / executor tổng quát | Chưa có; các task/activity khác vẫn unsupported |
| State machine, planner, protocol codec và queue | Có source; model/offline logic chưa nối vào live quest runtime |
| `EmulatorStartupQueue` | Có source/test, chưa có production callsite |

## Hướng dẫn đọc

- [Kiến trúc và call path hiện hành](ARCHITECTURE.md)
- [Bản đồ module](MODULES.md)
- [Danh sách file source](FILES.md)
- [Trạng thái sản phẩm](../AutoDock-HienTai/README.md)
- [Flow task 1001](../AutoDock-HienTai/NhiemVuNgay-FlowMap.md)

Không dùng trạng thái/bản đồ cũ để kết luận capability; kiểm tra file và callsite hiện hành trước khi sửa.
