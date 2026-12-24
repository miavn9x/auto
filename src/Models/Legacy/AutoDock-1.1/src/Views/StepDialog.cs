using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using AutoDock.Models;
using AutoDock.Services;
using static AutoDock.Views.Theme;

namespace AutoDock.Views
{
    internal sealed class StepDialog : Form
    {
        readonly Step step;
        readonly ScreenView screen;
        readonly List<Action> apply = new List<Action>();
        int y = 66;
        PictureBox preview;
        Label meta;
        readonly TextBox name;
        public Step Result => step;
        public StepDialog(Step model, ScreenView canvas, bool editing)
        {
            screen = canvas;
            step = model.Copy();
            Text = Step.Title(step.Kind);
            Font = Theme.Font();
            ForeColor = Ink;
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            this.Add(Label(Step.Title(step.Kind), 22, true), 22, 12, 420, 42);
            Field("Tên bước");
            name = this.Add(new TextBox { Text = step.Caption, MaxLength = 100, Font = Theme.Font(15) }, 182, y, 290, 30);
            y += 42;
            if (!editing && (step.IsOcr || step.IsImage) && screen.SelectionArea.Width >= 8 && screen.SelectionArea.Height >= 8)
                SetRegion(screen.SelectionArea);
            if (!editing && (step.Kind == ActionKind.Tap || step.Kind == ActionKind.Swipe) && screen.From.HasValue)
            {
                step.X = screen.From.Value.X; step.Y = screen.From.Value.Y;
                if (screen.To.HasValue) { step.EndX = screen.To.Value.X; step.EndY = screen.To.Value.Y; }
            }
            if (step.Kind == ActionKind.Tap || step.Kind == ActionKind.Swipe || step.IsOcr)
                Pair(step.IsOcr ? "Góc trái  X, Y" : "Vị trí  X, Y", step.X, step.Y, 0, 1079, 1919, (x, v) => { step.X = x; step.Y = v; });
            if (step.Kind == ActionKind.Swipe)
                Pair("Đến  X, Y", step.EndX, step.EndY, 0, 1079, 1919, (x, v) => { step.EndX = x; step.EndY = v; });
            if (step.Kind == ActionKind.Swipe || step.Kind == ActionKind.Delay)
                Numeric("Thời gian (ms)", step.Duration, 1, step.Kind == ActionKind.Swipe ? 10000 : 3600000, x => step.Duration = x);
            if (step.IsImage)
            {
                preview = this.Add(new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Pale }, 24, y, 144, 92);
                this.Add(Button("Lấy vùng đã kéo", UseSelection), 182, y, 155, 32);
                this.Add(Button("Mở ảnh…", Import), 345, y, 127, 32);
                meta = this.Add(Label("", 13, false, Muted), 182, y + 37, 290, 51);
                y += 108;
                if (!editing && screen.SelectionArea.Width >= 8 && screen.SelectionArea.Height >= 8) UseSelection();
                else ShowImage();
                Numeric("Khớp tối thiểu (%)", step.Score, 70, 100, n => step.Score = n);
                var box = this.Add(new CheckBox { Text = "Tìm trên toàn màn hình", Checked = step.WholeScreen }, 182, y, 292, 27);
                apply.Add(() => step.WholeScreen = box.Checked);
                y += 35;
            }
            if (step.IsOcr)
            {
                Pair("Rộng, cao", step.Width, step.Height, 1, 1080, 1920, (x, v) => { step.Width = x; step.Height = v; });
                Numeric("Lọc chữ sáng", step.White, 0, 255, n => step.White = n);
                Hint("0 giữ nguyên ảnh. Thử 190 với chữ trắng trên nền tối.");
                if (step.Kind != ActionKind.Read)
                {
                    bool compare = step.Kind == ActionKind.Compare;
                    Field(compare ? "So sánh với" : "Khớp cả dòng");
                    if (compare)
                    {
                        var op = this.Add(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 182, y, 68, 29);
                        op.Items.AddRange(new object[] { ">=", ">", "=", "<", "<=" });
                        op.SelectedItem = step.Operator;
                        apply.Add(() => step.Operator = op.Text);
                    }
                    var text = this.Add(new TextBox { Text = step.Text, MaxLength = 160, Font = Theme.Font(15) }, compare ? 260 : 182, y, compare ? 212 : 290, 28);
                    apply.Add(() => step.Text = text.Text.Trim());
                    y += 35;
                    Hint(compare ? "Ví dụ  1500, 1.5K, 2M. Dấu phẩy là dấu thập phân." : "Bỏ qua dấu và hoa thường. Chỉ chạm khi có một dòng trùng.");
                }
            }
            if (step.Conditional)
            {
                Numeric("Chờ tối đa (ms)", step.Timeout, 0, 600000, x => step.Timeout = x);
                Numeric("Nếu không khớp", step.OnMiss, -1, 500, n => step.OnMiss = n);
                Hint("−1 dừng, 0 tiếp tục, số dương bỏ qua từng ấy bước tiếp.");
            }
            if (step.Kind == ActionKind.Resources) Hint("Đọc 11 chỉ số tại màn hình chính của game.");
            if (step.Kind == ActionKind.Back) Hint("Gửi phím Quay lại của Android.");
            var cancel = this.Add(Button("Hủy", Close), 225, y + 10, 105, 38);
            var save = this.Add(Button(editing ? "Lưu bước" : "Thêm bước", Submit, true), 342, y + 10, 130, 38);
            CancelButton = cancel;
            AcceptButton = save;
            ClientSize = new Size(496, y + 69);
        }
        void SetRegion(Rectangle r)
        {
            step.X = r.X; step.Y = r.Y; step.Width = r.Width; step.Height = r.Height;
        }
        void Field(string title) => this.Add(Label(title, 14, true), 22, y - 1, 155, 28);
        void Hint(string text)
        {
            this.Add(Label(text, 13, false, Muted), 22, y, 460, 28);
            y += 37;
        }
        void Pair(string title, int a, int b, int low, int m, int n, Action<int, int> setter)
        {
            Field(title);
            var x = this.Add(Number(low, m, a), 182, y, 139, 28);
            var v = this.Add(Number(low, n, b), 333, y, 139, 28);
            apply.Add(() => setter((int)x.Value, (int)v.Value));
            y += 40;
        }
        void Numeric(string title, int value, int low, int high, Action<int> setter)
        {
            Field(title);
            var number = this.Add(Number(low, high, value, high > 10000 ? 100 : 1), 182, y, 290, 29);
            apply.Add(() => setter((int)number.Value));
            y += 40;
        }
        void ShowImage()
        {
            preview.Image?.Dispose();
            preview.Image = step.Picture.Length == 0 ? null : Vision.Decode(Convert.FromBase64String(step.Picture));
            meta.Text = preview.Image == null ? "Kéo một vùng trên ảnh game hoặc mở tệp PNG, JPG." : $"Vị trí   {step.X}, {step.Y}\r\nMẫu   {step.Width} × {step.Height} px";
        }
        void UseSelection()
        {
            var r = screen.SelectionArea;
            if (screen.Frame == null || r.Width < 8 || r.Height < 8 || r.Width * r.Height > 600000)
            {
                MessageBox.Show(this, "Kéo một vùng từ 8 × 8 đến 600.000 điểm ảnh trên ảnh game.");
                return;
            }
            using (var bmp = Vision.Crop(screen.Frame, r))
            {
                SetRegion(r);
                step.Picture = Vision.Encode(bmp);
                ShowImage();
            }
        }
        void Import()
        {
            using (var picker = new OpenFileDialog { Filter = "Ảnh mẫu|*.png;*.jpg;*.jpeg;*.bmp" })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (var img = Vision.Decode(File.ReadAllBytes(picker.FileName)))
                    {
                        if (img.Width > 1080 || img.Height > 1920 || img.Width * img.Height > 600000) throw new Exception("Ảnh mẫu quá lớn.");
                        SetRegion(new Rectangle(Math.Min(step.X, 1080 - img.Width), Math.Min(step.Y, 1920 - img.Height), img.Width, img.Height));
                        step.Picture = Vision.Encode(img);
                        ShowImage();
                    }
                }
                catch (Exception e) { MessageBox.Show(this, e.Message); }
            }
        }
        void Submit()
        {
            try
            {
                foreach (var action in apply) action();
                step.Name = name.Text.Trim();
                step.Validate();
                if (step.Kind == ActionKind.Compare && !GameReader.Number(step.Text, out _)) throw new Exception("Kiểm tra lại số cần so sánh.");
                DialogResult = DialogResult.OK;
            }
            catch (Exception e) { MessageBox.Show(this, e.Message); }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) preview?.Image?.Dispose();
            base.Dispose(disposing);
        }
    }
}

