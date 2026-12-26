# Khảo sát thông báo sự kiện

Ngày kiểm tra: 25/12/2026

## Kết quả runtime

- ADB BlueStacks nhận `emulator-5554`; package `com.thegioinuoc.vn` đang chạy ở `com.cocos.game.AppActivity` khi kiểm tra.
- Log của tiến trình cho thấy game thử tải `https://dhyaoj-asia-cdn.flotsheltergame.com/HotUpdateRes/vi_gf/android/notice.manifest` nhiều lần và nhận `Not Found`.
- Log không cung cấp nội dung popup hoặc trạng thái nút. Vì vậy chưa xác nhận được popup có nút đóng, nút “không hiện lại mỗi ngày”, hay cách lưu lựa chọn đó.
- Không quét UI tree, ảnh, RAM hoặc traffic mạng. Quy tắc này nằm trong `src/AutoDock/AGENTS.md`.

## Thông báo sự kiện công khai tìm được

Bài Vihub gần nhất tìm thấy có nội dung sự kiện riêng cho game được đăng ngày 26/11/2026: **Lễ Tạ Ơn – Đại Tiệc Lễ Hội**. Bài ghi thời gian bắt đầu 00:00 ngày 26/11 (UTC+7), điều kiện cấp 12, mỗi ngày làm mới ba món ăn, tích điểm và xu để đổi quà, cùng cửa hàng lễ hội và các phúc lợi. Bài không ghi ngày kết thúc, nên không thể kết luận sự kiện còn hoạt động ngày 25/12.

Các bài liên quan tìm thấy trong tháng 12 nói về thuật ngữ chỉ số (14/12) và nhân vật (03/12), không xác nhận nội dung popup khi mở game.

## Nguồn

- [Bài sự kiện Lễ Tạ Ơn – Đại Tiệc Lễ Hội trên Vihub](https://vihub.vn/tin-tuc/su-kien-game-the-gioi-nuoc-sinh-ton-le-ta-on-dai-tiec-le-hoi-NmIwN2RlMDFlNWI5OWQ2YjczMjhmYjZk)
- [Trang game Thế giới nước sinh tồn trên Google Play](https://play.google.com/store/apps/details?id=com.thegioinuoc.vn)
- [Trang web do nhà phát hành liên kết trên Google Play](https://www.thegioinuocdiencuong.vn/)
- Fanpage được dẫn từ bài Vihub: [CSKH Vượt Tường Thép KAN Game](https://www.facebook.com/cskh.vuottuongthep.kangame/)

## Kết luận

Thông báo `notice.manifest` hiện bị CDN trả 404 trong log của lần chạy này; đó là dấu hiệu nguồn manifest ở URL trên không tải được, không chứng minh game không có thông báo từ nguồn khác. Nội dung popup và hành vi đóng/ẩn theo ngày vẫn chưa được xác minh.

## Kiểm tra bổ sung · OpenCode · 2026-12-25

- Kiểm tra lúc game vừa vào (khoảng 12:22, `emulator-5554` online, `mResumedActivity` = `com.thegioinuoc.vn/com.cocos.game.AppActivity`):
  - `dumpsys notification` không có notification nào của `com.thegioinuoc.vn` → thông báo sự kiện không phải notification Android mà là UI vẽ bên trong game (Cocos 3.8.3).
  - Log Cocos: hot update bản local 1.4.10.30 khớp remote; đăng nhập WSS thành công (không ghi thông tin tài khoản/phiên vào tài liệu); sau đó game gọi `notice.manifest` 5 lần trong khoảng 12:22:15–12:22:24, cả 5 lần CDN trả `Not Found`.
  - Không có dòng log nào mô tả nội dung popup, nút đóng hay cờ "không hiện lại hôm nay".
  - Bộ nhớ ngoài công khai `/sdcard/Android/data/com.thegioinuoc.vn/files/` chỉ có `Download/IyaGame/com.thegioinuoc.vn/ewrcds.sys` (321 byte, file SDK) và thư mục `neCrash` rỗng; không có cache thông báo.
  - Package khai báo thêm `DeepLinkActivity` của SDK (`com.ew.intl...`) nhưng không có activity/intent nào liên quan tới đóng thông báo sự kiện.
- Kết luận: trong phạm vi quy tắc dự án (`src/AutoDock/AGENTS.md`, `01-YeuCau.md`), không có cách hợp lệ để tự đóng popup sự kiện trong game: không phải notification Android, không có API/intent/cài đặt đã xác minh, và dự án cấm macro/chạm/tọa độ/OCR/UI tree/đọc RAM/root/hook.
- Hướng hợp lệ duy nhất: Gate 0 — đề nghị KAN/nhà phát hành xác nhận có API/SDK/intent/cấu hình tài khoản để tắt thông báo sự kiện khi vào game.

## Cập nhật từ phiên Codex (Lượt 11–13 · 2026-12-25)

- Người dùng đã cho phép chụp màn hình và thử thao tác trên `emulator-5554`; Codex chụp banner sự kiện đang hiện: có CTA `Đi Đến Sự Kiện` và checkbox `Không hiển thị lại hôm nay.`, không thấy nút X/Đóng.
- Chạm checkbox → checkbox tick xanh nhưng banner vẫn mở. Chạm vào dòng chữ cạnh checkbox → toggle checkbox sang unchecked (banner vẫn mở); chạm lại → checked trở lại. Vậy checkbox và nhãn chỉ toggle lựa chọn, không tự đóng banner.
- Chưa thử CTA `Đi Đến Sự Kiện` hoặc chạm ra ngoài, nên chưa xác minh thao tác đóng banner và việc lưu lựa chọn "không hiển thị lại hôm nay".
- Các thao tác trên là thử thủ công có người dùng giám sát để khảo sát; không phải code tự động hóa của AutoDock và không thay đổi quy tắc dự án (vẫn cấm tap/OCR/UI tree... trong app).
