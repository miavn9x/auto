# AutoDock · Tài liệu chuẩn hiện hành

**Đối chiếu code và tài liệu: 2026-12-28.** Tài liệu này mô tả capability có trong source; nghiên cứu tĩnh về game không đồng nghĩa connector live.

## Trạng thái sản phẩm

- Ứng dụng WinForms .NET 10 có một project tại `src/AutoDock/AutoDock.csproj`. Danh sách giả lập được lưu bền vững; có adapter BlueStacks/LDPlayer và ADB discovery/lifecycle.
- Công tắc tổng của mỗi giả lập mặc định OFF khi mở AutoDock. Cấu hình `Làm nhiệm vụ ngày` lưu 18 lựa chọn theo hồ sơ; đây mới là cấu hình, chưa thực thi quest.
- `DailyQuest` có catalog tĩnh, validator/state machine, presence tracker, planner Chiêu Mộ/Login và hàng đợi lập kế hoạch. OpenCode vừa thêm model + protobuf codec thuần C# cho daily-task; đây là lớp offline, chưa có transport. Chưa nối snapshot game hoặc executor gameplay.
- `IGameStateReader` mặc định trả `Unsupported`; reader JSON chỉ phục vụ offline. Chưa có session coordinator, live game connector, semantic executor hoặc claim journal.
- Bundle Cocos 1.2.4 cho biết flow nội bộ task 1001 và message daily-task. Đây là bằng chứng tĩnh; package chưa có public quest IPC/API được xác minh. Xem [flow map](NhiemVuNgay-FlowMap.md) và [nghiên cứu kỹ thuật](07-NghienCuu-KyThuat-Memory-RE.md).

## Phạm vi mới nhất

Chỉ dẫn trực tiếp ngày 2026-12-27 cho phép nghiên cứu runtime riêng `com.thegioinuoc.vn` trên LDPlayer, daily task `1001`. Không bypass anti-cheat/anti-tamper, không lấy credential/session token và không mở rộng sang package/gameplay khác. Claim chỉ xác nhận sau server response/readback. Không dùng OCR, pixel, tọa độ, macro hoặc accessibility/UI-tree để đọc tiến độ hay làm quest. Hiện chưa có bằng chứng live state, invocation an toàn hoặc claim; AutoDock vẫn phải hiện `Unsupported`.

## Việc cần làm tiếp

1. Xác minh đường đọc snapshot authoritative task 1001, đúng nhân vật/kỳ, không trích xuất credential.
2. Xác minh invocation an toàn, không crash và không né bảo vệ.
3. Chỉ khi hai điều trên đạt mới thử một claim, rồi kiểm tra server readback. `rewardClaimed` phía client hoặc response chỉ chứa activity không đủ.
4. Nếu không đạt, dừng và giữ `Unsupported`; không suy rộng runtime từ map tĩnh sang task 1002–1017.

## Tài liệu

- [Yêu cầu](01-YeuCau.md) · [Kiến trúc](02-KienTruc.md) · [Kế hoạch](03-KeHoach.md)
- [Banner sự kiện](04-KhaoSat-Thong-Bao-Su-Kien.md) · [Portable trên hai máy](05-KiemThu-Portable-2May.md) · [Portable và bảo vệ code](06-GiamDungLuong-ChongDichNguoc.md)
- [Nghiên cứu connector/task 1001](07-NghienCuu-KyThuat-Memory-RE.md) · [LDPlayer](08-KeHoach-TichHop-LDPlayer.md) · [Flow map quest](NhiemVuNgay-FlowMap.md)
- [Bản nhớ nhanh agent](AI-Memory.md)

`EmulatorStartupQueue` còn source/tests nhưng chưa có callsite production; các báo cáo agent đã được gộp vào trang chuẩn hoặc handoff và dọn khỏi thư mục này.