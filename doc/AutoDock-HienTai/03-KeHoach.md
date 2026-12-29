# 03 · Kế hoạch và trạng thái thực hiện

**Đối chiếu source:** 2026-12-29. Lịch sử build/test trong handoff chỉ là lịch sử; trạng thái capability bên dưới được xác định từ code và callsite.

## Đã có trong app

- Danh sách giả lập ADB được lưu bằng JSON schema 2, giữ hồ sơ offline, aliases và thứ tự; master auto luôn OFF khi mở app.
- Discovery dùng một ADB chính ổn định. BlueStacks đang chạy nhưng chưa xuất hiện trong ADB được nối từ cổng đọc trong `bluestacks.conf`. Identity/package probe có cache; deep runtime và ANR check được throttle.
- Có lifecycle cho BlueStacks/LDPlayer, giám sát runtime/recovery khi master ON, cùng các tính năng banner/account-conflict theo setting hẹp.
- Dispatcher chạy activity đã bật theo thứ tự hiển thị. Riêng `Làm nhiệm vụ ngày` có one-shot nhận thưởng login task 1001 khi cả master, activity và checkbox con `login` đều ON. Attempt bị hủy khi một điều kiện tắt hoặc dòng/app bị đóng/xóa.
- Helper C# + Java JDI đã nối vào call path để mở TaskView/tab ngày, kiểm tra row/model task 1001, chỉ gọi handler ở state index 1 chưa claimed và đợi tối đa 30 giây tín hiệu client. Đã claimed/chưa đủ tiến độ thì bỏ qua; không retry.

## Còn thiếu

- Chưa có live `IGameStateReader`, authoritative task snapshot, session/period coordinator, claim journal hoặc server readback độc lập.
- `rewardClaimed=true`/state index 2 là tín hiệu client. Thiếu tín hiệu trong thời hạn trả `Unknown`; không được báo server đã ghi nhận.
- Activity khác và task khác chưa có reader/executor; lựa chọn UI chỉ lưu cấu hình. State machine, queue, planner và protobuf codec chưa nối vào runtime quest.

## Cổng tiếp theo

1. Chỉ mở rộng task 1001 nếu tìm được snapshot authoritative và server readback trong phạm vi đã cho phép; nếu chưa có, giữ giới hạn hiện tại.
2. Không mở rộng package, task hoặc gameplay dựa trên static map hay hành vi client.
3. Trước khi sửa, trace call path và cập nhật test phù hợp; khi người dùng yêu cầu kiểm chứng, dùng `build.cmd verify test` để không chạm bản đang dùng.

## Ranh giới

Không dùng macro, tọa độ, screenshot/OCR/pixel matching hoặc accessibility/UI-tree để đọc/điều khiển quest. Không bypass anti-cheat/anti-tamper hoặc trích xuất credential/session token. Không coi checkbox, progress hoàn tất hoặc callback client là bằng chứng server đã nhận thưởng.
