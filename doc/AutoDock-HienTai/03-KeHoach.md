# 03 · Kế hoạch triển khai và cổng kiểm chứng

## Trạng thái mở đầu

Thiết bị/giả lập, cấu hình activity và service lập kế hoạch quest đã có. OpenCode vừa thêm protobuf codec cùng LoginQuestPlanner thuần offline; task đó báo `build.cmd verify test` đạt 108/108. Chưa có game live reader/executor; `UnverifiedGameStateReader` vẫn trả `Unsupported`. Bundle Cocos 1.2.4 xác định flow static task 1001 nhưng chưa chứng minh live state, invocation an toàn hoặc server readback.

## Gate 0 · Scope và bằng chứng

- Task runtime duy nhất được chỉ định: `1001`, package `com.thegioinuoc.vn`, LDPlayer.
- Dùng static client facts làm giả thuyết định vị; không gọi chúng là public API hoặc live capability.
- Không lấy credential/session token, bypass anti-cheat/anti-tamper, hoặc dùng screenshot/OCR/tọa độ/UI-tree/macro.
- Nếu attach/invoke gây crash hoặc cần né bảo vệ, dừng và giữ `Unsupported`.

**Đạt:** có đường đọc/invoke trong scope không vượt ranh giới và có server readback. Chưa đạt thì không nối executor.

## Gate 1 · Snapshot task 1001

Xác minh authoritative presence, progress/target, claim state và reset period. Gắn đúng phiên/nhân vật bằng metadata không nhạy cảm; thử stale/reconnect/version mismatch. Client cache hoặc lần thấy task trong UI không đủ.

**Đạt:** snapshot ổn định, cùng kỳ và đối chiếu được thay đổi theo server. Không quét UI để thay nguồn state.

## Gate 2 · Claim thử có đối soát

Chỉ khi Gate 1 đạt và server xác nhận task đủ điều kiện/chưa claim: gửi tối đa một request task 1001. Phân biệt transport ACK với kết quả; response chỉ có activity hoặc mơ hồ thì đọc lại task state. Mất response thành `UnknownOutcome`; không retry trước khi đối soát.

**Đạt:** lưu pre-state, request correlation, server result và readback; không suy thành công từ client flag.

## Gate 3 · Tích hợp sản phẩm

Sau khi hai gate đạt mới thiết kế adapter `GameConnection`, session coordinator, journal và UI status. UI phải hiển thị source/time/reason, giữ `Unsupported` khi adapter không khả dụng, không coi checkbox là lệnh chạy.

## Gate 4 · Mở rộng

Task 1002–1017 và mục không có task ID chưa được mở runtime theo suy luận từ static map. Cần chỉ dẫn scope riêng hoặc hợp đồng được hỗ trợ, cùng policy phí/đối soát từng task.

## Kiểm tra dự án

- Khi cần xác minh code, `build.cmd verify` build vào `bin/build-test/`; chỉ chạy test khi được yêu cầu hoặc cần thiết cho thay đổi.
- Bản dùng thật `bin/AutoDock.exe`; không ghi đè khi app đang mở.
- Build/test pass, fixture, bundle static và cờ client không chứng minh live capability.