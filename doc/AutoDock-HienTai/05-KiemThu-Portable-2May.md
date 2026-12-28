# Kiểm thử bản portable trên 2 máy

Đây là checklist nghiệm thu thủ công. Các số liệu build/test đã ghi là snapshot lịch sử của thời điểm thực hiện, không phải xác nhận artifact hiện tại. Máy thứ hai vẫn chờ người dùng kiểm thử.

## Bản cần kiểm thử

- Tạo trên máy phát triển: `build.cmd portable`.
- File cần copy: `bin\portable\AutoDock.exe` (một file, self-contained .NET 10 win-x64).
- Không cần copy `obj`, `src` hoặc thư mục build khác.

## Phân biệt output

- `build.cmd` tạo bản dev framework-dependent dưới `bin/`; máy đích cần .NET.
- `build.cmd test` đặt test runner dưới `bin\tests`.
- AI kiểm tra cô lập bằng `build.cmd verify` (`bin/build-test/`) hoặc `build.cmd verify test`; không ghi vào bản dùng thật `bin\AutoDock.exe`.
- `build.cmd portable` tạo `bin\portable\AutoDock.exe`; `bin\.publish-stage` là thư mục tạm và bị dọn sau publish.

## Máy 1 · Máy phát triển hiện tại

Các mục sau là kết quả đã ghi cho một bản cũ, không được dùng làm trạng thái build mới nhất:

- [x] Portable self-contained từng khởi động trên máy phát triển khi thiếu .NET từ PATH/DOTNET_ROOT.
- [x] File portable từng được copy riêng ra thư mục tạm và khởi động.
- [x] Khi ghi nhận, bộ test có 50/50 pass; test suite/source đã thay đổi sau đó, nên con số này không đại diện test hiện hành.
- Ghi chú: không thay thế kiểm tra bản build hiện tại hoặc test trên máy thứ hai.

## Máy 2 · Máy đích (cần người dùng thực hiện)

Ghi Windows/kiến trúc, .NET, vị trí BlueStacks, ADB và virtualization trước khi thử.

- [ ] Copy riêng `AutoDock.exe` sang thư mục bất kỳ và mở app; xác nhận không cần .NET runtime.
- [ ] Nếu BlueStacks nằm ở đường dẫn khác, app tìm được ADB/instance.
- [ ] Nếu chỉ có ADB trong PATH hoặc `AUTODOCK_ADB_PATH`, app dùng được để discovery.
- [ ] Thiếu BlueStacks/ADB thì app vẫn mở và báo lỗi discovery rõ ràng.
- [ ] Lưu danh sách thiết bị, thoát hẳn, mở lại và xác nhận danh sách còn trong `%LOCALAPPDATA%\AutoDock\device-research.json`.
- [ ] Ghi riêng lỗi driver/ảo hóa; AutoDock không tự cài driver.

## Mẫu ghi kết quả

```text
Ngày/giờ:
Máy:
Windows / kiến trúc:
.NET SDK/runtime:
BlueStacks / vị trí:
ADB dùng được:
Kết quả từng mục:
Lỗi:
File/thay đổi kèm theo:
```