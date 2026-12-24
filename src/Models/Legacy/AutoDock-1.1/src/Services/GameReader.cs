using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using AutoDock.Models;

namespace AutoDock.Services
{
    public static class GameReader
    {
        public const string Package = "com.thegioinuoc.vn";
        public static readonly Rectangle Mission = new Rectangle(140, 1530, 396, 90);
        public static readonly string[] Labels = { "Cấp", "Dân số", "Vàng", "Kim cương", "Cá", "Nước", "Gỗ", "Vải", "Kim loại", "Thủy tinh", "Rong" };

        public static Rectangle Region(int i)
        {
            switch (i)
            {
                case 0: return new Rectangle(163, 15, 64, 53);
                case 1: return new Rectangle(490, 21, 135, 45);
                case 2: return new Rectangle(715, 21, 101, 45);
                case 3: return new Rectangle(898, 21, 114, 45);
                default: return new Rectangle(51, 183 + (i - 4) * 48, 86, 29);
            }
        }

        public static void CheckSize(Size screen)
        {
            double ratio = screen.Width / (double)screen.Height;
            if (screen.Width < 1 || screen.Height < 1 || Math.Abs(ratio - 9.0 / 16) > .009)
                throw new InvalidOperationException("Game cần ở chế độ dọc 9:16. Hãy đặt 1080 × 1920 hoặc 720 × 1280.");
        }

        public static Bitmap Normalize(Bitmap screen)
        {
            CheckSize(screen.Size);
            return screen.Size == Script.Screen.Size ? new Bitmap(screen) : Vision.Scale(screen, Script.Screen.Size);
        }

        public static Point Map(Point p, Size size)
        {
            return new Point(Math.Min(size.Width - 1, (int)Math.Round(p.X * size.Width / 1080.0)),
                             Math.Min(size.Height - 1, (int)Math.Round(p.Y * size.Height / 1920.0)));
        }

        public static List<Reading> ReadStats(Bitmap frame, string device, CancellationToken ct)
        {
            var values = new List<Reading>();
            for (int i = 0; i < Labels.Length; i++)
            {
                ct.ThrowIfCancellationRequested();
                string raw = string.Concat(Vision.Read(frame, Region(i), i == 0 ? 0 : 190, ct).Select(x => x.Text)).ToUpperInvariant().Replace(" ", "").Replace(',', '.');
                string pattern = i == 0 ? @"^\d{1,3}$" : i == 1 ? @"^\d+/\d+$" : @"^\d+(?:\.\d+)?[KMBT]?$";
                values.Add(new Reading { Device = device, Key = Labels[i], Value = Regex.IsMatch(raw, pattern) ? raw : "—" });
            }
            if (values.Count(v => v.Value != "—") < 3)
                throw new InvalidOperationException("Không thấy bảng tài nguyên. Hãy về màn hình chính của game.");
            return values;
        }

        public static bool Number(string text, out decimal value)
        {
            value = 0;
            var m = Regex.Match(text.Trim().ToUpperInvariant().Replace(" ", ""), @"^(\d{1,15}(?:[.,]\d{1,6})?)([KMBT]?)$");
            if (!m.Success || !decimal.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                   CultureInfo.InvariantCulture, out value)) return false;
            switch (m.Groups[2].Value)
            {
                case "K": value *= 1000; break;
                case "M": value *= 1000000; break;
                case "B": value *= 1000000000; break;
                case "T": value *= 1000000000000; break;
            }
            return true;
        }
    }
}
