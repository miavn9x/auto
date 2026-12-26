# Hàng đợi khởi động giả lập tuần tự — OpenCode

- **Mã việc:** `AD-EMULATOR-STARTQUEUE-OPENCODE-20261226-06`
- **Ngày:** 2026-12-26
- **Người thực hiện:** OpenCode
- **Yêu cầu đại lão:** hàng đợi khởi động tuần tự, mặc định cách nhau 20 giây; đợi ADB online rồi chờ 15 giây mới mở game; timeout chờ ADB 120 giây.
- **Phạm vi đã sửa:** chỉ file mới dưới `src/AutoDock/EmulatorControl/Services/` và test mới dưới `tests/AutoDock.Tests/`, kèm báo cáo/handoff/bus. **Không sửa** `MainForm.*`, `DeviceRow`, UI hay file của Claude/Codex. Chưa tích hợp vào UI (Claude phụ trách task `AD-EMULATOR-INTENT-CLAUDE-20261226-06`).
- **Không thao tác emulator/ADB live.**

## 1. File đã thêm

- `src/AutoDock/EmulatorControl/Services/EmulatorStartupModels.cs`
  - `enum EmulatorStartupStage { StartEmulator, WaitForAdbOnline, StartGame }`
  - `enum EmulatorStartupOutcome { Completed, Failed, TimedOut, Canceled }`
  - `record EmulatorStartupStepResult(bool Succeeded, string Message = "")` + `Success(...)`, `Failed(...)`
  - `record EmulatorStartupResult(string DeviceKey, EmulatorStartupOutcome Outcome, EmulatorStartupStage? FailedStage = null, string Message = "")`, có `bool Succeeded`
  - `record EmulatorStartupOptions` với `static Default`: `EmulatorSpacing = 20s`, `GameStartDelayAfterAdbOnline = 15s`, `AdbOnlineTimeout = 120s`, `AdbPollInterval = 1s`, `StartEmulatorTimeout = 60s`, `StartGameTimeout = 60s` (đều `init`, ghi đè được để test/cấu hình; các timeout callback phải > 0)
  - `enum EmulatorStartupEventKind { Queued, Deduplicated, Waiting, StageStarted, StageCompleted, Completed, Failed, TimedOut, Canceled, QueueIdle }`
  - `record EmulatorStartupLogEntry(DateTimeOffset TimestampUtc, string DeviceKey, EmulatorStartupEventKind Kind, EmulatorStartupStage? Stage, TimeSpan? WaitDuration, int QueuePosition, string Message)` — log có cấu trúc, message tiếng Việt sẵn để đưa vào UI log; `WaitDuration` là thời gian chờ dự kiến/còn lại với event `Waiting`, là thời gian đã trôi qua với event `StageCompleted`/`Completed`/`Failed`/`TimedOut`/`Canceled`/`QueueIdle`; `QueuePosition` 1-based khi đang chờ/chạy
  - `record EmulatorStartupRequest(string DeviceKey, Func<CancellationToken, Task<EmulatorStartupStepResult>>? StartEmulatorAsync = null, Func<CancellationToken, Task<bool>>? IsAdbOnlineAsync = null, Func<CancellationToken, Task<EmulatorStartupStepResult>>? StartGameAsync = null)`
- `src/AutoDock/EmulatorControl/Services/EmulatorStartupQueue.cs`
  - Constructor `EmulatorStartupQueue(EmulatorStartupOptions? options = null, Func<TimeSpan, CancellationToken, Task>? delayAsync = null, TimeProvider? timeProvider = null, Action<EmulatorStartupLogEntry>? log = null)`.
  - API:
    - `Task<EmulatorStartupResult> EnqueueAsync(EmulatorStartupRequest request, CancellationToken cancellationToken = default)`
    - `bool Cancel(string deviceKey)`
    - `bool IsActive(string deviceKey)`
    - `int ActiveCount { get; }`
    - `int CancelAll()`
- `tests/AutoDock.Tests/EmulatorStartupQueueTests.cs`: 12 test mới `Q01`–`Q12`.

## 2. Hành vi và semantics

- **Tuần tự toàn cục, FIFO:** một worker nền (`Task.Run`, không block UI/refresh timer) xử lý đúng một startup pipeline tại một thời điểm theo thứ tự enqueue. Các job khác chờ trong hàng đợi; job lỗi/timeout/bị hủy không chặn job kế tiếp.
- **Dedupe theo DeviceKey:** key được trim và so sánh không phân biệt hoa/thường (`OrdinalIgnoreCase`). Nếu key đang chờ/đang chạy, `EnqueueAsync` trả lại chính task hoàn tất của job cũ, không chạy callback lần hai. Sau khi job xong (hoặc bị hủy), key có thể enqueue lại bình thường.
- **Quy trình một job:**
  1. Nếu có `StartEmulatorAsync`: chờ đủ khoảng cách `EmulatorSpacing` (mặc định 20 giây) tính từ **thời điểm bắt đầu pipeline giả lập trước đó** (đo bằng `TimeProvider.GetElapsedTime`; nếu pipeline trước đã chạy lâu hơn 20 giây thì không chờ thêm), rồi gọi `StartEmulatorAsync(token)`.
  2. Nếu `StartEmulatorAsync` trả `Failed` hoặc ném lỗi: kết thúc `Failed`, `FailedStage = StartEmulator`, không chạy bước game.
  3. Nếu có `StartGameAsync`: chuyển sang chờ ADB qua `IsAdbOnlineAsync(token)` theo chu kỳ `AdbPollInterval` (mặc định 1 giây), tối đa `AdbOnlineTimeout` (mặc định 120 giây). Hết thời gian mà ADB chưa online: kết quả `TimedOut`, `FailedStage = WaitForAdbOnline`, message nêu số giây timeout, **không gọi `StartGameAsync`** và nhả queue cho instance sau.
  4. Khi ADB online: chờ thêm `GameStartDelayAfterAdbOnline` (mặc định 15 giây) rồi mới gọi `StartGameAsync(token)`. Bước game lỗi/exception → `Failed`, `FailedStage = StartGame`.
  5. Thành công hết các bước hiện có → `Completed`.
- **Phân loại bước và khoảng cách riêng:** khoảng cách 20 giây chỉ áp dụng giữa các lần bắt đầu bước `StartEmulator`; bước chờ ADB + 15 giây trước `StartGame` dùng `GameStartDelayAfterAdbOnline`. Request chỉ có `StartGameAsync` ("game-only") vẫn chờ ADB online + 15 giây nhưng không phải chờ khoảng cách 20 giây của emulator.
- **Hủy job:** `Cancel(deviceKey)`, `CancelAll()`, hoặc `CancellationToken` truyền vào `EnqueueAsync` đều hủy job đang chờ hoặc đang chạy và cho kết quả `Canceled` (không ném `OperationCanceledException` ra caller):
  - Job đang chờ trong FIFO được hoàn tất ngay với `Canceled`, gỡ khỏi bảng active và callback không bao giờ chạy.
  - Job đang chạy nhận tín hiệu qua token truyền vào callback; queue dùng `WaitAsync(token)` khi chờ callback/ADB probe nên không bị treo nếu callback chậm, và job kế tiếp được chạy. Token đã hủy trước khi `EnqueueAsync` trả ngay kết quả `Canceled`.
- **Xử lý lỗi:** callback `StartEmulatorAsync`/`StartGameAsync` ném exception hoặc trả kết quả null/task null đều được bắt và đổi thành `Failed` kèm `FailedStage` hiện tại và message lỗi; ADB probe ném exception → `Failed` stage `WaitForAdbOnline`. Queue không chết vì lỗi của một job.
- **Validation:** thiếu `DeviceKey`, không có callback nào, có `StartGameAsync` mà thiếu `IsAdbOnlineAsync` đều ném `ArgumentException` ngay khi enqueue; options âm (hoặc `AdbPollInterval <= 0`) ném `ArgumentOutOfRangeException` ở constructor.
- **Không bền:** hàng đợi chỉ tồn tại trong RAM của tiến trình; không ghi file, không đổi `DeviceResearchRecord`/`AutoRequested`. Khi đóng app, state hàng đợi mất (caller có thể gọi `CancelAll()` khi thoát nếu muốn dừng gọn).

## 2b. Log hàng đợi và hạn thời gian từng bước (bổ sung sau phối hợp Claude)

- **Log có cấu trúc:** truyền callback `log` vào constructor; mọi sự kiện được phát ra kèm `TimestampUtc`, `DeviceKey` (key chuẩn hóa trim/ignore-case), `Kind`, `Stage`, `WaitDuration`, `QueuePosition` và `Message` tiếng Việt:
  - `Queued`: khi job vào hàng đợi, ghi vị trí chờ và số job phía trước + trạng thái hàng đợi (`QueueStateTextLocked`).
  - `Deduplicated`: khi enqueue trùng `DeviceKey` đang chờ/đang chạy — dùng chung task, không xếp trùng.
  - `Waiting`: ghi rõ đang chờ gì và chờ bao lâu — khoảng cách `EmulatorSpacing` còn lại trước khi mở giả lập, thời hạn chờ ADB `AdbOnlineTimeout` (mặc định 120 giây, poll mỗi `AdbPollInterval`), và warm-up `GameStartDelayAfterAdbOnline` (mặc định 15 giây) sau khi ADB online.
  - `StageStarted`/`StageCompleted`: bắt đầu/xong từng bước (`StartEmulator`, `WaitForAdbOnline`, `StartGame`) kèm thời gian bước đó chạy.
  - `Completed`/`Failed`/`TimedOut`/`Canceled`: kết thúc job, message nêu tổng thời gian từ lúc xếp hàng và trạng thái hàng đợi (job đang xử lý, số job còn chờ, hoặc "Hàng đợi trống, tiến trình kế tiếp có thể chạy").
  - `QueueIdle`: phát khi job cuối cùng xong và hàng đợi trống, báo tiến trình kế tiếp có thể chạy.
  - Callback `log` chạy trên worker thread của queue (không phải UI thread) và nếu ném exception sẽ bị nuốt để không làm chết hàng đợi; phía UI cần marshal về UI thread (ví dụ `BeginInvoke`) khi gọi `AddLog`.
- **Hạn thời gian cho callback đang chạy:** `StartEmulatorTimeout` và `StartGameTimeout` (mặc định 60 giây, cấu hình được, phải > 0). Callback chạy quá hạn bị `WaitAsync(timeout)` ngắt → kết quả `TimedOut`, `FailedStage` đúng bước (`StartEmulator` hoặc `StartGame`), **token của job được hủy** để callback dừng lại, log `TimedOut` kèm thời hạn, và hàng đợi nhả ngay cho job kế tiếp. Không có callback nào có thể treo hàng đợi vô hạn.
- **ADB probe cũng bị chặn hạn:** mỗi lần gọi `IsAdbOnlineAsync` được bọc `WaitAsync` với thời gian còn lại của ngân sách `AdbOnlineTimeout`; probe treo quá hạn được xem như ADB chưa online và kết thúc `TimedOut` ở `WaitForAdbOnline`.
- **Log không làm lỗi hàng đợi:** `EmitLog` bọc try/catch, queue vẫn tiếp tục nếu callback UI ném lỗi. Khi `Cancel` job đang chờ sẽ phát `Canceled` và (nếu không còn job) `QueueIdle`.

## 3. Hướng tích hợp cho phần UI/runtime (Claude sở hữu, OpenCode chưa sửa)

- Tạo **một instance dùng chung** `EmulatorStartupQueue` trong `MainForm` (mặc định `EmulatorStartupOptions.Default` = 20s/15s/120s/1s/60s/60s), truyền `log: entry => ...` để đưa `entry.Message` vào `AddLog` cho đúng row theo `entry.DeviceKey` (marshal về UI thread nếu cần, ví dụ `BeginInvoke`).
- `EnqueueAsync` với `DeviceKey = row.Key` (stable key của row):
  - `StartEmulatorAsync`: gọi `BlueStacksInstanceService.Start(instanceName)` (có thể bọc qua coordinator nếu cần), trả `EmulatorStartupStepResult.Success(result.Message)` / `Failed(result.Message)`.
  - `IsAdbOnlineAsync`: trả nhanh `Task.FromResult(row.State == "ONLINE" && row.CurrentSerial is not null && !row.CurrentSerialAmbiguous)` hoặc đọc trạng thái hiện hành tương đương.
  - `StartGameAsync`: gọi `GameLaunchService.OpenInstalledGameAsync(...)` (hoặc wrapper phù hợp) sau 15 giây kể từ lúc ADB online, trả `Success/Failed` theo kết quả.
- Khi người dùng bỏ chọn/`UserStopIntent` hoặc tắt công tắc tổng: gọi `queue.Cancel(row.Key)` để hủy job còn chờ/đang chờ ADB/15 giây; nhờ vậy instance sau không bị chiếm hàng đợi và game không bị mở sau khi người dùng đã tắt.
- Không cần tự dedupe phía UI: enqueue trùng `row.Key` sẽ nhận chung task; nhưng nên tránh chờ/lặp vô hạn vì queue không block UI thread.
- Lưu ý callback `IsAdbOnlineAsync` nên trả về nhanh và tôn trọng `CancellationToken`; ngân sách timeout 120 giây được trừ theo các khoảng `AdbPollInterval` giữa các lần probe (probe bình thường gần như tức thời như đọc biến trạng thái).

## 4. Kiểm tra đã chạy

- Lệnh (vùng riêng theo quy tắc mới): `build.cmd verify test` (build Release vào `bin/build-test/`, chạy `AutoDock.Tests.dll` từ đó; không đụng `bin/AutoDock.exe` bản dùng thật).
- Kết quả: **Build succeeded, 0 Warning, 0 Error**; **SUMMARY passed=85 failed=0 total=85**. Trong đó 14 test mới `Q01`–`Q14` đều PASS:
  - `Q01` default timings + validation
  - `Q02` FIFO và chỉ một pipeline chạy tại một thời điểm
  - `Q03` dedupe key chuẩn hóa (trim/case-insensitive) và enqueue lại sau khi xong
  - `Q04` hủy job đang chờ theo key
  - `Q05` hủy job đang chạy, token callback được signal, nhả queue
  - `Q06` `CancellationToken` bên ngoài hủy job chờ và token đã hủy trước
  - `Q07` khoảng cách 20 giây giữa các lần bắt đầu emulator (delay inject, không chờ thật)
  - `Q08` poll ADB online rồi chờ đúng 15 giây trước khi mở game
  - `Q09` timeout ADB 120 giây → `TimedOut` stage `WaitForAdbOnline`, không mở game, instance kế tiếp vẫn chạy
  - `Q10` lỗi/exception từng stage → `Failed` đúng stage, queue không kẹt
  - `Q11` hủy trong lúc chờ 15 giây → `Canceled`, game không mở, nhả queue
  - `Q12` pipeline game-only chờ ADB + 15 giây, không cần khoảng cách emulator
  - `Q13` log vòng đời: Queued (vị trí 1/2), Deduplicated theo key chuẩn hóa, StageStarted, Waiting ghi thời gian chờ 20 giây/120 giây/15 giây, Completed có tổng thời gian và báo tiến trình kế tiếp, QueueIdle khi hàng đợi trống
  - `Q14` callback mở giả lập/mở game treo bị timeout (80ms cấu hình cho test) → `TimedOut` đúng stage, token callback được hủy, log `TimedOut`, hàng đợi nhả cho job kế tiếp và `QueueIdle`

## 5. Việc còn lại

- Claude tích hợp `EmulatorStartupQueue` vào `MainForm.DeviceListActions.cs`/`MainForm.DeviceRuntime.cs` (không thuộc phạm vi OpenCode).
- Chưa test với BlueStacks/ADB live (đúng quy tắc dự án).
