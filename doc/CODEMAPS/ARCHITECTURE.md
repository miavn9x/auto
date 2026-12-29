# AutoDock · Architecture Map

**Đối chiếu source:** 2026-12-29.

## Thành phần

```text
Program.Main
  └─ MainForm (WinForms, partial classes)
       ├─ DeviceResearchService ─ DeviceResearchStore (JSON schema 2)
       ├─ BlueStacksInstanceService / LdPlayerInstanceService
       ├─ AdbDeviceService / GameRuntimeMonitor / GameLaunchService
       ├─ GameEventBannerService / GameAccountConflictService
       ├─ CocosTaskPanelOpener (task 1001, phạm vi hẹp)
       └─ DeviceOperationCoordinator (tuần tự theo serial/key)

DailyQuest
  ├─ Catalog/configuration and flow/protocol models
  ├─ QuestStateMachine / planners / presence tracker / execution queue
  └─ Not wired as a general live quest reader/executor
```

## Khởi động và danh sách thiết bị

```text
Program.Main -> new MainForm
  -> LoadSavedEmulators
       -> DeviceResearchStore.Load
            -> device-research.json schema 2 (schema 1 được migrate)
            -> hoặc legacy emulators.json
       -> AutoRequested = false cho mọi hồ sơ
       -> khôi phục activity/quest child settings và thứ tự
Shown -> RefreshDevicesAsync ngay -> timer mỗi 15 giây
```

`RefreshDevicesAsync` chống scan chồng lấn. Trước discovery, BlueStacks service đọc `bluestacks.conf` và tự connect instance đang chạy nếu ADB chưa thấy cổng đó. ADB client được resolve một lần; discovery nhóm serial alias theo endpoint. Android ID/boot serial/package probe cache xấp xỉ 30 phút có jitter, đồng thời tối đa 2 probe; lỗi probe có thể dùng metadata cache cũ làm fallback. `DeviceResearchService` cập nhật observation nhưng giữ hồ sơ offline và thứ tự đã lưu.

## Auto tổng và vận hành giả lập

Checkbox dòng ánh xạ `row.Selected` với `Profile.AutoRequested`; giá trị luôn reset OFF khi khởi động app. OFF vẫn discovery nhưng không chạy kiểm tra sâu game. ON cho phép runtime check (khoảng 90 giây/lần), ANR check (5 phút/lần), recovery đã cấu hình và activity dispatch. Thao tác ADB/game trên cùng serial được xếp qua `DeviceOperationCoordinator`; thiết bị khác có thể chạy song song.

BlueStacks và LDPlayer được phân loại/resolved riêng. BlueStacks đọc instance config/registry và start/stop/restart đúng instance khi resolve duy nhất. Bản đồ provider/callsite đầy đủ ở `MODULES.md` và `src/AutoDock/AGENTS.md`.

## Task 1001 · Login reward

```text
master ON
  + activity "Làm nhiệm vụ ngày" ON
  + profile.EnabledDailyQuestIds contains "login"
    -> dispatcher theo thứ tự activity
    -> DeviceOperationCoordinator(serial)
    -> CocosTaskPanelOpener.ClaimLoginTask1001Async
    -> JDI helper nhúng gọi Cocos JavaScript trên game thread
    -> mở TaskView/tab ngày, tìm row/model 1001
    -> skip claimed hoặc chưa đủ tiến độ
    -> state index 1 + chưa claimed: gọi _onBtnOperate một lần
    -> đợi tối đa 30 giây client rewardClaimed=true
```

Nếu thiết bị chưa online, activity được dispatch khi discovery thấy online. Tắt master/activity/login, xóa device hoặc đóng app sẽ cancel attempt; không ghi log kết quả sau khi điều kiện bị tắt. Không retry. `progress == targetProgress` chỉ biểu thị đủ tiến độ. Client callback không phải server readback; app chưa thể xác nhận độc lập server đã nhận.

## Phần chưa nối vào runtime quest

- `IGameStateReader` mặc định trả `Unsupported`; JSON reader chỉ offline.
- `QuestStateMachine`, `DailyQuestExecutionQueue`, `DailyQuestPresenceTracker`, `LoginQuestPlanner`, `HeroRecruitmentPlanner`, protobuf codec chưa tạo thành reader/executor quest live.
- Activity khác và task khác chưa được thực thi.
- `EmulatorStartupQueue` có source/test nhưng chưa có production callsite.

## Lưu ý source còn dư

- `DesktopUI/Controls/ActivityConfigurationPanel.cs` còn source nhưng `MainForm` dựng cấu hình qua `MainForm.ActivityPanel.cs`.
- `DesktopUI/Models/GameRecoveryState.cs` còn source; runtime hiện dùng lớp lồng trong `MainForm.DeviceRuntime.cs`.
- `tools/open-daily-task-v3.ps1` nếu còn trong workspace là công cụ thử nghiệm lịch sử, không phải app call path; app hiện dùng `CocosTaskPanelOpener` và helper Java nhúng.

Xem `src/AutoDock/AGENTS.md` trước khi thay source; không suy rộng ngoại lệ task 1001 sang package, task hay gameplay khác.
