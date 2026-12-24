using System.Drawing;
using System.IO;
using AutoDock.Models;
using AutoDock.Services;
using AutoDock.Infrastructure;

namespace AutoDock.Tests
{
    internal static class SampleBuilder
    {
        static Step Image(Bitmap frame, string name, Rectangle area, bool tap)
        {
            using (var crop = Vision.Crop(frame, area))
            {
                return new Step
                {
                    Name = name,
                    Kind = tap ? ActionKind.FindTap : ActionKind.WaitImage,
                    WholeScreen = false,
                    X = area.X,
                    Y = area.Y,
                    Width = area.Width,
                    Height = area.Height,
                    Score = 90,
                    Picture = Vision.Encode(crop)
                };
            }
        }
        public static void Build(Bitmap frame, string folder)
        {
            var home = Image(frame, "Kiểm tra màn hình chính", new Rectangle(380, 103, 64, 69), false);
            var stats = new Step { Kind = ActionKind.Resources, Name = "Đọc cấp và tài nguyên" };
            var region = GameReader.Mission;
            var mission = new Step
            {
                Kind = ActionKind.Read,
                Name = "Nhiệm vụ hiện tại",
                X = region.X,
                Y = region.Y,
                Width = region.Width,
                Height = region.Height,
                White = 190
            };
            Files.Save(Path.Combine(folder, "01-TaiNguyen.json"), new Script
            {
                Name = "Đọc tài nguyên",
                Steps = { home, stats }
            });
            Files.Save(Path.Combine(folder, "02-NhiemVu.json"), new Script
            {
                Name = "Xem nhiệm vụ",
                Steps = { home, mission, Image(frame, "Chạm biểu tượng nhiệm vụ", new Rectangle(29, 1510, 92, 111), true) }
            });
            Files.Save(Path.Combine(folder, "03-Thu.json"), new Script
            {
                Name = "Mở hộp thư",
                Steps = { home, Image(frame, "Tìm và mở Thư", new Rectangle(952, 1393, 95, 106), true) }
            });
            Files.Save(Path.Combine(folder, "04-NhanThuong.json"), new Script
            {
                Name = "Nhận thưởng theo chữ",
                Steps ={
                    new Step { Kind=ActionKind.TapText, Name="Chạm đúng dòng Nhận",Text="Nhận", X=65,Y=980,Width=950,Height=760,Timeout=3000 }
                }
            });
        }
    }
}
