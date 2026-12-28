# AutoDock · Bản nhớ nhanh cho agent

**Đối chiếu: 2026-12-28.** Code và tài liệu chuẩn hiện hành là căn cứ; handoff cũ chỉ là lịch sử.

## Hiện trạng

- App duy nhất: `src/AutoDock/AutoDock.csproj` (WinForms .NET 10), module tại `src/AutoDock/<Module>/`; output build trong `bin/`.
- BlueStacks/LDPlayer có adapter discovery/lifecycle; UI gọi `DeviceOperationCoordinator` để tuần tự theo serial/stable device key.
- Công tắc tổng mặc định OFF khi mở. `Làm nhiệm vụ ngày` lưu 18 lựa chọn nhưng chưa đọc/điều khiển game.
- DailyQuest có static map 17 task ID, validator/state machine, presence tracker, planner/queue, protobuf models + codec thuần offline và LoginQuestPlanner. Chưa nối game live; OpenCode báo build/test offline 108/108.
- `IGameStateReader`: default `Unsupported`; JSON reader chỉ offline. Chưa có live connector, session coordinator, executor hoặc claim journal.
- Flow task 1001, schema và callsites: [NhiemVuNgay-FlowMap.md](NhiemVuNgay-FlowMap.md). Private Cocos message không phải public IPC; chưa có live state/invocation/readback.
- Runtime scope hẹp: `com.thegioinuoc.vn`/LDPlayer/task `1001`; không bypass anti-cheat/anti-tamper, không lấy credential/session token, không mở rộng quest. Claim cần server readback.
- Menu daily đã từng mở thủ công để xác định TaskView; không claim. Đây không phải capability AutoDock.

## Việc hiện hành

Xác minh snapshot task 1001 authoritative và invocation an toàn trong scope. Nếu không đạt, giữ `Unsupported`. Không dùng ảnh/OCR/pixel, tọa độ, macro hoặc accessibility/UI-tree cho quest. Xem [README](README.md), [kiến trúc](02-KienTruc.md), [kế hoạch](03-KeHoach.md), [nghiên cứu](07-NghienCuu-KyThuat-Memory-RE.md).

## Nạp ngữ cảnh và phối hợp

1. Đọc `AGENTS.md`, `src/AutoDock/AGENTS.md`, handoff mới nhất và bus liên quan.
2. Trước khi sửa source, xem cây và callsite; source chỉ dưới `src/AutoDock/<Module>/`.
3. Bus task cần ID, owner/file, output; agent ACK trước khi sửa. Bus và handoff chỉ append.
4. Sau mọi nhiệm vụ, append handoff; không ghi bí mật. Chỉ sửa memory khi có tri thức bền.
5. Khi tài liệu lệch code, kiểm chứng code và ghi rõ `Unsupported` thay vì đoán.

## Lệnh

- Build kiểm tra cô lập: `build.cmd verify` → `bin/build-test/`.
- Build và test cô lập: `build.cmd verify test`.
- Bản dùng thật: `build.cmd` → `bin/AutoDock.exe`; portable: `build.cmd portable` → `bin/portable/AutoDock.exe`.

Đọc thêm theo việc: `01-YeuCau.md`, `02-KienTruc.md`, `03-KeHoach.md`, `05-KiemThu-Portable-2May.md`, `06-GiamDungLuong-ChongDichNguoc.md`, `07-NghienCuu-KyThuat-Memory-RE.md`, `08-KeHoach-TichHop-LDPlayer.md`.