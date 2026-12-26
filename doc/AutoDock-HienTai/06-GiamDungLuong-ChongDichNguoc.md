# Giảm dung lượng file portable và chống dịch ngược

## Kết quả giảm dung lượng (đã áp dụng)

- Trước khi gom output: `dist\AutoDock-win-x64\AutoDock.exe` = 51.872.147 byte.
- Sau khi thêm `-p:SatelliteResourceLanguages=en` vào `build.cmd portable`: còn 49.341.374 byte (~47 MB), giảm 2.530.773 byte (~4,9%).
- Vẫn là 1 file self-contained single-file nén, win-x64, không cần cài .NET trên máy đích. Chuỗi UI tiếng Việt nằm trong `AutoDock.dll` nên không bị ảnh hưởng; chỉ bỏ bớt resource ngôn ngữ khác của framework.
- Lịch sử: `build.cmd portable` trước đây ghi tạm vào `dist\.publish-stage`; output hiện hành đã chuyển sang `bin\portable\AutoDock.exe`, tạm build ở `bin\.publish-stage`.
- Đã chạy lại `build.cmd portable` và `build.cmd test`: build 0 warning/0 error, 50/50 test pass, chạy thử file portable với `DOTNET_ROOT` không tồn tại vẫn khởi động.

## Các hướng không khả dụng / không khuyến nghị

- `PublishTrimmed=true`: không dùng được với WinForms. Đã thử và MSBuild báo `NETSDK1175: Windows Forms is not supported or recommended with trimming enabled.`
- NativeAOT: không hỗ trợ Windows Forms, đồng thời P/Invoke/reflection của app dễ gãy; không khả dụng cho project này.
- Framework-dependent: file rất nhỏ nhưng máy đích bắt buộc có .NET 10 Desktop Runtime, làm mất mục tiêu mang sang máy khác chạy ngay.
- UPX/packer: nén thêm được nhưng dễ bị Windows Defender/antivirus báo nhầm và lỗi khi giải nén; không khuyến nghị cho bản phát hành.

## Chống dịch ngược / mã hóa code

- Không có cách mã hóa tuyệt đối cho ứng dụng .NET chạy trên máy khách: IL luôn có thể dịch ngược bằng ILSpy/dnSpy; mọi loader/giải mã phải mang khóa hoặc logic khôi phục ngay trong file.
- Obfuscation chỉ làm tăng độ khó đọc: đổi tên symbol private, mã hóa chuỗi, làm rối control flow. Công cụ tham khảo: Obfuscar (mã nguồn mở), ConfuserEx, .NET Reactor/Babel/Dotfuscator (thương mại).
- Nếu tích hợp obfuscation cần giữ nguyên: tên property của model JSON (`System.Text.Json` trong `DeviceResearchStore`), method P/Invoke, các kiểu dùng reflection/WinForms; phải obfuscate trước bước đóng gói single-file và test lại toàn bộ luồng.
- Chưa tích hợp obfuscation vào `build.cmd`; chỉ nên thêm bước riêng `portable-obfuscated` sau khi có quyết định dùng công cụ nào và cấu hình keep rule, test kỹ. Code signing chỉ xác thực nhà phát hành, không chống dịch ngược.

## Quyết định hiện tại

- Theo yêu cầu người dùng, hiện chưa dùng hoặc tích hợp Obfuscation vào build.
- Chỉ xem xét triển khai sau khi code AutoDock hoàn chỉnh. Trước mốc đó, giữ nguyên quy trình build không obfuscate; ghi lại quyết định ở `doc/Agent-Handoff.md`.
