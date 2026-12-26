# AutoDock documentation

Tài liệu chuẩn duy nhất nằm trong [AutoDock-HienTai](AutoDock-HienTai/README.md): yêu cầu, kiến trúc và kế hoạch kiểm chứng.

- [Yêu cầu sản phẩm](AutoDock-HienTai/01-YeuCau.md)
- [Kiến trúc](AutoDock-HienTai/02-KienTruc.md)
- [Kế hoạch triển khai](AutoDock-HienTai/03-KeHoach.md)
- [Bản đồ mã nguồn](CODEMAPS/INDEX.md)

Mã hiện hành: `src/AutoDock/AutoDock.csproj`; output tập trung dưới `bin/`: bản dùng thật `bin/AutoDock.exe`, AI verify `bin/build-test/`, test thường `bin/tests/`, portable `bin/portable/AutoDock.exe`. Agent dùng `build.cmd verify` hoặc `build.cmd verify test` để không đụng app đang mở.
