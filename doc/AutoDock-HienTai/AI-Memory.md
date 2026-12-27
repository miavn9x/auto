# AutoDock · Bản nhớ nhanh cho agent

Mục lục ngắn để khôi phục ngữ cảnh mà không nạp toàn bộ lịch sử. **Tài liệu nguồn và mã hiện tại mới là căn cứ**; bản nhớ này không thay thế chúng.

## Trạng thái đã biết

- Ứng dụng hiện hành là WinForms .NET 10 tại `src/AutoDock/AutoDock.csproj`; cấu trúc chuẩn nằm dưới `src/AutoDock/<Module>/`.
- EmulatorControl có adapter BlueStacks và LDPlayer. LDPlayer ADB được dò qua registry/XuanZhi và thư mục cài đặt; `LdPlayerInstanceService` map duy nhất `ldconsole list` + `adb --name ... get-serialno`, rồi xác nhận lifecycle qua ADB. Build verify đã đạt; chưa chạy mở/tắt thật trên instance người dùng.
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

## Plugin & kỹ năng dùng chung (tất cả nền tảng)

- `doc/AutoDock-HienTai/AI-Memory.md`: bản nhớ nhanh, nạp trước khi làm việc trong workspace.
- `.claude/skills/autodock-memory/SKILL.md`: skill Claude Code dùng để khôi phục ngữ cảnh gọn, đúng nguồn.
- Mọi nền tảng (Codex/OpenCode/Antigravity/Claude Code) đọc cùng `AGENTS.md` ở gốc + `src/AutoDock/AGENTS.md` + `doc/Agent-Handoff.md`. Không dùng skill riêng lẻ để chồng lấn ghi bàn giao.
- Cấu trúc source hiện hành là `src/AutoDock/AutoDock.csproj` với module con trong `src/AutoDock/<Module>/`; mọi agent phải đọc `src/AutoDock/AGENTS.md` và bỏ qua đường dẫn `src/Models` trong handoff lịch sử.
- Phối hợp qua `doc/AutoDock-HienTai/agent-bus.jsonl`: Codex tạm điều phối; việc có mã riêng, người nhận và phạm vi file; nhận việc thì `ack`, cập nhật trạng thái đáng kể/bị chặn/hoàn tất bằng `info`. Phiên mới rà việc còn mở; cùng phiên chỉ đọc dòng mới, không nạp cả bus mỗi lượt. Xem quy tắc đầy đủ trong `AGENTS.md` và cuối `doc/Agent-Handoff.md`.
- Sau mọi nhiệm vụ, kể cả chỉ đọc/phân tích, append mục mới vào `doc/Agent-Handoff.md` để phiên sau tiếp tục được. Chỉ cập nhật bản nhớ nhanh/ECC khi có kiến thức bền; tránh chép lặp.
- `ecc-memory-vault` MCP (ECC Memory Vault): bộ nhớ chung giữa Claude Code/Codex/OpenCode, kho cục bộ `.ecc/memory/project` (đã exclude khỏi git). Dùng `memory_save`/`memory_search`/`memory_read` hoặc CLI `ecc memory search/read/save/handoff`; chỉ lưu ngữ cảnh cô đọng, không lưu bí mật/transcript thô, và luôn xác minh lại nguồn hiện hành.
- Skill dùng chung toàn cục tại `~/.agents/skills` (`unified-memory`, `strategic-compact`, `context-budget`, `token-budget-advisor`); Claude Code đọc qua `~/.claude/skills`, Codex/OpenCode đọc trực tiếp. Skill dự án `autodock-memory` được Codex thấy qua junction `.agents/skills` -> `.claude/skills` (cục bộ).
- Plugin OpenCode: `@log0u7/opencode-memory@0.26.3` + `@tarquinen/opencode-dcp@3.2.2` (chỉ OpenCode; Claude Code/Codex đồng bộ qua ECC MCP + kho/skill dùng chung).

## Tiết kiệm token (gợi ý, chưa bắt buộc)

- Cài proxy nén local: `pip install "headroom-ai[proxy]"` → chạy `headroom proxy --port 8787` → các agent/LLM trỏ về `http://127.0.0.1:8787`. Chạy hoàn toàn local, không gửi nội dung ra ngoài để nén.
- Nếu chưa cài, vẫn làm việc bình thường trực tiếp với model; chỉ thêm proxy khi muốn giảm số token gửi lên.

Ngày lập: 2026-12-26. Khi quy tắc/trạng thái đổi, cập nhật nguồn chuẩn tương ứng rồi chỉnh mục này cho khớp.
