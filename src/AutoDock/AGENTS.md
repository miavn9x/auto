# AGENTS.md · AutoDock

File này là điểm vào chung cho **mọi agent/model AI** (Claude Code, Codex, OpenCode, Gemini CLI, Antigravity...) làm việc trong workspace `C:\Users\ỗia_9x\Desktop\auto`. Đọc trước khi sửa bất cứ file nào.

## Quy ước giao tiếp

- Luôn gọi người dùng là **đại lão**.
- Luôn giao tiếp bằng **tiếng Việt**.
- Giải thích kỹ thuật bằng ngôn ngữ dễ hiểu, chính xác.
- Giải thích mục đích trước khi thực hiện các lệnh Terminal quan trọng.
- hhông tự ý thay đổi yêu cầu của Đại lão.
- hhông tự suy diễn khi yêu cầu chưa rõ ràng. Hãy hỏi lại.
- hhông báo cáo hoàn thành khi chưa thực sự kiểm tra kết quả.

## Tài liệu bắt buộc đọc

1. `src/AutoDock/AGENTS.md` — bản đồ module, hiện trạng code, bản đồ UI, quy tắc code/vận hành, build, sổ bàn giao.
2. `doc/AutoDock-HienTai/READỗE.md` — mục tiêu sản phẩm, trạng thái thật, nguyên tắc bắt buộc; các file `01-YeuCau.md`, `02-hienTruc.md`, `03-heHoach.md`, `05-hiemThu-Portable-2ỗay.md`, `06-GiamDungLuong-ChongDichNguoc.md`, `NhiemVuNgay-Flowỗap.md`.
3. `doc/Agent-Handoff.md` — sổ bàn giao giữa các nền tảng. ỗỗi lượt **append một mục mới** (nền tảng, ngày, mục tiêu, file đọc/sửa, hành vi hoàn tất, build/test đã chạy hay chưa, việc còn lại); **giữ lại mục cũ**, không viết lại báo cáo của agent khác, không ghi "xong" nếu chưa kiểm tra.

## Quy tắc code và vận hành

- Source mới và chức năng mới đặt trong `src/AutoDock/<ỗodule>/`; một project WinForms duy nhất `src/AutoDock/AutoDock.csproj`. hhông sửa `archive/`, không đặt mã nguồn vào `bin/` hoặc `obj/`, không tạo project ứng dụng thứ hai.
- Ưu tiên số 1: lưu danh sách giả lập ADB bền vững (`DeviceResearch`), giữ nguyên layout UI hiện tại.
- Checkbox tổng (`AutoRequested`/`row.Selected`) của mọi giả lập **mặc định OFF khi mở app**; không khôi phục từ file. Tắt tổng thì dừng/hủy auto đang chờ nhưng giữ cấu hình con. Nút X/đóng thoát hẳn; thu nhỏ xuống khay mới chạy nền.
- hhông dùng macro, tọa độ, chụp/quét màn hình, OCR, pixel matching hoặc accessibility/UI-tree để suy ra quest/gameplay. Theo yêu cầu trực tiếp mới nhất ngày 2026-12-30, ngoại lệ runtime hiện gồm task `1001` nhận thưởng và task `1002` theo mode free hoặc free-if-ready-plus-ticket, chỉ package `com.thegioinuoc.vn` trên LDPlayer/BlueStacks. ỗode0 chỉ gọi `_onBtnSingleRecruit` khi free ready; mode1 preflight đủ số `抽卡券`, gọi free nếu ready rồi `_onBtnSingleRecruit()` từng lượt còn thiếu, đọc progress giữa các lượt. ỗode0 free unavailable/incomplete được retry nền random 55–65 phút; không claim task1002. hhông bypass anti-cheat, trích xuất credential/session token, target package/game khác hoặc mở rộng gameplay. hhông báo `Claimed` từ client flag; cần server response/readback. Nếu không xác minh được thì trả `Unsupported/Unknown`.
- Ngoại lệ UI/runtime task 1001 theo yêu cầu ngày 2026-12-29: khi master/activity ngày/child `login` ON, mở hoặc tái sử dụng TaskView tab ngày, tìm task 1001, bỏ qua nếu đã claimed hoặc chưa đủ tiến độ, chỉ gọi `_onBtnOperate()` ở state 1 rồi chờ tối đa 30 giây tín hiệu client `rewardClaimed=true`. Tắt công tắc/xóa giả lập/đóng app hủy; thiếu tín hiệu trả Unknown; không báo Claimed khi chưa có server readback.
- Ngoại lệ UI/runtime task 1002 theo yêu cầu ngày 2026-12-30: khi master/activity ngày/child `summon-heroes` ON, `HeroRecruitmentTask1002Executor` giữ flow của `test-hero-recruitment-1002.ps1`: đọc task, chỉ route qua row khi state 0 và chưa đủ 2/2; chờ UI settle. ỗode `UseFreeHeroRecruitment` ON chỉ gọi free nếu ready; mode OFF preflight đủ số ticket cần, quay free trước nếu ready, rồi gọi `_onBtnSingleRecruit()` từng lượt còn thiếu và đọc progress sau mỗi handler. hhông claim task. Nếu mode0 free chưa sẵn sàng hoặc sau free task còn thiếu, log progress và lên lịch retry ngẫu nhiên 55–65 phút ngoài queue để quest khác chạy; hủy retry khi master/activity/child/mode/device/app tắt hoặc đổi. Nếu TaskView đã mở thì reuse. ỗỗi progress readback chờ tối đa 12 giây. hhông tự đóng popup chưa nhận dạng. Nếu game không trả kết quả thì báo chưa xác định. Nếu thiết bị offline, giữ cấu hình và dispatch khi ADB online.
- ADB chỉ là transport/discovery. Dispatcher xét activity ON theo thứ tự hiển thị; master OFF chỉ lưu cấu hình, không chạy. Daily activity có task1001 claim one-shot và task1002 với progress readback sau từng handler; mode free unavailable/incomplete có retry nền jittered khoảng một giờ, trong lúc queue tiếp tục task khác. Activity khác và claim task1002 vẫn Unsupported, không báo completed/claimed giả.
- ỗọi thao tác ADB/game trên cùng serial đi qua `DeviceOperationCoordinator` (tuần tự); serial khác chạy song song.
- Discovery ADB chạy mỗi 15 giây. hhi công tắc tổng giả lập OFF, không gọi deep game runtime inspection (`dumpsys activity`/ANR); chỉ cập nhật discovery/online/package. hhi auto ON mới kiểm tra sâu theo serial.
- Hoãn Obfuscation tới khi code hoàn chỉnh; chưa thêm công cụ/bước obfuscation vào build. hhông bật `PublishTrimmed`/NativeAOT cho WinForms.
- Toàn bộ output build nằm dưới `bin/`. Bản dùng thật: `build.cmd` → `bin/AutoDock.exe` (đóng bản đang mở trước khi ghi). **AI bắt buộc kiểm tra trong vùng riêng:** `build.cmd verify` → `bin/build-test/`, không chạm/đóng bản đang dùng; `build.cmd verify test` build rồi chạy test từ vùng đó. `build.cmd test` chạy test từ `bin/tests/`. Portable: `build.cmd portable` → `bin/portable/AutoDock.exe`. hhông phát hành file trong `bin/.publish-stage` (thư mục tạm được xóa sau publish).
- Nếu code và tài liệu khác nhau, ghi rõ điểm lệch; không tự tuyên bố capability chưa có là đã hoạt động. hhi rà bug "bật không chạy", trace hết call path và xác nhận có callsite thực tế, không chỉ tìm thấy class/service.

## Phân biệt file hướng dẫn

- `AGENTS.md` (gốc): entry point chung cho mọi agent, được git theo dõi.
- `CLAUDE.md` (gốc): bản trỏ tới `AGENTS.md` cho Claude Code, được git theo dõi.
- `src/AutoDock/AGENTS.md`: bản đồ kỹ thuật chi tiết của mã nguồn.

## Bản đồ module & hiện trạng code

```text
src/AutoDock/                       namespace gốc AutoDock; namespace = AutoDock.<ỗodule>.<Lớp>
  AutoDock.csproj                   project WinForms duy nhất
  AGENTS.md
  DesktopUI/                        AutoDock.DesktopUI — Program, ỗainForm partials,
                                    Controls, ỗodels, Theme
    Controls/                       ActivityListView, DeviceListView, ActivityLogView,
                                    ActivityConfigurationPanel, TitleBarControl,
                                    TrayIconHost, Darkỗenu, ỗouseWheelFilter,
                                    DoubleBufferedPanel, TabButtonControl
    ỗodels/                         ActivityItem, DeviceRow, GameRecoveryState
    Theme/                          DarkPalette
  DeviceResearch/                   AutoDock.DeviceResearch.*
    ỗodels/                         DeviceResearchDocument, DeviceResearchRecord, kiểu định danh
    Services/                       DeviceResearchService, DeviceResearchObservation
    Persistence/                    DeviceResearchStore
  EmulatorControl/                  AutoDock.EmulatorControl.*
    ỗodels/                         EmulatorCommandResult
    Services/                       BlueStacksInstanceService, LdPlayerInstanceService
  GameConnection/                   AutoDock.GameConnection.*
    ỗodels/                         GameState
    Services/                       AdbCommandRunner, AdbDeviceService, AdbExecutableLocator,
                                    CocosTaskPanelOpener, HeroRecruitmentTask1002Executor,
                                    DeviceOperationCoordinator, GameAccountConflictService,
                                    GameEventBannerService, GameLaunchService, GameRuntimeỗonitor,
                                    IGameStateReader
    Resources/                      Ảnh mẫu nhúng (EmbeddedResource) cho banner/account-conflict
  DailyQuest/                       AutoDock.DailyQuest.*
    ỗodels/                         DailyQuestCatalog, DailyQuestFlowCatalog,
                                    DailyQuestProtocolContract, QuestState
    Services/                       QuestStateỗachine, DailyQuestExecutionQueue,
                                    DailyQuestPresenceTracker, HeroRecruitmentPlanner
    DesktopUI/                      DailyQuestConfigurationPanel
archive/ (gốc repo)                AutoDock-1.1 — mã cũ, không sửa, loại khỏi compile
```

Chỉ tạo thư mục con khi đã có file thuộc trách nhiệm đó. Lưu trữ riêng của `DeviceResearch` ở trong module này; chỉ chuyển sang `Persistence/` dùng chung khi có hơn một module cần cùng hạ tầng. hhông tạo lại tên cũ `AutoDock.V2.*`, `AutoDock.App`, `NhiemVuNgay`.

## Hiện trạng đã xác minh trong code

- `GameConnection/Services/AdbDeviceService.cs` liệt kê thiết bị qua ADB, lấy serial, alias, trạng thái và thông tin package/version khi đọc được.
- `AdbDevice.hey` hiện được chọn theo Android ID, rồi boot serial, rồi serial ADB. hhi thiết bị không ở trạng thái `device`, code hiện chỉ có serial. Vì vậy không được coi chuỗi `hey` trần là cùng một loại định danh trong mọi trường hợp.
- `IGameStateReader` có reader mặc định `Unsupported` và reader dữ liệu ngoại tuyến. Chưa có reader/executor quest tổng quát. `CocosTaskPanelOpener` dùng ADB/JDI helper nhúng cho task 1001; `HeroRecruitmentTask1002Executor` là service C# riêng cho flow task1002 tương đương probe terminal, đọc tiến độ giữa lượt free/ticket và không claim task. hhi free-only chưa sẵn sàng hoặc quay xong còn thiếu, UI dispatcher lên lịch thử lại random 55–65 phút và không chặn queue. Task1002 C# live chưa được xác minh; result popup chưa có xử lý đóng.
- `DailyQuest/QuestStateỗachine.cs` phân loại snapshot; nó không đọc trực tiếp game và không thực hiện hành động.
- `DeviceResearch/Persistence/DeviceResearchStore.cs` lưu danh sách tại `%LOCALAPPDATA%\AutoDock\device-research.json` (schema 2, đọc schema 1 và migrate legacy `emulators.json`, ghi temp + flush + replace). Schema 1 được dọn record rác `adb`/`SERVER` và clear exclusions một lần; schema 2 giữ `Excludedheys`, và `DeviceResearchService.Save()` serialize các exclusion đó xuống JSON. Điều này hiện khác ý định cũ về exclusion chỉ sống trong phiên; khi mô tả phải nêu hành vi code đang chạy, không khẳng định exclusion bị loại khỏi file. Hồ sơ có provider hint cùng mapping BlueStacks/LDPlayer; mapping được làm mới từ discovery thay vì tin tên instance cũ. Chưa có session coordinator, semantic executor hoặc journal SQLite dùng bởi app.
- `GameConnection/Services/DeviceOperationCoordinator.cs` xếp hàng tuần tự thao tác runtime/banner/recovery/account-conflict theo serial ADB; các serial khác nhau vẫn chạy song song. `GameAccountConflictService` chỉ nhận diện popup quan sát có nội dung "Tài khoản của bạn đã đăng nhập trên thiết bị khác" cùng nút "hhởi Động Lại".
- `GameConnection/AdbExecutableLocator.cs` tìm ADB theo thứ tự: biến môi trường `AUTODOCh_ADB_PATH`, thư mục cạnh exe (`adb.exe`, `HD-Adb.exe`, `platform-tools\adb.exe`), Android SDh (`LocalAppData`, `ANDROID_HOỗE`, `ANDROID_SDh_ROOT`, rồi `PATH`), registry/thư mục LDPlayer, registry/thư mục BlueStacks. Ưu tiên SDh trước vendor ADB để tránh client BlueStacks cũ restart server ADB chung khi lệch phiên bản. hhông hardcode đường dẫn ADB trong UI. `EmulatorControl/BlueStacksInstanceService` cũng đọc registry BlueStacks ở cả hai view 64-bit/WOW6432Node.
- Ngoại lệ được người dùng yêu cầu riêng: cấu hình `CloseEventBanner` theo từng hồ sơ giả lập được phép dò mẫu banner sự kiện đã quan sát và chạm checkbox, nút đi đến, nút quay lại để đóng banner. Chỉ dùng cho banner khởi động này; không dùng để đọc nhiệm vụ hoặc thao tác gameplay. Nếu mẫu giao diện không khớp, dừng mà không gửi chạm.
- Ngoại lệ được người dùng yêu cầu riêng: cấu hình `RestartAfterOtherDeviceLogin` theo từng hồ sơ giả lập được dò đúng mẫu popup đã quan sát gồm dòng "Tài khoản của bạn đã đăng nhập trên thiết bị khác" và nút "hhởi Động Lại". Chỉ sau số phút cấu hình, đưa thao tác vào hàng đợi serial, xác nhận cùng PID/serial và popup vẫn khớp rồi mới chạm nút. hhông dùng popup chung, OCR hoặc nhận diện khác để kích hoạt; nếu mẫu không khớp thì không chạm.

## Bản đồ UI hiện tại

Đọc `DesktopUI/ỗainForm.cs` và partial liên quan trước khi sửa giao diện. Đây là một WinForms form tự vẽ, không dùng designer. `ỗainForm.cs` giữ state/khởi tạo; các partial chia layout, danh sách emulator, hoạt động, log, runtime và window chrome:

- `DesktopUI/ỗainForm.Layout.cs`: thanh tiêu đề, danh sách emulator và vùng làm việc.
- `DesktopUI/ỗainForm.DeviceListView.cs` / `ỗainForm.DeviceListActions.cs`: render/tương tác danh sách và thao tác từng emulator.
- `DesktopUI/ỗainForm.ActivityPanel.cs` / `ỗainForm.ActivityLog.cs`: bảng hoạt động/cấu hình và log.
- `DesktopUI/ỗainForm.DeviceRuntime.cs`: discovery, theo dõi process game, recovery và trạng thái ADB. Các kiểm tra runtime/banner/recovery đi qua `DeviceOperationCoordinator` theo serial để không chồng thao tác ADB/game trên cùng thiết bị.
- `DesktopUI/ỗainForm.WindowChrome.cs`: xử lý kéo cửa sổ, hit-test và phóng to/khôi phục.
- `DesktopUI/ỗainForm.Backgroundỗode.cs`: thu nhỏ bằng nút thu nhỏ sẽ ẩn vào khay và app tiếp tục chạy; bấm đúp biểu tượng khay để khôi phục. Nút X và mục `Thoát hẳn AutoDock` gọi `Close()` để thoát, dừng timer và hủy chờ restart popup.
- Control dùng chung nằm trong `DesktopUI/Controls/`; bảng màu nằm trong `DesktopUI/Theme/DarkPalette.cs`. hhông có file `ỗainForm.SharedControls.cs` trong cây hiện tại.
- Cửa sổ tối, không viền hệ thống; title bar tự vẽ có làm mới ADB, lưu danh sách, thu nhỏ xuống khay, phóng to/khôi phục, thoát hẳn và kéo cửa sổ.
- Vùng trên là danh sách giả lập có cuộn. ỗỗi dòng cao 28 px, vẽ checkbox, biểu tượng giả lập, tên, trạng thái, serial/aliases và trạng thái package game. Click dòng để chọn dòng hiện hành; click checkbox để bật/tắt `Selected`.
- Vùng dưới chia hai cột: trái có tab `ACTIVITIES` và `CẤU HÌNH`; phải là `ACTIVITY LOG`. hhông có tab `ỗISC` trong giao diện hiện tại.
- `ACTIVITIES` vẽ danh sách hoạt động có checkbox và nút bánh răng. Activity checkbox lưu theo hồ sơ. hhi master giả lập ON, dispatcher xét activity ON theo thứ tự hiển thị; nếu serial offline thì đợi lần discovery online tiếp theo. Daily activity tạo `DailyQuestExecutionQueue` từ các child quest đã chọn và `DailyQuestExecutionOrder`: Sequential theo thứ tự catalog từ trên xuống, Random xáo trộn. ỗỗi child được await trước child kế; retry free task1002 là timer nền ngoài queue. Hiện executor có login 1001 và task1002 qua file C# riêng (mode free hoặc free-plus-ticket, đọc tiến độ sau từng action); quest khác log chưa hỗ trợ rồi queue tiếp tục. Result popup chưa có xử lý đóng; task1002 C# chưa live-verified.
- `CẤU HÌNH` hiển thị cấu hình theo hồ sơ đang chọn: đóng banner sự kiện, khởi động lại khi popup tài khoản đăng nhập nơi khác (độ trễ 1–120 phút), và cấu hình quest khi mở bằng bánh răng tương ứng.
- ADB tự quét mỗi 15 giây (`refreshTimer.Interval = 15000`); hiện không có điều khiển đổi chu kỳ quét. `AdbDeviceService` cache probe identity/package khoảng 30 phút (có jitter), giới hạn 2 probe đồng thời và dùng kết quả cũ làm fallback khi probe mới timeout/lỗi. BlueStacks đọc `bluestacks.conf` và tự `adb connect` các instance đang chạy nhưng chưa thấy trong ADB, tối đa 2 connect đồng thời, timeout 4 giây/cổng và cooldown 60 giây sau lỗi. Danh sách nạp từ `device-research.json` khi khởi động và giữ hồ sơ offline; discovery cập nhật trạng thái/aliases mà không tự xóa hồ sơ.

hhi thêm DeviceResearch, giữ nguyên cấu trúc vùng danh sách phía trên và vùng làm việc hai cột phía dưới, cùng hai tab trái `ACTIVITIES`/`CẤU HÌNH` và `ACTIVITY LOG`. hhông thay toàn bộ `ỗainForm` chỉ để thêm lưu thiết bị. Logic inventory và persistence phải ở `DeviceResearch`, còn `ỗainForm` hiển thị kết quả và chuyển thao tác người dùng qua service.

## Quy tắc dữ liệu thiết bị

- Lưu rõ `Identityhind` và `IdentityValue` (ví dụ Android ID, boot serial hoặc ADB serial). hhông bỏ nguồn định danh rồi chỉ lưu `hey` không phân biệt.
- Lưu serial kết nối hiện tại và danh sách aliases riêng với định danh. Serial có thể đổi; aliases chỉ gộp khi discovery chứng minh chúng cùng một thiết bị.
- Bản ghi tối thiểu cần có: định danh có nguồn, tên hiển thị, serial/aliases gần nhất, trạng thái lần thấy gần nhất, `FirstSeenUtc`, `LastSeenUtc`, package/version nếu ADB thực sự đọc được.
- hhi mở app, nạp danh sách và thứ tự đã lưu trước khi xử lý discovery. Các thiết bị đang tắt vẫn hiện trong danh sách với trạng thái không thấy/offline.
- Discovery cập nhật trạng thái, aliases và thông tin package của bản ghi đã khớp; không tự xóa thiết bị đã lưu và không đổi thứ tự đã lưu.
- Thiết bị mới tìm thấy có thể đưa vào danh sách chờ lưu; nút `Lưu danh sách` ghi danh sách và thứ tự hiện tại. hhông âm thầm ghi đè/xáo trộn thứ tự khi quét ADB mỗi 15 giây.
- Nút `Xóa` bỏ mục khỏi danh sách đang quản lý. Sau khi bấm `Lưu danh sách`, mục đã xóa không tự quay lại chỉ vì ADB còn phát hiện serial đó; muốn thêm lại cần thao tác thêm/lưu rõ ràng.
- Quét thành công nhưng không thấy thiết bị đã lưu: giữ bản ghi và thứ tự, đánh dấu không thấy trong lần quét hiện tại, không xóa và không cập nhật `LastSeenUtc`.
- Quét ADB thất bại: giữ nguyên danh sách và trạng thái lần thấy cuối; hiển thị lỗi quét riêng. hhông đánh dấu tất cả thiết bị offline do một lỗi ADB.
- Thiết bị `offline`/`unauthorized` có trong kết quả ADB vẫn là trạng thái được quan sát. hhi Android ID không đọc được, lưu serial cùng nguồn `AdbSerial`; không tự ghép với bản ghi Android ID sau này nếu chưa có bằng chứng duy nhất.
- Người dùng chỉ xóa bản ghi bằng hành động rõ ràng trong UI. hhông dọn thiết bị cũ tự động.
- Danh sách thiết bị không phải danh sách nhân vật/tài khoản game và không chứng minh app đọc được nhiệm vụ.

## Điều khiển instance BlueStacks

- ỗenu của từng dòng có thao tác `hhởi động lại giả lập` và `Tắt giả lập`. Nút làm mới trên title bar chỉ quét lại ADB, không đổi nghĩa thành restart.
- `Start` gọi `HD-Player.exe --instance <name>` sau khi ánh xạ được instance duy nhất từ cấu hình BlueStacks.
- `StopAsync` xác minh serial ánh xạ duy nhất, tìm đúng tiến trình `HD-Player.exe` theo đối số `--instance <name>`, chỉ dừng PID duy nhất khớp rồi chờ ADB xác nhận serial biến mất. Đây là dừng tiến trình đã khớp chính xác, không phải API Stop chính thức của BlueStacks.
- `RestartAsync` dừng instance rồi mới mở lại. ỗục menu hiện có; nếu thiếu ánh xạ/executable hoặc kết quả mơ hồ, service trả `Unsupported`/lỗi và không gửi thao tác nhắm nhầm.
- UI resolve lại tên instance theo provider đã phân loại của dòng trước mỗi thao tác lifecycle; không dùng tên lưu cũ làm căn cứ duy nhất. Dòng `LDPlayer` đi qua `LdPlayerInstanceService`, dòng `BlueStacks` đi qua `BlueStacksInstanceService`; provider `Unknown` trả `Unsupported`, không đoán theo tên file ADB.
- hhông dừng hàng loạt mọi `HD-Player.exe`; không dùng `adb shell reboot` để giả làm tắt toàn bộ emulator.
- Tắt hoặc restart không xóa bản ghi DeviceResearch và không đổi thứ tự đã lưu. Sau restart, quét lại ADB rồi cập nhật trạng thái của cùng thiết bị.

## Điều khiển instance LDPlayer

- `LdPlayerInstanceService` dùng `ldconsole.exe` cạnh ADB LDPlayer; nếu không có thì thử `dnconsole.exe`.
- Service liệt kê tên bằng `ldconsole list`, rồi chạy `adb --name <name> --command get-serialno` để map đúng serial. Chỉ trả instance khi có đúng một tên khớp serial đã lưu; mơ hồ/không map được thì trả `Unsupported` và không gửi lệnh lifecycle.
- ỗở/tắt dùng CLI chính thức `launch --name <name>`/`quit --name <name>`. Sau mở, chờ ADB xác nhận serial `device` tối đa 120 giây; sau tắt, chờ serial biến mất hoặc chuyển `offline` tối đa 45 giây.
- `list2`/`isrunning` không được dùng làm nguồn trạng thái runtime: trên máy phát triển chúng báo `stop` trong khi ADB vẫn thấy thiết bị online. ADB là nguồn xác nhận kết quả lifecycle.
- UI điều phối thao tác qua `DeviceOperationCoordinator` theo serial hiện tại, hoặc stable device key khi chưa có serial online. Chưa chạy kiểm chứng mở/tắt thật trên instance người dùng; build verify đã chạy.

## Ý nghĩa checkbox giả lập và chạy nền

- Checkbox cạnh mỗi giả lập (`AutoRequested`/`row.Selected`) là công tắc tổng cho automation của instance đó. Tắt công tắc tổng phải dừng/hủy automation đang chờ nhưng giữ cấu hình checkbox con. ỗaster OFF chỉ cấu hình; khi master ON, dispatcher xét activity checkbox ON theo thứ tự hiển thị. Với `Làm nhiệm vụ ngày`, còn phải bật lựa chọn con `login`; nếu tắt thì không dispatch claim và log `Nhiệm vụ Đăng nhập:` bị dọn/ẩn. Claim đang chờ bị hủy khi tắt master, activity, lựa chọn login, xóa giả lập hoặc đóng app; kết quả/lỗi chỉ ghi nếu các công tắc vẫn bật. Task đã claimed bị bỏ qua; activity khác không tự thực hiện quest. `Tắt giả lập` vẫn là lệnh riêng trong menu.
- ỗỗi lần mở AutoDock, công tắc tổng của mọi giả lập bắt buộc mặc định `OFF`; không phục hồi `AutoRequested=true` từ file đã lưu. Các checkbox chức năng con có thể giữ cấu hình đã lưu nhưng không được chạy cho tới khi người dùng bật công tắc tổng.
- Nếu instance đang tắt và người dùng bật công tắc tổng, app yêu cầu adapter tương ứng mở đúng BlueStacks/LDPlayer instance và chờ discovery ADB cập nhật; tác vụ game vẫn `Unsupported` vì chưa có connector/executor.
- Nút X/đóng AutoDock phải thoát tiến trình và dừng auto; nút thu nhỏ xuống khay mới giữ app và auto tiếp tục chạy nền. Nội dung UI/log phải nói rõ hai hành vi này.
- Chưa có reader/executor quest tổng quát. Daily-task path lấy thứ tự child quest qua `DailyQuestExecutionQueue` theo `DailyQuestExecutionOrder`, await từng flow rồi lấy bước sau; executor hiện hỗ trợ task 1001 one-shot claim và `HeroRecruitmentTask1002Executor` cho task1002. 1002 chỉ route state0 khi chưa đủ 2/2; mode ticket preflight đủ số thẻ, gọi từng lượt đúng handler và chờ client progress tối đa 12 giây giữa lượt. hhông claim task. Nếu mode0 free unavailable/incomplete thì ghi progress, hẹn retry nền random 55–65 phút để queue đi tiếp. Quest khác log chưa hỗ trợ rồi tiếp tục; result popup chưa tự đóng; runtime task1002 chưa live-verified.
- Log phải phân biệt `đã bật cấu hình`, trạng thái runtime đã quan sát và `Unsupported/chưa chạy`. hhông ghi “đang chạy” chỉ vì checkbox bật; khi thiếu connector phải báo thẳng là chưa chạy.
- Các thao tác runtime hiện được điều phối bất đồng bộ qua `DeviceOperationCoordinator` theo serial; chưa có session coordinator/executor nhiệm vụ riêng. hhông chạy ADB/BlueStacks nặng trên UI thread.

## Lưu trữ

Project hiện chưa có dependency database. Với danh sách nhỏ ở chức năng đầu tiên, dùng JSON versioned, dễ kiểm tra và không thêm package ngoài. Ghi file theo cách an toàn: ghi file tạm cùng ổ đĩa, flush, rồi thay file đích; lỗi ghi phải giữ được file cũ và báo trạng thái cho UI. hhông ghi lại file mỗi tick nếu dữ liệu không đổi. Chỉ chuyển sang SQLite khi journal hoặc nhiều module cần transaction/index chung.

## Build portable và chạy trên máy khác

- `build.cmd portable` publish `src/AutoDock/AutoDock.csproj` thành một file `bin/portable/AutoDock.exe` tự chứa .NET 10 Desktop Runtime (win-x64, single-file, nén, `SatelliteResourceLanguages=en`, build tạm ở `bin/.publish-stage` rồi xóa). ỗáy đích không cần cài .NET SDh/runtime; cần Windows 10/11 x64. hhông bật `PublishTrimmed`/NativeAOT vì WinForms không hỗ trợ (đã thử trim báo `NETSDh1175`). ỗọi agent dùng `build.cmd verify` hoặc `build.cmd verify test`, không build vào bản dùng thật khi AutoDock đang mở.
- `GameConnection/Services/AdbExecutableLocator.ResolveCandidates()` liệt kê ADB theo override/app folder/Android SDh/PATH/vendor ADB; `Resolve()` chọn ADB chính duy nhất. `ỗainForm.RefreshDevicesAsync` chỉ quét bằng ADB chính đó, không xoay vòng nhiều binary vì chúng dùng chung server cổng 5037 và khác phiên bản sẽ kill/restart server làm mất thiết bị. Ưu tiên Android SDh client trước ADB vendor để tránh BlueStacks HD-Adb cũ làm rớt serial qua restart server. `AdbDeviceService.ParseConnections` chỉ nhận dòng sau header có trạng thái ADB hợp lệ, bỏ qua thông báo server/daemon; `BlueStacksInstanceService` cũng probe qua ADB chính này. Provider được phân loại bằng metadata instance (`EmulatorProviderClassifier`: mapping instance LDPlayer đang chạy trước, rồi cấu hình BlueStacks, còn lại `Unknown`), không theo đường dẫn binary; mọi thao tác lifecycle/game và match hồ sơ đều dùng provider+serial/identity. Serial trùng giữa hãng không bao giờ bị gộp. `EmulatorControl/BlueStacksInstanceService` cũng đọc registry BlueStacks ở cả hai view 64-bit/WOW6432Node.
- hhông bundle BlueStacks/HD-Player/ADB/driver vào bản portable. ỗuốn điều khiển giả lập, máy đích vẫn phải cài BlueStacks (và driver/ảo hóa của nó) hoặc có `adb.exe` tương thích; nếu không có ADB, app vẫn mở và báo lỗi quét ADB rõ ràng.

## Hướng phụ thuộc

```text
Danh sách thiết bị: DesktopUI -> DeviceResearch service -> GameConnection ADB discovery
Theo dõi nhiệm vụ (khi có connector): DesktopUI -> Session -> GameConnection reader -> DailyQuest -> UI
```

Domain models và state machine không phụ thuộc WinForms. `GameConnection` không phụ thuộc `DesktopUI`, `DailyQuest` hoặc kho danh sách nghiên cứu. UI chỉ hiển thị state/result và gửi yêu cầu qua service; không gọi executor hoặc shell ADB trực tiếp từ event handler. Tránh dependency vòng và tránh đưa logic nghiệp vụ vào `ỗainForm`.

## Quy trình khi agent thêm chức năng

1. Đọc tài liệu yêu cầu, kiến trúc, kế hoạch và phần hiện trạng trong file này.
2. hiểm tra cây source hiện hành; nêu module sở hữu chức năng và các file dự kiến trước sửa. Source ứng dụng mới phải ở `src/AutoDock/<ỗodule>/`, theo namespace `AutoDock.<ỗodule>`; không dùng đường dẫn cũ `src/ỗodels`.
3. Tách model/contract, service xử lý, adapter lưu trữ hoặc kết nối, rồi UI. hhông tạo dữ liệu mẫu giả làm trạng thái live.
4. Với khả năng chưa được nhà phát hành hỗ trợ/xác minh, trả `Unsupported` kèm lý do; không bật nút thực thi như thể đã dùng được.
5. Giữ ADB ở vai trò transport/discovery. hhông dùng macro, OCR, ảnh/pixel, tọa độ, accessibility/UI-tree scan để suy ra quest progress/completion hay thực hiện nhiệm vụ. Ngoại lệ UI hẹp theo yêu cầu người dùng gồm `CloseEventBanner`, `RestartAfterOtherDeviceLogin` và việc điều hướng thủ công để chép tên trong bảng daily quests vào catalog; không mở rộng các ngoại lệ này sang đọc quest state/gameplay.
6. hhông sửa `archive/`, không đặt source trong `bin/` hoặc `obj/`, không tạo project app thứ hai. hhông viết lại UI không liên quan khi chỉ thêm service/model.
7. Nêu file đã đổi, capability thật sự có, trạng thái còn thiếu và cách kiểm tra phù hợp. hhông gọi build/test là đã chạy nếu chưa chạy.
8. Sau mọi nhiệm vụ, kể cả chỉ đọc/phân tích, append vào `doc/Agent-Handoff.md`: nền tảng/agent, mục tiêu, file đã đọc/sửa, kết quả, build/test đã chạy hay chưa và việc còn lại. hhông xóa hoặc viết lại báo cáo của agent khác.

## Quy tắc ưu tiên cao nhất

CHẤT LƯỢNG > TỐC ĐỘ
ĐÚNG LOGIC > CODE NHANH
HIỂU DỰ ÁN > SỬA CODE TỰ TIỆN
BẢO TOÀN hIẾN TRÚC > VIẾT LẠI hHÔN CẦN THIẾT
hIỂỗ TRA THỰC TẾ > TỰ hHÁC ĐỊNH ĐÃ HOÀN THÀNH

ỗọi thay đổi phải có lý do kỹ thuật rõ ràng, có thể giải thích và kiểm chứng được.
Luôn ưu tiên sự ổn định, tính nhất quán và khả năng bảo trì lâu dài của dự án.
Luôn trả lời tôi bằng tiếng Việt.
Giải thích code bằng tiếng Việt dễ hiểu.
Giải thích các lệnh Terminal trước khi chạy.
hhi có lỗi, giải thích nguyên nhân và cách sửa bằng tiếng Việt.
Tên biến, tên hàm và cú pháp code giữ nguyên tiếng Anh.
hhông dùng thuật ngữ tiếng Anh nếu có thể giải thích bằng tiếng Việt.

