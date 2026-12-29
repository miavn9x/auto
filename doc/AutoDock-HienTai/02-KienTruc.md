# 02 · Kiến trúc và call path hiện hành

**Đối chiếu source:** 2026-12-29. Đây là mô tả code đang có; ý tưởng tương lai nằm trong `03-KeHoach.md`.

## Các module

```text
DesktopUI (WinForms, một project)
  ├─ DeviceResearch: hồ sơ giả lập, ghép discovery và JSON persistence
  ├─ EmulatorControl: nhận diện/lifecycle BlueStacks và LDPlayer
  ├─ GameConnection: ADB, runtime monitor, điều phối theo serial,
  │                  recovery, banner/account-conflict và task 1001 giới hạn
  └─ DailyQuest: catalog/cấu hình, model, codec, planner và state machine
```

Entry point là `DesktopUI/Program.cs`; `MainForm` cùng các partial điều phối service và UI. Chỉ có `src/AutoDock/AutoDock.csproj` cho ứng dụng; test ở `tests/AutoDock.Tests`.

## Khởi động và discovery

1. `Program.Main` tạo `MainForm`. Constructor nạp hồ sơ từ `%LOCALAPPDATA%\AutoDock\device-research.json`; `AutoRequested` luôn đặt OFF khi mở app, còn các cấu hình activity/quest con được giữ.
2. Khi form hiện, `RefreshDevicesAsync` chạy ngay rồi timer lặp mỗi 15 giây. Một cờ ngăn scan chồng lấn.
3. `BlueStacksInstanceService.EnsureRunningInstancesConnectedAsync` đọc `bluestacks.conf`, lấy các instance đang chạy nhưng thiếu ADB connection rồi gọi `adb connect 127.0.0.1:<port>`. Tối đa 2 connect song song, timeout 4 giây và cooldown 60 giây cho cổng lỗi.
4. `AdbDeviceService.DiscoverAsync` dùng duy nhất ADB đã chọn bởi `AdbExecutableLocator`; nhóm alias theo endpoint, probe Android ID/boot serial/package, cache kết quả khoảng 30 phút có jitter và giới hạn 2 probe đồng thời. Khi probe lỗi có thể dùng identity/package cache cũ để không làm rớt dòng thiết bị. Endpoint trùng identity được tách riêng.
5. `DeviceResearchService` ghép observation với hồ sơ, giữ thiết bị offline và thứ tự. Store hiện dùng schema 2, đọc/migrate schema 1 và legacy `emulators.json`; ghi file tạm, flush rồi replace.

## Công tắc tổng và runtime

- Checkbox mỗi dòng map tới `DeviceRow.Selected`/`Profile.AutoRequested`, nhưng luôn được reset OFF khi app mở. Tắt master hủy claim login/account-conflict đang chờ, xóa log login liên quan và giữ cấu hình con.
- Khi OFF, discovery vẫn cập nhật thiết bị nhưng không kiểm tra sâu process/activity/ANR. Khi ON, runtime check bị giới hạn khoảng 90 giây/lần, ANR tối đa 5 phút/lần; thao tác ADB/game cùng serial đi qua `DeviceOperationCoordinator`.
- Thiết bị OFFLINE có thể được start theo provider nếu master được bật và người dùng chưa đặt ý định dừng. Lifecycle BlueStacks/LDPlayer tách khỏi quest.
- Nút thu nhỏ đưa app xuống khay và giữ timer; nút X thoát hẳn.

## Call path activity đăng nhập 1001

```text
master ON + activity "Làm nhiệm vụ ngày" ON + child "login" ON
  -> MainForm.DeviceRuntime.DispatchEnabledActivitiesAsync
  -> DeviceOperationCoordinator (queue theo serial)
  -> MainForm.ActivityPanel.ClaimLoginTask1001ForActivityAsync
  -> CocosTaskPanelOpener.ClaimLoginTask1001Async
  -> JDI helper nhúng gọi Cocos JavaScript trên game thread
  -> mở TaskView/tab ngày, tìm row/model 1001
  -> skip nếu claimed/chưa đủ tiến độ; chỉ gọi handler một lần ở state index 1
  -> chờ tối đa 30 giây tín hiệu client rewardClaimed=true
```

Nếu thiết bị chưa online, cấu hình vẫn được giữ và dispatch ở discovery online sau đó. Tắt master, activity, lựa chọn login, xóa dòng hoặc đóng app sẽ hủy lần chờ; kết quả/lỗi chỉ được log nếu các công tắc còn bật. Task đã nhận được bỏ qua; task chưa đủ tiến độ không gọi handler. `progress == targetProgress` không chứng minh đã nhận. Tín hiệu client không phải server readback; chưa có server receipt/readback độc lập, nên không tuyên bố `Claimed`. Không retry.

Đây là ngoại lệ hẹp cho `com.thegioinuoc.vn`, task `1001` trên LDPlayer và BlueStacks theo chỉ dẫn trực tiếp ngày 2026-12-29. Các activity khác, task khác và đọc tiến độ quest live chưa có executor/reader, giữ `Unsupported`.

## Code có nhưng chưa nằm trong call path sản phẩm

- `IGameStateReader`: reader mặc định trả `Unsupported`; JSON reader dùng offline.
- `QuestStateMachine`, `DailyQuestExecutionQueue`, `DailyQuestPresenceTracker`, `LoginQuestPlanner`, `HeroRecruitmentPlanner` và protobuf codec là model/logic thuần hoặc offline, chưa nối vào reader/executor quest live.
- `EmulatorStartupQueue` có source/test nhưng chưa có production callsite.
- `ActivityConfigurationPanel` và `DesktopUI.Models.GameRecoveryState` còn trong source nhưng không phải implementation đang được `MainForm` sử dụng; UI cấu hình được dựng trong `MainForm.ActivityPanel.cs`, recovery state hiện là lớp lồng trong `MainForm.DeviceRuntime.cs`.

## Ranh giới và xác nhận

Không dùng macro, tọa độ, ảnh/OCR/pixel matching hay accessibility/UI-tree để suy ra tiến độ hoặc thực hiện quest. Không bypass anti-cheat, trích xuất credential/session token, target package/game khác hoặc mở rộng task 1001. Không biến cấu hình checkbox thành bằng chứng hành động đã thành công. Khi code và tài liệu lệch nhau, trace callsite hiện hành trước khi kết luận.
