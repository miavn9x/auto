# Flow map nhiệm vụ ngày · client 1.2.4 và AutoDock

Nguồn game là bundle Cocos/config tĩnh client 1.2.4. Tên message/route mô tả code client, không chứng minh server/live state và không tạo public API.

## Mở bảng và phân biệt nút hàng

- Biểu tượng kẹp giấy/nhiệm vụ góc dưới trái đã được quan sát mở `TaskView`; tab `Nhiệm Vụ Hàng Ngày` là bảng daily.
- Static main UI `SeaMainTask.onClickAchieve()` mở `TASK_VIEW` không args. Route `JumpProxy.jumpToModule` cho main/side/daily cũng mở `TASK_VIEW` kèm `args[0]`.
- `TaskView.open`: route daily với `args[0] == 1` chọn tab daily; `args[0] == 3` chọn video nếu hiện; không args chọn tab dựa `dailyTask.hasReward()`.
- `DailyTaskItem.btn_operate` là action của row đã nạp, không mở bảng. Chưa đủ target thì thử jump module; đủ target và chưa claim thì gọi `_gotReward()`.
- Menu từng được mở để nhận diện entry/tab; không bấm reward hay gửi claim.

## Dữ liệu và protocol tĩnh

- Login gửi `DailyTaskInfoRequest`; snapshot vào `DailyTaskModel.setData` từ batch login, `LoginProxy.requestPlayerInfo` hoặc `DailyTaskModel.resetDaily`.
- `DailyTaskInfoResponse`: field 1 `dailyTask` (repeated `DispDailyTask`); field 2 `dailyActivity` int32; field 3 `weeklyActivity` int32; field 4 `dailyRewardClaimed` repeated int32; field 5 `weeklyRewardClaimed` repeated int32; field 6 `dailyResetTime` int32.
- `DispDailyTask`: field 1 `id`, 2 `progress`, 3 `targetProgress` int32; field 4 `rewardClaimed` bool.
- `DrawDailyTaskRewardRequest` mang `id`; `DrawDailyTaskRewardResponse` có `activity`, không có receipt/claimed riêng. Push/reset: `SCDailyTaskUpdate{task}`, `SCDailyTaskReset{dailyTask,dailyResetTime}`, `SCDailyWeeklyReset` rỗng.
- Model/cache và callback client không xác nhận claim server. Cần authoritative readback; AutoDock chưa có đường đó.

## Task 1001 · Đăng nhập

- Config client: `type=登录游戏`, mô tả đăng nhập trò chơi, `point=5`, `exp=100`, `moduleId` rỗng.
- Nếu row chưa đủ progress, `btn_operate` route `MainlineBattle (0)` tới `Stage`; nhánh jump trả false nên lệnh close TaskView trong nhánh đó không chạy theo code tĩnh. Nếu đủ target và chưa claimed, `_gotReward()` gửi `DrawDailyTaskRewardRequest{id:1001}`.
- Client code gợi ý task liên quan login nhưng server trigger/trạng thái tài khoản chưa xác minh. `DailyQuestPresenceTracker` chỉ là model in-memory; rule `CompletesOnGameLogin`/missing-after-observed không dùng live khi chưa có authoritative connector.

## Map taskId → route client

| ID | Lựa chọn | JumpModuleId / route tĩnh |
|---:|---|---|
| 1001 | Đăng nhập | 0 · MainlineBattle/Stage |
| 1002 | Chiêu Mộ Anh Hùng | 3 · HeroRecruit |
| 1003 | Chiến đấu Thử Thách | 12 · MainlineDungeon |
| 1004 | Nhận thưởng Vắng Mặt Thử Thách | 7 · AfkReward |
| 1005 | Đấu Trường | 5 · Arena |
| 1006 | Đổi | 8 · Gold |
| 1007 | Cửa Hàng Giảm Giá | 14 · DiscountShopBuilding |
| 1008 | Giao Dịch | 25 · TradeShipBuilding |
| 1009 | Boss AI | 45 · TrialHeroExperience |
| 1010 | Cướp Biển | 33 · WorldPirate |
| 1011 | Tình Báo Liên Minh | 64 · AllianceIntel |
| 1012 | Chiêu Mộ quân Liên Minh | 32 · AllianceOrders |
| 1013 | Trợ Giúp đồng minh | 22 · AllianceHelp |
| 1014 | Yêu Cầu Trợ Giúp | 23 · AllianceHelpRequests |
| 1015 | Tranh Đoạt Thành Trì | 44 · CityWar |
| 1016 | Săn Kho Báu Phiêu Lưu | 79 · MuseumExploration |
| 1017 | Đấu Điểm | 66 · CrossServerLeague |
| — | Tiêu hao thể lực trong Hợp Nhất Nơi Trú Ẩn | Không có entry trong DailyTaskCfg 1.2.4 |

## Trạng thái AutoDock

- Catalog UI có 18 lựa chọn; map game có 17 task ID. AutoDock có `DailyTaskProtocolMessages` + `DailyTaskProtocolCodec` để encode/decode protobuf thuần offline và `LoginQuestPlanner` để lập plan task 1001 từ report/presence. Không có transport/callsite runtime; planner không gửi action.
- `DailyQuestExecutionQueue` chỉ sắp thứ tự lựa chọn; `HeroRecruitmentPlanner` chỉ lập plan từ input caller. Chưa có live inventory/progress reader hoặc gameplay executor.
- `IGameStateReader` live mặc định trả `Unsupported`; JSON reader chỉ offline. Không báo `Done`, `RewardAvailable` hoặc `Claimed` từ static map/cache.
- Chưa có public quest IPC/API được xác minh. Runtime scope chỉ task 1001; cần authoritative snapshot, invocation an toàn và server readback.