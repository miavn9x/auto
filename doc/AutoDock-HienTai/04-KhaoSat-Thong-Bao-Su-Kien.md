# 04 · Banner sự kiện khi khởi động game

**Trạng thái source đối chiếu: 2026-12-28.** Đây là ngoại lệ UI hẹp do người dùng cho phép; không áp dụng cho nhiệm vụ/gameplay.

## Bằng chứng đã quan sát

- Popup là UI bên trong game Cocos, không phải Android notification. Log một lần cũ ghi `notice.manifest` bị CDN trả 404; điều đó không chứng minh mọi nguồn thông báo đều lỗi.
- Banner đã quan sát có nút `Đi Đến Sự Kiện` và checkbox `Không hiển thị lại hôm nay`; checkbox tự nó chỉ đổi trạng thái, không đóng popup.
- Trong lượt mở game gần nhất, chạm vùng ngoài popup làm popup biến mất; checkbox được giữ ở trạng thái tắt. Đây là quan sát thao tác thủ công, không phải hành vi của AutoDock.

## Hành vi đã có trong code

- Mỗi hồ sơ có setting `CloseEventBanner`, mặc định OFF. Chỉ khi công tắc tổng bật, game đang foreground và setting này bật thì `MainForm.DeviceRuntime` mới gọi `GameEventBannerService`.
- Service chụp màn hình để đối chiếu riêng mẫu CTA và nhãn checkbox của banner đã duyệt. Nếu không match thì không chạm. Nếu checkbox chưa tick, service tick, bấm `Đi Đến Sự Kiện`, nhận diện nút quay lại rồi quay về game.
- Mẫu tham chiếu 1080×1920; code scale mẫu theo kích thước capture. Nếu không nhận diện được banner/nút quay lại hoặc không xác nhận được đã trở về, service dừng và log trạng thái không xác nhận.
- Đây là xử lý popup khởi động được cho phép riêng. Không dùng ảnh/OCR/pixel/tọa độ để đọc quest, tiến độ hoặc thao tác gameplay.

## Giới hạn

- Kết quả khảo sát CDN và bài sự kiện công khai bên dưới là dữ liệu lịch sử tại thời điểm truy vấn, không mô tả banner hiện tại.
- Mẫu UI có thể không khớp khi game đổi ngôn ngữ, bố cục hoặc artwork; khi đó cần dừng an toàn, không đoán vị trí.
- Tính năng mặc định tắt. Bản build hay việc thấy log service không chứng minh đã xử lý banner trên mọi thiết bị.

## Nguồn lịch sử

- [Bài sự kiện Lễ Tạ Ơn – Đại Tiệc Lễ Hội trên Vihub](https://vihub.vn/tin-tuc/su-kien-game-the-gioi-nuoc-sinh-ton-le-ta-on-dai-tiec-le-hoi-NmIwN2RlMDFlNWI5OWQ2YjczMjhmYjZk)
- [Trang game trên Google Play](https://play.google.com/store/apps/details?id=com.thegioinuoc.vn)
- [Website nhà phát hành liên kết từ Google Play](https://www.thegioinuocdiencuong.vn/)