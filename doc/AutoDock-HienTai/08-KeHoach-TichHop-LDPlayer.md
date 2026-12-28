# 08 · Tích hợp LDPlayer · trạng thái hiện hành

**Đối chiếu source: 2026-12-28.** Adapter LDPlayer đã có trong code; audit CLI cục bộ không thay cho kiểm chứng lifecycle live.

## Capability hiện có

- `AdbExecutableLocator` tìm ADB từ override, app folder, registry/thư mục LDPlayer, BlueStacks, Android SDK và PATH; UI không hardcode ổ E.
- `LdPlayerInstanceService` dùng `ldconsole.exe` (fallback `dnconsole.exe`), liệt kê instance và xác minh mapping name→serial. Chỉ thao tác khi resolve duy nhất; dùng `launch --name`/`quit --name`, sau đó xác nhận bằng ADB.
- `DeviceOperationCoordinator` được MainForm gọi: tuần tự theo serial khi online hoặc stable device key khi chưa có serial. Serial LDPlayer không đi qua resolver BlueStacks.
- `DeviceResearchStore` giữ hồ sơ thiết bị; lifecycle không tự xóa hồ sơ hay thay thứ tự lưu.

## Giới hạn còn mở

- Chưa có biên bản smoke test launch/quit an toàn trên nhiều instance. Có adapter/source và build verify không chứng minh mọi cấu hình máy chạy đúng.
- Audit cục bộ từng ghi nhận `list2`/`isrunning` báo khác ADB ở hai thời điểm. Không dùng hai lệnh đó làm nguồn authoritative; source đối chiếu lifecycle bằng ADB.
- `EmulatorStartupQueue` có implementation/tests nhưng chưa thấy production callsite. Hàng đợi đang được UI dùng cho operation theo thiết bị là `DeviceOperationCoordinator`.
- Lifecycle giả lập không xác nhận game login, character identity hay quest progress.

## Việc tiếp theo

1. Trong cửa sổ kiểm chứng không ảnh hưởng phiên người dùng, map duy nhất một instance LDPlayer rồi kiểm tra launch/quit và ADB readback.
2. Khi cần build, dùng `build.cmd verify` vào `bin/build-test/`; không ghi đè `bin/AutoDock.exe` đang dùng.
3. Giữ lifecycle emulator tách khỏi game connector/quest executor.