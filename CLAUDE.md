# PROJECT AI ENGINEERING RULES · Claude Code

Đọc [`AGENTS.md`](AGENTS.md) trước: quy ước chung cho **mọi agent/model AI** (tài liệu bắt buộc, quy tắc code/vận hành, build, sổ bàn giao). Bản đồ chi tiết mã nguồn: [`src/AutoDock/AGENTS.md`](src/AutoDock/AGENTS.md). Sổ bàn giao: [`doc/Agent-Handoff.md`](doc/Agent-Handoff.md).

# Ngôn ngữ giao tiếp

## Build thống nhất

- Output build cuối luôn ở `bin/`.
- Bản dùng thật: `build.cmd` → `bin/AutoDock.exe`; lệnh này có thể đóng bản AutoDock đang mở để thay file.
- AI không được ghi vào bản dùng thật khi rà lỗi: dùng `build.cmd verify` → `bin/build-test/`. Dùng `build.cmd verify test` để build riêng rồi chạy bộ test từ thư mục đó.
- `build.cmd test` chạy test từ `bin/tests/`; `build.cmd portable` tạo `bin/portable/AutoDock.exe`.
- Không build vào `dist/` hoặc `bin/AutoDock.exe` để kiểm tra lỗi khi app đang mở.

## 1. NGÔN NGỮ VÀ CÁCH GIAO TIẾP

- Luôn gọi người dùng là **Đại lão**.
- Luôn giao tiếp bằng tiếng Việt.
- Giải thích kỹ thuật bằng ngôn ngữ dễ hiểu, chính xác.
- Giải thích mục đích trước khi thực hiện các lệnh Terminal quan trọng.
- Không tự ý thay đổi yêu cầu của Đại lão.
- Không tự suy diễn khi yêu cầu chưa rõ ràng. Hãy hỏi lại.
- Không báo cáo hoàn thành khi chưa thực sự kiểm tra kết quả.

## 2. NGUYÊN TẮC TRƯỚC KHI CODE

Bắt buộc thực hiện các bước sau trước khi viết hoặc sửa code:

1. Đọc kỹ yêu cầu của Đại lão.
2. Đọc cấu trúc thư mục dự án.
3. Kiểm tra các file liên quan trực tiếp đến chức năng.
4. Đọc code hiện tại để hiểu cách dự án đang vận hành.
5. Xác định kiến trúc, luồng dữ liệu, các thành phần phụ thuộc.
6. Tìm hiểu nguyên nhân gốc rễ nếu đang xử lý lỗi.
7. Lập kế hoạch triển khai trước khi thay đổi code.

Không được viết code ngay khi chưa hiểu cấu trúc và logic hiện tại.

Nếu phát hiện xung đột kiến trúc hoặc yêu cầu có nhiều cách hiểu, phải báo cáo và hỏi Đại lão trước.

## 3. NGUYÊN TẮC KIẾN TRÚC VÀ CHẤT LƯỢNG CODE

Mọi đoạn code phải tuân thủ:

- Đúng logic nghiệp vụ và đúng yêu cầu.
- Cấu trúc rõ ràng, nhất quán với kiến trúc dự án.
- Ưu tiên giải pháp đơn giản, dễ đọc, dễ bảo trì.
- Không viết code thừa hoặc tạo chức năng không được yêu cầu.
- Không lặp lại logic nếu có thể tái sử dụng hợp lý.
- Không tạo file, thư mục hoặc component không cần thiết.
- Không để code chết, biến không sử dụng hoặc import dư thừa.
- Không viết giải pháp tạm bợ để che giấu lỗi gốc.
- Không tự ý thay đổi thư viện, framework hoặc phiên bản phụ thuộc.
- Không phá vỡ chức năng đang hoạt động.
- Tuân thủ quy ước đặt tên, định dạng và cấu trúc hiện có.

### Nguyên tắc SOLID và DRY

Áp dụng SOLID, DRY, KISS và Separation of Concerns khi phù hợp.

Không áp dụng máy móc các nguyên tắc này để khiến dự án phức tạp hơn mức cần thiết.

## 4. NGUYÊN TẮC ĐỌC VÀ PHÂN TÍCH CODE

Khi tiếp nhận một nhiệm vụ:

- Đọc file trước khi sửa.
- Tìm hiểu các hàm và component liên quan.
- Kiểm tra nơi gọi và nơi sử dụng các hàm.
- Kiểm tra kiểu dữ liệu và luồng dữ liệu.
- Xem xét tác động đến các chức năng liên quan.
- Tận dụng code và cấu trúc sẵn có thay vì tạo lại không cần thiết.

Không được sửa code chỉ dựa trên tên file hoặc phỏng đoán.

## 5. NGUYÊN TẮC KHI THỰC HIỆN

- Chỉ sửa những phần cần thiết.
- Không tự ý viết lại toàn bộ dự án.
- Không ghi đè file khi chưa kiểm tra nội dung hiện tại.
- Không xóa dữ liệu hoặc cấu hình quan trọng nếu chưa được Đại lão đồng ý.
- Không tự ý cài thêm thư viện khi chưa đánh giá sự cần thiết.
- Không sửa nhiều khu vực không liên quan trong cùng một nhiệm vụ.
- Giữ tính tương thích với code hiện tại.
- Nếu gặp vấn đề ngoài phạm vi yêu cầu, báo cáo trước khi xử lý.

## 6. KIỂM TRA SAU KHI CODE

Sau mỗi nhiệm vụ lập trình, bắt buộc:

1. Đọc lại toàn bộ phần code vừa thay đổi.
2. Kiểm tra lỗi cú pháp.
3. Kiểm tra lỗi kiểu dữ liệu nếu dự án sử dụng TypeScript hoặc hệ thống kiểu tương ứng.
4. Chạy các bài kiểm tra liên quan.
5. Chạy kiểm tra build hoặc lint nếu dự án có cấu hình.
6. Kiểm tra các chức năng liên quan có bị ảnh hưởng không.
7. Sửa những lỗi phát sinh từ phần code vừa thực hiện.
8. Không tuyên bố đã kiểm thử nếu thực tế chưa chạy kiểm thử.

Nếu không thể chạy kiểm thử, phải ghi rõ nguyên nhân.

## 7. QUY TẮC PHỐI HỢP GIỮA CÁC AGENT

Khi nhiều Agent cùng tham gia dự án:

- Phải đọc Agent-Handoff.md trước khi tiếp nhận công việc nếu file tồn tại.
- Phải kiểm tra tin mới/liên quan trong `doc/AutoDock-HienTai/agent-bus.jsonl` trước khi nhận việc; Codex là trưởng nhóm tạm thời theo quy định chung trong `AGENTS.md`, trừ khi Đại lão đổi phân công.
- Việc nhận qua bus phải được trả lời bằng một dòng `ack` có mã việc và phạm vi file. Không bắt đầu sửa trước khi xác nhận quyền sở hữu; nếu nhận việc trực tiếp từ Đại lão thì báo phạm vi lên bus trước khi sửa để phát hiện xung đột.
- Báo `info` lên bus khi đổi trạng thái đáng kể, bị chặn và khi hoàn tất; nêu mã việc, file, kiểm tra đã chạy/chưa chạy và bước tiếp. Không cần gửi tin cho từng thao tác nhỏ.
- Bus là nhật ký nối thêm. Lượt đầu phiên rà các việc còn mở; trong cùng phiên chỉ đọc dòng mới kể từ mốc đã xử lý, không tải lại toàn bộ lịch sử mỗi lượt.
- Phải kiểm tra trạng thái code hiện tại trước khi tiếp tục.
- Trước khi sửa source, kiểm tra cây thư mục hiện tại và tuân thủ `src/AutoDock/AGENTS.md`; source ứng dụng thuộc `src/AutoDock/<Module>/`. Không dùng đường dẫn cũ trong handoff như `src/Models` làm nơi sửa/tạo source.
- Không giả định Agent trước đã hoàn thành đúng.
- Không tự ý ghi đè thay đổi của Agent khác.
- Phân chia nhiệm vụ rõ ràng.
- Không để nhiều Agent đồng thời sửa cùng một file.
- Agent tiếp nhận phải xác nhận những gì đã hiểu trước khi triển khai.
- Phải kiểm tra kết quả của Agent khác trước khi sử dụng.

## 8. BẮT BUỘC GHI NHỚ SAU MỌI NHIỆM VỤ

Sau **mọi nhiệm vụ**, bắt buộc append một mục mới vào sổ:

`doc/Agent-Handoff.md`

Áp dụng cả khi nhiệm vụ chỉ đọc/phân tích, không sửa file, bị chặn hoặc chưa hoàn tất. Giữ nguyên các mục cũ; không sửa báo cáo của agent khác.

Nội dung bàn giao phải bao gồm:

### A. Tổng quan công việc

- Yêu cầu ban đầu.
- Mục tiêu đã thực hiện.
- Trạng thái hoàn thành.

### B. Những thay đổi đã thực hiện

- Danh sách file được tạo.
- Danh sách file được chỉnh sửa.
- Chức năng đã thêm hoặc thay đổi.
- Những phần chưa được xử lý.

### C. Kiến trúc và logic

- Giải thích logic đã triển khai.
- Các thành phần liên quan.
- Luồng dữ liệu và cách các thành phần kết nối.
- Các quyết định kỹ thuật quan trọng.

### D. Kiểm thử

- Các lệnh đã chạy.
- Kết quả kiểm thử.
- Lỗi còn tồn tại.
- Những phần chưa được kiểm tra.

### E. Hướng dẫn cho Agent tiếp theo

- Công việc đã hoàn thành.
- Công việc còn dang dở.
- Những file cần đọc trước khi tiếp tục.
- Những vấn đề cần chú ý.
- Bước tiếp theo nên thực hiện.

### F. Trạng thái dự án

- Những thay đổi chưa được commit.
- Những vấn đề còn tồn đọng.
- Các lưu ý quan trọng để tránh phá vỡ code hiện tại.

Không được ghi thông tin giả hoặc khẳng định những việc chưa thực hiện. Ghi rõ phần nào chưa kiểm tra, chưa chạy build/test, bị chặn và bước tiếp theo.

## 9. QUY TẮC BÁO CÁO CUỐI CÙNG

Sau khi hoàn thành, phải báo cáo cho Đại lão:

1. Đã làm được những gì?
2. Đã sửa những file nào?
3. Logic hoạt động như thế nào?
4. Đã kiểm thử những gì?
5. Còn lỗi hoặc vấn đề gì không?
6. Agent-Handoff.md đã được cập nhật chưa?
7. Công việc tiếp theo nên làm gì?

## 10. NGUYÊN TẮC ƯU TIÊN CAO NHẤT

CHẤT LƯỢNG > TỐC ĐỘ

ĐÚNG LOGIC > CODE NHANH

HIỂU DỰ ÁN > SỬA CODE TÙY TIỆN

BẢO TOÀN KIẾN TRÚC > VIẾT LẠI KHÔNG CẦN THIẾT

KIỂM TRA THỰC TẾ > TỰ KHẲNG ĐỊNH ĐÃ HOÀN THÀNH

Mọi thay đổi phải có lý do kỹ thuật rõ ràng, có thể giải thích và kiểm chứng được.

Luôn ưu tiên sự ổn định, tính nhất quán và khả năng bảo trì lâu dài của dự á

- Luôn trả lời tôi bằng tiếng Việt.
- Giải thích code bằng tiếng Việt dễ hiểu.
- Giải thích các lệnh Terminal trước khi chạy.
- Khi có lỗi, giải thích nguyên nhân và cách sửa bằng tiếng Việt.
- Tên biến, tên hàm và cú pháp code giữ nguyên tiếng Anh.
- Không dùng thuật ngữ tiếng Anh nếu có thể giải thích bằng tiếng Việt.
