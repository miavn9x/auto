# 03 · Kế hoạch triển khai và cổng kiểm chứng

## Gate 0 · Chốt kênh được hỗ trợ

Trước code connector nghiệp vụ, xin KAN xác nhận có API/SDK/intent/debug build/test environment để đọc quest state và gửi semantic action hay không, điều khoản sử dụng, định danh nhân vật/kỳ, giới hạn tần suất và cách đối soát. Chưa có yêu cầu nào được gửi ra ngoài.

ADB-only smoke check được giới hạn ở `devices`, package/version, foreground/process và độ ổn định kết nối. Không thử vượt sandbox/HTProtect, không đọc RAM, không hook/patch, không capture/OCR.

**Gate đạt:** có tài liệu/hỗ trợ hoặc môi trường thử được cho phép, quyền đọc đúng snapshot khi bảng đóng và một action semantic kiểm thử không gây hại. Nếu không đạt, giữ app ở trạng thái monitoring unsupported; không dựng bộ đọc giả bằng macro/ảnh.

## Gate 1 · Device/session

Viết ADB adapter chỉ cho khám phá và diagnostics. Thử 1 giả lập trước, rồi nhiều giả lập; serial luôn explicit. Connector phải trả đúng server/character/session/period. Thử disconnect, đổi nhân vật, restart game và version mismatch.

## Gate 2 · Read-only quest tracking

Gắn adapter được hỗ trợ vào `IGameStateReader`. Nạp snapshot atomic, validate schema/freshness/sequence. Kiểm chứng cold start với bảng đóng, cùng một read không đổi, rồi một tiến độ đổi thật do người dùng làm; so sánh sau cùng với game UI chỉ để đối chứng. Không ghi vào game.

## Gate 3 · UI theo dữ liệu thật

Nối dashboard với session coordinator. Mỗi character có status, kỳ, last update, số nhiệm vụ, completed, claim state, lỗi và lý do dừng. Fixture phải có nhãn “ngoại tuyến”. Không tạo nút chạy/claim có hiệu lực trước khi capability được cấp.

## Gate 4 · Journal và một action miễn phí

Chỉ sau khi Gate 2 đạt: thêm SQLite intent journal, unique business key, unknown outcome, recovery và semantic executor. Kiểm thử mất phản hồi trước/sau server apply, crash, duplicate, đổi kỳ, mất session, phí unknown. Thử đúng một action miễn phí trong môi trường được phép; không dùng account chính để thử hành động mất phí.

## Gate 5 · Mở rộng

Đo một session trước, sau đó 2, rồi tối đa cấu hình cần thiết. Báo p50/p95, freshness, lỗi, CPU/RAM, hàng đợi. Không gọi “nhanh hơn 360Auto” nếu không có benchmark cùng game, cùng nhiệm vụ và điều kiện. Mục tiêu p95 trong tài liệu cũ là ngưỡng thử đề xuất, không phải số đã đạt.

## Checklist phát hành

- `dotnet build AutoDock.slnx -c Release --nologo` sạch; chạy tests suite.
- `bin/AutoDock.exe` được build từ `src/AutoDock/AutoDock.csproj`.
- Test runner nằm trong `bin/tests/`; bản portable một file nằm tại `bin/portable/AutoDock.exe`. Toàn bộ output build cuối cùng tập trung dưới `bin/`.
- Không có reference compile tới `Legacy`; không có macro/OCR/capture/input coordinate trong v2.
- UI nêu rõ capability thật hay unsupported, data source và timestamp.
- Tài liệu cũ được đánh dấu lịch sử hoặc link tới bộ này; không còn hướng dẫn người dùng build từ path cũ.
- Không phát hành tuyên bố “đọc đủ nhiệm vụ khi bảng đóng” cho đến khi Gate 2 có biên bản đạt.

