# AutoDock documentation

## Đọc nhanh

- [Trạng thái và quy tắc dự án](AutoDock-HienTai/README.md)
- [Ghi nhớ ngắn cho agent](AutoDock-HienTai/AI-Memory.md)
- [Bản đồ mã nguồn](CODEMAPS/INDEX.md)
- [Bàn giao gần nhất](Agent-Handoff.md)

Chỉ mở report chuyên đề bên dưới khi công việc liên quan trực tiếp; `agent-bus.jsonl` là nhật ký phối hợp, không phải tài liệu cần đọc toàn bộ mỗi lượt.

## Tài liệu chuẩn

Tài liệu yêu cầu, kiến trúc và kế hoạch kiểm chứng nằm trong [AutoDock-HienTai](AutoDock-HienTai/README.md).

- [Yêu cầu sản phẩm](AutoDock-HienTai/01-YeuCau.md)
- [Kiến trúc](AutoDock-HienTai/02-KienTruc.md)
- [Kế hoạch triển khai](AutoDock-HienTai/03-KeHoach.md)
Mã hiện hành: `src/AutoDock/AutoDock.csproj`; output tập trung dưới `bin/`: bản dùng thật `bin/AutoDock.exe`, AI verify `bin/build-test/`, test thường `bin/tests/`, portable `bin/portable/AutoDock.exe`. Agent dùng `build.cmd verify` hoặc `build.cmd verify test` để không đụng app đang mở.
