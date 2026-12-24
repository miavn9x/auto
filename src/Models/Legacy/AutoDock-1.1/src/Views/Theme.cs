using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AutoDock.Views
{
    internal static class Theme
    {
        public static readonly Color Background = Color.FromArgb(239, 243, 248), Ink = Color.FromArgb(23, 39, 64),
            Muted = Color.FromArgb(89, 108, 133), Border = Color.FromArgb(220, 228, 237), Ocean = Color.FromArgb(12, 29, 50),
            Accent = Color.FromArgb(0, 115, 102), Tint = Color.FromArgb(222, 246, 240), Red = Color.FromArgb(183, 49, 65),
            Pale = Color.FromArgb(245, 248, 251), Mint = Color.FromArgb(69, 231, 192);
        public static Font Font(float px = 14, bool bold = false) => new Font("Segoe UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        public static T Add<T>(this Control c, T child, int x, int y, int w, int h) where T : Control
        {
            child.SetBounds(x, y, w, h);
            c.Controls.Add(child);
            return child;
        }

        public static Label Label(string text, float px = 14, bool bold = false, Color? color = null) =>
            new Label
            {
                Text = text,
                AutoSize = false,
                ForeColor = color ?? Ink,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = Font(px, bold),
                AutoEllipsis = true,
                UseMnemonic = false
            };
        public static Button Button(string text, Action action, bool strong = false)
        {
            var btn = new Button
            {
                Text = text,
                Font = Font(14, true),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = strong ? Accent : Pale,
                ForeColor = strong ? Color.White : Ink,
                UseVisualStyleBackColor = false
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = strong ? Color.FromArgb(0, 137, 118) : Color.FromArgb(223, 235, 242);
            btn.FlatAppearance.MouseDownBackColor = strong ? Color.FromArgb(0, 98, 88) : Color.FromArgb(202, 220, 230);
            btn.Click += (s, e) => action();
            return btn;
        }
        public static Panel Panel(Color? bg = null) => new Panel { BackColor = bg ?? Color.White };
        public static NumericUpDown Number(int min, int max, int value, int increment = 1) =>
            new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Min(max, Math.Max(min, value)),
                Increment = increment,
                Font = Font(16),
                ForeColor = Ink,
                TextAlign = HorizontalAlignment.Center
            };
        public static void Text(Graphics g, string text, Font font, Color color, int x, int y, int w, int h, bool center = false)
        {
            TextRenderer.DrawText(g, text, font, new Rectangle(x, y, w, h), color, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
        }
        public static void Logo(Graphics g, int x, int y, int size)
        {
            var state = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(size / 40f, size / 40f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var green = new SolidBrush(Mint))
            using (var light = new SolidBrush(Color.FromArgb(119, 180, 251)))
            {
                g.FillPolygon(green, new[] { new Point(21, 1), new Point(20, 27), new Point(3, 27) });
                g.FillPolygon(Brushes.White, new[] { new Point(25, 9), new Point(37, 27), new Point(24, 27) });
                g.FillPolygon(light, new[] { new Point(2, 31), new Point(38, 31), new Point(31, 38), new Point(9, 38) });
            }
            g.Restore(state);
        }
    }

    internal class SmoothList : ListBox
    {
        public SmoothList()
        {
            IntegralHeight = false;
            BorderStyle = BorderStyle.None;
            DrawMode = DrawMode.OwnerDrawFixed;
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
        }
    }
}
