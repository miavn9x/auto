namespace AutoDock.DesktopUI;

/// <summary>Custom title bar: app name, ADB badge, device count and window buttons.</summary>
internal sealed class TitleBarControl : UserControl
{
    private readonly Label adbBadge = new();
    private readonly Label deviceCountLabel = new();
    private readonly Button saveListButton;
    private readonly ToolTip toolTip;

    public TitleBarControl(ToolTip toolTip, Action dragWindow, Action toggleMaximize)
    {
        this.toolTip = toolTip;
        BackColor = DarkPalette.TitleBarBg;

        var bar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 8,
            BackColor = DarkPalette.TitleBarBg,
            Padding = new Padding(10, 0, 6, 0),
            Margin = new Padding(0)
        };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var title = new Label
        {
            Text = "AutoDock 1.0.0.0",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = DarkPalette.TextPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Margin = new Padding(0)
        };
        title.MouseDown += (_, e) => dragWindow();
        title.MouseDoubleClick += (_, _) => toggleMaximize();
        bar.MouseDown += (_, _) => dragWindow();
        bar.MouseDoubleClick += (_, _) => toggleMaximize();

        adbBadge.Text = "ADB · Đang kết nối";
        adbBadge.AutoSize = true;
        adbBadge.ForeColor = DarkPalette.TextMuted;
        adbBadge.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
        adbBadge.Margin = new Padding(0, 9, 10, 0);
        adbBadge.MouseDown += (_, _) => dragWindow();

        deviceCountLabel.Text = "0 online · 0 chọn";
        deviceCountLabel.AutoSize = true;
        deviceCountLabel.ForeColor = DarkPalette.TextMuted;
        deviceCountLabel.Font = new Font("Segoe UI", 8f);
        deviceCountLabel.Margin = new Padding(0, 9, 10, 0);
        deviceCountLabel.MouseDown += (_, _) => dragWindow();

        var refreshBtn = TitleIconButton("↻", "Làm mới danh sách giả lập");
        refreshBtn.Click += (_, _) => RefreshRequested?.Invoke();

        var saveListBtn = new Button
        {
            Text = "Lưu",
            AutoSize = true,
            Height = 26,
            FlatStyle = FlatStyle.Flat,
            BackColor = DarkPalette.PillBg,
            ForeColor = DarkPalette.TextPrimary,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            Margin = new Padding(0, 3, 6, 3),
            Padding = new Padding(4, 0, 4, 0),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        saveListButton = saveListBtn;
        saveListBtn.FlatAppearance.BorderColor = DarkPalette.BorderColor;
        saveListBtn.FlatAppearance.BorderSize = 1;
        saveListBtn.FlatAppearance.MouseOverBackColor = DarkPalette.RowHoverBg;
        toolTip.SetToolTip(saveListBtn, "Lưu danh sách giả lập và thứ tự hiện tại");
        saveListBtn.Click += (_, _) => SaveRequested?.Invoke();

        var minBtn = TitleIconButton("—", "Thu nhỏ xuống khay (auto tiếp tục chạy)");
        minBtn.Click += (_, _) => MinimizeRequested?.Invoke();

        var maxBtn = TitleIconButton("□", "Phóng to / Khôi phục");
        maxBtn.Click += (_, _) => toggleMaximize();

        var closeBtn = TitleIconButton("✕", "Thoát AutoDock và dừng toàn bộ auto");
        closeBtn.Click += (_, _) => CloseRequested?.Invoke();
        closeBtn.MouseEnter += (_, _) => closeBtn.BackColor = DarkPalette.AccentRed;
        closeBtn.MouseLeave += (_, _) => closeBtn.BackColor = DarkPalette.TitleBarBg;

        bar.Controls.Add(title, 0, 0);
        bar.Controls.Add(adbBadge, 1, 0);
        bar.Controls.Add(deviceCountLabel, 2, 0);
        bar.Controls.Add(refreshBtn, 3, 0);
        bar.Controls.Add(saveListBtn, 4, 0);
        bar.Controls.Add(minBtn, 5, 0);
        bar.Controls.Add(maxBtn, 6, 0);
        bar.Controls.Add(closeBtn, 7, 0);
        Controls.Add(bar);
    }

    public event Action? RefreshRequested;
    public event Action? SaveRequested;
    public event Action? MinimizeRequested;
    public event Action? CloseRequested;

    public void SetAdbBadge(string text, Color color)
    {
        adbBadge.Text = text;
        adbBadge.ForeColor = color;
    }

    public void SetDeviceCount(string text) => deviceCountLabel.Text = text;

    public void SetSaveDirty(bool dirty)
    {
        saveListButton.Text = dirty ? "Lưu *" : "Lưu";
        saveListButton.BackColor = dirty ? DarkPalette.RowSelectedBg : DarkPalette.PillBg;
    }

    private Button TitleIconButton(string text, string tip)
    {
        var btn = new Button
        {
            Text = text,
            Width = 30,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = DarkPalette.TitleBarBg,
            ForeColor = DarkPalette.TextPrimary,
            Font = new Font("Segoe UI", 9f),
            Margin = new Padding(0),
            TabStop = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = DarkPalette.RowHoverBg;
        toolTip.SetToolTip(btn, tip);
        return btn;
    }
}
