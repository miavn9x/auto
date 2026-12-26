# Luồng nhiệm vụ ngày đã rà từ client 1.2.4

Nguồn rà là bundle Cocos `main/index.js` và bảng `config_vi/DailyTaskCfg` trong gói game cài trên emulator. Không dựa vào ảnh để suy ra target.

## Luồng dữ liệu

1. Client gửi `DailyTaskInfoRequest`; `DailyTaskInfoResponse` đưa `dailyTask` vào `DailyTaskModel`.
2. Mỗi dòng mang `id`, `progress`, `targetProgress` và `rewardClaimed`. `SCDailyTaskUpdate` cập nhật một dòng; `SCDailyTaskReset` và `SCDailyWeeklyReset` làm mới kỳ tương ứng.
3. Nếu chưa đạt target, `DailyTaskItem` lấy `type` từ `DailyTaskCfg`, đổi sang `JumpModuleId`, rồi gọi `JumpProxy.jumpToModule`.
4. Nếu đạt target nhưng chưa nhận, client gửi `DrawDailyTaskRewardRequest` kèm `id`.

## Map taskId sang luồng điều hướng trong client

| taskId | Mục trong AutoDock | JumpModuleId | Luồng client đã xác định |
|---:|---|---:|---|
| 1001 | Đăng nhập | 0 | Mở TaskView qua JumpModuleId 9 với args[0]=1 để chọn tab nhiệm vụ ngày; sau đó thao tác task 1001 mới route sang scene chính tuyến (module 0). Task hoàn thành khi login game. |
| 1002 | Chiêu mộ Anh Hùng | 3 | Kiểm tra tòa nhà Broadcast rồi mở tuyển Anh Hùng; quest yêu cầu 2 lần. Cấu hình có thể chọn chỉ dùng lượt miễn phí hoặc dùng đúng 2 thẻ chiêu mộ. Thiếu đủ 2 tài nguyên đã chọn thì bỏ qua, không chạy một phần. |
| 1003 | Chiến đấu Thử Thách | 12 | Kiểm tra module chính tuyến rồi mở scene Stage |
| 1004 | Thưởng vắng mặt Thử Thách | 7 | Kiểm tra module chính tuyến rồi mở Offline Reward |
| 1005 | Đấu Trường | 5 | Qua sea scene tới tòa Arena |
| 1006 | Đổi | 8 | Kiểm tra module điểm vàng, gửi ClickGoldInfoRequest rồi mở popup |
| 1007 | Cửa Hàng Giảm Giá | 14 | Qua sea scene tới Shop với nhánh Discount |
| 1008 | Giao Dịch | 25 | Qua sea scene tới tòa Trade Ship |
| 1009 | Boss AI | 45 | Kiểm tra Trial rồi mở Trial Hero Experience |
| 1010 | Cướp Biển | 33 | Mở world; cần Fleet và world đã mở, chọn mục tiêu pirate phù hợp |
| 1011 | Tình Báo Liên Minh | 64 | Kiểm tra Alliance Intel rồi mở Radar |
| 1012 | Chiêu Mộ quân cho thành phố Liên Minh | 32 | Kiểm tra Alliance rồi mở Guild Orders |
| 1013 | Trợ Giúp đồng minh | 22 | Kiểm tra Alliance rồi mở Guild Help |
| 1014 | Yêu cầu Trợ Giúp | 23 | Kiểm tra Alliance rồi mở My Help Requests |
| 1015 | Tranh Đoạt Thành Trì | 44 | Mở world và chọn thành địch theo declaration hoặc thành lân cận |
| 1016 | Săn Kho Báu Phiêu Lưu | 79 | Qua Museum flow rồi mở Museum Exploration |
| 1017 | Đấu Điểm | 66 | Kiểm tra Cross Server League; dòng bị ẩn nếu league chưa mở |
| — | Tiêu hao Thể Lực trong Hợp Nhất Nơi Trú Ẩn | — | Không có trong `DailyTaskCfg` của client 1.2.4; cần đối chiếu nguồn live/update |

## Quy tắc task đăng nhập 1001

- Khi snapshot authoritative có task `1001`, ghi nhận task đang hiện diện.
- Nếu task đã từng hiện trong cùng kỳ ngày rồi biến mất khỏi snapshot authoritative, đánh dấu `Done` và bỏ qua khi quest đang bật. Riêng `1001` cũng là `Done` nếu snapshot authoritative đầu tiên sau login đã không còn task, vì client xác nhận loại task này hoàn thành khi login.
- `DailyQuestPresenceTracker` giữ dấu vết trong bộ nhớ của tiến trình; caller phải cung cấp task IDs, kỳ ngày và trạng thái enabled từ connector game. Hiện AutoDock chưa có connector đó, nên quy tắc đã được mô hình hóa nhưng chưa chạy trong runtime.

## Công tắc tổng và thứ tự hàng chờ

- Checkbox giả lập (`AutoRequested`) là công tắc tổng. Tắt nó thì các chức năng con không được phép gửi thao tác; cài đặt checkbox con vẫn được giữ.
- Đóng hẳn AutoDock thoát tiến trình và dừng auto. Thu nhỏ xuống khay vẫn giữ tiến trình chạy.
- Cấu hình nhiệm vụ có thứ tự `Ngẫu nhiên` (mặc định) hoặc `Tuần tự`. `DailyQuestExecutionQueue` loại task đã done/chưa resolve và chỉ dequeued từng task để caller await xong mới lấy task kế tiếp. `DeviceOperationCoordinator` tiếp tục tuần tự hóa lệnh ADB/game theo từng serial.
- Vì chưa có connector game, hàng chờ chỉ tạo được kế hoạch; chưa có executor để chạy các task thật.

### Chiêu Mộ Anh Hùng 2 lần

- Checkbox con `UseFreeHeroRecruitment` được lưu theo hồ sơ. Chọn thì chỉ dùng lượt miễn phí; bỏ chọn thì chỉ dùng thẻ chiêu mộ.
- `HeroRecruitmentPlanner` chỉ lập plan khi quest đã chọn và snapshot Tracking có taskId 1002. `RewardAvailable`/`CompletedUnclaimed` thì lập bước nhận thưởng trước, không summon thêm; `CompletedRewardUnknown`/`RewardConfirmed` coi là xong; trạng thái `InProgress` với target=2 thì đi tới nhà Chiêu Mộ và chỉ lập số lượt còn thiếu (0/2 cần 2, 1/2 cần 1). Thiếu tài nguyên thì skip toàn quest, không fallback sang nguồn khác.
- Planner chỉ nhận số lượt từ caller; chưa có nguồn inventory live hoặc executor game được nối. Vì vậy đây là logic kiểm tra/kế hoạch, chưa thao tác trên giả lập.

## Giới hạn đã xác minh

Các route ở trên là route nội bộ Cocos. Gói cài không khai báo public IPC/provider cho gọi `JumpProxy`, và app không debuggable (`run-as` bị từ chối). Vì vậy AutoDock có map tĩnh của client, nhưng chưa có connector để nhận live protobuf state hoặc gọi các route nội bộ. Không gửi `DrawDailyTaskRewardRequest` hay lệnh điều hướng từ AutoDock cho tới khi transport/adapter được xác minh.
