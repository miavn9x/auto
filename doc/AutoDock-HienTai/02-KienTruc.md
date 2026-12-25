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
src/Models/
  AutoDock.csproj                 một executable WinForms
  GameConnection/                ADB device adapter + supported connector contracts
  DailyQuests/                   quest models, validator, state machine, policies
  Session/                       character/session coordinator và bounded queues
  Persistence/                   SQLite journal, migrations, recovery
  DesktopUI/                     views và presenters
  Legacy/AutoDock-1.1/            mã lịch sử, không compile vào v2
tests/AutoDock.Tests/             tests đơn vị/integration bằng fake connector
bin/AutoDock.exe                  app build hiện hành
```

`Legacy` được loại khỏi compile. Không để một DLL/project app v2 thứ hai hoặc output build bên trong thư mục nguồn. Project tests có thể giữ assembly riêng nhưng phải tham chiếu duy nhất `src/Models/AutoDock.csproj`.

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

Đã có `GameState`, `QuestState`, JSON reader ngoại tuyến, `UnverifiedGameStateReader`, `QuestStateMachine` và UI shell. Chưa có ADB adapter ở v2, supported game connector, semantic executor, coordinator/queue, SQLite journal hay màn hình dữ liệu thật. V1.1 có ADB và các thao tác ảnh/macro nhưng nằm trong `Legacy`, không tái sử dụng các capability bị loại.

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
