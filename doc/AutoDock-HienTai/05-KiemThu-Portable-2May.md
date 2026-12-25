# Kiểm thử bản portable trên 2 máy

Người dùng có 2 máy để kiểm thử bản portable. Ghi lại kết quả thực tế vào bảng dưới đây và append vào `doc/Agent-Handoff.md` sau mỗi lần kiểm thử; không ghi “đạt” nếu chưa chạy.

## Bản cần kiểm thử

- Tạo trên máy phát triển: `build.cmd portable`
- File cần copy: `dist\AutoDock-win-x64\AutoDock.exe` (một file duy nhất, self-contained .NET 10 win-x64, hiện 49.341.374 byte)
- Không cần copy `bin`, `obj`, `src`, `dist` khác.

## Phân biệt file build

- `build.cmd` (không có `portable`) tạo bản dev framework-dependent trong `bin` gồm `AutoDock.exe`, `AutoDock.dll`, `AutoDock.deps.json`, `AutoDock.runtimeconfig.json`, `AutoDock.pdb` → nhiều file, cần .NET trên máy chạy, không dùng để mang sang máy khác.
- `build.cmd test` cũng build bản dev và tạo thêm file trong `tests/AutoDock.Tests/bin`, `obj`.
- `build.cmd portable` tạo bản phát hành đúng 1 file `dist\AutoDock-win-x64\AutoDock.exe`; `bin`, `obj`, `tests/.../bin` chỉ là file trung gian/cache build, không cần copy.
- `bin\win-x64` không còn được tạo nữa: trước đây là thư mục trung gian khi publish; nay `build.cmd portable` build tạm ở `dist\.publish-stage` rồi tự xóa. Bản chạy portable luôn nằm tại `dist\AutoDock-win-x64\AutoDock.exe`; chạy `build.cmd` không có `portable` chỉ tạo bản dev trong `bin`.

## Máy 1 · Máy phát triển hiện tại

- [x] `build.cmd portable` thành công, output đúng 1 file `AutoDock.exe` (~52 MB), 0 warning/0 error.
- [x] Chạy `dist\AutoDock-win-x64\AutoDock.exe`: app khởi động và sống > 4 giây.
- [x] Chạy lại với `DOTNET_ROOT` trỏ thư mục không tồn tại, `DOTNET_MULTILEVEL_LOOKUP=0`, `PATH` chỉ còn `System32` và `Windows`: app vẫn khởi động.
- [x] Copy riêng file `AutoDock.exe` sang `%TEMP%\AutoDock-portable-test\AutoDock.exe`, chạy với môi trường tương tự: app vẫn khởi động.
- [x] `build.cmd test`: build 0 warning/0 error, 50/50 test pass.
- Ghi chú: đây là kiểm tra trên cùng máy phát triển, chưa thay thế test máy thứ hai.

## Máy 2 · Máy đích (cần người dùng thực hiện)

Ghi thông tin máy: phiên bản Windows, kiến trúc x64/arm64, đã cài .NET runtime/SDK hay chưa, vị trí cài BlueStacks (ổ/thư mục), có `adb.exe` trong `PATH` không, có driver/ảo hóa BlueStacks chạy được không.

- [ ] Copy riêng `AutoDock.exe` sang thư mục bất kỳ trên máy 2, mở app: app hiện cửa sổ, không báo thiếu .NET runtime.
- [ ] Nếu máy 2 có BlueStacks cài ở ổ/thư mục khác mặc định: app quét được ADB và hiện instance.
- [ ] Nếu máy 2 chỉ có `adb.exe` trong `PATH` hoặc đặt `AUTODOCK_ADB_PATH`: app dùng được ADB đó để quét thiết bị.
- [ ] Nếu máy 2 không có BlueStacks/ADB: app vẫn mở và báo lỗi quét ADB rõ ràng, không crash.
- [ ] Lưu danh sách giả lập, đóng hẳn app, mở lại: danh sách còn nguyên (lưu tại `%LOCALAPPDATA%\AutoDock\device-research.json`).
- [ ] Nếu BlueStacks trên máy 2 thiếu driver/ảo hóa: ghi rõ app báo gì; không kỳ vọng AutoDock tự cài driver.

## Mẫu ghi kết quả

```text
Ngày/giờ:
Máy:
Windows / kiến trúc:
.NET SDK/runtime đã cài:
BlueStacks / vị trí:
ADB dùng được:
Kết quả từng mục:
Lỗi gặp phải (nếu có):
File/thay đổi kèm theo:
```
