using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Web.Script.Serialization;

namespace AutoDock.Models
{
    public enum ActionKind
    {
        Tap, Swipe, Delay, FindTap, WaitImage, Read, WaitText, TapText, Resources, Back, Compare
    }

    public sealed class Step
    {
        public ActionKind Kind { get; set; } = (ActionKind)(-1);
        public string Name { get; set; } = "";
        public int X { get; set; } = 540;
        public int Y { get; set; } = 960;
        public int EndX { get; set; } = 540;
        public int EndY { get; set; } = 500;
        public int Width { get; set; } = 100;
        public int Height { get; set; } = 50;
        public int Duration { get; set; } = 500;
        public int Timeout { get; set; } = 4000;
        public int OnMiss { get; set; } = -1;
        public int Score { get; set; } = 94;
        public int White { get; set; }
        public string Picture { get; set; } = "";
        public string Text { get; set; } = "";
        public string Operator { get; set; } = ">=";
        public bool WholeScreen { get; set; } = true;

        [ScriptIgnore] public Rectangle Area => new Rectangle(X, Y, Width, Height);
        [ScriptIgnore] public Point Start => new Point(X, Y);
        [ScriptIgnore] public Point End => new Point(EndX, EndY);
        [ScriptIgnore] public bool IsImage => Kind == ActionKind.FindTap || Kind == ActionKind.WaitImage;
        [ScriptIgnore] public bool IsOcr => Kind == ActionKind.Read || Kind == ActionKind.WaitText || Kind == ActionKind.TapText || Kind == ActionKind.Compare;
        [ScriptIgnore]
        public bool IsInput => Kind == ActionKind.Tap || Kind == ActionKind.Swipe || Kind == ActionKind.Back ||
            Kind == ActionKind.FindTap || Kind == ActionKind.TapText;
        [ScriptIgnore] public bool Conditional => IsImage || (IsOcr && Kind != ActionKind.Read);
        [ScriptIgnore] public string Caption => string.IsNullOrWhiteSpace(Name) ? Title(Kind) : Name;
        public static string Title(ActionKind kind)
        {
            switch (kind)
            {
                case ActionKind.Tap: return "Chạm";
                case ActionKind.Swipe: return "Vuốt";
                case ActionKind.Delay: return "Chờ";
                case ActionKind.FindTap: return "Tìm ảnh và chạm";
                case ActionKind.WaitImage: return "Chờ ảnh";
                case ActionKind.Read: return "Đọc chữ";
                case ActionKind.WaitText: return "Chờ chữ";
                case ActionKind.TapText: return "Chạm theo chữ";
                case ActionKind.Compare: return "So sánh số";
                case ActionKind.Resources: return "Đọc tài nguyên";
                case ActionKind.Back: return "Quay lại";
                default: throw new InvalidDataException("Loại bước không hợp lệ.");
            }
        }

        [ScriptIgnore]
        public string Detail
        {
            get
            {
                string zone = $"{X}, {Y}   ·   {Width} × {Height}";
                if (IsImage) return $"{Score}%   ·   " + (WholeScreen ? "Toàn màn hình" : "Quanh vị trí mẫu");
                if (Kind == ActionKind.Read) return zone;
                if (Kind == ActionKind.Compare) return Operator + " " + Text;
                if (IsOcr) return "“" + Text + "”";
                if (Kind == ActionKind.Tap) return $"{X}, {Y}";
                if (Kind == ActionKind.Swipe) return $"{X}, {Y} → {EndX}, {EndY}   ·   {Duration} ms";
                if (Kind == ActionKind.Delay) return Duration + " ms";
                if (Kind == ActionKind.Resources) return "11 chỉ số";
                return "Android Back";
            }
        }

        public Step Copy() => (Step)MemberwiseClone();
        public void Validate()
        {
            if (!Enum.IsDefined(typeof(ActionKind), Kind) || Name == null || Name.Length > 100 ||
                Text == null || Text.Length > 160 || Picture == null || Picture.Length > 4000000 ||
                Timeout < 0 || Timeout > 600000 || OnMiss < -1 || OnMiss > 500 || White < 0 || White > 255 ||
                Score < 70 || Score > 100 || Duration < 1 || Duration > (Kind == ActionKind.Swipe ? 10000 : 3600000))
                throw new InvalidDataException("Thông số bước không hợp lệ.");
            if (!Script.Screen.Contains(Start) || !Script.Screen.Contains(End) || Width < 1 || Width > 1080 ||
                Height < 1 || Height > 1920 || ((IsImage || IsOcr) && !Script.Screen.Contains(Area)))
                throw new InvalidDataException("Điểm hoặc vùng vượt quá khung 1080 × 1920.");
            if (IsImage && (Width < 8 || Height < 8 || Width * Height > 600000 || Picture.Length == 0))
                throw new InvalidDataException("Chọn ảnh mẫu từ 8 × 8 đến 600.000 điểm ảnh.");
            if (IsOcr && Kind != ActionKind.Read && string.IsNullOrWhiteSpace(Text))
                throw new InvalidDataException("Cần nhập nội dung cần tìm.");
            if (Kind == ActionKind.Compare && !new[] { ">=", ">", "=", "<", "<=" }.Contains(Operator))
                throw new InvalidDataException("Phép so sánh không hợp lệ.");
        }
    }
}
