using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using AutoDock.Models;
using AutoDock.Presenters;
using AutoDock.Services;
using AutoDock.Infrastructure;
using static AutoDock.Views.Theme;

namespace AutoDock.Views
{
    public sealed partial class MainWindow : Form, IWorkspace
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        const int stopId = 818;
        readonly MainPresenter presenter;
        readonly Panel header = Panel(Ocean), devicesPanel = Panel(), preview = Panel(), desk = Panel(), footer = Panel();
        readonly Panel editor = Panel(), results = Panel(), journal = Panel(), commands = Panel();
        readonly SmoothList devices = new SmoothList { ItemHeight = 49 };
        readonly SmoothList steps = new SmoothList { ItemHeight = 61 };
        readonly Dictionary<int, string> state = new Dictionary<int, string>();
        HashSet<int> selected = new HashSet<int>();
        readonly Font titleFont = Theme.Font(14, true), smallFont = Theme.Font(13), badgeFont = Theme.Font(12, true);
        readonly Label count = Label("", 13, false, Muted), connection = Label("", 13, true, Mint), deviceTitle = Label("Màn hình", 16, true),
            coords = Label("Bấm chọn điểm  •  Kéo để chọn vùng", 13, false, Muted), status = Label("Sẵn sàng", 13, false, Muted);
        readonly CheckBox live = new CheckBox { Text = "Trực tiếp", Font = Theme.Font(13), ForeColor = Ink };
        readonly Timer timer = new Timer { Interval = 1800 };
        readonly ScreenView screen = new ScreenView();
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 10000 };
        Button stop, refresh, settings, all, execute, dry, snapshot, help;
        readonly Button[] tabs = new Button[3];
        bool registered;

        public MainWindow(IBridge bridge = null)
        {
            presenter = new MainPresenter(this, bridge);
            Text = "AutoDock   •   Điều khiển BlueStacks";
            Font = Theme.Font();
            BackColor = Background;
            ForeColor = Ink;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            var bounds = Screen.FromPoint(Cursor.Position).WorkingArea;
            MinimumSize = new Size(1130, 690);
            ClientSize = new Size(Math.Min(1440, bounds.Width - 56), Math.Min(910, bounds.Height - 72));
            KeyPreview = true;
            DoubleBuffered = true;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            SuspendLayout();
            Controls.AddRange(new Control[] { header, devicesPanel, preview, desk, footer });
            BuildHeader();
            BuildDevices();
            BuildScreen();
            BuildDesk();
            BuildFooter();
            ResumeLayout();
            Resize += (s, e) => Arrange();
            Arrange();
            Shown += (s, e) => presenter.Init();
            timer.Tick += async (s, e) => { if (Live) await presenter.Capture(); };
            timer.Start();
            FormClosing += (s, e) =>
            {
                if (presenter.Running && !Confirm("Dừng mọi thao tác và đóng ứng dụng?")) { e.Cancel = true; return; }
                if (!presenter.MayDiscard()) { e.Cancel = true; return; }
                presenter.Dispose();
                if (registered) UnregisterHotKey(Handle, stopId);
                timer.Stop();
            };
            FormClosed += (s, e) =>
            {
                timer.Dispose();
                titleFont.Dispose();
                smallFont.Dispose();
                badgeFont.Dispose();
                tips.Dispose();
            };
        }

        void BuildHeader()
        {
            header.Paint += (s, e) => Logo(e.Graphics, 22, 14, 35);
            header.Add(Label("AutoDock", 24, true, Color.White), 65, 8, 139, 46);
            header.Add(Panel(Color.FromArgb(52, 72, 93)), 207, 19, 1, 26);
            header.Add(Label("Thế Giới Nước", 15, true, Color.FromArgb(214, 225, 239)), 226, 11, 168, 42);
            header.Add(connection, 407, 11, 315, 42);
            stop = header.Add(Button("Dừng   F8", presenter.Stop), 0, 13, 120, 38);
            stop.BackColor = Color.FromArgb(249, 215, 218);
            stop.ForeColor = Red;
            stop.FlatAppearance.MouseOverBackColor = Color.MistyRose;
            stop.Enabled = false;
            help = header.Add(Button("Hướng dẫn", () => OpenPath(Path.Combine(Files.Root, "HuongDan.txt"))), 0, 13, 123, 38);
            help.BackColor = Color.FromArgb(37, 56, 80);
            help.ForeColor = Color.White;
            help.FlatAppearance.MouseOverBackColor = Color.FromArgb(59, 85, 112);
        }
        void BuildDevices()
        {
            var p = devicesPanel;
            p.Add(Label("Giả lập", 18, true), 14, 11, 108, 34);
            refresh = p.Add(Button("Quét lại", presenter.Refresh), 0, 12, 90, 34);
            p.Add(count, 14, 48, 215, 26);
            p.Add(devices, 7, 83, 235, 328);
            devices.DrawItem += DrawDevice;
            devices.MouseDown += (s, e) =>
            {
                int n = devices.IndexFromPoint(e.Location);
                if (n >= 0) presenter.Choose((Instance)devices.Items[n], e.X < 40);
            };
            devices.KeyDown += (s, e) =>
            {
                if (devices.SelectedItem is Instance d && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
                { presenter.Choose(d, e.KeyCode == Keys.Space); e.Handled = true; }
            };
            tips.SetToolTip(devices, "Nhấp tên để xem màn hình. Tích ô bên trái để chọn máy chạy kịch bản.");
            all = p.Add(Button("Chọn hết", presenter.ToggleAll), 0, 0, 100, 32);
            var info = p.Add(Button("Thông tin", presenter.Info), 0, 0, 100, 32);
            settings = p.Add(Button("Cấu hình ADB", Configure), 0, 0, 205, 34);
            p.Resize += (s, e) =>
            {
                int w = p.Width, h = p.Height;
                refresh.Left = w - 104;
                devices.SetBounds(7, 83, w - 14, Math.Max(96, h - 190));
                all.SetBounds(12, h - 94, (w - 30) / 2, 34);
                info.SetBounds(all.Right + 6, h - 94, (w - 30) / 2, 34);
                settings.SetBounds(12, h - 51, w - 24, 36);
            };
        }
        void DrawDevice(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= devices.Items.Count) return;
            var d = (Instance)devices.Items[e.Index];
            var g = e.Graphics;
            int y = e.Bounds.Y, w = e.Bounds.Width;
            bool active = presenter.Active == d;
            using (var bg = new SolidBrush(active ? Tint : Color.White))
                g.FillRectangle(bg, 0, y, w, 47);
            var ink = d.Online ? Ink : Muted;
            if (selected.Contains(d.Port))
            {
                using (var brush = new SolidBrush(Accent)) g.FillRectangle(brush, 10, y + 15, 17, 17);
                using (var pen = new Pen(Color.White, 2)) g.DrawLines(pen, new[] { new Point(13, y + 23), new Point(17, y + 27), new Point(24, y + 19) });
            }
            else using (var pen = new Pen(d.Online ? Muted : Border, 1.5f)) g.DrawRectangle(pen, 10, y + 15, 16, 16);
            Theme.Text(g, d.Name, titleFont, ink, 36, y + 3, w - 54, 23);
            string label = d.Online ? "Đã kết nối" : "Ngoại tuyến";
            if (state.TryGetValue(d.Port, out string runState) && d.Online) label = runState;
            Theme.Text(g, d.Port + "  ·  " + label, smallFont, label == "Lỗi" ? Red : d.Online ? Accent : Muted, 36, y + 23, w - 45, 21);
            using (var dot = new SolidBrush(label == "Lỗi" ? Red : d.Online ? Color.FromArgb(14, 180, 133) : Border))
                g.FillEllipse(dot, w - 17, y + 19, 8, 8);
        }
        void BuildScreen()
        {
            var p = preview;
            p.Add(deviceTitle, 13, 9, 187, 34);
            p.Add(live, 100, 12, 90, 30);
            snapshot = p.Add(Button("Chụp", async () => await presenter.Capture()), 0, 11, 68, 32);
            var export = p.Add(Button("PNG", SaveImage), 0, 11, 58, 32);
            tips.SetToolTip(export, "Lưu ảnh hiện tại dưới dạng PNG");
            tips.SetToolTip(screen, "Bấm để chọn điểm. Kéo để lấy vùng hoặc đường vuốt. Bấm chuột phải để xóa vùng.");
            p.Add(screen, 0, 53, 300, 500);
            p.Add(coords, 10, 550, 320, 30);
            coords.TextAlign = ContentAlignment.MiddleCenter;
            screen.Started += () => Live = false;
            screen.Position += s => coords.Text = s;
            p.Resize += (s, e) =>
            {
                int w = p.Width, h = p.Height;
                export.Left = w - 69;
                snapshot.Left = export.Left - 73;
                live.Left = snapshot.Left - 91;
                deviceTitle.Width = live.Left - 16;
                if (presenter.Active != null) deviceTitle.Text = PortTitle(presenter.Active);
                screen.SetBounds(0, 54, w, Math.Max(100, h - 95));
                coords.SetBounds(4, h - 40, w - 8, 39);
            };
        }
        void Arrange()
        {
            if (WindowState == FormWindowState.Minimized) return;
            int w = ClientSize.Width, h = ClientSize.Height;
            header.SetBounds(0, 0, w, 64);
            stop.Left = w - 140; help.Left = stop.Left - 134;
            int left = w >= 1350 ? 251 : 224;
            int center = Math.Max(332, Math.Min(w - left - 588, (int)((h - 158) * .5625) + 44));
            devicesPanel.SetBounds(16, 80, left, h - 96);
            preview.SetBounds(devicesPanel.Right + 14, 80, center, h - 96);
            int x = preview.Right + 14;
            desk.SetBounds(x, 80, w - 16 - x, h - 250);
            footer.SetBounds(x, desk.Bottom + 14, w - 16 - x, 140);
        }

        public bool Live { get => live.Checked; set => live.Checked = value; }
        public void SetBusy(bool scanning, bool working)
        {
            refresh.Enabled = settings.Enabled = all.Enabled = editor.Enabled = commands.Enabled = !scanning && !working;
            stop.Enabled = working;
            execute.Enabled = dry.Enabled = !working && !scanning;
            snapshot.Enabled = live.Enabled = !scanning && !working;
            macro.Enabled = !scanning && !working;
            if (scanning) connection.Text = "Đang quét cổng ADB…";
            if (working)
            {
                state.Clear();
                devices.Invalidate();
                registered = RegisterHotKey(Handle, stopId, 0x4000, (uint)Keys.F8);
                if (!registered) Message("F8 chỉ hoạt động trong cửa sổ này do ứng dụng khác đang dùng phím.", true);
            }
            else if (registered)
            {
                UnregisterHotKey(Handle, stopId);
                registered = false;
            }
        }
        public void ShowDevices(List<Instance> items, HashSet<int> ports, Instance active)
        {
            selected = ports;
            int total = items.Count(d => d.Online);
            if (!presenter.Running) state.Clear();
            connection.Text = $"●   {total} / {items.Count} đang kết nối";
            count.Text = $"Đã chọn {ports.Count}   •   {items.Count} cấu hình";
            all.Text = ports.Count == total && total > 0 ? "Bỏ chọn" : "Chọn hết";
            if (devices.Items.Count != items.Count || (items.Count > 0 && devices.Items[0] != items[0]))
            {
                devices.Items.Clear();
                devices.Items.AddRange(items.ToArray());
            }
            devices.Invalidate();
        }
        string PortTitle(Instance d) => deviceTitle.Width < 103 ? "• " + d.Port : "Cổng " + d.Port;
        public void ShowScreen(Bitmap image, Instance active)
        {
            deviceTitle.Text = active == null ? "Màn hình" : PortTitle(active);
            screen.LoadFrame(image);
        }
        public void Mark(Rectangle area) => screen.Mark(area);
        public void SetState(int port, string text) { state[port] = text; devices.Invalidate(); }
        public void Dispatch(Action action)
        {
            if (!IsDisposed && IsHandleCreated)
                try { BeginInvoke(action); } catch (InvalidOperationException) when (IsDisposed || Disposing || !IsHandleCreated) { }
        }
        public void Alert(string text) => MessageBox.Show(this, text, "AutoDock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        public void Information(string text) => MessageBox.Show(this, text, "Thông tin giả lập", MessageBoxButtons.OK, MessageBoxIcon.Information);
        public bool Confirm(string text) => MessageBox.Show(this, text, "AutoDock", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        void Configure()
        {
            using (var dialog = new SettingsDialog(presenter.Options))
                if (dialog.ShowDialog(this) == DialogResult.OK) presenter.Configure(dialog.Result);
        }
        void SaveImage()
        {
            if (screen.Frame == null) { Alert("Chưa có ảnh."); return; }
            using (var d = new SaveFileDialog { FileName = "Game-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png", Filter = "Ảnh PNG|*.png" })
            {
                if (d.ShowDialog(this) == DialogResult.OK)
                    try { screen.Frame.Save(d.FileName, ImageFormat.Png); } catch (Exception ex) { Alert(ex.Message); }
            }
        }
        void OpenPath(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { Alert(ex.Message); }
        }
        protected override void WndProc(ref System.Windows.Forms.Message m)
        {
            if (m.Msg == 0x0312 && (int)m.WParam == stopId) presenter.Stop();
            base.WndProc(ref m);
        }
        protected override bool ProcessCmdKey(ref System.Windows.Forms.Message msg, Keys keyData)
        {
            if (keyData == Keys.F8) { presenter.Stop(); return true; }
            if (!presenter.Locked && keyData == (Keys.Control | Keys.S)) { Save(false); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}


