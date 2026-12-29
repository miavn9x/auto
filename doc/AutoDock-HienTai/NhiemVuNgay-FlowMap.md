# Flow map nhiệm vụ ngày · client 1.2.4 và AutoDock

Nguồn game là bundle Cocos/config tĩnh client 1.2.4. Tên message/route mô tả code client, không chứng minh server/live state và không tạo public API.

## Mở bảng và phân biệt nút hàng

- Biểu tượng kẹp giấy/nhiệm vụ góc dưới trái đã được quan sát mở `TaskView`; tab `Nhiệm Vụ Hàng Ngày` là bảng daily.
- Static main UI `SeaMainTask.onClickAchieve()` mở `TASK_VIEW` không args. Route `JumpProxy.jumpToModule` cho main/side/daily cũng mở `TASK_VIEW` kèm `args[0]`.
- `TaskView.open`: route daily với `args[0] == 1` chọn tab daily; `args[0] == 3` chọn video nếu hiện; không args chọn tab dựa `dailyTask.hasReward()`. Chưa xác minh được chỉ số route/tab của `Nhiệm Vụ Phát Triển`; không suy ra là `2` khi chưa có bằng chứng static.
- Tài nguyên Việt hóa static `Achievement/Main.xml` ánh xạ `btn_daily` → `Nhiệm Vụ Hàng Ngày`, `btn_main` → `Nhiệm Vụ Phát Triển`, `btn_video` → `Truyện Tranh`. Đây là ID control/tên hiển thị, không phải tab index hay lời gọi có thể gửi từ ADB. Resource này không có `btn_back`; các chuỗi `btn_back` chung ở resource khác chưa chứng minh callback quay lại của `TaskView`.
- `AutoDock.DailyQuestFlowCatalog` lưu `DailyTaskPanel = 9` và `DailyTaskPanelTabIndex = 1`. Call path chỉ chạy khi master giả lập ON, activity `Làm nhiệm vụ ngày` ON và lựa chọn con `login` ON. Dispatcher theo thứ tự hiển thị gọi `CocosTaskPanelOpener` native C# bên trong queue theo serial; helper JDI nhúng gọi `UIManager.show(TASK_VIEW, 1)`, chờ TaskView nạp rồi gọi handler Cocos `_onBtnDailyTask` của node `btn_daily`. Helper đọc `_ctl_panel.selectedIndex` và chỉ tiếp tục khi bằng `1`; runtime trên BlueStacks đã xác nhận view visible, daily available và index 1, không dùng tọa độ. Nếu serial chưa online, cấu hình được giữ và dispatch sau discovery online. Sau khi chọn tab ngày, helper tìm row/model task 1001; nếu `rewardClaimed=true` hoặc state index 2 thì bỏ qua không gọi lại, nếu chưa đủ tiến độ (state index 0/`progressComplete=false`) thì bỏ qua, chỉ gọi `_onBtnOperate()` một lần khi state index 1 và chưa claimed; không xử lý quest khác. Tắt master/activity/login, xóa giả lập hoặc đóng app hủy attempt đang chờ và chặn log kết quả. `progress==targetProgress` chỉ là hoàn thành tiến độ, không phải đã nhận.
- Quét resource Việt hóa plaintext thấy `btn_back` thuộc `Battle/pop/StageBattleWinPop.xml`, `Battle/pop/TowerBattleWinPop.xml` và `HeroDetail/panel/HeroSkinPanel.xml`; không thấy nó trong `Achievement/Main.xml`. FGUI prefab `ui_achievement` có node `btn_close` trong đoạn component `FunctionPreviewPop`, nhưng chưa chứng minh đó là mũi tên quay lại của `TaskView` chính hoặc có callback nào. Không dùng các nút màn khác làm bằng chứng và không coi Android Back key/tọa độ là callback static.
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
- Runtime/static node path đã xác nhận: `TaskView._mc_daily_task._lst_daily_task` → row `name=1001` → control `btn_operate` (`_btn_operate`), bind với handler `_onBtnOperate`. `_refreshState()` đặt state index `0` khi chưa đủ tiến độ, `1` khi đủ tiến độ/chưa nhận, `2` khi đã nhận. `mc_reward` chỉ được `_gotReward()` dùng làm vị trí hiệu ứng thưởng; click binding nằm trên `_btn_operate`. Vậy `btn_operate` là đúng control tương tác, nhưng chỉ là nút nhận khi state index `1`; không được gọi mù. Row phải được chọn theo `itemData.id == 1001`/`name == "1001"` sau khi render; không dùng `getChildAt(0)` làm selector, vì `btn_operate` tái dùng cho từng task ID. Probe trước chỉ cho thấy phần tử đầu tình cờ là 1001 ở snapshot đó, không chứng minh index 0 là selector ổn định.
- Nếu row chưa đủ progress, `btn_operate` route `MainlineBattle (0)` tới `Stage`; nhánh jump trả false nên lệnh close TaskView trong nhánh đó không chạy theo code tĩnh. Nếu đủ target và chưa claimed, `_gotReward()` gửi `DrawDailyTaskRewardRequest{id:1001}`. Runtime method source cho thấy callback nhận response `t`, rồi đặt `rewardClaimed=true`, tăng activity từ `t.activity` và gọi `updateDailyTask`; vì vậy row có thể biến mất do client refresh sau callback. Response contract không có cờ receipt riêng và cache client tự đổi không đủ chứng minh trạng thái đã được server readback; cần quan sát `SCDailyTaskUpdate`/snapshot authoritative trước khi báo đã nhận.
- Client code gợi ý task liên quan login nhưng server trigger/trạng thái tài khoản chưa xác minh. `DailyQuestPresenceTracker` chỉ là model in-memory; rule `CompletesOnGameLogin`/missing-after-observed không dùng live khi chưa có authoritative connector. Dòng mô tả `tools/open-daily-task-v3.ps1` và cửa sổ chờ 8 giây là lịch sử thử nghiệm V3, không phải call path hiện hành của app. Bản app gọi native C# `CocosTaskPanelOpener` với Java JDI helper nhúng, chờ tối đa 30 giây để quan sát cờ phía client; nếu thiếu thì trả Unknown, không retry. Phạm vi task `1001` được phép trên LDPlayer và theo chỉ dẫn trực tiếp ngày 2026-12-29 cũng trên BlueStacks. Một lượt quét read-only trên BlueStacks từng thấy model `_mc_daily_task._taskResp.dailyTask` có `progress=1`, `targetProgress=1`, `rewardClaimed=true` trong khi row đã ẩn; đây là tín hiệu client, không phải server readback. Luôn phân biệt `progress==targetProgress` với đã nhận.

## Task 1002 · Chiêu Mộ Anh Hùng

- Game config route task 1002 qua `HeroRecruit` (jump module 3). Production executor là `HeroRecruitmentTask1002Executor`, dispatcher gọi khi master, activity ngày và child `summon-heroes` bật. Đã `>=2/2` thì bỏ qua; state 0 route qua row task, reuse TaskView nếu đã mở rồi chờ UI settle.
- Checkbox `UseFreeHeroRecruitment` ON chọn free-only: gọi `_onBtnSingleRecruit()` chỉ khi free ready. OFF chọn mode dùng thẻ: preflight số thẻ cho phần còn thiếu, dùng free trước nếu ready, rồi gọi nút đơn `_onBtnSingleRecruit()` khi timer free đã chạy. Không gọi x10.
- Mỗi lượt quay hiện popup kết quả. Khi mode thẻ còn thiếu tiến độ, executor kiểm tra số thẻ, chạm CTA popup `Chiêu Mộ x1`, rồi poll task readback trước lượt kế; dừng khi đạt 2/2, thiếu thẻ hoặc readback không xác nhận. Popup cuối đóng và quay về TaskView. Nếu task đã `2/2` từ lần chạy trước nhưng màn Chiêu Mộ vẫn mở, executor kiểm tra window rồi back tối đa hai lần, đọc lại sau mỗi lần để đóng popup/màn quay mà không gọi lượt mới. Mode free-only không dùng CTA tiếp tục vì có thể tiêu thẻ; phần thiếu được log và retry nền ngẫu nhiên 55–65 phút, ngoài queue để quest khác chạy.
- Không claim task reward. C# executor/JDI helper đã qua `build.cmd verify`; chưa live-confirm sau thay đổi này. Vị trí popup x1 được suy ra từ UI đã quan sát trên màn hình 720×1280 và scale theo `wm size`; bố cục khác chưa được xác minh live.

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

- Catalog UI có 18 lựa chọn; map game có 17 task ID. AutoDock có `DailyTaskProtocolMessages` + `DailyTaskProtocolCodec` để encode/decode protobuf thuần offline và `LoginQuestPlanner` để lập plan task 1001 từ report/presence. Chúng không có transport/callsite runtime; planner không gửi action. Luồng Cocos one-shot task 1001 là call path riêng, không dùng các class này.
- `DailyQuestExecutionQueue` chỉ sắp thứ tự lựa chọn; `HeroRecruitmentPlanner` chỉ lập plan từ input caller. Chưa có live inventory/progress reader hoặc gameplay executor.
- `IGameStateReader` live mặc định trả `Unsupported`; JSON reader chỉ offline. Không báo `Done`, `RewardAvailable` hoặc `Claimed` từ static map/cache.
- Không có public quest IPC/API đã xác minh. One-shot mở TaskView + thử claim task 1001 đã tích hợp qua Cocos bridge native C# khi cả ba công tắc master/activity/login ON; attempt có cancellation và log bị chặn khi công tắc tắt. Runtime reader/executor quest tổng quát vẫn không có. Task 1001 cần authoritative snapshot và server readback trước khi xác nhận claim; client `rewardClaimed=true` chỉ là quan sát client. Thiếu xác nhận client trong 30 giây trả `Unknown`, không retry. Task đã claimed hoặc chưa đủ tiến độ được bỏ qua, không gọi handler.
- Gói XAPK local có prefab/tài nguyên `ui_achievement`, nhưng không chứa mã Cocos route dạng đọc được trong entry đó; phần script hot-update đã khảo sát trước có header NHPK mã hóa/nén. Bằng chứng hiện tại chỉ chốt tab daily index 1; muốn chốt tab development cần nguồn static plaintext/edition đã giải mã hợp lệ hoặc callsite đủ rõ, không dùng UI guess.
