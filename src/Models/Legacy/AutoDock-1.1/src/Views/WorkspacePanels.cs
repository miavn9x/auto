using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using AutoDock.Models;
using AutoDock.Infrastructure;
using AutoDock.Services;
using static AutoDock.Views.Theme;

namespace AutoDock.Views
{
    public sealed partial class MainWindow
    {
        readonly Label name = Label("", 18, true), noSteps = Label("Nhập macro BlueStacks hoặc thêm bước chạm, vuốt, chờ.", 14, false, Muted);
        Button macro;
        readonly ListBox log = new ListBox
        {
            BorderStyle = BorderStyle.None,
            IntegralHeight = false,
            Font = Theme.Font(14),
            ForeColor = Ink,
            HorizontalScrollbar = true
        };
        readonly DataGridView table = new DataGridView();
        readonly NumericUpDown loops = Number(0, 100000, 1), interval = Number(0, 3600000, 800, 100);
        bool updating;
        int tabIndex;
        void Switch(int n)
        {
            tabIndex = n;
            for (int i = 0; i < 3; i++)
            {
                tabs[i].ForeColor = i == n ? Accent : Muted;
                tabs[i].BackColor = i == n ? Tint : Color.White;
            }
            editor.Visible = n == 0;
            results.Visible = n == 1;
            journal.Visible = n == 2;
            desk.Invalidate();
        }
        void BuildDesk()
        {
            var names = new[] { "Kịch bản", "Tài nguyên", "Nhật ký" };
            for (int k = 0; k < 3; k++)
            {
                int index = k;
                tabs[k] = desk.Add(Button(names[k], () => Switch(index)), 13 + 114 * k, 12, 112, 36);
            }
            macro = desk.Add(Button("Nhập macro", ImportMacro, true), 355, 12, 127, 36);
            tips.SetToolTip(macro, "Mở tệp JSON đã xuất từ trình quản lý macro của BlueStacks.");
            desk.Paint += (s, e) =>
            {
                using (var pen = new Pen(Border)) e.Graphics.DrawLine(pen, 0, 59, desk.Width, 59);
            };
            desk.Controls.AddRange(new Control[] { editor, results, journal });
            BuildEditor();
            BuildData();
            BuildJournal();
            desk.Resize += (s, e) =>
            {
                macro.Left = desk.Width - macro.Width - 14;
                foreach (Panel panel in new[] { editor, results, journal })
                    panel.SetBounds(0, 60, desk.Width, Math.Max(225, desk.Height - 60));
            };
            Switch(0);
        }
        void BuildEditor()
        {
            var p = editor;
            p.Add(name, 14, 12, 200, 36);
            var menu = p.Add(Button("Mẫu  ▾", Samples), 0, 13, 80, 34);
            var create = p.Add(Button("Mới", () => presenter.Load(null)), 0, 13, 59, 34);
            var open = p.Add(Button("Mở", Open), 0, 13, 55, 34);
            var save = p.Add(Button("Lưu", () => Save(false)), 0, 13, 60, 34);
            var tools = new List<Button>();
            Action<string, Action> add = (text, handler) => tools.Add(p.Add(Button(text, handler), 0, 61, 70, 36));
            add("+ Chạm", () => AddStep(ActionKind.Tap));
            add("+ Vuốt", () => AddStep(ActionKind.Swipe));
            add("+ Ảnh", () => AddStep(ActionKind.FindTap));
            add("+ OCR", () => AddStep(ActionKind.Read));
            add("+ Chờ", () => AddStep(ActionKind.Delay));
            add("Khác  ▾", () => Extra(tools.Last()));
            foreach (var tool in tools) { tool.BackColor = Pale; tool.ForeColor = Accent; }
            tips.SetToolTip(tools[2], "Kéo vùng trên ảnh rồi chọn + Ảnh để tự tìm và chạm vào ảnh đó.");
            tips.SetToolTip(tools[3], "Kéo vùng cần đọc, sau đó thêm bước OCR.");
            p.Add(steps, 14, 111, 400, 168);
            steps.DrawItem += DrawStep;
            steps.DoubleClick += (s, e) => Edit();
            steps.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete) DeleteStep();
                if (e.KeyCode == Keys.Enter) Edit();
            };
            steps.SelectedIndexChanged += (s, e) =>
            {
                if (!(steps.SelectedItem is Step step) || updating) return;
                if (step.IsImage || step.IsOcr) screen.Mark(step.Area);
                else if (step.Kind == ActionKind.Tap || step.Kind == ActionKind.Swipe)
                    screen.Mark(new Rectangle(step.X - 14, step.Y - 14, 29, 29));
                else screen.ClearSelection();
            };
            p.Add(noSteps, 0, 140, 430, 47);
            noSteps.TextAlign = ContentAlignment.MiddleCenter;
            noSteps.BringToFront();
            var bottom = new[]
            {
                p.Add(Button("↑",()=>presenter.Move(steps.SelectedIndex,-1)),0,0,43,34),
                p.Add(Button("↓",()=>presenter.Move(steps.SelectedIndex,1)),0,0,43,34),
                p.Add(Button("Sửa",Edit),0,0,58,34),
                p.Add(Button("Nhân đôi",()=>{
                    if(steps.SelectedItem is Step step) presenter.Change(-1,step.Copy());
                }),0,0,86,34),
                p.Add(Button("Xóa",DeleteStep),0,0,59,34),
                p.Add(Button("Thử bước",async ()=>
                {
                    if(steps.SelectedItem is Step step){Switch(2);await presenter.Start(true,step);}
                    else Alert("Chọn bước cần kiểm tra.");
                }),0,0,100,34)
            };
            bottom[0].Font = bottom[1].Font = Theme.Font(18, true);
            bottom[4].ForeColor = Red;
            bottom[5].ForeColor = Accent;
            p.Resize += (s, e) =>
            {
                int w = p.Width, h = p.Height;
                save.Left = w - 75; open.Left = save.Left - 61; create.Left = open.Left - 65; menu.Left = create.Left - 86;
                name.Width = Math.Max(90, menu.Left - 22);
                for (int i = 0; i < tools.Count; i++)
                {
                    int l = 15 + (w - 25) * i / 6, r = 15 + (w - 25) * (i + 1) / 6;
                    tools[i].SetBounds(l, 62, r - l - 5, 36);
                }
                steps.SetBounds(14, 110, w - 28, Math.Max(70, h - 171));
                noSteps.SetBounds(18, 115, w - 36, Math.Max(55, h - 181));
                int x = 15;
                foreach (var b in bottom) { b.Left = x; b.Top = h - 49; x += b.Width + 5; }
                bottom[5].Left = w - 115;
            };
        }
        void DrawStep(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= steps.Items.Count) return;
            var s = (Step)steps.Items[e.Index];
            bool sel = (e.State & DrawItemState.Selected) != 0;
            var g = e.Graphics;
            int y = e.Bounds.Y, w = e.Bounds.Width;
            using (var bg = new SolidBrush(sel ? Tint : Color.White)) g.FillRectangle(bg, 0, y, w, 60);
            using (var line = new Pen(Border)) g.DrawLine(line, 0, y + 60, w, y + 60);
            using (var badge = new SolidBrush(sel ? Color.White : Pale)) g.FillRectangle(badge, 8, y + 13, 34, 34);
            Theme.Text(g, (e.Index + 1).ToString("00"), badgeFont, Accent, 8, y + 13, 34, 34, true);
            Theme.Text(g, s.Caption, titleFont, Ink, 52, y + 6, w - 209, 24);
            Theme.Text(g, s.Detail, smallFont, Muted, 52, y + 29, w - 63, 22);
            var label = Step.Title(s.Kind);
            Theme.Text(g, label, badgeFont, s.IsInput ? Color.FromArgb(45, 88, 168) : Accent, w - 151, y + 7, 146, 23, true);
        }
        void BuildFooter()
        {
            var p = footer;
            p.Add(commands, 8, 8, 216, 73);
            commands.Add(Label("Số lượt", 13, true), 7, 5, 91, 25);
            commands.Add(loops, 8, 33, 93, 30);
            commands.Add(Label("Nghỉ (ms)", 13, true), 113, 5, 100, 25);
            commands.Add(interval, 114, 33, 98, 30);
            tips.SetToolTip(loops, "Đặt 0 để lặp liên tục cho đến khi bấm Dừng hoặc F8.");
            tips.SetToolTip(interval, "Khoảng nghỉ sau khi gửi thao tác và giữa các lượt.");
            EventHandler timing = (s, e) =>
            {
                if (updating) return;
                presenter.Timing((int)loops.Value, (int)interval.Value);
                if (presenter.Dirty) name.Text = presenter.Current.Name + " *";
            };
            loops.ValueChanged += timing;
            interval.ValueChanged += timing;
            dry = p.Add(Button("Chạy thử", async () => { Switch(2); await presenter.Start(true); }), 0, 27, 104, 42);
            execute = p.Add(Button("▶   Chạy", async () =>
            {
                if (!presenter.Current.Steps.Any(s => s.IsInput) && presenter.Current.Steps.Any(s => s.Kind == ActionKind.Resources || s.IsOcr)) Switch(1);
                else Switch(2);
                await presenter.Start(false);
            }, true), 0, 27, 130, 42);
            dry.ForeColor = Accent;
            dry.BackColor = Tint;
            tips.SetToolTip(dry, "Kiểm tra trên màn hình hiện tại một lượt. Không gửi chạm, vuốt hay phím.");
            p.Add(status, 15, 86, 390, 44);
            status.Cursor = Cursors.Hand;
            status.Click += (s, e) => Switch(2);
            p.Resize += (s, e) =>
            {
                int w = p.Width;
                execute.Width = w > 600 ? 150 : 115;
                execute.Left = w - execute.Width - 16;
                dry.Left = execute.Left - dry.Width - 9;
                status.Width = w - 30;
            };
            p.Paint += (s, e) => { using (var pen = new Pen(Border)) e.Graphics.DrawLine(pen, 15, 83, p.Width - 15, 83); };
        }
        void BuildData()
        {
            results.Add(Label("Dữ liệu đã đọc", 17, true), 13, 12, 224, 34);
            var scan = results.Add(Button("Đọc ngay", async () => await presenter.Start(true, new Step { Kind = ActionKind.Resources }), true), 0, 12, 108, 34);
            var csv = results.Add(Button("Xuất CSV", ExportData), 0, 12, 96, 34);
            var clear = results.Add(Button("Xóa", () => { table.Rows.Clear(); presenter.ClearData(); }), 0, 12, 60, 34);
            results.Add(table, 14, 61, 365, 240);
            table.BackgroundColor = Color.White;
            table.BorderStyle = BorderStyle.None;
            table.RowHeadersVisible = false;
            table.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            table.AllowUserToAddRows = table.AllowUserToDeleteRows = table.AllowUserToResizeRows = false;
            table.ReadOnly = true;
            table.EnableHeadersVisualStyles = false;
            table.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            table.ColumnHeadersHeight = 36;
            table.RowTemplate.Height = 32;
            table.GridColor = Border;
            table.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            table.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            table.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { Font = titleFont, BackColor = Pale, ForeColor = Ink };
            table.DefaultCellStyle = new DataGridViewCellStyle { Font = smallFont, BackColor = Color.White, ForeColor = Ink, SelectionBackColor = Tint, SelectionForeColor = Accent };
            foreach (string n in new[] { "Lúc", "Giả lập", "Chỉ số", "Giá trị" }) table.Columns.Add(n, n);
            table.Columns[0].FillWeight = 65;
            table.Columns[1].FillWeight = 129;
            table.Columns[3].FillWeight = 130;
            foreach (DataGridViewColumn c in table.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            results.Resize += (s, e) =>
            {
                int w = results.Width;
                clear.Left = w - 75; csv.Left = clear.Left - 104; scan.Left = csv.Left - 116;
                table.SetBounds(14, 59, w - 28, Math.Max(75, results.Height - 73));
            };
        }
        void BuildJournal()
        {
            journal.Add(Label("Hoạt động gần đây", 17, true), 13, 12, 198, 34);
            var folder = journal.Add(Button("Mở thư mục", () =>
            {
                try { Directory.CreateDirectory(RunLog.DirectoryPath); OpenPath(RunLog.DirectoryPath); }
                catch (Exception ex) { Alert(ex.Message); }
            }), 0, 12, 130, 34);
            var clear = journal.Add(Button("Xóa màn hình", () => log.Items.Clear()), 0, 12, 130, 34);
            journal.Add(log, 13, 60, 380, 220);
            log.DoubleClick += (s, e) => { if (log.SelectedItem != null) Information(log.SelectedItem.ToString()); };
            journal.Resize += (s, e) =>
            {
                int w = journal.Width;
                clear.Left = w - 144; folder.Left = clear.Left - 136;
                log.SetBounds(14, 60, w - 28, Math.Max(75, journal.Height - 75));
            };
        }

        public void ShowProgram(Script script, int index, bool changed)
        {
            screen.SetMode(script.RequiresImage);
            updating = true;
            try
            {
                steps.Items.Clear();
                foreach (var step in script.Steps) steps.Items.Add(step);
                noSteps.Visible = steps.Items.Count == 0;
                steps.SelectedIndex = index;
                name.Text = script.Name + (changed ? " *" : "");
                tips.SetToolTip(name, script.Name);
                loops.Value = script.Loops;
                interval.Value = script.Interval;
                Switch(0);
            }
            finally { updating = false; }
        }
        public void Message(string line, bool error)
        {
            if (log.Items.Count >= 1200) log.Items.RemoveAt(0);
            log.Items.Add(line);
            log.TopIndex = Math.Max(0, log.Items.Count - Math.Max(1, log.ClientSize.Height / log.ItemHeight) + 1);
            status.Text = line;
            status.ForeColor = error ? Red : Muted;
            tips.SetToolTip(status, line);
        }
        public void Receive(List<Reading> rows)
        {
            foreach (var item in rows.AsEnumerable().Reverse())
                table.Rows.Insert(0, item.Time.ToString("HH:mm:ss"), item.Device, item.Key, item.Value);
            while (table.Rows.Count > 1000) table.Rows.RemoveAt(table.Rows.Count - 1);
            if (table.Rows.Count > 0 && table.Visible) table.FirstDisplayedScrollingRowIndex = 0;
        }
        void Edit()
        {
            if (steps.SelectedIndex < 0) { Alert("Chọn bước cần sửa."); return; }
            AddStep(((Step)steps.SelectedItem).Kind, steps.SelectedIndex);
        }
        void AddStep(ActionKind kind, int index = -1)
        {
            if (presenter.Locked) return;
            Live = false;
            try
            {
                var step = index < 0 ? new Step { Kind = kind } : (Step)steps.Items[index];
                using (var dialog = new StepDialog(step, screen, index >= 0))
                    if (dialog.ShowDialog(this) == DialogResult.OK) presenter.Change(index, dialog.Result);
            }
            catch (Exception ex) { Alert(ex.Message); }
        }
        void DeleteStep() { if (steps.SelectedIndex >= 0) presenter.Change(steps.SelectedIndex, null); }
        void Extra(Button sender)
        {
            var m = new ContextMenuStrip { Font = Theme.Font(15) };
            foreach (var kind in new[] { ActionKind.WaitImage, ActionKind.WaitText, ActionKind.TapText, ActionKind.Compare, ActionKind.Resources, ActionKind.Back })
                m.Items.Add(Step.Title(kind), null, (s, e) => AddStep(kind));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Lưu thành…", null, (s, e) => Save(true));
            m.Closed += (s, e) => BeginInvoke((Action)m.Dispose);
            m.Show(sender, 0, sender.Height);
        }
        void Samples()
        {
            var m = new ContextMenuStrip { Font = Theme.Font(15) };
            foreach (var path in presenter.Samples)
            {
                try { m.Items.Add(Files.Read(path).Name, null, (s, e) => presenter.Load(path, true)); }
                catch (Exception ex) { Message(ex.Message, true); }
            }
            m.Closed += (s, e) => BeginInvoke((Action)m.Dispose);
            if (m.Items.Count == 0) Alert("Không có tệp trong thư mục Samples.");
            else m.Show(editor, Math.Max(0, editor.Width - 290), 47);
        }
        void ImportMacro()
        {
            using (var dialog = new OpenFileDialog { Title = "Nhập macro đã xuất từ BlueStacks", Filter = "Macro BlueStacks|*.json" })
                if (dialog.ShowDialog(this) == DialogResult.OK) presenter.ImportMacro(dialog.FileName);
        }
        void Open()
        {
            using (var f = new OpenFileDialog { Filter = "Kịch bản AutoDock|*.json", InitialDirectory = Files.Folder })
                if (f.ShowDialog(this) == DialogResult.OK) presenter.Load(f.FileName);
        }
        void Save(bool copy)
        {
            if (presenter.CurrentFile != null && !copy) { presenter.Save(presenter.CurrentFile); return; }
            try
            {
                Directory.CreateDirectory(Files.Folder);
                using (var f = new SaveFileDialog { Filter = "Kịch bản AutoDock|*.json", InitialDirectory = Files.Folder, FileName = presenter.Current.Name + ".json" })
                    if (f.ShowDialog(this) == DialogResult.OK) presenter.Save(f.FileName);
            }
            catch (Exception e) { Alert(e.Message); }
        }
        void ExportData()
        {
            using (var f = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "AutoDock-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv" })
                if (f.ShowDialog(this) == DialogResult.OK) presenter.Export(f.FileName);
        }
    }
}

