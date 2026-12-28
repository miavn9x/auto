# Giảm dung lượng file portable và chống dịch ngược

Các con số dung lượng và test trong trang này là kết quả của những lần publish trước; không đại diện artifact mới nhất nếu source/build đã đổi.

## Kết quả giảm dung lượng đã ghi

- Một bản portable trước đây giảm từ 51.872.147 byte còn 49.341.374 byte (~4,9%) sau khi giới hạn satellite resources bằng `SatelliteResourceLanguages=en`.
- Bản đó là self-contained single-file nén win-x64; chuỗi UI tiếng Việt không bị ảnh hưởng.
- Output phát hành hiện hành: `bin\portable\AutoDock.exe`; `bin\.publish-stage` là output tạm.

## Giới hạn kỹ thuật

- WinForms không dùng `PublishTrimmed`; thử nghiệm trước báo `NETSDK1175`.
- NativeAOT không phù hợp với WinForms hiện tại.
- Framework-dependent nhỏ hơn nhưng đòi máy đích có .NET Desktop Runtime.
- UPX/packer không được chọn do rủi ro antivirus và giải nén.

## Obfuscation

Obfuscation không mã hóa tuyệt đối ứng dụng .NET chạy trên máy khách. Có thể làm khó đọc IL nhưng không thay thế bảo vệ dữ liệu/credential. Nếu cân nhắc sau này, phải giữ JSON property, P/Invoke, reflection và WinForms hoạt động; test lại trước phát hành.

## Quyết định

Theo yêu cầu hiện tại, chưa tích hợp obfuscation vào build. Chỉ xem xét sau khi code hoàn chỉnh; không thêm bước vào `build.cmd` lúc này.