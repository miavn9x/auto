# AutoDock · Mục lục tài liệu

## Nguồn chuẩn

Thông tin sản phẩm và kỹ thuật hiện hành nằm trong `doc/AutoDock-HienTai/`:

- [Trạng thái, giới hạn và việc đang mở](AutoDock-HienTai/README.md)
- [Bản nhớ nhanh cho agent](AutoDock-HienTai/AI-Memory.md)
- [Yêu cầu](AutoDock-HienTai/01-YeuCau.md) · [Kiến trúc](AutoDock-HienTai/02-KienTruc.md) · [Kế hoạch](AutoDock-HienTai/03-KeHoach.md)
- [Flow nhiệm vụ ngày](AutoDock-HienTai/NhiemVuNgay-FlowMap.md)
- [Bản đồ source](CODEMAPS/INDEX.md)

Code hiện hành là `src/AutoDock/AutoDock.csproj`. Khi tài liệu lệch code, kiểm tra source và callsite; không lấy báo cáo cũ làm bằng chứng capability hiện tại.

## Cách nạp ngữ cảnh

1. Đọc `AGENTS.md` và `doc/AutoDock-HienTai/AI-Memory.md`.
2. Mở `src/AutoDock/AGENTS.md` trước khi sửa source.
3. Đọc mục cuối của [sổ bàn giao](Agent-Handoff.md) và chỉ các dòng bus liên quan trong `AutoDock-HienTai/agent-bus.jsonl`.
4. Chỉ mở tài liệu chuyên đề cần thiết cho nhiệm vụ.

## Nhật ký

- [Agent-Handoff.md](Agent-Handoff.md): lịch sử bàn giao append-only; mục mới nhất phản ánh lượt gần nhất, các mục cũ chỉ là lịch sử.
- `AutoDock-HienTai/agent-bus.jsonl`: nhật ký phối hợp append-only. Không nạp toàn bộ mỗi lượt.

## Dữ liệu công cụ

- `.ecc/`: memory cục bộ giữa các agent; chỉ chứa ngữ cảnh bền, không thay thế `doc`.
- `.kilo/`: metadata phiên và worktree do Kilo quản lý. Worktree bên trong là checkout riêng; không gộp/xóa như tài liệu.
- Các thư mục này không phải bản sao nguồn chuẩn của tài liệu dự án.

## Tài liệu chuyên đề

Chỉ mở khi liên quan trực tiếp: `04-KhaoSat-Thong-Bao-Su-Kien.md`, `05-KiemThu-Portable-2May.md`, `06-GiamDungLuong-ChongDichNguoc.md`, `07-NghienCuu-KyThuat-Memory-RE.md`, `08-KeHoach-TichHop-LDPlayer.md`.
