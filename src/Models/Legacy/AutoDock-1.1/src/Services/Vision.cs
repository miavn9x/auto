using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Globalization;

namespace AutoDock.Services
{
    public sealed class TextLine
    {
        public string Text;
        public Rectangle Bounds;
    }

    public static class Vision
    {
        public static string Languages()
        {
            try { return string.Join(", ", OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag)); }
            catch { return ""; }
        }

        public static string Fold(string s)
        {
            string text = s.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
            text = Regex.Replace(text, @"\p{Mn}", "");
            return Regex.Replace(text, @"[^\p{L}\d]+", " ").Trim();
        }

        public static Bitmap Crop(Bitmap src, Rectangle region)
        {
            region.Intersect(new Rectangle(Point.Empty, src.Size));
            if (region.Width < 1 || region.Height < 1) throw new ArgumentException("Vùng ảnh nằm ngoài màn hình.");
            return src.Clone(region, PixelFormat.Format32bppArgb);
        }

        public static Bitmap Scale(Bitmap src, Size size)
        {
            var b = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, new Rectangle(Point.Empty, size));
            }
            return b;
        }

        public static string Encode(Bitmap b)
        {
            using (var ms = new MemoryStream())
            {
                b.Save(ms, ImageFormat.Png);
                return Convert.ToBase64String(ms.ToArray());
            }
        }

        public static Bitmap Decode(byte[] bytes)
        {
            using (var ms = new MemoryStream(bytes))
            using (var b = new Bitmap(ms))
            {
                if (b.Width > 8192 || b.Height > 8192 || (long)b.Width * b.Height > 20000000)
                    throw new InvalidDataException("Ảnh quá lớn.");
                return new Bitmap(b);
            }
        }

        public static byte[] Pixels(Bitmap b)
        {
            var bits = b.LockBits(new Rectangle(Point.Empty, b.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var bytes = new byte[b.Width * b.Height * 4];
                Marshal.Copy(bits.Scan0, bytes, 0, bytes.Length);
                return bytes;
            }
            finally { b.UnlockBits(bits); }
        }

        // Black on white for light HUD text. The original-colour mode keeps dark letters intact.
        public static List<TextLine> Read(Bitmap frame, Rectangle area, int threshold, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            var langs = OcrEngine.AvailableRecognizerLanguages;
            var language = langs.FirstOrDefault(l => l.LanguageTag.StartsWith("vi")) ??
                langs.FirstOrDefault(l => l.LanguageTag.StartsWith("en")) ?? langs.FirstOrDefault();
            if (language == null) throw new InvalidOperationException("Windows chưa cài ngôn ngữ OCR.");
            var engine = OcrEngine.TryCreateFromLanguage(language);
            if (engine == null) throw new InvalidOperationException("Không mở được Windows OCR.");
            using (var crop = Crop(frame, area))
            {
                const int pad = 12;
                int factor = Math.Min(crop.Width < 70 ? 2 : crop.Height < 80 ? 3 : 2, (int)(OcrEngine.MaxImageDimension - 2 * pad) / Math.Max(crop.Width, crop.Height));
                if (factor < 1) throw new ArgumentException("Vùng OCR quá lớn. Hãy chọn vùng nhỏ hơn.");
                int w = crop.Width * factor + 2 * pad, h = crop.Height * factor + 2 * pad;
                byte[] raw;
                using (var img = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(img))
                    {
                        g.Clear(threshold > 0 ? Color.Black : Color.White);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(crop, pad, pad, w - 2 * pad, h - 2 * pad);
                    }
                    raw = Pixels(img);
                }
                if (threshold > 0)
                {
                    for (int i = 0; i < raw.Length; i += 4)
                    {
                        byte value = (byte)(Math.Min(raw[i], Math.Min(raw[i + 1], raw[i + 2])) >= threshold ? 0 : 255);
                        raw[i] = raw[i + 1] = raw[i + 2] = value;
                    }
                }

                using (var image = SoftwareBitmap.CreateCopyFromBuffer(raw.AsBuffer(), BitmapPixelFormat.Bgra8, w, h, BitmapAlphaMode.Ignore))
                {
                    var result = engine.RecognizeAsync(image).AsTask(cancel).GetAwaiter().GetResult();
                    var lines = new List<TextLine>();
                    foreach (var line in result.Lines.Where(l => l.Words.Count > 0))
                    {
                        var boxes = line.Words.Select(t => t.BoundingRect).ToList();
                        int x = (int)(boxes.Min(b => b.X) - pad) / factor + area.Left;
                        int y = (int)(boxes.Min(b => b.Y) - pad) / factor + area.Top;
                        int right = (int)(boxes.Max(b => b.X + b.Width) - pad) / factor + area.Left;
                        int bottom = (int)(boxes.Max(b => b.Y + b.Height) - pad) / factor + area.Top;
                        lines.Add(new TextLine { Text = line.Text.Trim(), Bounds = Rectangle.FromLTRB(x, y, right, bottom) });
                    }
                    return lines;
                }
            }
        }
    }
}


