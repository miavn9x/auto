using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using AutoDock.Models;

namespace AutoDock.Views
{
    internal sealed class ScreenView : Control
    {
        public Bitmap Frame { get; private set; }
        public Point? From { get; private set; }
        public Point? To { get; private set; }
        public Rectangle SelectionArea => From == null || To == null ? Rectangle.Empty :
            Rectangle.FromLTRB(Math.Min(From.Value.X, To.Value.X), Math.Min(From.Value.Y, To.Value.Y),
                1 + Math.Max(From.Value.X, To.Value.X), 1 + Math.Max(From.Value.Y, To.Value.Y));
        Rectangle marker;
        bool drag, requiresImage;
        public void SetMode(bool image)
        {
            requiresImage = image;
            ClearSelection();
        }
        public event Action Started;
        public event Action<string> Position;
        public ScreenView()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.Ocean;
            Cursor = Cursors.Cross;
        }
        public void LoadFrame(Bitmap image)
        {
            Frame?.Dispose();
            Frame = image;
            if (image == null) ClearSelection();
            Invalidate();
        }
        public void ClearSelection()
        {
            From = null;
            To = null;
            marker = Rectangle.Empty;
            Invalidate();
            Position?.Invoke(requiresImage ? "Kịch bản có bước dùng ảnh" : "ADB   •   Chạy không quét ảnh");
        }
        public void Mark(Rectangle area)
        {
            From = null;
            To = null;
            marker = area;
            Invalidate();
        }
        Rectangle Box
        {
            get
            {
                double k = Math.Min((Width - 16) / 1080d, (Height - 16) / 1920d);
                int w = (int)(1080 * k), h = (int)(1920 * k);
                return new Rectangle((Width - w) / 2, (Height - h) / 2, w, h);
            }
        }
        Point ToFrame(Point p)
        {
            var box = Box;
            return new Point(Math.Max(0, Math.Min(1079, (p.X - box.X) * 1080 / Math.Max(1, box.Width))),
                             Math.Max(0, Math.Min(1919, (p.Y - box.Y) * 1920 / Math.Max(1, box.Height))));
        }
        Point ToCanvas(Point p)
        {
            var b = Box;
            return new Point(b.X + p.X * b.Width / 1080, b.Y + p.Y * b.Height / 1920);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Box.Contains(e.Location)) return;
            if (e.Button == MouseButtons.Right) { ClearSelection(); return; }
            if (e.Button != MouseButtons.Left) return;
            Started?.Invoke();
            marker = Rectangle.Empty;
            Capture = drag = true;
            From = ToFrame(e.Location);
            To = null;
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!Box.Contains(e.Location) && !drag) return;
            Point p = ToFrame(e.Location);
            if (drag && From.HasValue) { To = p; Invalidate(); }
            if (From.HasValue && To.HasValue)
                Position?.Invoke($"{From.Value.X}, {From.Value.Y} → {To.Value.X}, {To.Value.Y}    •    {SelectionArea.Width} × {SelectionArea.Height}");
            else if (!From.HasValue) Position?.Invoke($"X   {p.X}      Y   {p.Y}    •    Kéo để chọn vùng");
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!drag || From == null) return;
            Capture = drag = false;
            Point p = ToFrame(e.Location);
            if (Math.Abs(p.X - From.Value.X) < 6 && Math.Abs(p.Y - From.Value.Y) < 6)
            {
                To = null;
                Position?.Invoke($"Đã chọn    X   {From.Value.X}     Y   {From.Value.Y}");
            }
            else To = p;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var box = Box;
            if (Frame == null)
            {
                using (var grid = new Pen(Color.FromArgb(35, 57, 79)))
                {
                    for (int x = 0; x <= 9; x++)
                        g.DrawLine(grid, box.Left + box.Width * x / 9, box.Top, box.Left + box.Width * x / 9, box.Bottom);
                    for (int y = 0; y <= 16; y++)
                        g.DrawLine(grid, box.Left, box.Top + box.Height * y / 16, box.Right, box.Top + box.Height * y / 16);
                }
                if (marker.IsEmpty && !From.HasValue)
                {
                    using (var fill = new SolidBrush(Theme.Ocean))
                    using (var head = Theme.Font(17, true))
                    using (var body = Theme.Font(13))
                    {
                        g.FillRectangle(fill, box.Left, Height / 2 - 59, box.Width, 118);
                        Theme.Text(g, requiresImage ? "Kịch bản có bước dùng ảnh" : "ADB không quét ảnh",
                            head, Theme.Mint, 0, Height / 2 - 47, Width, 30, true);
                        Theme.Text(g, "Chọn điểm hoặc kéo để lấy tọa độ.", body,
                            Color.White, 0, Height / 2 - 7, Width, 22, true);
                        Theme.Text(g, "Bấm Chụp nếu cần ảnh tham chiếu.", body,
                            Color.LightSteelBlue, 0, Height / 2 + 17, Width, 22, true);
                    }
                }
            }
            else
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(Frame, box);
            }
            using (var pen = new Pen(Color.FromArgb(255, 215, 56), 2))
            using (var fill = new SolidBrush(Color.FromArgb(45, 255, 206, 46)))
            {
                var selected = marker.IsEmpty ? SelectionArea : marker;
                if (!selected.IsEmpty)
                {
                    Point p = ToCanvas(selected.Location), q = ToCanvas(new Point(selected.Right, selected.Bottom));
                    var area = Rectangle.FromLTRB(p.X, p.Y, Math.Max(p.X + 1, q.X), Math.Max(p.Y + 1, q.Y));
                    g.FillRectangle(fill, area);
                    g.DrawRectangle(pen, area);
                    if (From.HasValue && To.HasValue)
                    {
                        pen.EndCap = LineCap.ArrowAnchor;
                        g.DrawLine(pen, ToCanvas(From.Value), ToCanvas(To.Value));
                    }
                }
                else if (From.HasValue)
                {
                    var p = ToCanvas(From.Value);
                    g.DrawEllipse(pen, p.X - 9, p.Y - 9, 18, 18);
                    g.DrawLine(pen, p.X - 15, p.Y, p.X + 15, p.Y);
                    g.DrawLine(pen, p.X, p.Y - 15, p.X, p.Y + 15);
                }
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) Frame?.Dispose();
            base.Dispose(disposing);
        }
    }
}

