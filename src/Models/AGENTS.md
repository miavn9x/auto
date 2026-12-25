# Hướng dẫn OpenCode phát triển AutoDock

Tài liệu này áp dụng cho toàn bộ mã trong `src/Models`. Đọc cùng `doc/AutoDock-HienTai/01-YeuCau.md`, `02-KienTruc.md` và `03-KeHoach.md` trước khi thêm chức năng. Nếu code và tài liệu khác nhau, ghi rõ điểm lệch trong kế hoạch; không tự tuyên bố capability chưa có là đã hoạt động.

## Phạm vi và cấu trúc

Mọi mã nguồn ứng dụng đang phát triển nằm dưới `src/Models`, trong một project WinForms duy nhất là `AutoDock.csproj`. Mỗi chức năng có một thư mục gốc riêng; không đưa mã nguồn sang `archive`, `bin` hoặc tạo project ứng dụng thứ hai.

```text
src/Models/
  DeviceResearch/       Danh sách thiết bị giả lập đã lưu — chức năng ưu tiên đầu tiên
    Models/             Bản ghi thiết bị và kiểu định danh
    Services/           Hợp nhất kết quả ADB với danh sách đã lưu
    Persistence/        Đọc/ghi danh sách bền vững
  EmulatorControl/     Lệnh khởi động lại/tắt đúng một instance BlueStacks
    Models/             Định danh instance và kết quả lệnh
    Services/           Điều phối thao tác theo đúng instance
    BlueStacks/         Adapter lệnh được xác minh cho BlueStacks cục bộ
  GameConnection/       ADB discovery, điều phối thao tác theo serial và contract đọc trạng thái game
  NhiemVuNgay/          Model, kiểm tra và state machine nhiệm vụ
  Session/              Điều phối phiên/nhân vật; chỉ tạo khi bắt đầu triển khai
  Persistence/          Hạ tầng lưu trữ dùng chung; chỉ tạo khi nhiều module thực sự cần
  DesktopUI/            WinForms, điều khiển hiển thị và nối service với UI
  Legacy/               Mã lịch sử, không sửa để làm chức năng mới, không compile
  obj/                  MSBuild tạo tự động; không đặt mã nguồn thủ công
  AutoDock.csproj
```

Chỉ tạo thư mục con khi đã có file thuộc trách nhiệm đó. Lưu trữ riêng của `DeviceResearch` ở trong module này; chỉ chuyển sang `Persistence/` dùng chung khi có hơn một module cần cùng hạ tầng.

## Hiện trạng đã xác minh trong code

- `GameConnection/AdbDeviceService.cs` liệt kê thiết bị qua ADB, lấy serial, alias, trạng thái và thông tin package/version khi đọc được.
- `AdbDevice.Key` hiện được chọn theo Android ID, rồi boot serial, rồi serial ADB. Khi thiết bị không ở trạng thái `device`, code hiện chỉ có serial. Vì vậy không được coi chuỗi `Key` trần là cùng một loại định danh trong mọi trường hợp.
- `IGameStateReader` có reader mặc định `Unsupported` và reader dữ liệu ngoại tuyến. Chưa có connector game đã xác minh.
- `NhiemVuNgay/QuestStateMachine.cs` phân loại snapshot; nó không đọc trực tiếp game và không thực hiện hành động.
- Chưa có kho danh sách thiết bị bền vững, session coordinator, semantic executor hoặc journal SQLite dùng bởi app.
- `GameConnection/DeviceOperationCoordinator.cs` xếp hàng tuần tự thao tác runtime/banner/recovery/account-conflict theo serial ADB; các serial khác nhau vẫn chạy song song. `GameAccountConflictService` chỉ nhận diện popup đã quan sát có nội dung "Tài khoản của bạn đã đăng nhập trên thiết bị khác" cùng nút "Khởi Động Lại".
- `Legacy/` chứa mã lịch sử gồm công nghệ đã loại khỏi bản hiện tại. `AutoDock.csproj` loại `Legacy/**/*.cs` khỏi compile. Không copy macro, OCR, xử lý ảnh, thao tác tọa độ hoặc quét UI cũ vào module mới.
- Ngoại lệ được người dùng yêu cầu riêng: cấu hình `CloseEventBanner` theo từng hồ sơ giả lập được phép dò mẫu banner sự kiện đã quan sát và chạm checkbox, nút đi đến, nút quay lại để đóng banner. Chỉ dùng cho banner khởi động này; không dùng để đọc nhiệm vụ hoặc thao tác gameplay. Nếu mẫu giao diện không khớp, dừng mà không gửi chạm.
- Ngoại lệ được người dùng yêu cầu riêng: cấu hình `RestartAfterOtherDeviceLogin` theo từng hồ sơ giả lập được dò đúng mẫu popup đã quan sát gồm dòng "Tài khoản của bạn đã đăng nhập trên thiết bị khác" và nút "Khởi Động Lại". Chỉ sau số phút cấu hình, đưa thao tác vào hàng đợi serial, xác nhận cùng PID/serial và popup vẫn khớp rồi mới chạm nút. Không dùng popup chung, OCR hoặc nhận diện khác để kích hoạt; nếu mẫu không khớp thì không chạm.
- Ngoại lệ theo yêu cầu người dùng: mở bảng Nhiệm Vụ Hàng Ngày để ghi thủ công tên quest vào `DailyQuestCatalog` và hiển thị checkbox cấu hình. Không dùng danh sách tên này làm bằng chứng tiến độ/hoàn thành, không nhận thưởng hay tự thực hiện nhiệm vụ; phần đọc state/executor vẫn Unsupported nếu chưa có connector hợp lệ.

## Bản đồ UI hiện tại

Đọc `DesktopUI/MainForm.cs` và partial liên quan trước khi sửa giao diện. Đây là một WinForms form tự vẽ, không dùng designer. `MainForm.cs` giữ state/khởi tạo; các partial chia layout, danh sách emulator, hoạt động, log, runtime và window chrome:

- `DesktopUI/MainForm.Layout.cs`: thanh tiêu đề, danh sách emulator và vùng làm việc.
- `DesktopUI/MainForm.DeviceListView.cs` / `MainForm.DeviceListActions.cs`: render/tương tác danh sách và thao tác từng emulator.
- `DesktopUI/MainForm.ActivityPanel.cs` / `MainForm.ActivityLog.cs`: bảng hoạt động/cấu hình và log.
- `DesktopUI/MainForm.DeviceRuntime.cs`: discovery, theo dõi process game, recovery và trạng thái ADB. Các kiểm tra runtime/banner/recovery đi qua `DeviceOperationCoordinator` theo serial để không chồng thao tác ADB/game trên cùng thiết bị.
- `DesktopUI/MainForm.WindowChrome.cs` / `MainForm.SharedControls.cs`: chrome cửa sổ và control dùng chung.
- `DesktopUI/MainForm.BackgroundMode.cs`: icon khay hệ thống; thu nhỏ/đóng cửa sổ thì ẩn xuống khay nhưng timer quét ADB và auto vẫn chạy; bấm đúp icon khay để mở lại, menu chuột phải có `Thoát hẳn AutoDock`.

- Cửa sổ tối, không viền hệ thống; title bar tự vẽ có làm mới ADB, thu nhỏ (ẩn xuống khay), phóng to/khôi phục, đóng (ẩn xuống khay) và kéo cửa sổ.
- Vùng trên là danh sách giả lập có cuộn. Mỗi dòng cao 28 px, vẽ checkbox, biểu tượng BlueStacks, tên, trạng thái, serial/aliases và trạng thái package game. Click dòng để chọn dòng hiện hành; click checkbox để bật/tắt `Selected`.
- Vùng dưới chia hai cột: trái có tab `ACTIVITIES`/`MISC`; phải là `ACTIVITY LOG`.
- `ACTIVITIES` hiện chỉ có bốn mục placeholder: đọc nhiệm vụ ngày, theo dõi tiến độ nền, tự làm mục tiêu, nhận thưởng. Toggle và hộp cài đặt hiện chỉ đổi trạng thái UI/chu kỳ quét ADB; chúng không chạy thao tác game.
- `MISC` hiện là thông tin tĩnh về ADB, khoảng làm mới, chạy nền và nguồn nhiệm vụ.
- ADB tự quét mỗi 5 giây; hộp cài đặt cho phép đổi khoảng 2–60 giây. Danh sách `rows` hiện ở bộ nhớ; mỗi lần quét thành công, thiết bị không còn xuất hiện sẽ bị bỏ khỏi danh sách. Chưa có danh sách thiết bị lưu bền vững.

Khi thêm DeviceResearch, giữ nguyên cấu trúc hai vùng dưới và các tab hiện có. Tích hợp danh sách đã lưu theo cách rõ ràng, không xóa Activity Log/MISC hoặc thay toàn bộ `MainForm` chỉ để thêm lưu thiết bị. Logic inventory và persistence phải ở `DeviceResearch`, còn `MainForm` chỉ hiển thị kết quả và chuyển thao tác người dùng qua service.

## Ưu tiên số 1: danh sách nghiên cứu thiết bị giả lập

Chức năng đầu tiên cần triển khai là danh sách giả lập nghiên cứu có thứ tự, nạp lại khi mở app và còn nguyên dù giả lập đang tắt.

Đây là thứ tự ưu tiên triển khai mới do người dùng chốt; nó đặt danh sách thiết bị trước các gate triển khai trong tài liệu hiện tại. Nó không thay đổi tiêu chí sản phẩm về connector game đã xác minh, không biến ADB thành nguồn quest state và không cho phép tuyên bố đọc/chạy nhiệm vụ khi capability đó chưa có.

### Trách nhiệm theo lớp

- `DeviceResearch/Models/`: bản ghi thiết bị đã lưu, kiểu nguồn định danh và trạng thái hiện diện. Không chứa control WinForms hoặc lệnh ADB.
- `DeviceResearch/Services/`: nạp kết quả discovery, đối chiếu định danh, cập nhật hiện diện của bản ghi đã lưu và giữ thiết bị đã lưu nhưng hiện không thấy.
- `DeviceResearch/Persistence/`: contract kho và phần đọc/ghi file. Dữ liệu runtime được lưu tại `%LOCALAPPDATA%\AutoDock\device-research.json`; đây là dữ liệu app, không phải mã nguồn.
- `GameConnection/AdbDeviceService.cs`: chỉ discovery/diagnostic ADB. Không để service này tự ghi file hoặc phụ thuộc UI.
- `GameConnection/GameLaunchService.cs`: mở đúng component game đã xác minh trên một serial online duy nhất; recovery ANR chỉ khi PID còn khớp.
- `GameConnection/GameRuntimeMonitor.cs`: kiểm tra process, foreground activity, mất kết nối, ADB không phản hồi và ANR Android.
- `DesktopUI/`: hiển thị danh sách nghiên cứu, thứ tự, trạng thái lần quét gần nhất, nút `Xóa` và nút `Lưu danh sách`. UI gọi service, không tự hợp nhất hay ghi file.

### Quy tắc dữ liệu thiết bị

- Lưu rõ `IdentityKind` và `IdentityValue` (ví dụ Android ID, boot serial hoặc ADB serial). Không bỏ nguồn định danh rồi chỉ lưu `Key` không phân biệt.
- Lưu serial kết nối hiện tại và danh sách aliases riêng với định danh. Serial có thể đổi; aliases chỉ gộp khi discovery chứng minh chúng cùng một thiết bị.
- Bản ghi tối thiểu cần có: định danh có nguồn, tên hiển thị, serial/aliases gần nhất, trạng thái lần thấy gần nhất, `FirstSeenUtc`, `LastSeenUtc`, package/version nếu ADB thực sự đọc được.
- Khi mở app, nạp danh sách và thứ tự đã lưu trước khi xử lý discovery. Các thiết bị đang tắt vẫn hiện trong danh sách với trạng thái không thấy/offline.
- Discovery cập nhật trạng thái, aliases và thông tin package của bản ghi đã khớp; không tự xóa thiết bị đã lưu và không đổi thứ tự đã lưu.
- Thiết bị mới tìm thấy có thể đưa vào danh sách chờ lưu; nút `Lưu danh sách` ghi membership và thứ tự hiện tại. Không âm thầm ghi đè/xáo trộn thứ tự khi quét ADB mỗi 5 giây.
- Nút `Xóa` bỏ mục khỏi danh sách đang quản lý. Sau khi bấm `Lưu danh sách`, mục đã xóa không tự quay lại chỉ vì ADB còn phát hiện serial đó; muốn thêm lại cần thao tác thêm/lưu rõ ràng.
- Quét thành công nhưng không thấy thiết bị đã lưu: giữ bản ghi và thứ tự, đánh dấu không thấy trong lần quét hiện tại, không xóa và không cập nhật `LastSeenUtc`.
- Quét ADB thất bại: giữ nguyên danh sách và trạng thái lần thấy cuối; hiển thị lỗi quét riêng. Không đánh dấu tất cả thiết bị offline do một lỗi ADB.
- Thiết bị `offline`/`unauthorized` có trong kết quả ADB vẫn là trạng thái được quan sát. Khi Android ID không đọc được, lưu serial cùng nguồn `AdbSerial`; không tự ghép với bản ghi Android ID sau này nếu chưa có bằng chứng duy nhất.
- Người dùng chỉ xóa bản ghi bằng hành động rõ ràng trong UI. Không dọn thiết bị cũ tự động.
- Danh sách thiết bị không phải danh sách nhân vật/tài khoản game và không chứng minh app đọc được nhiệm vụ.

### Điều khiển instance BlueStacks

- Menu của từng dòng có thao tác `Khởi động lại giả lập` và `Tắt giả lập`. Nút làm mới trên title bar chỉ quét lại ADB, không đổi nghĩa thành restart.
- Chỉ gửi lệnh đến đúng instance của dòng được chọn. Trước khi thêm handler, phải xác minh được cách ánh xạ serial/identity tới instance BlueStacks và lệnh start/stop hiện có trên máy.
- Không kill mọi `HD-Player.exe`; không dùng `adb shell reboot` để giả làm tắt toàn bộ emulator. Nếu chưa xác minh được API/lệnh điều khiển instance, giữ thao tác disabled với lý do cụ thể.
- Tắt hoặc restart không xóa bản ghi DeviceResearch và không đổi thứ tự đã lưu. Sau restart, quét lại ADB rồi cập nhật trạng thái của cùng thiết bị.

### Ý nghĩa checkbox giả lập và chạy nền

- Checkbox cạnh mỗi giả lập (`AutoRequested`/`row.Selected`) là công tắc tổng cho toàn bộ auto của instance đó. Chỉ khi công tắc tổng bật thì checkbox hoạt động con mới được phép chạy; tắt công tắc tổng phải dừng/huỷ thao tác auto đang chờ nhưng giữ cấu hình checkbox con. `Tắt giả lập` vẫn là lệnh riêng trong menu.
- Mỗi lần mở AutoDock, công tắc tổng của mọi giả lập bắt buộc mặc định `OFF`; không phục hồi `AutoRequested=true` từ file đã lưu. Các checkbox chức năng con có thể giữ cấu hình đã lưu nhưng không được chạy cho tới khi người dùng bật công tắc tổng.
- Nếu instance đang tắt, trước hết phải mở đúng BlueStacks instance, chờ ADB xác nhận đúng identity đã online, rồi mới cho session worker bắt đầu.
- Nút X/đóng AutoDock phải thoát tiến trình và dừng auto; nút thu nhỏ xuống khay mới giữ app và auto tiếp tục chạy nền. Nội dung UI/log phải nói rõ hai hành vi này.
- Hiện chưa có game connector/executor đã xác minh. Vì vậy checkbox có thể quản lý lựa chọn và khởi chạy emulator nếu đã xác minh được lệnh BlueStacks, nhưng phần auto nhiệm vụ phải hiện `Unsupported/Chưa có connector`, không giả vờ chạy.
- Log phải phân biệt `đã bật cấu hình`, `đang chạy`, `Done/đã bỏ qua` và `Unsupported/chưa chạy`. Không ghi “đang chạy” chỉ vì checkbox bật; khi thiếu connector phải báo thẳng là chưa chạy.
- Điều phối theo từng thiết bị phải dùng session/service ngoài `MainForm`, chạy bất đồng bộ và cô lập lỗi giữa các instance. Không chạy ADB/BlueStacks nặng trên UI thread.

### Lưu trữ

Project hiện chưa có dependency database. Với danh sách nhỏ ở chức năng đầu tiên, dùng JSON versioned, dễ kiểm tra và không thêm package ngoài. Ghi file theo cách an toàn: ghi file tạm cùng ổ đĩa, flush, rồi thay file đích; lỗi ghi phải giữ được file cũ và báo trạng thái cho UI. Không ghi lại file mỗi tick nếu dữ liệu không đổi. Chỉ chuyển sang SQLite khi journal hoặc nhiều module cần transaction/index chung.

## Build portable và chạy trên máy khác

- `build.cmd portable` publish `src/Models/AutoDock.csproj` thành một file `dist/AutoDock-win-x64/AutoDock.exe` tự chứa .NET 10 Desktop Runtime (win-x64, single-file, nén, `SatelliteResourceLanguages=en`, build tạm ở `dist/.publish-stage` rồi xóa). Máy đích không cần cài .NET SDK/runtime; cần Windows 10/11 x64. Không bật `PublishTrimmed`/NativeAOT vì WinForms không hỗ trợ (đã thử trim báo `NETSDK1175`).
- `GameConnection/AdbExecutableLocator.cs` tìm ADB theo thứ tự: biến môi trường `AUTODOCK_ADB_PATH`, thư mục cạnh exe (`adb.exe`, `HD-Adb.exe`, `platform-tools\adb.exe`), registry BlueStacks `InstallDir` (64-bit và WOW6432Node), thư mục BlueStacks mặc định, Android SDK, rồi `PATH`. Không hardcode đường dẫn ADB trong UI. `EmulatorControl/BlueStacksInstanceService` cũng đọc registry BlueStacks ở cả hai view 64-bit/WOW6432Node.
- Không bundle BlueStacks/HD-Player/ADB/driver vào bản portable. Muốn điều khiển giả lập, máy đích vẫn phải cài BlueStacks (và driver/ảo hóa của nó) hoặc có `adb.exe` tương thích; nếu không có ADB, app vẫn mở và báo lỗi quét ADB rõ ràng.

## Hướng phụ thuộc

```text
Danh sách thiết bị: DesktopUI -> DeviceResearch service -> GameConnection ADB discovery
Theo dõi nhiệm vụ (khi có connector): DesktopUI -> Session -> GameConnection reader -> NhiemVuNgay -> UI
```

Domain models và state machine không phụ thuộc WinForms. `GameConnection` không phụ thuộc `DesktopUI`, `NhiemVuNgay` hoặc kho danh sách nghiên cứu. UI chỉ hiển thị state/result và gửi yêu cầu qua service; không gọi executor hoặc shell ADB trực tiếp từ event handler. Tránh dependency vòng và tránh đưa logic nghiệp vụ vào `MainForm`.

## Quy trình khi OpenCode thêm chức năng

1. Đọc tài liệu yêu cầu, kiến trúc, kế hoạch và phần hiện trạng trong file này.
2. Nêu module sở hữu chức năng và các file dự kiến trước khi sửa; toàn bộ source mới phải ở `src/Models/<Module>/`.
3. Tách model/contract, service xử lý, adapter lưu trữ hoặc kết nối, rồi UI. Không tạo dữ liệu mẫu giả làm trạng thái live.
4. Với khả năng chưa được nhà phát hành hỗ trợ/xác minh, trả `Unsupported` kèm lý do; không bật nút thực thi như thể đã dùng được.
5. Giữ ADB ở vai trò transport/discovery. Không dùng macro, OCR, ảnh/pixel, tọa độ, accessibility/UI-tree scan để suy ra quest progress/completion hay thực hiện nhiệm vụ. Ngoại lệ UI hẹp theo yêu cầu người dùng gồm `CloseEventBanner`, `RestartAfterOtherDeviceLogin` và việc điều hướng thủ công để chép tên trong bảng daily quests vào catalog; không mở rộng các ngoại lệ này sang đọc quest state/gameplay.
6. Không sửa `Legacy/`, không đặt source trong `bin/` hoặc `obj/`, không tạo project app thứ hai. Không viết lại UI không liên quan khi chỉ thêm service/model.
7. Nêu file đã đổi, capability thật sự có, trạng thái còn thiếu và cách kiểm tra phù hợp. Không gọi build/test là đã chạy nếu chưa chạy.
8. Sau mỗi lượt làm việc, append vào `doc/Agent-Handoff.md`: nền tảng/agent, mục tiêu, file đã đọc/sửa, hành vi đã hoàn tất, build/test đã chạy hay chưa và việc còn lại. Không xóa hoặc viết lại báo cáo của agent khác.

## Tiêu chí hoàn thành chức năng danh sách nghiên cứu

- Có nút lưu danh sách; membership và thứ tự đã lưu được phục hồi sau khi khởi động lại app.
- Thiết bị đã lưu vẫn còn trong danh sách khi emulator tắt hoặc biến mất khỏi ADB.
- Alias của cùng thiết bị chỉ thành một bản ghi khi có định danh khớp rõ ràng.
- Mất thiết bị khỏi lần quét sau không xóa bản ghi; lỗi ADB không làm sai trạng thái lịch sử.
- Có thể xóa bản ghi chủ động từ UI và lưu việc xóa; thao tác xóa không gửi lệnh tới game.
- Bản ghi không chứa hoặc suy diễn danh tính nhân vật, tiến độ nhiệm vụ hay trạng thái thưởng.



- NhiemVuNgay/ gom catalog, state, state machine và checkbox cấu hình, mỗi phần ở file riêng. Không quét ảnh hoặc tự điều hướng UI để xử lý quest. Chỉ triển khai đọc/auto quest qua connector dữ liệu game đã xác minh.

- NhiemVuNgay/DailyQuestFlowCatalog.cs chứa ánh xạ taskId/JumpModuleId đọc từ client 1.2.4; DailyQuestProtocolContract.cs ghi tên request/response/event và field live. Đây là metadata nội bộ client, không phải connector external. DailyQuestFlowCatalog giữ task không khớp client ở trạng thái unresolved, không tự gán ID.
- Daily quest phải có hàng chờ một consumer: chỉ lấy task kế tiếp sau khi task hiện tại kết thúc. Thứ tự chọn theo setting `Sequential` hoặc `Random` (mặc định Random); khi master off thì queue rỗng. Lệnh ADB/game trên cùng serial luôn tuần tự hóa qua `DeviceOperationCoordinator`.
- Chỉ trả trạng thái quest `Done`/bỏ qua khi dữ liệu từ snapshot authoritative chứng minh hoàn tất. Với task đăng nhập 1001, nếu task biến mất sau khi đã thấy hoặc vắng mặt trong snapshot authoritative sau login thì ghi `Done`; task unresolved hoặc snapshot không authoritative không được tự kết luận xong. Không dùng ảnh/OCR/toạ độ để suy ra tiến độ quest.
