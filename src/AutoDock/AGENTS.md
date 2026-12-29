# AGENTS.md · AutoDock

File này là điểm vào chung cho **mọi agent/model AI** (Claude Code, Codex, OpenCode, Gemini CLI, Antigravity...) làm việc trong workspace `C:\Users\Mia_9x\Desktop\auto`. Đọc trước khi sửa bất cứ file nào.

## Quy ước giao tiếp

- Luôn gọi người dùng là **đại lão**.
- Luôn giao tiếp bằng **tiếng Việt**.
- Giải thích kỹ thuật bằng ngôn ngữ dễ hiểu, chính xác.
- Giải thích mục đích trước khi thực hiện các lệnh Terminal quan trọng.
- Không tự ý thay đổi yêu cầu của Đại lão.
- Không tự suy diễn khi yêu cầu chưa rõ ràng. Hãy hỏi lại.
- Không báo cáo hoàn thành khi chưa thực sự kiểm tra kết quả.

## Tài liệu bắt buộc đọc

1. `src/AutoDock/AGENTS.md` — bản đồ module, hiện trạng code, bản đồ UI, quy tắc code/vận hành, build, sổ bàn giao.
2. `doc/AutoDock-HienTai/README.md` — mục tiêu sản phẩm, trạng thái thật, nguyên tắc bắt buộc; các file `01-YeuCau.md`, `02-KienTruc.md`, `03-KeHoach.md`, `05-KiemThu-Portable-2May.md`, `06-GiamDungLuong-ChongDichNguoc.md`, `NhiemVuNgay-FlowMap.md`.
3. `doc/Agent-Handoff.md` — sổ bàn giao giữa các nền tảng. Mỗi lượt **append một mục mới** (nền tảng, ngày, mục tiêu, file đọc/sửa, hành vi hoàn tất, build/test đã chạy hay chưa, việc còn lại); **giữ lại mục cũ**, không viết lại báo cáo của agent khác, không ghi "xong" nếu chưa kiểm tra.

## Quy tắc code và vận hành

- Source mới và chức năng mới đặt trong `src/AutoDock/<Module>/`; một project WinForms duy nhất `src/AutoDock/AutoDock.csproj`. Không sửa `archive/`, không đặt mã nguồn vào `bin/` hoặc `obj/`, không tạo project ứng dụng thứ hai.
- Ưu tiên số 1: lưu danh sách giả lập ADB bền vững (`DeviceResearch`), giữ nguyên layout UI hiện tại.
- Checkbox tổng (`AutoRequested`/`row.Selected`) của mọi giả lập **mặc định OFF khi mở app**; không khôi phục từ file. Tắt tổng thì dừng/hủy auto đang chờ nhưng giữ cấu hình con. Nút X/đóng thoát hẳn; thu nhỏ xuống khay mới chạy nền.
- Không dùng macro, tọa độ, chụp/quét màn hình, OCR, pixel matching hoặc accessibility/UI-tree để suy ra quest/gameplay. Ngoại lệ hẹp theo yêu cầu trực tiếp ngày 2026-12-30: riêng `com.thegioinuoc.vn`, task `1001` nhận thưởng và task `1002` Chiêu Mộ Anh Hùng trên LDPlayer/BlueStacks. Task `1002` đọc task/progress và free/thẻ; mode dùng thẻ chỉ tiếp tục qua CTA popup x1 khi còn thiếu và đủ thẻ, đọc lại progress sau mỗi lượt; không bấm x10, không claim task reward. Cấm bypass anti-cheat, trích xuất credential/session token, target package/game khác hoặc mở rộng gameplay. Không báo `Claimed` từ client flag; cần server response/readback. Nếu không xác minh được thì trả `Unsupported/Unknown`.
- Ngoại lệ UI/runtime riêng theo yêu cầu trực tiếp ngày 2026-12-29: chỉ khi master giả lập ON, activity `Làm nhiệm vụ ngày` ON và `EnabledDailyQuestIds` có `login`, dispatcher gọi Cocos JavaScript một lần để mở `TaskView` tab ngày trên `com.thegioinuoc.vn`/LDPlayer hoặc BlueStacks, tìm row/model task `1001`; nếu `rewardClaimed=true` hoặc state index `2` thì bỏ qua không gọi lại, nếu chưa đủ tiến độ (state index `0`/`progressComplete=false`) thì bỏ qua không gọi handler, chỉ gọi `_onBtnOperate()` khi state index `1` và chưa claimed, rồi chờ tối đa 30 giây tín hiệu client `rewardClaimed=true` từ row/model. Tắt master/activity/login, xóa giả lập hoặc đóng app sẽ hủy attempt; không ghi kết quả sau khi điều kiện bị tắt. `progress==targetProgress` chỉ là hoàn thành tiến độ, không phải đã nhận; nếu thiếu xác nhận client thì báo `Unknown`, không thử lại và không báo `Claimed` khi chưa có server readback. Nếu thiết bị offline thì giữ cấu hình và dispatch sau khi ADB báo online. Không đọc progress cho mục đích khác, thao tác quest khác hay mở rộng gameplay.
- Ngoại lệ UI/runtime task `1002`: khi master/activity ngày/child `summon-heroes` ON, executor đọc task, state 0 chỉ route qua row, đủ `2/2` thì bỏ qua thêm lượt. `UseFreeHeroRecruitment` ON là free-only; OFF là free nếu ready rồi dùng thẻ cho phần thiếu. Preflight số thẻ cần trước lượt; sau mỗi lượt, chỉ tiếp tục qua CTA popup x1 khi còn thiếu và đủ thẻ, rồi đọc lại progress. Dừng ở `2/2`, thiếu thẻ hoặc readback không xác nhận; không bấm x10/claim reward. Nếu task đã đủ nhưng còn màn Chiêu Mộ mở từ lần trước, executor kiểm tra window, back tối đa hai lần và đọc lại sau từng lần để về TaskView mà không quay thêm. Mode free-only chưa đủ thì log và retry nền random 55–65 phút ngoài queue để quest khác chạy.
- ADB chỉ là transport/discovery. Dispatcher xét activity ON theo thứ tự hiển thị; master OFF chỉ lưu cấu hình, không chạy. `Làm nhiệm vụ ngày` có task `1001` one-shot và task `1002` executor riêng trong phạm vi đã nêu; activity khác và claim task khác vẫn `Unsupported`, không báo completed/claimed giả.
- Mọi thao tác ADB/game trên cùng serial đi qua `DeviceOperationCoordinator` (tuần tự); serial khác chạy song song.
- Discovery ADB chạy mỗi 15 giây. Khi công tắc tổng giả lập OFF, không gọi deep game runtime inspection (`dumpsys activity`/ANR); chỉ cập nhật discovery/online/package. Khi auto ON mới kiểm tra sâu theo serial.
- Hoãn Obfuscation tới khi code hoàn chỉnh; chưa thêm công cụ/bước obfuscation vào build. Không bật `PublishTrimmed`/NativeAOT cho WinForms.
- Toàn bộ output build nằm dưới `bin/`. Bản dùng thật: `build.cmd` → `bin/AutoDock.exe` (đóng bản đang mở trước khi ghi). **AI bắt buộc kiểm tra trong vùng riêng:** `build.cmd verify` → `bin/build-test/`, không chạm/đóng bản đang dùng; `build.cmd verify test` build rồi chạy test từ vùng đó. `build.cmd test` chạy test từ `bin/tests/`. Portable: `build.cmd portable` → `bin/portable/AutoDock.exe`. Không phát hành file trong `bin/.publish-stage` (thư mục tạm được xóa sau publish).
- Nếu code và tài liệu khác nhau, ghi rõ điểm lệch; không tự tuyên bố capability chưa có là đã hoạt động. Khi rà bug "bật không chạy", trace hết call path và xác nhận có callsite thực tế, không chỉ tìm thấy class/service.

## Phân biệt file hướng dẫn

- `AGENTS.md` (gốc): entry point chung cho mọi agent, được git theo dõi.
- `CLAUDE.md` (gốc): bản trỏ tới `AGENTS.md` cho Claude Code, được git theo dõi.
- `src/AutoDock/AGENTS.md`: bản đồ kỹ thuật chi tiết của mã nguồn.

## Bản đồ module & hiện trạng code

```text
src/AutoDock/                       namespace gốc AutoDock; namespace = AutoDock.<Module>.<Lớp>
  AutoDock.csproj                   project WinForms duy nhất
  AGENTS.md
  DesktopUI/                        AutoDock.DesktopUI — Program, MainForm partials,
                                    Controls, Models, Theme
    Controls/                       ActivityListView, DeviceListView, ActivityLogView,
                                    ActivityConfigurationPanel, TitleBarControl,
                                    TrayIconHost, DarkMenu, MouseWheelFilter,
                                    DoubleBufferedPanel, TabButtonControl
    Models/                         ActivityItem, DeviceRow, GameRecoveryState
    Theme/                          DarkPalette
  DeviceResearch/                   AutoDock.DeviceResearch.*
    Models/                         DeviceResearchDocument, DeviceResearchRecord, kiểu định danh
    Services/                       DeviceResearchService, DeviceResearchObservation
    Persistence/                    DeviceResearchStore
  EmulatorControl/                  AutoDock.EmulatorControl.*
    Models/                         EmulatorCommandResult
    Services/                       BlueStacksInstanceService, LdPlayerInstanceService
  GameConnection/                   AutoDock.GameConnection.*
    Models/                         GameState
    Services/                       AdbCommandRunner, AdbDeviceService, AdbExecutableLocator,
                                    CocosTaskPanelOpener, DeviceOperationCoordinator, GameAccountConflictService,
                                    GameEventBannerService, GameLaunchService, GameRuntimeMonitor,
                                    IGameStateReader
    Resources/                      Ảnh mẫu nhúng (EmbeddedResource) cho banner/account-conflict
  DailyQuest/                       AutoDock.DailyQuest.*
    Models/                         DailyQuestCatalog, DailyQuestFlowCatalog,
                                    DailyQuestProtocolContract, QuestState
    Services/                       QuestStateMachine, DailyQuestExecutionQueue,
                                    DailyQuestPresenceTracker, HeroRecruitmentPlanner
    DesktopUI/                      DailyQuestConfigurationPanel
archive/ (gốc repo)                AutoDock-1.1 — mã cũ, không sửa, loại khỏi compile
```

Chỉ tạo thư mục con khi đã có file thuộc trách nhiệm đó. Lưu trữ riêng của `DeviceResearch` ở trong module này; chỉ chuyển sang `Persistence/` dùng chung khi có hơn một module cần cùng hạ tầng. Không tạo lại tên cũ `AutoDock.V2.*`, `AutoDock.App`, `NhiemVuNgay`.

## Hiện trạng đã xác minh trong code

- `GameConnection/Services/AdbDeviceService.cs` liệt kê thiết bị qua ADB, lấy serial, alias, trạng thái và thông tin package/version khi đọc được.
- `AdbDevice.Key` hiện được chọn theo Android ID, rồi boot serial, rồi serial ADB. Khi thiết bị không ở trạng thái `device`, code hiện chỉ có serial. Vì vậy không được coi chuỗi `Key` trần là cùng một loại định danh trong mọi trường hợp.
- `IGameStateReader` có reader mặc định `Unsupported` và reader dữ liệu ngoại tuyến. Chưa có reader/executor quest tổng quát. `CocosTaskPanelOpener` native C# dùng ADB/JDI helper nhúng để mở TaskView, chọn tab ngày, tìm row/model task `1001`; bỏ qua nếu `rewardClaimed=true`/state index `2` hoặc chưa đủ tiến độ, chỉ gọi `_onBtnOperate()` khi state index `1` và chưa claimed, chờ tối đa 30 giây tín hiệu `rewardClaimed=true`; thiếu xác nhận trả `Unknown`, không thử lại, không báo `Claimed` khi chưa có server readback.
- `DailyQuest/QuestStateMachine.cs` phân loại snapshot; nó không đọc trực tiếp game và không thực hiện hành động.
- `DeviceResearch/Persistence/DeviceResearchStore.cs` lưu danh sách tại `%LOCALAPPDATA%\AutoDock\device-research.json` (schema 2, đọc schema 1 và migrate legacy `emulators.json`, ghi temp + flush + replace). Schema 1 được dọn record rác `adb`/`SERVER` và clear exclusions một lần; schema 2 giữ `ExcludedKeys`, và `DeviceResearchService.Save()` serialize các exclusion đó xuống JSON. Điều này hiện khác ý định cũ về exclusion chỉ sống trong phiên; khi mô tả phải nêu hành vi code đang chạy, không khẳng định exclusion bị loại khỏi file. Hồ sơ có provider hint cùng mapping BlueStacks/LDPlayer; mapping được làm mới từ discovery thay vì tin tên instance cũ. Chưa có session coordinator, semantic executor hoặc journal SQLite dùng bởi app.
- `GameConnection/Services/DeviceOperationCoordinator.cs` xếp hàng tuần tự thao tác runtime/banner/recovery/account-conflict theo serial ADB; các serial khác nhau vẫn chạy song song. `GameAccountConflictService` chỉ nhận diện popup quan sát có nội dung "Tài khoản của bạn đã đăng nhập trên thiết bị khác" cùng nút "Khởi Động Lại".
- `GameConnection/AdbExecutableLocator.cs` tìm ADB theo thứ tự: biến môi trường `AUTODOCK_ADB_PATH`, thư mục cạnh exe (`adb.exe`, `HD-Adb.exe`, `platform-tools\adb.exe`), Android SDK (`LocalAppData`, `ANDROID_HOME`, `ANDROID_SDK_ROOT`, rồi `PATH`), registry/thư mục LDPlayer, registry/thư mục BlueStacks. Ưu tiên SDK trước vendor ADB để tránh client BlueStacks cũ restart server ADB chung khi lệch phiên bản. Không hardcode đường dẫn ADB trong UI. `EmulatorControl/BlueStacksInstanceService` cũng đọc registry BlueStacks ở cả hai view 64-bit/WOW6432Node.
- Ngoại lệ được người dùng yêu cầu riêng: cấu hình `CloseEventBanner` theo từng hồ sơ giả lập được phép dò mẫu banner sự kiện đã quan sát và chạm checkbox, nút đi đến, nút quay lại để đóng banner. Chỉ dùng cho banner khởi động này; không dùng để đọc nhiệm vụ hoặc thao tác gameplay. Nếu mẫu giao diện không khớp, dừng mà không gửi chạm.
- Ngoại lệ được người dùng yêu cầu riêng: cấu hình `RestartAfterOtherDeviceLogin` theo từng hồ sơ giả lập được dò đúng mẫu popup đã quan sát gồm dòng "Tài khoản của bạn đã đăng nhập trên thiết bị khác" và nút "Khởi Động Lại". Chỉ sau số phút cấu hình, đưa thao tác vào hàng đợi serial, xác nhận cùng PID/serial và popup vẫn khớp rồi mới chạm nút. Không dùng popup chung, OCR hoặc nhận diện khác để kích hoạt; nếu mẫu không khớp thì không chạm.

## Bản đồ UI hiện tại

Đọc `DesktopUI/MainForm.cs` và partial liên quan trước khi sửa giao diện. Đây là một WinForms form tự vẽ, không dùng designer. `MainForm.cs` giữ state/khởi tạo; các partial chia layout, danh sách emulator, hoạt động, log, runtime và window chrome:

- `DesktopUI/MainForm.Layout.cs`: thanh tiêu đề, danh sách emulator và vùng làm việc.
- `DesktopUI/MainForm.DeviceListView.cs` / `MainForm.DeviceListActions.cs`: render/tương tác danh sách và thao tác từng emulator.
- `DesktopUI/MainForm.ActivityPanel.cs` / `MainForm.ActivityLog.cs`: bảng hoạt động/cấu hình và log.
- `DesktopUI/MainForm.DeviceRuntime.cs`: discovery, theo dõi process game, recovery và trạng thái ADB. Các kiểm tra runtime/banner/recovery đi qua `DeviceOperationCoordinator` theo serial để không chồng thao tác ADB/game trên cùng thiết bị.
- `DesktopUI/MainForm.WindowChrome.cs`: xử lý kéo cửa sổ, hit-test và phóng to/khôi phục.
- `DesktopUI/MainForm.BackgroundMode.cs`: thu nhỏ bằng nút thu nhỏ sẽ ẩn vào khay và app tiếp tục chạy; bấm đúp biểu tượng khay để khôi phục. Nút X và mục `Thoát hẳn AutoDock` gọi `Close()` để thoát, dừng timer và hủy chờ restart popup.
- Control dùng chung nằm trong `DesktopUI/Controls/`; bảng màu nằm trong `DesktopUI/Theme/DarkPalette.cs`. Không có file `MainForm.SharedControls.cs` trong cây hiện tại.
- Cửa sổ tối, không viền hệ thống; title bar tự vẽ có làm mới ADB, lưu danh sách, thu nhỏ xuống khay, phóng to/khôi phục, thoát hẳn và kéo cửa sổ.
- Vùng trên là danh sách giả lập có cuộn. Mỗi dòng cao 28 px, vẽ checkbox, biểu tượng giả lập, tên, trạng thái, serial/aliases và trạng thái package game. Click dòng để chọn dòng hiện hành; click checkbox để bật/tắt `Selected`.
- Vùng dưới chia hai cột: trái có tab `ACTIVITIES` và `CẤU HÌNH`; phải là `ACTIVITY LOG`. Không có tab `MISC` trong giao diện hiện tại.
- `ACTIVITIES` vẽ danh sách hoạt động có checkbox và nút bánh răng. Activity checkbox lưu theo hồ sơ. Khi master giả lập ON, dispatcher xét activity ON theo thứ tự hiển thị; nếu serial offline thì đợi lần discovery online tiếp theo. Daily activity có one-shot task 1001 khi state index 1, chưa claimed; task 1002 được xử lý bởi `HeroRecruitmentTask1002Executor` khi child `summon-heroes` ON. Checkbox `UseFreeHeroRecruitment` chọn free-only hay mode free-if-ready-plus-ticket. Mỗi popup kết quả được tiếp tục bằng CTA x1 khi mode thẻ còn thiếu tiến độ và đủ thẻ; progress được đọc lại sau từng lượt. Không x10/claim task reward; thiếu free trong mode free-only được retry nền để quest khác chạy. Activity khác chưa có executor.
- `CẤU HÌNH` hiển thị cấu hình theo hồ sơ đang chọn: đóng banner sự kiện, khởi động lại khi popup tài khoản đăng nhập nơi khác (độ trễ 1–120 phút), và cấu hình quest khi mở bằng bánh răng tương ứng.
- ADB tự quét mỗi 15 giây (`refreshTimer.Interval = 15000`); hiện không có điều khiển đổi chu kỳ quét. `AdbDeviceService` cache probe identity/package khoảng 30 phút (có jitter), giới hạn 2 probe đồng thời và dùng kết quả cũ làm fallback khi probe mới timeout/lỗi. BlueStacks đọc `bluestacks.conf` và tự `adb connect` các instance đang chạy nhưng chưa thấy trong ADB, tối đa 2 connect đồng thời, timeout 4 giây/cổng và cooldown 60 giây sau lỗi. Danh sách nạp từ `device-research.json` khi khởi động và giữ hồ sơ offline; discovery cập nhật trạng thái/aliases mà không tự xóa hồ sơ.

Khi thêm DeviceResearch, giữ nguyên cấu trúc vùng danh sách phía trên và vùng làm việc hai cột phía dưới, cùng hai tab trái `ACTIVITIES`/`CẤU HÌNH` và `ACTIVITY LOG`. Không thay toàn bộ `MainForm` chỉ để thêm lưu thiết bị. Logic inventory và persistence phải ở `DeviceResearch`, còn `MainForm` hiển thị kết quả và chuyển thao tác người dùng qua service.

## Quy tắc dữ liệu thiết bị

- Lưu rõ `IdentityKind` và `IdentityValue` (ví dụ Android ID, boot serial hoặc ADB serial). Không bỏ nguồn định danh rồi chỉ lưu `Key` không phân biệt.
- Lưu serial kết nối hiện tại và danh sách aliases riêng với định danh. Serial có thể đổi; aliases chỉ gộp khi discovery chứng minh chúng cùng một thiết bị.
- Bản ghi tối thiểu cần có: định danh có nguồn, tên hiển thị, serial/aliases gần nhất, trạng thái lần thấy gần nhất, `FirstSeenUtc`, `LastSeenUtc`, package/version nếu ADB thực sự đọc được.
- Khi mở app, nạp danh sách và thứ tự đã lưu trước khi xử lý discovery. Các thiết bị đang tắt vẫn hiện trong danh sách với trạng thái không thấy/offline.
- Discovery cập nhật trạng thái, aliases và thông tin package của bản ghi đã khớp; không tự xóa thiết bị đã lưu và không đổi thứ tự đã lưu.
- Thiết bị mới tìm thấy có thể đưa vào danh sách chờ lưu; nút `Lưu danh sách` ghi danh sách và thứ tự hiện tại. Không âm thầm ghi đè/xáo trộn thứ tự khi quét ADB mỗi 15 giây.
- Nút `Xóa` bỏ mục khỏi danh sách đang quản lý. Sau khi bấm `Lưu danh sách`, mục đã xóa không tự quay lại chỉ vì ADB còn phát hiện serial đó; muốn thêm lại cần thao tác thêm/lưu rõ ràng.
- Quét thành công nhưng không thấy thiết bị đã lưu: giữ bản ghi và thứ tự, đánh dấu không thấy trong lần quét hiện tại, không xóa và không cập nhật `LastSeenUtc`.
- Quét ADB thất bại: giữ nguyên danh sách và trạng thái lần thấy cuối; hiển thị lỗi quét riêng. Không đánh dấu tất cả thiết bị offline do một lỗi ADB.
- Thiết bị `offline`/`unauthorized` có trong kết quả ADB vẫn là trạng thái được quan sát. Khi Android ID không đọc được, lưu serial cùng nguồn `AdbSerial`; không tự ghép với bản ghi Android ID sau này nếu chưa có bằng chứng duy nhất.
- Người dùng chỉ xóa bản ghi bằng hành động rõ ràng trong UI. Không dọn thiết bị cũ tự động.
- Danh sách thiết bị không phải danh sách nhân vật/tài khoản game và không chứng minh app đọc được nhiệm vụ.

## Điều khiển instance BlueStacks

- Menu của từng dòng có thao tác `Khởi động lại giả lập` và `Tắt giả lập`. Nút làm mới trên title bar chỉ quét lại ADB, không đổi nghĩa thành restart.
- `Start` gọi `HD-Player.exe --instance <name>` sau khi ánh xạ được instance duy nhất từ cấu hình BlueStacks.
- `StopAsync` xác minh serial ánh xạ duy nhất, tìm đúng tiến trình `HD-Player.exe` theo đối số `--instance <name>`, chỉ dừng PID duy nhất khớp rồi chờ ADB xác nhận serial biến mất. Đây là dừng tiến trình đã khớp chính xác, không phải API Stop chính thức của BlueStacks.
- `RestartAsync` dừng instance rồi mới mở lại. Mục menu hiện có; nếu thiếu ánh xạ/executable hoặc kết quả mơ hồ, service trả `Unsupported`/lỗi và không gửi thao tác nhắm nhầm.
- UI resolve lại tên instance theo provider đã phân loại của dòng trước mỗi thao tác lifecycle; không dùng tên lưu cũ làm căn cứ duy nhất. Dòng `LDPlayer` đi qua `LdPlayerInstanceService`, dòng `BlueStacks` đi qua `BlueStacksInstanceService`; provider `Unknown` trả `Unsupported`, không đoán theo tên file ADB.
- Không dừng hàng loạt mọi `HD-Player.exe`; không dùng `adb shell reboot` để giả làm tắt toàn bộ emulator.
- Tắt hoặc restart không xóa bản ghi DeviceResearch và không đổi thứ tự đã lưu. Sau restart, quét lại ADB rồi cập nhật trạng thái của cùng thiết bị.

## Điều khiển instance LDPlayer

- `LdPlayerInstanceService` dùng `ldconsole.exe` cạnh ADB LDPlayer; nếu không có thì thử `dnconsole.exe`.
- Service liệt kê tên bằng `ldconsole list`, rồi chạy `adb --name <name> --command get-serialno` để map đúng serial. Chỉ trả instance khi có đúng một tên khớp serial đã lưu; mơ hồ/không map được thì trả `Unsupported` và không gửi lệnh lifecycle.
- Mở/tắt dùng CLI chính thức `launch --name <name>`/`quit --name <name>`. Sau mở, chờ ADB xác nhận serial `device` tối đa 120 giây; sau tắt, chờ serial biến mất hoặc chuyển `offline` tối đa 45 giây.
- `list2`/`isrunning` không được dùng làm nguồn trạng thái runtime: trên máy phát triển chúng báo `stop` trong khi ADB vẫn thấy thiết bị online. ADB là nguồn xác nhận kết quả lifecycle.
- UI điều phối thao tác qua `DeviceOperationCoordinator` theo serial hiện tại, hoặc stable device key khi chưa có serial online. Chưa chạy kiểm chứng mở/tắt thật trên instance người dùng; build verify đã chạy.

## Ý nghĩa checkbox giả lập và chạy nền

- Checkbox cạnh mỗi giả lập (`AutoRequested`/`row.Selected`) là công tắc tổng cho automation của instance đó. Tắt công tắc tổng phải dừng/hủy automation đang chờ nhưng giữ cấu hình checkbox con. Master OFF chỉ cấu hình; khi master ON, dispatcher xét activity checkbox ON theo thứ tự hiển thị. Với `Làm nhiệm vụ ngày`, còn phải bật lựa chọn con `login`; nếu tắt thì không dispatch claim và log `Nhiệm vụ Đăng nhập:` bị dọn/ẩn. Claim đang chờ bị hủy khi tắt master, activity, lựa chọn login, xóa giả lập hoặc đóng app; kết quả/lỗi chỉ ghi nếu các công tắc vẫn bật. Task đã claimed bị bỏ qua; activity khác không tự thực hiện quest. `Tắt giả lập` vẫn là lệnh riêng trong menu.
- Mỗi lần mở AutoDock, công tắc tổng của mọi giả lập bắt buộc mặc định `OFF`; không phục hồi `AutoRequested=true` từ file đã lưu. Các checkbox chức năng con có thể giữ cấu hình đã lưu nhưng không được chạy cho tới khi người dùng bật công tắc tổng.
- Nếu instance đang tắt và người dùng bật công tắc tổng, app yêu cầu adapter tương ứng mở đúng BlueStacks/LDPlayer instance và chờ discovery ADB cập nhật; tác vụ game vẫn `Unsupported` vì chưa có connector/executor.
- Nút X/đóng AutoDock phải thoát tiến trình và dừng auto; nút thu nhỏ xuống khay mới giữ app và auto tiếp tục chạy nền. Nội dung UI/log phải nói rõ hai hành vi này.
- Chưa có reader/executor quest tổng quát. Daily-task path có task 1001 one-shot và task 1002 executor riêng. Task 1001 chỉ gọi khi master + activity ngày + child `login` ON; task 1002 chỉ chạy với child `summon-heroes` ON. Task 1002 dừng ở `>=2/2`, không bấm x10/claim reward; popup x1 tiếp tục chỉ dùng trong mode thẻ khi còn thiếu và đủ thẻ, có progress readback sau từng lượt. Activity/task khác và claim task khác vẫn `Unsupported`.
- Log phải phân biệt `đã bật cấu hình`, trạng thái runtime đã quan sát và `Unsupported/chưa chạy`. Không ghi “đang chạy” chỉ vì checkbox bật; khi thiếu connector phải báo thẳng là chưa chạy.
- Các thao tác runtime hiện được điều phối bất đồng bộ qua `DeviceOperationCoordinator` theo serial; chưa có session coordinator/executor nhiệm vụ riêng. Không chạy ADB/BlueStacks nặng trên UI thread.

## Lưu trữ

Project hiện chưa có dependency database. Với danh sách nhỏ ở chức năng đầu tiên, dùng JSON versioned, dễ kiểm tra và không thêm package ngoài. Ghi file theo cách an toàn: ghi file tạm cùng ổ đĩa, flush, rồi thay file đích; lỗi ghi phải giữ được file cũ và báo trạng thái cho UI. Không ghi lại file mỗi tick nếu dữ liệu không đổi. Chỉ chuyển sang SQLite khi journal hoặc nhiều module cần transaction/index chung.

## Build portable và chạy trên máy khác

- `build.cmd portable` publish `src/AutoDock/AutoDock.csproj` thành một file `bin/portable/AutoDock.exe` tự chứa .NET 10 Desktop Runtime (win-x64, single-file, nén, `SatelliteResourceLanguages=en`, build tạm ở `bin/.publish-stage` rồi xóa). Máy đích không cần cài .NET SDK/runtime; cần Windows 10/11 x64. Không bật `PublishTrimmed`/NativeAOT vì WinForms không hỗ trợ (đã thử trim báo `NETSDK1175`). Mọi agent dùng `build.cmd verify` hoặc `build.cmd verify test`, không build vào bản dùng thật khi AutoDock đang mở.
- `GameConnection/Services/AdbExecutableLocator.ResolveCandidates()` liệt kê ADB theo override/app folder/Android SDK/PATH/vendor ADB; `Resolve()` chọn ADB chính duy nhất. `MainForm.RefreshDevicesAsync` chỉ quét bằng ADB chính đó, không xoay vòng nhiều binary vì chúng dùng chung server cổng 5037 và khác phiên bản sẽ kill/restart server làm mất thiết bị. Ưu tiên Android SDK client trước ADB vendor để tránh BlueStacks HD-Adb cũ làm rớt serial qua restart server. `AdbDeviceService.ParseConnections` chỉ nhận dòng sau header có trạng thái ADB hợp lệ, bỏ qua thông báo server/daemon; `BlueStacksInstanceService` cũng probe qua ADB chính này. Provider được phân loại bằng metadata instance (`EmulatorProviderClassifier`: mapping instance LDPlayer đang chạy trước, rồi cấu hình BlueStacks, còn lại `Unknown`), không theo đường dẫn binary; mọi thao tác lifecycle/game và match hồ sơ đều dùng provider+serial/identity. Serial trùng giữa hãng không bao giờ bị gộp. `EmulatorControl/BlueStacksInstanceService` cũng đọc registry BlueStacks ở cả hai view 64-bit/WOW6432Node.
- Không bundle BlueStacks/HD-Player/ADB/driver vào bản portable. Muốn điều khiển giả lập, máy đích vẫn phải cài BlueStacks (và driver/ảo hóa của nó) hoặc có `adb.exe` tương thích; nếu không có ADB, app vẫn mở và báo lỗi quét ADB rõ ràng.

## Hướng phụ thuộc

```text
Danh sách thiết bị: DesktopUI -> DeviceResearch service -> GameConnection ADB discovery
Theo dõi nhiệm vụ (khi có connector): DesktopUI -> Session -> GameConnection reader -> DailyQuest -> UI
```

Domain models và state machine không phụ thuộc WinForms. `GameConnection` không phụ thuộc `DesktopUI`, `DailyQuest` hoặc kho danh sách nghiên cứu. UI chỉ hiển thị state/result và gửi yêu cầu qua service; không gọi executor hoặc shell ADB trực tiếp từ event handler. Tránh dependency vòng và tránh đưa logic nghiệp vụ vào `MainForm`.

## Quy trình khi agent thêm chức năng

1. Đọc tài liệu yêu cầu, kiến trúc, kế hoạch và phần hiện trạng trong file này.
2. Kiểm tra cây source hiện hành; nêu module sở hữu chức năng và các file dự kiến trước sửa. Source ứng dụng mới phải ở `src/AutoDock/<Module>/`, theo namespace `AutoDock.<Module>`; không dùng đường dẫn cũ `src/Models`.
3. Tách model/contract, service xử lý, adapter lưu trữ hoặc kết nối, rồi UI. Không tạo dữ liệu mẫu giả làm trạng thái live.
4. Với khả năng chưa được nhà phát hành hỗ trợ/xác minh, trả `Unsupported` kèm lý do; không bật nút thực thi như thể đã dùng được.
5. Giữ ADB ở vai trò transport/discovery. Không dùng macro, OCR, ảnh/pixel, tọa độ, accessibility/UI-tree scan để suy ra quest progress/completion hay thực hiện nhiệm vụ. Ngoại lệ UI hẹp theo yêu cầu người dùng gồm `CloseEventBanner`, `RestartAfterOtherDeviceLogin` và việc điều hướng thủ công để chép tên trong bảng daily quests vào catalog; không mở rộng các ngoại lệ này sang đọc quest state/gameplay.
6. Không sửa `archive/`, không đặt source trong `bin/` hoặc `obj/`, không tạo project app thứ hai. Không viết lại UI không liên quan khi chỉ thêm service/model.
7. Nêu file đã đổi, capability thật sự có, trạng thái còn thiếu và cách kiểm tra phù hợp. Không gọi build/test là đã chạy nếu chưa chạy.
8. Sau mọi nhiệm vụ, kể cả chỉ đọc/phân tích, append vào `doc/Agent-Handoff.md`: nền tảng/agent, mục tiêu, file đã đọc/sửa, kết quả, build/test đã chạy hay chưa và việc còn lại. Không xóa hoặc viết lại báo cáo của agent khác.

## Quy tắc ưu tiên cao nhất

CHẤT LƯỢNG > TỐC ĐỘ
ĐÚNG LOGIC > CODE NHANH
HIỂU DỰ ÁN > SỬA CODE TỰ TIỆN
BẢO TOÀN KIẾN TRÚC > VIẾT LẠI KHÔN CẦN THIẾT
KIỂM TRA THỰC TẾ > TỰ KHÁC ĐỊNH ĐÃ HOÀN THÀNH

Mọi thay đổi phải có lý do kỹ thuật rõ ràng, có thể giải thích và kiểm chứng được.
Luôn ưu tiên sự ổn định, tính nhất quán và khả năng bảo trì lâu dài của dự án.
Luôn trả lời tôi bằng tiếng Việt.
Giải thích code bằng tiếng Việt dễ hiểu.
Giải thích các lệnh Terminal trước khi chạy.
Khi có lỗi, giải thích nguyên nhân và cách sửa bằng tiếng Việt.
Tên biến, tên hàm và cú pháp code giữ nguyên tiếng Anh.
Không dùng thuật ngữ tiếng Anh nếu có thể giải thích bằng tiếng Việt.

