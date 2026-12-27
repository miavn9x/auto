# Audit cục bộ CLI LDPlayer (chỉ đọc)

Ngày: 2026-12-27 (giờ +07:00)  
Task: `AD-LDPLAYER-LOCAL-CLI-AUDIT-OPENCODE-20261227-02`  
Người thực hiện: OpenCode

## Phạm vi và ràng buộc

- Chỉ kiểm chứng read-only trên máy; không sửa source, không sửa báo cáo Gemini.
- Không gọi `launch`, `quit`, `reboot` hay bất kỳ lệnh thay đổi trạng thái nào.
- Không ghi Android ID, IMEI, MAC hay serial thiết bị thật vào báo cáo; serial được thay bằng `<serial>`.
- Không chạy build/test.

## Tóm tắt kết luận

Tại thời điểm audit (16:21–16:22 +07:00), `ldconsole.exe` báo instance index `0` đang chạy và ánh xạ được tới `<serial>` qua `ldconsole.exe adb --index 0 --command get-serialno`; serial này khớp chính xác với thiết bị đang `device` trong `adb devices`. PID trong `list2` cũng khớp tiến trình `dnplayer.exe` và `Ld9BoxHeadless.exe` đang chạy.

Tuy nhiên, **chưa đủ căn cứ để nối lifecycle tự động chỉ dựa vào `list2`/`isrunning`**, vì:

1. Kết quả hiện tại mâu thuẫn với quan sát trước đó tại handoff Lượt 116 (`list2` báo Android started `0`, PID `-1`; `isrunning` báo `stop`), chưa giải thích được nguyên nhân.
2. `dnconsole.exe` không chạy được trong phiên không nâng quyền (yêu cầu elevation), nên chưa đối chiếu được hành vi của nó với `ldconsole.exe`.
3. Chỉ có một instance đang chạy; chưa kiểm chứng mapping trước/sau launch, quit, restart hay với nhiều instance.

## Metadata file

| File | Kích thước | Version ghi nhận | SHA-256 |
|---|---:|---|---|
| `E:\LDPlayer\LDPlayer9\ldconsole.exe` | 495072 | Help in `ldplayer v9.5.51.0`; FileVersion trống | `EE7DDB019EB76B8FB3DCD7FA3ABAC50BD3909F67E3F7E958FE6F194FFB6F3E16` |
| `E:\LDPlayer\LDPlayer9\dnconsole.exe` | 495584 | FileVersion trống; chưa chạy được | `BE4E7FA1608723DB06698C6FF5F564A8671FD5F731F9DF9E70889A8126848819` |
| `E:\LDPlayer\LDPlayer9\dnplayer.exe` | 4531688 | `9.5.51.0`, ProductName `LDPlayer` | `7A5C295BB8CE80E43870BA7E183D83D61143A7258895031C6A7ECBE694A6A083` |
| `E:\LDPlayer\LDPlayer9\adb.exe` | 5916440 | FileVersion trống | `705DDC21F33AC52105D1B075B019962AD0E44FB3D560BDE69CE8CB3A36BCA183` |

`ldconsole.exe --help` in ra danh sách lệnh có `list`, `list2`, `list3`, `runninglist`, `isrunning`, `adb`, `launch`, `quit`, `reboot`, v.v. Không chạy các lệnh lifecycle/thay đổi trạng thái.

## Kết quả lệnh tại 16:21:54 +07:00 (xác nhận lại 16:22:19)

### `ldconsole.exe`

| Lệnh | Exit | Output (đã che serial) |
|---|---:|---|
| `list2` | 0 | `0,LDPlayer,1049570,5375176,1,28936,30880,900,1600,320` |
| `isrunning --index 0` | 0 | `running` |
| `runninglist` | 0 | `LDPlayer` |
| `list` | 0 | `LDPlayer` |
| `list3 --index 0` | 0 | `0,LDPlayer,0,900,1600,320` |
| `adb --index 0 --command get-serialno` | 0 | `<serial>` |

Diễn giải các trường đáng chú ý của `list2`: index `0`, title `LDPlayer`, trường trạng thái Android `1`, PID `28936`, PID `30880`, kích thước `900x1600`, DPI `320`. Hai PID này khớp với tiến trình đang chạy bên dưới.

### `adb.exe` và tiến trình

- `E:\LDPlayer\LDPlayer9\adb.exe devices -l`:

  ```text
  List of devices attached
  <serial>          device product:SM-S9180 model:SM_S9180 device:star2qltechn transport_id:1
  ```

- So sánh trực tiếp: `get-serialno` từ `ldconsole.exe` trùng khớp serial thiết bị `device` trong `adb devices` (`serial_match=True`, độ dài 13 ký tự).
- Tiến trình đang chạy:
  - `dnplayer.exe` PID `28936`, bắt đầu `15:36:08`, đường dẫn `E:\LDPlayer\LDPlayer9\dnplayer.exe`.
  - `Ld9BoxHeadless.exe` PID `30880`, bắt đầu `15:36:11`, đường dẫn `C:\Program Files\ldplayer9box\Ld9BoxHeadless.exe`.
  - `Ld9BoxSVC.exe` PID `26832`, bắt đầu `15:36:11`.
  - `dnmultiplayerex.exe` PID `11732`, bắt đầu `14:19:21`, đường dẫn `E:\LDPlayer\ldmutiplayer\dnmultiplayerex.exe`.
  - ADB server đang là tiến trình `adb.exe` PID `26132`, đường dẫn `E:\Android\Sdk\platform-tools\adb.exe`, bắt đầu `15:02:43`.

PID `28936` và `30880` trong `list2` khớp lần lượt với `dnplayer.exe` và `Ld9BoxHeadless.exe`.

### `dnconsole.exe`

Cả bốn lệnh `--help`, `list2`, `isrunning --index 0`, `adb --index 0 --command get-serialno` đều không khởi chạy được trong phiên hiện tại:

```text
Exception calling "Start" with "0" argument(s): "The requested operation requires elevation"
```

Do đó chưa có dữ liệu hành vi của `dnconsole.exe`; chỉ xác nhận được metadata/hash của file. Không thử nâng quyền trong task này.

## Đối chiếu với Lượt 116 và đánh giá độ tin cậy

- Lượt 116 ghi nhận `ldconsole.exe list2` cho Android started `0`, PID `-1`; `isrunning --index 0` trả `stop`, trong khi ADB vẫn online. Audit hiện tại lại thấy `list2` trạng thái `1`, PID `28936`, `isrunning` trả `running`.
- Dữ liệu hiện tại **không đủ để kết luận nguyên nhân khác biệt**: có thể trạng thái giả lập đã chuyển tiếp giữa hai thời điểm, do boot/chuyển trạng thái, hoặc khác cách gọi lệnh/ngữ cảnh. Không quy kết thành lỗi CLI hay lỗi tiến trình khi chưa có log theo thời gian.
- Với trạng thái hiện tại, ánh xạ `index 0 -> <serial>` được xác nhận chéo bởi `list2` (PID), `isrunning` (`running`), `ldconsole adb` (`get-serialno`) và `adb devices`. Đây là bằng chứng tốt cho mapping **snapshot khi instance đang chạy ổn định**.
- Chưa đủ tin cậy để tự động hóa lifecycle: cần xử lý mọi trạng thái mơ hồ/timeout là `Failed`/`Unsupported`, không dùng `list2`/`isrunning` đơn lẻ làm bằng chứng duy nhất, và vẫn cần kết luận semantics từ Gemini cùng kiểm chứng trước/sau launch/quit/restart (không thực hiện trong task read-only này).

## Lệnh tái kiểm tra thủ công (không chạy lifecycle)

```powershell
$ld = 'E:\LDPlayer\LDPlayer9\ldconsole.exe'
& $ld list2
& $ld isrunning --index 0
& $ld adb --index 0 --command get-serialno
& 'E:\LDPlayer\LDPlayer9\adb.exe' devices -l
Get-CimInstance Win32_Process | Where-Object { $_.Name -eq 'dnplayer.exe' }
```

Lưu ý kỹ thuật: khi gọi bằng `System.Diagnostics.ProcessStartInfo` trong PowerShell 5.1 phải truyền `Arguments`; nếu không truyền tham số, `ldconsole.exe` sẽ in help và dễ bị đọc nhầm là kết quả lệnh. Các kết quả trong báo cáo được lấy bằng lệnh có truyền tham số đầy đủ.
