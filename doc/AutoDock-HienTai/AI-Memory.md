# AutoDock · Bản nhớ nhanh cho agent

Mục lục ngắn để khôi phục ngữ cảnh mà không nạp toàn bộ lịch sử. **Tài liệu nguồn và mã hiện tại mới là căn cứ**; bản nhớ này không thay thế chúng.

## Trạng thái đã biết

- Ứng dụng hiện hành là WinForms .NET 10 tại `src/AutoDock/AutoDock.csproj`; cấu trúc chuẩn nằm dưới `src/AutoDock/<Module>/`.
- Ưu tiên sản phẩm là lưu danh sách giả lập ADB bền vững, giữ bố cục UI hiện có.
- Chưa có connector/executor game đã xác minh. Reader chưa xác minh phải trả `Unsupported`; fixture ngoại tuyến không phải trạng thái thật.
- ADB chỉ dùng kết nối/khám phá. Không dùng macro, tọa độ, OCR, ảnh/pixel, UI-tree hay đọc RAM cho trạng thái quest/gameplay. Chỉ giữ ngoại lệ hẹp đã ghi trong `AGENTS.md`.
- `DeviceOperationCoordinator` tuần tự thao tác cùng serial; serial khác có thể chạy song song.
- Checkbox tổng `AutoRequested` mặc định OFF khi mở app; đóng cửa sổ thoát, thu nhỏ khay mới chạy nền.
- Hoãn Obfuscation đến khi code hoàn chỉnh; không thêm bước vào build.

## Nạp tài liệu theo việc cần làm

1. Luôn đọc `AGENTS.md` ở gốc và mục handoff mới nhất trong `doc/Agent-Handoff.md`.
2. Khi sửa/tìm hiểu source, đọc `src/AutoDock/AGENTS.md`, rồi mở đúng file/module liên quan.
3. Khi đổi hành vi hoặc kiến trúc, đối chiếu `doc/AutoDock-HienTai/README.md` và chỉ đọc tài liệu con liên quan:
   - yêu cầu: `01-YeuCau.md`
   - kiến trúc/tích hợp: `02-KienTruc.md`
   - kế hoạch: `03-KeHoach.md`
   - kiểm chứng portable: `05-KiemThu-Portable-2May.md`
   - dung lượng/phòng dịch ngược: `06-GiamDungLuong-ChongDichNguoc.md`
   - luồng quest: `NhiemVuNgay-FlowMap.md`
4. Dùng `rg` để tìm symbol/callsite cụ thể trước khi đọc hàng loạt file. Với lỗi “bật mà không chạy”, trace từ UI đến callsite thật.
5. Đọc mã nguồn và trạng thái repo hiện tại trước khi tin các mục handoff cũ. Lịch sử có thể mô tả cấu trúc `src/Models` đã lỗi thời.
6. Sau lượt làm việc, append một mục handoff mới, ghi file đọc/sửa, kiểm chứng thật đã chạy và việc còn lại. Không ghi bí mật, token, dữ liệu cá nhân hay định danh thiết bị.

## Lệnh dự án

- Biên dịch: `build.cmd`
- Kiểm tra: `build.cmd test` (chỉ chạy khi được yêu cầu hoặc cần thiết để xác minh thay đổi)
- Bản portable: `build.cmd portable`

Ngày lập: 2026-12-26. Khi quy tắc/trạng thái đổi, cập nhật nguồn chuẩn tương ứng rồi chỉnh mục này cho khớp.
