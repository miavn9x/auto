# 07 · Nghiên cứu connector game và task 1001

**Cập nhật 2026-12-28.** Tài liệu này chỉ giữ kết luận kỹ thuật còn cần cho connector. Lịch sử thao tác từng lượt nằm trong handoff/bus.

## Kết luận hiện tại

- Client Cocos 1.2.4 có protocol/model nội bộ daily task và route `TaskView`; đây không phải public API/IPC của AutoDock.
- AutoDock hiện có `DailyTaskProtocolMessages`/`DailyTaskProtocolCodec` và `LoginQuestPlanner` thuần offline; theo lần rà callsite hiện chưa nối chúng với `GameConnection`/transport. `IGameStateReader` chưa có implementation live: reader mặc định trả `Unsupported`, JSON reader chỉ offline.
- Theo chỉ dẫn 2026-12-27, `com.thegioinuoc.vn` trên LDPlayer/task `1001` được thử runtime; theo chỉ dẫn trực tiếp ngày 2026-12-29, cùng task `1001` được phép trên BlueStacks. Không bypass anti-cheat/anti-tamper, không trích xuất credential/session token, không target package/task/gameplay khác.
- Chưa có authoritative live snapshot task 1001 hoặc server readback. AutoDock reader/executor quest tổng quát tiếp tục `Unsupported`; `CocosTaskPanelOpener` native C# đã tích hợp one-shot mở TaskView, chọn tab ngày, tìm row/model 1001; bỏ qua nếu `rewardClaimed=true`/state index 2 hoặc chưa đủ tiến độ, chỉ gọi `_onBtnOperate()` khi state index 1 và chưa claimed, chờ tối đa 30 giây tín hiệu `rewardClaimed=true`; thiếu xác nhận trả `Unknown`, không retry, không báo `Claimed` khi chưa có server readback. V3 direct test gọi handler một lần trên BlueStacks; callback không xuất hiện trong cửa sổ 8 giây cũ, sau đó quét read-only thấy model entry 1001 `rewardClaimed=true` và row 1001 ẩn.

## Bằng chứng static client 1.2.4

1. `DailyTaskInfoRequest`/`DailyTaskInfoResponse` nạp snapshot vào `DailyTaskModel`; `DispDailyTask` gồm id/progress/target/rewardClaimed. Push/reset events cập nhật model.
2. Row `DailyTaskItem.btn_operate` nếu đủ target và chưa claimed gọi `_gotReward()` để gửi `DrawDailyTaskRewardRequest{id}`. Callback đổi cờ client. Response static chỉ có `activity`, chưa phải receipt riêng chứng minh task đã claim.
3. Task 1001 có type đăng nhập, point 5, exp 100, `moduleId` rỗng. Row chưa đủ progress route nội bộ tới MainlineBattle/Stage. Server trigger, trạng thái tài khoản và thời điểm claim chưa được xác minh.
4. `TaskView` được mở bởi `SeaMainTask.onClickAchieve()` hoặc route `JumpProxy.jumpToModule` cho main/side/daily. `btn_operate` là action trên row đã nạp, không phải nút mở bảng.
5. Manifest APK đã khảo sát không công bố component/provider đọc quest hoặc semantic claim. DEX có `CocosJavascriptJavaBridge.evalString` và `CocosHelper.runOnGameThread`; đây là bridge cùng process, không phải external invocation contract.

Chi tiết schema/callsites và map 1001–1017 ở [NhiemVuNgay-FlowMap.md](NhiemVuNgay-FlowMap.md).

## Runtime đã thử và giới hạn

- Memory scan trước đây có candidate task ID nhưng không giữ được object/address ổn định, không ra snapshot/readback đáng tin.
- Attach Frida từng làm game crash/restart; đã dừng. Không lặp hoặc né anti-tamper. LLDB chưa tìm được đường invoke `evalString` khả dụng và chưa đọc task state.
- Hot-update bundle có header NHPK, encrypted/compressed; manifest/settings đã đọc không lộ key. Không giải mã/bypass protection để mở rộng scope.
- V3 dùng breakpoint `CocosHelper.flushTasksOnGameThread` và `CocosJavascriptJavaBridge.evalString` trên game thread. AutoDock C# đã port native sang `CocosTaskPanelOpener` (nhúng `CocosGameThreadInvoke.java`, không còn gọi PowerShell script V3): mở TaskView, chọn tab ngày, tìm row/model 1001, bỏ qua nếu đã claimed/chưa đủ tiến độ, chỉ gọi handler khi state index 1 và chưa claimed, chờ tối đa 30 giây tín hiệu `rewardClaimed=true` từ row/model. Lần thử V3 gần nhất gọi đúng handler; sau đó model có entry 1001 `rewardClaimed=true` và row 1001 ẩn. Không báo claim thành công khi chưa có server readback.

## Điều kiện trước khi claim task 1001

1. Snapshot authoritative trước action: đúng task/kỳ/nhân vật, progress đủ target, claim chưa thực hiện.
2. Invocation an toàn trong đúng package/task, không lấy credential/session token và không tác động gameplay khác.
3. Gửi tối đa một request, giữ correlation; mất response thành `UnknownOutcome`.
4. Đọc lại authoritative state sau response. Cờ `rewardClaimed` phía client hoặc `activity` đơn lẻ không xác nhận claim.

Không dùng ảnh/OCR/pixel, tọa độ, macro hoặc accessibility/UI-tree thay nguồn state/invocation. Thiếu bất kỳ gate nào thì không gửi request.
