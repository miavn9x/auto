# 02 · Kiến trúc và ranh giới tích hợp

## Luồng đích

```text
ADB discovery/lifecycle -> device identity
                         -> trusted game session + period
                         -> supported snapshot reader
                         -> validator/state machine -> UI
                         -> policy + semantic executor -> server readback
```

Luồng quest chỉ hoạt động khi connector cung cấp nguồn và invocation đã xác minh. ADB hiện chỉ discovery/transport/lifecycle; không tự đọc state Cocos hoặc thay giao thức nghiệp vụ.

## Cấu trúc source

```text
src/AutoDock/<Module>/
  DeviceResearch/   hồ sơ giả lập và JSON persistence
  EmulatorControl/  lifecycle BlueStacks/LDPlayer
  GameConnection/  ADB, device operation coordinator, reader contracts
  DailyQuest/      quest models, static catalogs, validation/planning
  DesktopUI/       WinForms UI và activity settings
```

Một WinForms project: `src/AutoDock/AutoDock.csproj`; test project: `tests/AutoDock.Tests/AutoDock.Tests.csproj`; output build dưới `bin/`.

## Contract cần có cho connector

Reader phải nhận device/session/period tường minh và trả status, snapshot atomic, source identity, observed/server time, sequence/version và reason. Dữ liệu thiếu/cũ không được chuyển thành `Tracking`.

Executor nhận action ID/claim key đã xác minh, không nhận tọa độ hoặc shell command từ dữ liệu ngoài. Kết quả cần correlation và đường readback. Client 1.2.4 có `DrawDailyTaskRewardResponse{activity}`; chưa chứng minh đây là receipt riêng của task 1001, vì vậy phải reload/đối chiếu authoritative state trước khi báo claim.

## Tuần tự hóa và dừng

- `DeviceOperationCoordinator` đã được UI dùng: cùng serial hoặc stable device key chạy tuần tự; thiết bị khác có thể song song.
- Quest execution cần session coordination theo `(server, character, session generation, period)`; hiện chưa có coordinator này.
- `DailyQuestExecutionQueue` chỉ lập thứ tự quest đã chọn/chưa done; không gọi game. `EmulatorStartupQueue` có source/tests nhưng chưa có production callsite.
- Tắt công tắc tổng phải dừng/hủy việc đang chờ; không khôi phục ON khi mở app. Không báo `Running` chỉ từ checkbox.

## Capability hiện có trong code

- `DeviceResearchStore` lưu danh sách thiết bị bằng JSON; adapter BlueStacks/LDPlayer resolve instance trước lifecycle.
- UI có 18 lựa chọn `Làm nhiệm vụ ngày`, thứ tự queue và setting lượt Chiêu Mộ; chúng chưa điều khiển game.
- `IGameStateReader`: `UnverifiedGameStateReader` trả `Unsupported`; `OfflineGameStateReader` đọc JSON fixture.
- `QuestStateMachine` phân loại snapshot đầu vào; `DailyQuestPresenceTracker` giữ presence trong RAM của app; `HeroRecruitmentPlanner` tính số lượt từ report/tài nguyên do caller truyền. Chưa service nào lấy các giá trị ấy từ game live.
- `DailyTaskProtocolMessages` và `DailyTaskProtocolCodec` encode/decode protobuf client 1.2.4; `DailyQuestProtocolContract` giữ tên message/field, `DailyQuestFlowCatalog` giữ map tĩnh. Không lớp nào mở socket/gửi network hoặc gọi game.
- `LoginQuestPlanner` lập kế hoạch task 1001 từ `QuestReport`/presence; không gửi action. Chưa có live reader, session coordinator, gameplay executor, claim journal hoặc server receipt adapter.

## Ranh giới

APK/client 1.2.4 đã khảo sát cho thấy message Cocos nội bộ và route `TaskView`, nhưng chưa thấy public quest IPC/API đã xác minh. Theo chỉ dẫn 2026-12-27, chỉ `com.thegioinuoc.vn`/LDPlayer/task `1001` được thử runtime read/write/instrumentation. Cấm bypass anti-cheat/anti-tamper và trích xuất credential/session token; cần server readback. Task khác chưa được mở rộng scope.

Không dùng macro, tọa độ, ảnh/OCR/pixel hoặc accessibility/UI-tree cho quest. Không biến route private thành API. Nếu attach/invoke gây crash hoặc đòi né bảo vệ, dừng.

## UI và tác vụ khác

- Banner sự kiện: setting riêng, mặc định tắt; chỉ áp dụng banner khởi động đã được người dùng cho phép, không dùng cho quest.
- Popup tài khoản đăng nhập ở thiết bị khác: setting restart theo delay, mặc định tắt; kiểm tra lại trạng thái trước action.
- Gear activity mở cấu hình; checkbox quest chỉ lưu lựa chọn.

## Việc kỹ thuật gần nhất

1. Với task 1001, xác minh snapshot authoritative và invocation an toàn, có identity/readback.
2. Nếu không đạt, giữ live quest `Unsupported`, chỉ làm rõ UI/log.
3. Không mở rộng task khác chỉ từ map static.