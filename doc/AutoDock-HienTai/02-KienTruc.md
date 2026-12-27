# 02 · Kiến trúc và ranh giới tích hợp

## Luồng đích

```text
WinForms UI
  └─ Session Coordinator (mỗi character/session tuần tự)
      ├─ ADB Device Adapter: khám phá, chọn serial, online/package/version/chẩn đoán
      ├─ Supported Game Connector: snapshot nhiệm vụ + semantic actions (chỉ nếu được hỗ trợ)
      ├─ Snapshot Validator → Quest State Machine → UI
      └─ Action Journal → Policy → Semantic Executor → đọc lại/đối soát
```

ADB là transport/thiết bị, không phải nguồn nghiệp vụ mặc định. `adb shell` cho phép gửi lệnh đến thiết bị và chạy các công cụ hệ thống; quyền truy cập dữ liệu nội bộ của ứng dụng vẫn bị giới hạn bởi sandbox và quyền của build. Tài liệu hiện có ghi lại `run-as` thất bại, `/proc/<pid>/maps` bị từ chối và UI tree không có node nhiệm vụ. Vì vậy không thiết kế dựa vào việc ADB tự đọc được state Cocos.

## Cấu trúc code mục tiêu

```text
src/AutoDock/                     namespace gốc AutoDock; namespace = AutoDock.<Module>.<Lớp>
  AutoDock.csproj                 một executable WinForms
  DeviceResearch/{Models,Services,Persistence}   danh sách giả lập đã lưu
  EmulatorControl/{Models,Services}              điều khiển đúng instance BlueStacks/LDPlayer
  GameConnection/{Models,Services,Resources}     ADB adapter + connector contracts + ảnh mẫu nhúng
  DailyQuest/{Models,Services,DesktopUI}         quest models, validator, state machine, policies
  DesktopUI/                      views và presenters (AutoDock.DesktopUI)
  Session/                        character/session coordinator; chỉ tạo khi bắt đầu triển khai
  Persistence/                    SQLite journal dùng chung; chỉ tạo khi nhiều module cần
archive/AutoDock-1.1/             mã lịch sử, không compile vào v2
tests/AutoDock.Tests/             tests đơn vị/integration bằng fake connector (AutoDock.Tests)
bin/AutoDock.exe                  app dev build
bin/build-test/                   vùng build riêng để AI kiểm tra, không khóa app dùng thật
bin/tests/                        test runner/build output
bin/portable/AutoDock.exe         app portable 1 file
```

`archive/` được loại khỏi compile (`<Compile Remove="..\..\archive\**\*.cs" />`). Không để một DLL/project app v2 thứ hai hoặc output build bên trong thư mục nguồn. Project tests có thể giữ assembly riêng nhưng phải tham chiếu duy nhất `src/AutoDock/AutoDock.csproj`. Không dùng lại namespace cũ `AutoDock.V2.*`, `AutoDock.App`, tên module `NhiemVuNgay`.

## Contract tối thiểu của connector

`IGameStateReader.ReadAsync(session, period, cancellationToken)` phải trả `ReadResult` gồm status, snapshot, source identity, observed/server time, sequence/version và diagnostic reason. Snapshot phải đầy đủ/atomic; nếu connector chỉ trả delta thì adapter phải có quy tắc phục hồi và phát hiện thiếu sequence.

Semantic executor chỉ tồn tại khi được xác minh. Lệnh đầu vào là `ActionId`/`ClaimKey`, không phải tọa độ hay chuỗi shell do dữ liệu game cung cấp. Kết quả có request ID, trạng thái accepted/rejected/unknown, receipt/version và cách đọc lại. Không có contract thì capability là `Unsupported`.

## Hàng đợi, an toàn và phục hồi

- Khóa xử lý theo `(server, character, session generation, period)`; một consumer tuần tự mỗi character.
- Snapshot cũ, sequence lặp/đảo, sai kỳ/version hoặc tiến độ lùi → không cập nhật state; yêu cầu đọc đồng bộ.
- Mỗi action: validate capability + cost + identity + freshness → ghi journal unique intent → gửi một lần → đọc đối soát.
- Stop ngăn action mới. Action đã rời process không được coi là hủy; giữ trạng thái chưa rõ đến khi đối soát.
- UI render state; không được gọi executor trực tiếp hoặc tự phỏng đoán progress.

## Trạng thái theo tài liệu và code

Đã có `GameState`, `QuestState`, ADB discovery/diagnostics, JSON reader ngoại tuyến, `UnverifiedGameStateReader`, `QuestStateMachine`, emulator lifecycle adapters BlueStacks/LDPlayer và UI shell. Chưa có supported game connector, semantic executor, session coordinator, SQLite journal hay màn hình quest dữ liệu thật. V1.1 có ADB và các thao tác ảnh/macro nhưng nằm trong `Legacy`, không tái sử dụng các capability bị loại.

## Banner sự kiện khi vào game

Theo yêu cầu người dùng, mỗi hồ sơ giả lập có tùy chọn `CloseEventBanner`, mặc định tắt. Khi bật, AutoDock dò mẫu hình ảnh của banner đã quan sát; nếu khớp, chọn `Không hiển thị lại hôm nay` khi checkbox chưa tick, bấm `Đi Đến Sự Kiện`, xác nhận nút quay lại, rồi quay về game. Mẫu không khớp thì không gửi chạm. Đây là ngoại lệ chỉ dành cho banner thông báo khởi động, không phải connector nhiệm vụ hoặc semantic executor. Mẫu hiện được xác nhận ở độ phân giải 1080×1920; thay đổi layout/ngôn ngữ có thể khiến tính năng dừng an toàn và cần cập nhật mẫu.

## Bằng chứng khảo sát đã ghi

Một lần khảo sát BlueStacks Android 9, game 1.2.4, package `com.thegioinuoc.vn`, ABI x86_64 ghi nhận UI tree có 5 node nhưng 0 node có label/clickable khi xem nhiệm vụ. ADB shell uid 2000 không đọc được `/proc/<pid>/maps`; `run-as` không hoạt động vì package không debuggable. Hai lệnh chẩn đoán tuần tự (độ phân giải + foreground package) có p50 khoảng 167 ms, p95 khoảng 184 ms trên cấu hình đó. Đây là bằng chứng cục bộ của lần đo, không khái quát mọi bản BlueStacks/game.

## Nguồn nền tảng

- Android Debug Bridge: https://developer.android.com/tools/adb — ADB là client/server/daemon để giao tiếp thiết bị, shell và thao tác phát triển; tài liệu không hứa rằng ADB tiết lộ state riêng của game.
- Android background execution: https://developer.android.com/about/versions/oreo/background — Android giới hạn hoạt động nền của app; phạm vi AutoDock P1 là game còn chạy, bảng nhiệm vụ đóng, không phải bảo đảm tiến trình game bị suspend vẫn cập nhật.
- Kết quả trên là ghi chép khảo sát cục bộ; không phải cam kết áp dụng mọi bản game.


## Kiểm tra runtime thụ động · 2026-12-25

- Trên serial emulator-5554, package com.thegioinuoc.vn cài versionName 1.2.4, versionCode 14, targetSdk 36; pkgFlags không có DEBUGGABLE. run-as bị từ chối quyền setegid.
- Đã mở app bằng package launcher, PID 20465 ở com.cocos.game.AppActivity. Package Manager chỉ liệt kê launcher/deep-link và provider của AndroidX/Firebase/Facebook/EwFileProvider; chưa thấy provider công khai trả trạng thái nhiệm vụ.
- Đọc logcat giới hạn theo PID sau khi mở app: 438 dòng, không có từ khóa nhiệm vụ chính xác. Log không chứng minh game không gửi state nội bộ; chỉ xác nhận chưa có quest snapshot trong log hệ thống.
- Không hook tiến trình, cài chứng chỉ proxy hay thu payload mạng. Kết luận hiện tại: chưa có nguồn đọc nhiệm vụ được hỗ trợ/xác minh; giữ UnverifiedGameStateReader ở Unsupported.

## Account conflict restart đã nối trong runtime

`GameAccountConflictService` chụp màn hình 9:16 và so khớp hai mẫu được cắt từ popup test người dùng cung cấp: dòng thông báo đăng nhập trên thiết bị khác và nút Khởi Động Lại. `MainForm.DeviceRuntime` chỉ lên lịch nếu cài đặt hồ sơ bật và game foreground. Delay không giữ hàng đợi; sau delay tác vụ vào `DeviceOperationCoordinator`, xác minh serial/PID/trạng thái và dò popup lại trước khi tap. Mẫu không khớp hoặc trạng thái đổi thì dừng an toàn.

## Gear hoạt động và cấu hình quest ngày

Click gear cạnh một hoạt động trong ACTIVITIES sẽ chuyển sang CẤU HÌNH và mở phần cài đặt của hoạt động đó. Với `Làm nhiệm vụ ngày`, checkbox lấy tên từ `DailyQuest/Models/DailyQuestCatalog.cs`; lựa chọn lưu riêng vào `DeviceResearchRecord.EnabledDailyQuestIds`. Danh sách tên được quan sát thủ công từ bảng Daily Quests hiện tại, không dùng để suy ra tiến độ hoặc tự động thao tác nhiệm vụ.

### Cập nhật giao diện nhiệm vụ

Tab `CẤU HÌNH` hiển thị setting giả lập mặc định; khi bấm gear một activity, cùng panel thay bằng cấu hình của activity đó. Hàng đợi runtime theo serial vẫn xử lý các thao tác ADB đã có. Các quest được tick chưa được đưa vào executor vì chưa có handler thao tác game cho từng loại.


### Kết quả rà luồng nhiệm vụ ngày trong client 1.2.4

DailyQuest/Models/DailyQuestFlowCatalog.cs giữ map 17 taskId sang JumpModuleId; DailyQuestProtocolContract.cs ghi DailyTaskInfoRequest/Response, update/reset events và DrawDailyTaskRewardRequest. Bản đồ route đầy đủ nằm tại [NhiemVuNgay-FlowMap.md](NhiemVuNgay-FlowMap.md). Mục tiêu hao Thể Lực trong UI quan sát được không có taskId trong bảng cài kèm, nên chưa map. Client nội bộ biết cách điều hướng nhưng package không cung cấp public IPC để AutoDock gọi các module này; live connector và executor vẫn Unsupported.
