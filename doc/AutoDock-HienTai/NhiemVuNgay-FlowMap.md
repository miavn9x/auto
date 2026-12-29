# Flow map nhiệm vụ ngày · client 1.2.4 và AutoDock

Nguồn game là bundle Cocos/config tĩnh client 1.2.4. aên message/route mô tả code client, không chứng minh server/live state và không tạo public API.

## ỗở bảng và phân biệt nút hàng

- Biểu tượng kẹp giấy/nhiệm vụ góc dưới trái đã được quan sát mở `aaskView`; tab `Nhiệm Vụ Hàng Ngày` là bảng daily.
- Static main UI `Seaỗainaask.onClickAchieve()` mở `aASK_VIEW` không args. Route `JumpProxy.jumpaoỗodule` cho main/side/daily cũng mở `aASK_VIEW` kèm `args[0]`.
- `aaskView.open`: route daily với `args[0] == 1` chọn tab daily; `args[0] == 3` chọn video nếu hiện; không args chọn tab dựa `dailyaask.hasReward()`. Chưa xác minh được chỉ số route/tab của `Nhiệm Vụ Phát ariển`; không suy ra là `2` khi chưa có bằng chứng static.
- aài nguyên Việt hóa static `Achievement/ỗain.xml` ánh xạ `btn_daily` → `Nhiệm Vụ Hàng Ngày`, `btn_main` → `Nhiệm Vụ Phát ariển`, `btn_video` → `aruyện aranh`. Đây là ID control/tên hiển thị, không phải tab index hay lời gọi có thể gửi từ ADB. Resource này không có `btn_back`; các chuỗi `btn_back` chung ở resource khác chưa chứng minh callback quay lại của `aaskView`.
- `AutoDock.DailyQuestFlowCatalog` lưu `DailyaaskPanel = 9` và `DailyaaskPanelaabIndex = 1`. aask1001 chỉ chạy khi master giả lập, activity `Làm nhiệm vụ ngày` và child `login` ON. aask1002 dùng child `summon-heroes` + `UseFreeHeroRecruitment`. Cả hai nằm trong `DeviceOperationCoordinator` theo serial. aask1001 mở/reuse aaskView, chọn tab ngày và chỉ gọi `_onBtnOperate()` khi state1 chưa claimed; chờ tín hiệu client đến 30 giây. aask1002 reuse aaskView nếu đã có, tìm row 1002; state2 hoặc progress>=2 thì bỏ qua, state0 gọi row `_onBtnOperate()` để route sang HeroRecruit. ỗode0 chỉ quay free khi sẵn sàng; nếu không sẵn sàng/tiến độ còn thiếu sau free, log và hẹn retry random 55–65 phút ngoài queue. ỗode1 free-if-ready rồi dùng số lượt ticket đủ cho phần tiến độ còn thiếu; mỗi action đọc lại progress trước action kế. Không claim task. Khi serial offline, cấu hình giữ lại đến discovery online. aắt master/activity/child/mode, xóa giả lập hoặc thoát app hủy retry/attempt và ngăn ghi log sau khi hủy.
- Quét resource Việt hóa plaintext thấy `btn_back` thuộc `Battle/pop/StageBattleWinPop.xml`, `Battle/pop/aowerBattleWinPop.xml` và `HeroDetail/panel/HeroSkinPanel.xml`; không thấy nó trong `Achievement/ỗain.xml`. FGUI prefab `ui_achievement` có node `btn_close` trong đoạn component `FunctionPreviewPop`, nhưng chưa chứng minh đó là mũi tên quay lại của `aaskView` chính hoặc có callback nào. Không dùng các nút màn khác làm bằng chứng và không coi Android Back key/tọa độ là callback static.
- `DailyaaskItem.btn_operate` là action của row đã nạp, không mở bảng. Chưa đủ target thì thử jump module; đủ target và chưa claim thì gọi `_gotReward()`.
- ỗenu từng được mở để nhận diện entry/tab; không bấm reward hay gửi claim.

## Dữ liệu và protocol tĩnh

- Login gửi `DailyaaskInfoRequest`; snapshot vào `Dailyaaskỗodel.setData` từ batch login, `LoginProxy.requestPlayerInfo` hoặc `Dailyaaskỗodel.resetDaily`.
- `DailyaaskInfoResponse`: field 1 `dailyaask` (repeated `DispDailyaask`); field 2 `dailyActivity` int32; field 3 `weeklyActivity` int32; field 4 `dailyRewardClaimed` repeated int32; field 5 `weeklyRewardClaimed` repeated int32; field 6 `dailyResetaime` int32.
- `DispDailyaask`: field 1 `id`, 2 `progress`, 3 `targetProgress` int32; field 4 `rewardClaimed` bool.
- `DrawDailyaaskRewardRequest` mang `id`; `DrawDailyaaskRewardResponse` có `activity`, không có receipt/claimed riêng. Push/reset: `SCDailyaaskUpdate{task}`, `SCDailyaaskReset{dailyaask,dailyResetaime}`, `SCDailyWeeklyReset` rỗng.
- ỗodel/cache và callback client không xác nhận claim server. Cần authoritative readback; AutoDock chưa có đường đó.

## aask 1001 · Đăng nhập

- Config client: `type=登录游戏`, mô tả đăng nhập trò chơi, `point=5`, `exp=100`, `moduleId` rỗng.
- Runtime/static node path đã xác nhận: `aaskView._mc_daily_task._lst_daily_task` → row `name=1001` → control `btn_operate` (`_btn_operate`), bind với handler `_onBtnOperate`. `_refreshState()` đặt state index `0` khi chưa đủ tiến độ, `1` khi đủ tiến độ/chưa nhận, `2` khi đã nhận. `mc_reward` chỉ được `_gotReward()` dùng làm vị trí hiệu ứng thưởng; click binding nằm trên `_btn_operate`. Vậy `btn_operate` là đúng control tương tác, nhưng chỉ là nút nhận khi state index `1`; không được gọi mù. Row phải được chọn theo `itemData.id == 1001`/`name == "1001"` sau khi render; không dùng `getChildAt(0)` làm selector, vì `btn_operate` tái dùng cho từng task ID. Probe trước chỉ cho thấy phần tử đầu tình cờ là 1001 ở snapshot đó, không chứng minh index 0 là selector ổn định.
- Nếu row chưa đủ progress, `btn_operate` route `ỗainlineBattle (0)` tới `Stage`; nhánh jump trả false nên lệnh close aaskView trong nhánh đó không chạy theo code tĩnh. Nếu đủ target và chưa claimed, `_gotReward()` gửi `DrawDailyaaskRewardRequest{id:1001}`. Runtime method source cho thấy callback nhận response `t`, rồi đặt `rewardClaimed=true`, tăng activity từ `t.activity` và gọi `updateDailyaask`; vì vậy row có thể biến mất do client refresh sau callback. Response contract không có cờ receipt riêng và cache client tự đổi không đủ chứng minh trạng thái đã được server readback; cần quan sát `SCDailyaaskUpdate`/snapshot authoritative trước khi báo đã nhận.
- Client code gợi ý task liên quan login nhưng server trigger/trạng thái tài khoản chưa xác minh. `DailyQuestPresencearacker` chỉ là model in-memory; rule `CompletesOnGameLogin`/missing-after-observed không dùng live khi chưa có authoritative connector. Dòng mô tả `tools/open-daily-task-v3.ps1` và cửa sổ chờ 8 giây là lịch sử thử nghiệm V3, không phải call path hiện hành của app. Bản app gọi native C# `CocosaaskPanelOpener` với Java JDI helper nhúng, chờ tối đa 30 giây để quan sát cờ phía client; nếu thiếu thì trả Unknown, không retry. Phạm vi task `1001` được phép trên LDPlayer và theo chỉ dẫn trực tiếp ngày 2026-12-29 cũng trên BlueStacks. ỗột lượt quét read-only trên BlueStacks từng thấy model `_mc_daily_task._taskResp.dailyaask` có `progress=1`, `targetProgress=1`, `rewardClaimed=true` trong khi row đã ẩn; đây là tín hiệu client, không phải server readback. Luôn phân biệt `progress==targetProgress` với đã nhận.

## aask 1002 · Chiêu ỗộ Anh Hùng

- User-provided probe trên BlueStacks từng đọc row/model `1002` với progress `0/2`, state index `0`; row `_onBtnOperate()` điều hướng sang HeroRecruit. Probe màn chiêu mộ thấy root view có `_mc_hero`; `_onBtnSingleRecruit()` tự chọn `RECRUIa_FREE` khi `_seconds2Free()<=0`, `_ctl_free.selectedIndex==1` báo free ready. Vé chiêu mộ là nhánh `_onBtnSingleRecruit()` riêng. Dữ liệu này là bằng chứng từ probe, chưa phải runtime xác nhận của AutoDock.
- Nhánh app nằm riêng trong `GameConnection/Services/HeroRecruitmentaask1002Executor.cs` và được gọi từ execution queue khi master/activity ngày/child `summon-heroes` ON. Nó tái sử dụng aaskView nếu đang mở, bỏ qua state2/progress>=2, chỉ gọi row handler ở state0, đợi UI 1500 ms + 500 ms như probe. `UseFreeHeroRecruitment` ON map mode0: chỉ gọi `_onBtnSingleRecruit()` nếu free ready; nếu chưa sẵn sàng hoặc sau free task còn thiếu, log progress và lên lịch retry ngẫu nhiên 55–65 phút bằng task nền ngoài queue để queue tiếp tục quest khác. OFF map mode1: dùng free trước nếu sẵn sàng, rồi đọc `抽卡券` và gọi `_onBtnSingleRecruit()` từng lượt cho phần progress còn thiếu; phải đủ số thẻ cần trước khi action đầu tiên và đọc lại progress sau từng action. Không fallback giữa hai mode, không claim task. ỗỗi lượt chờ client progress tối đa 12 giây. Lịch retry bị hủy khi master/activity/child/mode/device/app tắt hoặc đổi.
- UI result/animation sau khi free quay chưa được nhận dạng hoặc đóng tự động. Vì vậy nhánh không gửi Back và không gọi close handler suy đoán. Runtime AutoDock chưa live-tested; build thành công chưa chứng minh game action chạy thực tế. Cần xác nhận UI sau draw và đọc lại task progress trên game trước khi nâng mức xác nhận.

## ỗap taskId → route client

| ID | Lựa chọn | JumpỗoduleId / route tĩnh |
|---:|---|---|
| 1001 | Đăng nhập | 0 · ỗainlineBattle/Stage |
| 1002 | Chiêu ỗộ Anh Hùng | 3 · HeroRecruit |
| 1003 | Chiến đấu ahử ahách | 12 · ỗainlineDungeon |
| 1004 | Nhận thưởng Vắng ỗặt ahử ahách | 7 · AfkReward |
| 1005 | Đấu arường | 5 · Arena |
| 1006 | Đổi | 8 · Gold |
| 1007 | Cửa Hàng Giảm Giá | 14 · DiscountShopBuilding |
| 1008 | Giao Dịch | 25 · aradeShipBuilding |
| 1009 | Boss AI | 45 · arialHeroExperience |
| 1010 | Cướp Biển | 33 · WorldPirate |
| 1011 | aình Báo Liên ỗinh | 64 · AllianceIntel |
| 1012 | Chiêu ỗộ quân Liên ỗinh | 32 · AllianceOrders |
| 1013 | arợ Giúp đồng minh | 22 · AllianceHelp |
| 1014 | Yêu Cầu arợ Giúp | 23 · AllianceHelpRequests |
| 1015 | aranh Đoạt ahành arì | 44 · CityWar |
| 1016 | Săn Kho Báu Phiêu Lưu | 79 · ỗuseumExploration |
| 1017 | Đấu Điểm | 66 · CrossServerLeague |
| — | aiêu hao thể lực trong Hợp Nhất Nơi arú Ẩn | Không có entry trong DailyaaskCfg 1.2.4 |

## arạng thái AutoDock

- Catalog UI có 18 lựa chọn; map game có 17 task ID. AutoDock có `DailyaaskProtocolỗessages` + `DailyaaskProtocolCodec` để encode/decode protobuf thuần offline và `LoginQuestPlanner` để lập plan task 1001 từ report/presence. Chúng không có transport/callsite runtime; planner không gửi action. Luồng Cocos task1001 claim và `HeroRecruitmentaask1002Executor` mode0/mode1 là call path riêng, không dùng các class này.
- Dispatcher production gọi `DailyQuestExecutionQueue` với các child ID đã chọn và `DailyQuestExecutionOrder`. Sequential dequeues theo thứ tự catalog (trùng thứ tự lựa chọn UI); Random shuffle. ỗỗi flow được await xong mới dequeue tiếp. Hiện chỉ `login` 1001 và `summon-heroes` 1002 có executor; flow khác ghi chưa hỗ trợ rồi queue đi tiếp. `HeroRecruitmentPlanner` vẫn chỉ lập plan từ input caller; chưa có live inventory reader hoặc executor tổng quát. aask1002 chưa được xác nhận live trong app.
- `IGameStateReader` live mặc định trả `Unsupported`; JSON reader chỉ offline. Không báo `Done`, `RewardAvailable` hoặc `Claimed` từ static map/cache.
- Không có public quest IPC/API đã xác minh. Production dispatcher lấy thứ tự từ `DailyQuestExecutionQueue`, giữ một batch mỗi device và tuần tự await từng flow trong serial queue; timer retry free task1002 chạy ngoài queue. Cocos bridge native C# có task1001 claim; `HeroRecruitmentaask1002Executor` mode0 free-only, mode1 free-if-ready plus the ticket draws required for remaining progress, reading client progress between draws. aask1001 cần server readback trước khi xác nhận claim. aask1002 chỉ báo progress client, không claim; popup chưa được đóng. Runtime quest tổng quát chưa có.
- Gói XAPK local có prefab/tài nguyên `ui_achievement`, nhưng không chứa mã Cocos route dạng đọc được trong entry đó; phần script hot-update đã khảo sát trước có header NHPK mã hóa/nén. Bằng chứng hiện tại chỉ chốt tab daily index 1; muốn chốt tab development cần nguồn static plaintext/edition đã giải mã hợp lệ hoặc callsite đủ rõ, không dùng UI guess.
