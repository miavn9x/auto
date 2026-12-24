using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;
using AutoDock.DeviceResearch.Services;
using AutoDock.EmulatorControl.Services;
using AutoDock.V2.Services;

namespace AutoDock.App;

internal sealed class MainForm : Form
{
    private const string AdbPath = @"C:\Program Files\BlueStacks_nxt\HD-Adb.exe";
    // Palette matching the dark reference UI
    private static readonly Color WindowBg = Color.FromArgb(14, 19, 25);
    private static readonly Color TitleBarBg = Color.FromArgb(24, 31, 39);
    private static readonly Color PanelBg = Color.FromArgb(20, 26, 33);
    private static readonly Color RowHoverBg = Color.FromArgb(27, 36, 46);
    private static readonly Color RowSelectedBg = Color.FromArgb(34, 57, 78);
    private static readonly Color PillBg = Color.FromArgb(29, 38, 49);
    private static readonly Color BorderColor = Color.FromArgb(38, 50, 64);
    private static readonly Color CheckboxBorder = Color.FromArgb(115, 130, 145);
    private static readonly Color TextPrimary = Color.FromArgb(228, 235, 242);
    private static readonly Color TextMuted = Color.FromArgb(145, 160, 175);
    private static readonly Color AccentRed = Color.FromArgb(238, 57, 77);
    private static readonly Color OnlineBlue = Color.FromArgb(56, 159, 214);

    private readonly List<DeviceRow> rows = [];
    private readonly HashSet<string> startRequestedKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> unsupportedAutoLoggedKeys = new(StringComparer.Ordinal);
    private readonly List<string> globalLogs = [];
    private readonly List<(string Key, string Value)> miscSettings =
    [
        ("Kết nối", "ADB · BlueStacks"),
        ("Làm mới thiết bị", "5 giây"),
        ("Chạy nền", "Khi game và giả lập còn chạy"),
        ("Nguồn nhiệm vụ", "Chưa có connector game")
    ];

    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 5000 };
    private readonly DoubleBufferedPanel deviceListPanel = new();
    private readonly DoubleBufferedPanel leftListPanel = new();
    private readonly Panel miscPanel = new();
    private readonly RichTextBox activityLogBox = new();
    private readonly Label adbBadge = new();
    private readonly Label deviceCountLabel = new();
    private readonly Label activeDeviceBadge = new();
    private readonly ToolTip toolTip = new();
    private Button? saveListButton;
    private readonly BlueStacksInstanceService blueStacksInstances = new();
    private DeviceResearchService deviceResearchService = null!;
    private bool listDirty;

    private TabButtonControl? activitiesTab;
    private TabButtonControl? miscTab;
    private ActivityItem? selectedConfigActivity;
    private IMessageFilter? wheelFilter;
    private bool showingActivities = true;
    private string? activeDeviceKey;
    private int hoveredDeviceIndex = -1;
    private int hoveredDeviceDeleteIndex = -1;
    private int hoveredDeviceMenuIndex = -1;
    private int hoveredActivityIndex = -1;
    private int hoveredSettingsIndex = -1;
    private string? lastDeviceSummary;
    private string? lastAdbError;
    private bool scanning;

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    private const int WmNclButtonDown = 0xA1;
    private const int WmNcHitTest = 0x84;
    private const int WmMouseWheel = 0x020A;
    private const int HtCaption = 0x2;
    private const int HtLeft = 10;
    private const int HtRight = 11;
    private const int HtTop = 12;
    private const int HtTopLeft = 13;
    private const int HtTopRight = 14;
    private const int HtBottom = 15;
    private const int HtBottomLeft = 16;
    private const int HtBottomRight = 17;
    private const int ResizeBorder = 6;

    public MainForm()
    {
        Text = "AutoDock 1.0.0.0";
        Size = new Size(800, 560);
        MinimumSize = new Size(640, 480);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = WindowBg;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9f);
        DoubleBuffered = true;
        Padding = new Padding(3);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = WindowBg,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 340));

        root.Controls.Add(BuildTitleBar(), 0, 0);
        root.Controls.Add(BuildDeviceSection(), 0, 1);
        root.Controls.Add(BuildWorkArea(), 0, 2);
        Controls.Add(root);

        Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        LoadSavedEmulators();
        AddLog("AutoDock 1.0.0.0");
        AddLog("ADB tự cập nhật danh sách giả lập mỗi 5 giây. Chọn/bỏ chọn để theo dõi.");
        AddLog("Chưa có connector game; tác vụ và nhận thưởng chưa khả dụng.");

        Shown += async (_, _) =>
        {
            MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
            wheelFilter ??= new MouseWheelFilter(this);
            Application.AddMessageFilter(wheelFilter);
            await RefreshDevicesAsync();
            refreshTimer.Start();
        };
        refreshTimer.Tick += async (_, _) => await RefreshDevicesAsync();
        FormClosed += (_, _) =>
        {
            refreshTimer.Stop();
            if (wheelFilter is not null) Application.RemoveMessageFilter(wheelFilter);
        };
    }

    private Control BuildTitleBar()
    {
        var bar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 8,
            BackColor = TitleBarBg,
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
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Margin = new Padding(0)
        };
        title.MouseDown += DragWindow;
        title.MouseDoubleClick += (_, _) => ToggleMaximize();
        bar.MouseDown += DragWindow;
        bar.MouseDoubleClick += (_, _) => ToggleMaximize();

        adbBadge.Text = "ADB · Đang kết nối";
        adbBadge.AutoSize = true;
        adbBadge.ForeColor = TextMuted;
        adbBadge.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
        adbBadge.Margin = new Padding(0, 9, 10, 0);
        adbBadge.MouseDown += DragWindow;

        deviceCountLabel.Text = "0 online · 0 chọn";
        deviceCountLabel.AutoSize = true;
        deviceCountLabel.ForeColor = TextMuted;
        deviceCountLabel.Font = new Font("Segoe UI", 8f);
        deviceCountLabel.Margin = new Padding(0, 9, 10, 0);
        deviceCountLabel.MouseDown += DragWindow;

        var refreshBtn = TitleIconButton("↻", "Làm mới danh sách giả lập");
        refreshBtn.Click += async (_, _) =>
        {
            await RefreshDevicesAsync();
        };

        var saveListBtn = new Button
        {
            Text = "Lưu",
            AutoSize = true,
            Height = 26,
            FlatStyle = FlatStyle.Flat,
            BackColor = PillBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            Margin = new Padding(0, 3, 6, 3),
            Padding = new Padding(4, 0, 4, 0),
            Cursor = Cursors.Hand,
            TabStop = false
        };
        saveListButton = saveListBtn;
        saveListBtn.FlatAppearance.BorderColor = BorderColor;
        saveListBtn.FlatAppearance.BorderSize = 1;
        saveListBtn.FlatAppearance.MouseOverBackColor = RowHoverBg;
        toolTip.SetToolTip(saveListBtn, "Lưu danh sách giả lập và thứ tự hiện tại");
        saveListBtn.Click += (_, _) => SaveDeviceList();
        UpdateSaveButton();

        var minBtn = TitleIconButton("—", "Thu nhỏ");
        minBtn.Click += (_, _) => WindowState = FormWindowState.Minimized;

        var maxBtn = TitleIconButton("□", "Phóng to / Khôi phục");
        maxBtn.Click += (_, _) => ToggleMaximize();

        var closeBtn = TitleIconButton("✕", "Đóng");
        closeBtn.Click += (_, _) => Close();
        closeBtn.MouseEnter += (_, _) => closeBtn.BackColor = AccentRed;
        closeBtn.MouseLeave += (_, _) => closeBtn.BackColor = TitleBarBg;

        bar.Controls.Add(title, 0, 0);
        bar.Controls.Add(adbBadge, 1, 0);
        bar.Controls.Add(deviceCountLabel, 2, 0);
        bar.Controls.Add(refreshBtn, 3, 0);
        bar.Controls.Add(saveListBtn, 4, 0);
        bar.Controls.Add(minBtn, 5, 0);
        bar.Controls.Add(maxBtn, 6, 0);
        bar.Controls.Add(closeBtn, 7, 0);
        return bar;
    }

    private Control BuildDeviceSection()
    {
        var container = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PanelBg,
            Margin = new Padding(0, 0, 0, 6),
            Padding = new Padding(0)
        };

        deviceListPanel.Dock = DockStyle.Fill;
        deviceListPanel.BackColor = PanelBg;
        deviceListPanel.AutoScroll = true;
        deviceListPanel.Paint += PaintDeviceList;
        deviceListPanel.MouseMove += DeviceList_MouseMove;
        deviceListPanel.MouseLeave += (_, _) =>
        {
            if (hoveredDeviceIndex != -1 || hoveredDeviceDeleteIndex != -1 || hoveredDeviceMenuIndex != -1)
            {
                hoveredDeviceIndex = -1;
                hoveredDeviceDeleteIndex = -1;
                hoveredDeviceMenuIndex = -1;
                deviceListPanel.Cursor = Cursors.Default;
                deviceListPanel.Invalidate();
            }
        };
        deviceListPanel.MouseClick += DeviceList_MouseClick;
        deviceListPanel.Resize += (_, _) => deviceListPanel.Invalidate();

        container.Controls.Add(deviceListPanel);
        return container;
    }

    private Control BuildWorkArea()
    {
        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = WindowBg,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Left panel: ACTIVITIES / MISC tabs + list
        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = PanelBg,
            Margin = new Padding(0, 0, 4, 0),
            Padding = new Padding(6, 4, 6, 6)
        };
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var leftHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            BackColor = PanelBg,
            Margin = new Padding(0)
        };
        leftHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        leftHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var tabBar = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = PanelBg,
            Margin = new Padding(0)
        };
        activitiesTab = new TabButtonControl("ACTIVITIES", true);
        activitiesTab.Click += (_, _) => SwitchLeftTab(true);
        miscTab = new TabButtonControl("CẤU HÌNH", false);
        miscTab.Click += (_, _) => SwitchLeftTab(false);
        tabBar.Controls.Add(activitiesTab);
        tabBar.Controls.Add(miscTab);

        activeDeviceBadge.Text = "Chưa chọn giả lập";
        activeDeviceBadge.Dock = DockStyle.Fill;
        activeDeviceBadge.TextAlign = ContentAlignment.MiddleRight;
        activeDeviceBadge.ForeColor = TextMuted;
        activeDeviceBadge.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
        activeDeviceBadge.AutoEllipsis = true;
        activeDeviceBadge.Margin = new Padding(6, 0, 2, 0);

        leftHeader.Controls.Add(tabBar, 0, 0);
        leftHeader.Controls.Add(activeDeviceBadge, 1, 0);

        leftListPanel.Dock = DockStyle.Fill;
        leftListPanel.BackColor = PanelBg;
        leftListPanel.AutoScroll = true;
        leftListPanel.Paint += PaintLeftList;
        leftListPanel.MouseMove += LeftList_MouseMove;
        leftListPanel.MouseLeave += (_, _) =>
        {
            if (hoveredActivityIndex != -1 || hoveredSettingsIndex != -1)
            {
                hoveredActivityIndex = -1;
                hoveredSettingsIndex = -1;
                leftListPanel.Cursor = Cursors.Default;
                leftListPanel.Invalidate();
            }
        };
        leftListPanel.MouseClick += LeftList_MouseClick;
        leftListPanel.Resize += (_, _) => leftListPanel.Invalidate();

        miscPanel.Dock = DockStyle.Fill;
        miscPanel.BackColor = PanelBg;
        miscPanel.AutoScroll = true;
        miscPanel.Visible = false;
        miscPanel.MouseEnter += (_, _) =>
        {
            if (Form.ActiveForm == this) miscPanel.Focus();
        };

        var leftContentHost = new Panel { Dock = DockStyle.Fill, BackColor = PanelBg, Margin = new Padding(0) };
        leftContentHost.Controls.Add(leftListPanel);
        leftContentHost.Controls.Add(miscPanel);

        left.Controls.Add(leftHeader, 0, 0);
        left.Controls.Add(leftContentHost, 0, 1);

        // Right panel: ACTIVITY LOG
        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = PanelBg,
            Margin = new Padding(4, 0, 0, 0),
            Padding = new Padding(6, 4, 6, 6)
        };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var logHeader = new TabButtonControl("ACTIVITY LOG", true) { Cursor = Cursors.Default };
        right.Controls.Add(logHeader, 0, 0);

        activityLogBox.Dock = DockStyle.Fill;
        activityLogBox.BackColor = PanelBg;
        activityLogBox.ForeColor = TextPrimary;
        activityLogBox.BorderStyle = BorderStyle.None;
        activityLogBox.ReadOnly = true;
        activityLogBox.WordWrap = true;
        activityLogBox.DetectUrls = false;
        activityLogBox.ScrollBars = RichTextBoxScrollBars.Vertical;
        activityLogBox.Font = new Font("Segoe UI", 9f);
        activityLogBox.Margin = new Padding(0, 4, 0, 0);
        right.Controls.Add(activityLogBox, 0, 1);

        split.Controls.Add(left, 0, 0);
        split.Controls.Add(right, 1, 0);
        return split;
    }

    private void SwitchLeftTab(bool showActivities)
    {
        showingActivities = showActivities;
        if (activitiesTab is not null) activitiesTab.IsActive = showActivities;
        if (miscTab is not null) miscTab.IsActive = !showActivities;
        hoveredActivityIndex = -1;
        hoveredSettingsIndex = -1;
        leftListPanel.Cursor = Cursors.Default;
        leftListPanel.AutoScrollPosition = Point.Empty;
        leftListPanel.Visible = showActivities;
        miscPanel.Visible = !showActivities;
        if (showActivities)
        {
            leftListPanel.Invalidate();
        }
        else
        {
            RebuildMiscPanel();
        }
    }

    private void PaintDeviceList(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        const int rowHeight = 28;
        var width = deviceListPanel.ClientSize.Width;
        var neededSize = new Size(0, rows.Count * rowHeight);
        if (deviceListPanel.AutoScrollMinSize != neededSize) deviceListPanel.AutoScrollMinSize = neededSize;
        var scrollY = -deviceListPanel.AutoScrollPosition.Y;

        if (rows.Count == 0)
        {
            TextRenderer.DrawText(
                g,
                "Chưa phát hiện giả lập BlueStacks nào qua ADB.",
                Font,
                new Rectangle(0, 0, width, deviceListPanel.ClientSize.Height),
                TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var y = i * rowHeight - scrollY;
            if (y + rowHeight < 0 || y > deviceListPanel.ClientSize.Height) continue;

            var row = rows[i];
            var isSelected = row.Key == activeDeviceKey;
            var isHovered = i == hoveredDeviceIndex;
            var rowRect = new Rectangle(0, y, width, rowHeight);

            if (isSelected || isHovered)
            {
                using var bgBrush = new SolidBrush(isSelected ? RowSelectedBg : RowHoverBg);
                g.FillRectangle(bgBrush, rowRect);
            }

            // Checkbox
            DrawCheckbox(g, new Rectangle(10, y + 7, 14, 14), row.Selected);

            // Emulator mini icon
            DrawEmulatorIcon(g, 34, y + 7);

            // Instance name
            var nameRect = new Rectangle(56, y, 165, rowHeight);
            TextRenderer.DrawText(g, row.Name, Font, nameRect, TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            // State (ONLINE / OFFLINE)
            var stateColor = row.State == "ONLINE" ? OnlineBlue : TextMuted;
            var stateText = row.State == "ONLINE" ? "Online" : row.State;
            var stateRect = new Rectangle(224, y, 72, rowHeight);
            TextRenderer.DrawText(g, stateText, Font, stateRect, stateColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            // Serials / Aliases
            var serialWidth = Math.Max(80, width - 515);
            var serialRect = new Rectangle(300, y, serialWidth, rowHeight);
            TextRenderer.DrawText(g, row.Serials, Font, serialRect, TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            // Game status
            var gameRect = new Rectangle(Math.Max(380, width - 210), y, 140, rowHeight);
            TextRenderer.DrawText(g, row.Game, Font, gameRect, TextMuted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            // Delete icon + 3-dot menu icon
            var deleteRect = GetDeviceDeleteRect(width, y, rowHeight);
            var menuRect = GetDeviceMenuRect(width, y, rowHeight);
            DrawDeleteIcon(g, deleteRect, i == hoveredDeviceDeleteIndex ? AccentRed : TextMuted);
            DrawThreeDotsIcon(g, menuRect, i == hoveredDeviceMenuIndex ? OnlineBlue : TextMuted);
        }
    }

    private void DeviceList_MouseMove(object? sender, MouseEventArgs e)
    {
        const int rowHeight = 28;
        var scrollY = -deviceListPanel.AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / rowHeight;
        if (index < 0 || index >= rows.Count) index = -1;

        var deleteIndex = -1;
        var menuIndex = -1;
        if (index >= 0)
        {
            var y = index * rowHeight - scrollY;
            var width = deviceListPanel.ClientSize.Width;
            if (GetDeviceDeleteRect(width, y, rowHeight).Contains(e.Location)) deleteIndex = index;
            else if (GetDeviceMenuRect(width, y, rowHeight).Contains(e.Location)) menuIndex = index;
        }

        deviceListPanel.Cursor = (deleteIndex >= 0 || menuIndex >= 0) ? Cursors.Hand : Cursors.Default;
        if (index != hoveredDeviceIndex || deleteIndex != hoveredDeviceDeleteIndex || menuIndex != hoveredDeviceMenuIndex)
        {
            hoveredDeviceIndex = index;
            hoveredDeviceDeleteIndex = deleteIndex;
            hoveredDeviceMenuIndex = menuIndex;
            deviceListPanel.Invalidate();
        }
    }

    private static List<ActivityItem> CreateDefaultActivities() =>
    [
        new("Đọc nhiệm vụ ngày", "N/A", "Chưa có connector game"),
        new("Theo dõi tiến độ nền", "N/A", "Chưa có nguồn đọc"),
        new("Tự làm mục tiêu", "N/A", "Chưa có executor"),
        new("Nhận thưởng", "N/A", "Chưa xác minh")
    ];

    private DeviceRow? GetActiveDevice() =>
        activeDeviceKey is null ? null : rows.FirstOrDefault(r => r.Key == activeDeviceKey);

    private IReadOnlyList<ActivityItem> ActiveActivities =>
        GetActiveDevice()?.Activities ?? [];

    private void UpdateActiveDeviceBadge()
    {
        var active = GetActiveDevice();
        if (active is null)
        {
            activeDeviceBadge.Text = "Chưa chọn giả lập";
            activeDeviceBadge.ForeColor = TextMuted;
            return;
        }

        activeDeviceBadge.Text = active.Name;
        activeDeviceBadge.ForeColor = OnlineBlue;
    }

    private void SelectActiveDevice(string? key)
    {
        if (activeDeviceKey == key) return;
        activeDeviceKey = key;
        selectedConfigActivity = null;
        hoveredActivityIndex = -1;
        hoveredSettingsIndex = -1;
        UpdateActiveDeviceBadge();
        leftListPanel.Invalidate();
        if (!showingActivities) RebuildMiscPanel();
        RenderActiveLogs();
    }

    private async void DeviceList_MouseClick(object? sender, MouseEventArgs e)
    {
        const int rowHeight = 28;
        var scrollY = -deviceListPanel.AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / rowHeight;
        if (index < 0 || index >= rows.Count) return;

        var row = rows[index];
        SelectActiveDevice(row.Key);
        var y = index * rowHeight - scrollY;
        var width = deviceListPanel.ClientSize.Width;

        if (GetDeviceDeleteRect(width, y, rowHeight).Contains(e.Location))
        {
            RemoveDeviceRow(row);
            return;
        }

        if (GetDeviceMenuRect(width, y, rowHeight).Contains(e.Location) || e.Button == MouseButtons.Right)
        {
            OpenDeviceMenu(row, deviceListPanel.PointToScreen(e.Location));
            deviceListPanel.Invalidate();
            return;
        }

        if (e.X <= 32)
        {
            row.Selected = !row.Selected;
            MarkListDirty();
            UpdateCount();
            await HandleAutoRequestChangedAsync(row);
        }
        deviceListPanel.Invalidate();
    }

    private static Rectangle GetDeviceDeleteRect(int width, int y, int rowHeight) =>
        new(width - 56, y + 3, 24, rowHeight - 6);

    private static Rectangle GetDeviceMenuRect(int width, int y, int rowHeight) =>
        new(width - 30, y + 3, 24, rowHeight - 6);

    private static void DrawDeleteIcon(Graphics g, Rectangle rect, Color color)
    {
        var cx = rect.Left + rect.Width / 2f;
        var cy = rect.Top + rect.Height / 2f;
        const float r = 4.2f;
        using var pen = new Pen(color, 1.5f);
        g.DrawLine(pen, cx - r, cy - r, cx + r, cy + r);
        g.DrawLine(pen, cx + r, cy - r, cx - r, cy + r);
    }

    private static void DrawThreeDotsIcon(Graphics g, Rectangle rect, Color color)
    {
        var cx = rect.Left + rect.Width / 2f;
        var cy = rect.Top + rect.Height / 2f;
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, cx - 1.5f, cy - 5.5f, 3f, 3f);
        g.FillEllipse(brush, cx - 1.5f, cy - 1.5f, 3f, 3f);
        g.FillEllipse(brush, cx - 1.5f, cy + 2.5f, 3f, 3f);
    }

    private void RemoveDeviceRow(DeviceRow row)
    {
        deviceResearchService.Remove(row.Key);
        startRequestedKeys.Remove(row.Key);
        unsupportedAutoLoggedKeys.Remove(row.Key);
        rows.Remove(row);
        MarkListDirty();
        if (activeDeviceKey == row.Key) SelectActiveDevice(null);
        hoveredDeviceIndex = -1;
        hoveredDeviceDeleteIndex = -1;
        hoveredDeviceMenuIndex = -1;
        deviceListPanel.Cursor = Cursors.Default;
        deviceListPanel.Invalidate();
        UpdateCount();
        AddLog($"Đã xóa khỏi danh sách: {row.Name}");
    }

    private void SaveDeviceList()
    {
        try
        {
            foreach (var row in rows)
            {
                row.Profile.EnabledActivities = row.Activities.Where(activity => activity.Enabled)
                    .Select(activity => activity.Title).ToArray();
            }
            deviceResearchService.Save();
            listDirty = false;
            UpdateSaveButton();
            AddLog($"Đã lưu {rows.Count} giả lập theo thứ tự hiện tại.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AddLog("Không lưu được danh sách giả lập: " + ex.Message);
            MessageBox.Show(this, "Không lưu được danh sách giả lập. File trước đó vẫn được giữ.\n\n" + ex.Message,
                "AutoDock", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadSavedEmulators()
    {
        deviceResearchService = new DeviceResearchService(new DeviceResearchStore());
        try
        {
            deviceResearchService.Load();
            foreach (var profile in deviceResearchService.Devices)
            {
                profile.BlueStacksInstanceName ??= blueStacksInstances.ResolveInstanceName(profile.Serials);
                var acts = CreateDefaultActivities();
                var enabledSet = profile.EnabledActivities?.ToHashSet(StringComparer.Ordinal) ?? [];
                foreach (var act in acts)
                {
                    if (enabledSet.Contains(act.Title)) act.Enabled = true;
                }
                rows.Add(new DeviceRow(profile, acts));
            }
            UpdateCount();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AddLog("Không đọc được danh sách giả lập đã lưu: " + ex.Message);
        }
    }

    private void MarkListDirty()
    {
        listDirty = true;
        UpdateSaveButton();
    }

    private void UpdateSaveButton()
    {
        if (saveListButton is null) return;
        saveListButton.Text = listDirty ? "Lưu *" : "Lưu";
        saveListButton.BackColor = listDirty ? RowSelectedBg : PillBg;
    }

    private async Task HandleAutoRequestChangedAsync(DeviceRow row)
    {
        if (!row.Selected)
        {
            startRequestedKeys.Remove(row.Key);
            unsupportedAutoLoggedKeys.Remove(row.Key);
            AddLog($"Đã bỏ yêu cầu auto cho {row.Name}; giả lập vẫn tiếp tục chạy nếu đang mở.", row);
            return;
        }

        AddLog($"Đã nhận yêu cầu auto cho {row.Name}.", row);
        if (row.State == "ONLINE")
        {
            ReportAutoUnsupported(row);
            return;
        }
        if (row.State == "OFFLINE")
        {
            await EnsureRequestedEmulatorStartedAsync(row);
            return;
        }
        AddLog($"ADB chưa xác nhận trạng thái {row.State}; chưa gửi lệnh mở để tránh gọi nhầm instance.", row);
    }

    private void OpenDeviceMenu(DeviceRow row, Point screenLocation)
    {
        var menu = new ContextMenuStrip
        {
            BackColor = TitleBarBg,
            ForeColor = TextPrimary,
            ShowImageMargin = false,
            Renderer = new DarkMenuRenderer()
        };
        menu.Items.Add("Bật giả lập", null, async (_, _) => await StartEmulatorAsync(row));
        menu.Items.Add(row.Selected ? "Bỏ chọn giả lập" : "Chọn giả lập", null, (_, _) =>
        {
            row.Selected = !row.Selected;
            MarkListDirty();
            if (row.Selected) SelectActiveDevice(row.Key);
            deviceListPanel.Invalidate();
            UpdateCount();
            _ = HandleAutoRequestChangedAsync(row);
        });
        menu.Items.Add("Đưa lên một bậc", null, (_, _) => MoveDevice(row, -1));
        menu.Items.Add("Đưa xuống một bậc", null, (_, _) => MoveDevice(row, 1));
        var restart = new ToolStripMenuItem("Khởi động lại giả lập");
        restart.Click += async (_, _) => await RestartEmulatorAsync(row);
        menu.Items.Add(restart);
        var stop = new ToolStripMenuItem("Tắt giả lập");
        stop.Click += async (_, _) => await StopEmulatorAsync(row);
        menu.Items.Add(stop);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Xóa khỏi danh sách", null, (_, _) => RemoveDeviceRow(row));
        menu.Show(screenLocation);
    }

    private async Task StartEmulatorAsync(DeviceRow row)
    {
        row.Profile.BlueStacksInstanceName ??= blueStacksInstances.ResolveInstanceName(row.Profile.Serials);
        var result = blueStacksInstances.Start(row.Profile.BlueStacksInstanceName);
        AddLog(result.Message, row);
        if (result.Succeeded && row.Selected) startRequestedKeys.Add(row.Key);
        if (result.Succeeded) await RefreshDevicesAsync();
    }

    private async Task StopEmulatorAsync(DeviceRow row)
    {
        if (row.Selected)
        {
            row.Selected = false;
            MarkListDirty();
            UpdateCount();
            startRequestedKeys.Remove(row.Key);
        }
        row.Profile.BlueStacksInstanceName ??= blueStacksInstances.ResolveInstanceName(row.Profile.Serials);
        deviceListPanel.Invalidate();
        var result = await blueStacksInstances.StopAsync(row.Profile.BlueStacksInstanceName, row.Profile.Serials);
        AddLog(result.Message, row);
        if (result.Succeeded) await RefreshDevicesAsync();
    }

    private async Task RestartEmulatorAsync(DeviceRow row)
    {
        row.Profile.BlueStacksInstanceName ??= blueStacksInstances.ResolveInstanceName(row.Profile.Serials);
        if (row.Selected) startRequestedKeys.Add(row.Key);
        var result = await blueStacksInstances.RestartAsync(row.Profile.BlueStacksInstanceName, row.Profile.Serials);
        AddLog(result.Message, row);
        if (!result.Succeeded) startRequestedKeys.Remove(row.Key);
        if (result.Succeeded) await RefreshDevicesAsync();
    }

    private void MoveDevice(DeviceRow row, int direction)
    {
        var previousRows = rows.ToDictionary(item => item.Key, StringComparer.Ordinal);
        deviceResearchService.Move(row.Key, direction);
        rows.Clear();
        foreach (var profile in deviceResearchService.Devices)
        {
            if (previousRows.TryGetValue(profile.Key, out var existing)) rows.Add(existing);
        }
        MarkListDirty();
        deviceListPanel.Invalidate();
    }

    private void PaintLeftList(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        const int rowHeight = 28;
        var width = leftListPanel.ClientSize.Width;
        var scrollY = -leftListPanel.AutoScrollPosition.Y;

        if (showingActivities)
        {
            var currentActivities = ActiveActivities;
            if (currentActivities.Count == 0)
            {
                if (leftListPanel.AutoScrollMinSize != Size.Empty) leftListPanel.AutoScrollMinSize = Size.Empty;
                TextRenderer.DrawText(
                    g,
                    "Chọn một giả lập ở danh sách phía trên để xem chức năng.",
                    Font,
                    new Rectangle(0, 0, width, leftListPanel.ClientSize.Height),
                    TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            var neededSize = new Size(0, currentActivities.Count * rowHeight);
            if (leftListPanel.AutoScrollMinSize != neededSize) leftListPanel.AutoScrollMinSize = neededSize;
            scrollY = -leftListPanel.AutoScrollPosition.Y;
            for (var i = 0; i < currentActivities.Count; i++)
            {
                var y = i * rowHeight - scrollY;
                if (y + rowHeight < 0 || y > leftListPanel.ClientSize.Height) continue;

                var item = currentActivities[i];
                if (i == hoveredActivityIndex)
                {
                    using var hoverBrush = new SolidBrush(RowHoverBg);
                    g.FillRectangle(hoverBrush, 0, y, width, rowHeight);
                }

                DrawCheckbox(g, new Rectangle(6, y + 7, 14, 14), item.Enabled);

                const int settingsWidth = 38;
                var textWidth = Math.Max(80, width - settingsWidth - 36);
                TextRenderer.DrawText(
                    g,
                    item.Title,
                    Font,
                    new Rectangle(28, y, textWidth, rowHeight),
                    item.Enabled ? TextPrimary : Color.FromArgb(190, 200, 212),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                var badgeRect = GetActivitySettingsRect(width, y, rowHeight, settingsWidth);
                var isSettingsHovered = i == hoveredSettingsIndex;
                using var pillBrush = new SolidBrush(isSettingsHovered ? RowSelectedBg : PillBg);
                using var pillPen = new Pen(isSettingsHovered ? OnlineBlue : BorderColor, 1);
                g.FillRectangle(pillBrush, badgeRect);
                g.DrawRectangle(pillPen, badgeRect);
                DrawSettingsGearIcon(g, badgeRect, isSettingsHovered ? TextPrimary : TextMuted);
            }
            return;
        }

        leftListPanel.AutoScrollMinSize = new Size(0, miscSettings.Count * rowHeight);
        for (var i = 0; i < miscSettings.Count; i++)
        {
            var y = i * rowHeight - scrollY;
            if (y + rowHeight < 0 || y > leftListPanel.ClientSize.Height) continue;

            var (key, value) = miscSettings[i];
            TextRenderer.DrawText(
                g,
                key,
                Font,
                new Rectangle(6, y, 130, rowHeight),
                TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(
                g,
                value,
                Font,
                new Rectangle(140, y, Math.Max(80, width - 146), rowHeight),
                TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    private void LeftList_MouseMove(object? sender, MouseEventArgs e)
    {
        if (!showingActivities) return;
        var currentActivities = ActiveActivities;
        const int rowHeight = 28;
        var scrollY = -leftListPanel.AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / rowHeight;
        if (index < 0 || index >= currentActivities.Count) index = -1;

        var settingsIndex = -1;
        if (index >= 0)
        {
            var y = index * rowHeight - scrollY;
            var badgeRect = GetActivitySettingsRect(leftListPanel.ClientSize.Width, y, rowHeight, 38);
            if (badgeRect.Contains(e.Location)) settingsIndex = index;
        }

        leftListPanel.Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
        if (index != hoveredActivityIndex || settingsIndex != hoveredSettingsIndex)
        {
            hoveredActivityIndex = index;
            hoveredSettingsIndex = settingsIndex;
            leftListPanel.Invalidate();
        }
    }

    private void LeftList_MouseClick(object? sender, MouseEventArgs e)
    {
        if (!showingActivities) return;
        var currentActivities = ActiveActivities;
        const int rowHeight = 28;
        var scrollY = -leftListPanel.AutoScrollPosition.Y;
        var index = (e.Y + scrollY) / rowHeight;
        if (index < 0 || index >= currentActivities.Count) return;

        var item = currentActivities[index];
        var y = index * rowHeight - scrollY;
        var checkboxRect = new Rectangle(2, y + 2, 22, rowHeight - 4);
        if (checkboxRect.Contains(e.Location))
        {
            item.Enabled = !item.Enabled;
            MarkListDirty();
            leftListPanel.Invalidate();
            AddLog($"{(item.Enabled ? "Đã bật" : "Đã tắt")} chức năng: {item.Title}", GetActiveDevice());
            return;
        }

        OpenActivitySettings(item);
    }

    private static Rectangle GetActivitySettingsRect(int width, int y, int rowHeight, int badgeWidth) =>
        new(width - badgeWidth - 6, y + 3, badgeWidth, rowHeight - 6);

    private static void DrawSettingsGearIcon(Graphics g, Rectangle bounds, Color color)
    {
        var cx = bounds.Left + bounds.Width / 2f;
        var cy = bounds.Top + bounds.Height / 2f;
        const float outerR = 6.2f;
        const float innerR = 4.4f;
        const float holeR = 2.1f;

        using var pen = new Pen(color, 1.5f);
        for (var i = 0; i < 8; i++)
        {
            var angle = i * (MathF.PI / 4f);
            var cos = MathF.Cos(angle);
            var sin = MathF.Sin(angle);
            g.DrawLine(pen, cx + cos * innerR, cy + sin * innerR, cx + cos * outerR, cy + sin * outerR);
        }

        g.DrawEllipse(pen, cx - innerR, cy - innerR, innerR * 2f, innerR * 2f);
        using var holeBrush = new SolidBrush(PillBg);
        g.FillEllipse(holeBrush, cx - holeR, cy - holeR, holeR * 2f, holeR * 2f);
        g.DrawEllipse(pen, cx - holeR, cy - holeR, holeR * 2f, holeR * 2f);
    }

    private void OpenActivitySettings(ActivityItem item)
    {
        selectedConfigActivity = item;
        SwitchLeftTab(false);
    }

    private void RebuildMiscPanel()
    {
        miscPanel.SuspendLayout();
        miscPanel.Controls.Clear();

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            BackColor = PanelBg,
            Padding = new Padding(4, 6, 6, 6)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var row = 0;
        if (selectedConfigActivity is not null)
        {
            var activity = selectedConfigActivity;
            var headerBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 2,
                BackColor = PanelBg,
                Margin = new Padding(0, 0, 0, 8)
            };
            headerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            headerBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            headerBar.Controls.Add(new Label
            {
                Text = activity.Title.ToUpperInvariant(),
                AutoSize = true,
                ForeColor = OnlineBlue,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Margin = new Padding(0, 4, 0, 0)
            }, 0, 0);

            var backBtn = DialogButton("← QUAY LẠI", false);
            backBtn.MinimumSize = new Size(92, 24);
            backBtn.Click += (_, _) => SwitchLeftTab(true);
            headerBar.Controls.Add(backBtn, 1, 0);

            layout.Controls.Add(headerBar, 0, row);
            layout.SetColumnSpan(headerBar, 2);
            row++;

            AddSettingRow(
                layout,
                row++,
                "Kích hoạt",
                activity.Enabled ? "Đã bật (đã tích checkbox)" : "Chưa bật (tích checkbox ở ACTIVITIES để bật)",
                activity.Enabled ? OnlineBlue : TextMuted);
            AddSettingRow(layout, row++, "Giả lập", GetActiveDevice()?.Name ?? "Chưa chọn", TextPrimary);
            AddSettingRow(layout, row++, "Trạng thái", activity.Note, TextMuted);

            var divider = new Panel
            {
                Height = 1,
                Dock = DockStyle.Top,
                BackColor = BorderColor,
                Margin = new Padding(0, 4, 0, 8)
            };
            layout.Controls.Add(divider, 0, row);
            layout.SetColumnSpan(divider, 2);
            row++;
        }

        AddSettingRow(layout, row++, "Kết nối", miscSettings[0].Value, TextPrimary);

        layout.Controls.Add(new Label
        {
            Text = "Làm mới ADB (giây)",
            AutoSize = true,
            ForeColor = TextMuted,
            Margin = new Padding(0, 6, 0, 6)
        }, 0, row);
        var intervalInput = new NumericUpDown
        {
            Minimum = 2,
            Maximum = 60,
            Value = Math.Clamp(refreshTimer.Interval / 1000, 2, 60),
            Width = 72,
            BackColor = PillBg,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 3, 0, 6)
        };
        intervalInput.ValueChanged += (_, _) =>
        {
            var sec = (int)intervalInput.Value;
            refreshTimer.Interval = sec * 1000;
            miscSettings[1] = ("Làm mới thiết bị", $"{sec} giây");
        };
        layout.Controls.Add(intervalInput, 1, row++);

        AddSettingRow(layout, row++, "Chạy nền", miscSettings[2].Value, TextPrimary);
        AddSettingRow(layout, row++, "Nguồn nhiệm vụ", miscSettings[3].Value, TextMuted);

        miscPanel.Controls.Add(layout);
        miscPanel.ResumeLayout();
    }

    private static void AddSettingRow(TableLayoutPanel body, int rowIndex, string label, string value, Color valueColor)
    {
        body.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            ForeColor = TextMuted,
            Margin = new Padding(0, 4, 0, 6)
        }, 0, rowIndex);
        body.Controls.Add(new Label
        {
            Text = value,
            AutoSize = true,
            ForeColor = valueColor,
            Margin = new Padding(0, 4, 0, 6)
        }, 1, rowIndex);
    }

    private static Button DialogButton(string text, bool primary)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(84, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? RowSelectedBg : PillBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 8.5f, primary ? FontStyle.Bold : FontStyle.Regular),
            Margin = new Padding(6, 0, 0, 0),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderColor = primary ? OnlineBlue : BorderColor;
        btn.FlatAppearance.BorderSize = 1;
        return btn;
    }

    private static void DrawCheckbox(Graphics g, Rectangle rect, bool isChecked)
    {
        using var pen = new Pen(isChecked ? OnlineBlue : CheckboxBorder, 1.3f);
        g.DrawRectangle(pen, rect);
        if (!isChecked) return;

        using var checkPen = new Pen(OnlineBlue, 1.8f);
        g.DrawLines(checkPen,
        [
            new Point(rect.Left + 3, rect.Top + 7),
            new Point(rect.Left + 6, rect.Top + 10),
            new Point(rect.Left + 11, rect.Top + 4)
        ]);
    }

    private static void DrawEmulatorIcon(Graphics g, int x, int y)
    {
        // Minimal stacked layers icon inspired by BlueStacks
        using var green = new SolidBrush(Color.FromArgb(62, 185, 95));
        using var blue = new SolidBrush(Color.FromArgb(50, 145, 220));
        using var orange = new SolidBrush(Color.FromArgb(230, 140, 45));
        g.FillRectangle(blue, x, y + 8, 13, 4);
        g.FillRectangle(orange, x, y + 4, 13, 4);
        g.FillRectangle(green, x, y, 13, 4);
    }

    private Button TitleIconButton(string text, string tip)
    {
        var btn = new Button
        {
            Text = text,
            Width = 30,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = TitleBarBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9f),
            Margin = new Padding(0),
            TabStop = false
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = RowHoverBg;
        toolTip.SetToolTip(btn, tip);
        return btn;
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, WmNclButtonDown, HtCaption, 0);
    }

    private void ToggleMaximize()
    {
        MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
        WindowState = WindowState == FormWindowState.Maximized
            ? FormWindowState.Normal
            : FormWindowState.Maximized;
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != WmNcHitTest || WindowState != FormWindowState.Normal) return;

        var raw = m.LParam.ToInt64();
        var screenPoint = new Point(unchecked((short)(raw & 0xFFFF)), unchecked((short)((raw >> 16) & 0xFFFF)));
        var p = PointToClient(screenPoint);

        var left = p.X <= ResizeBorder;
        var right = p.X >= ClientSize.Width - ResizeBorder;
        var top = p.Y <= ResizeBorder;
        var bottom = p.Y >= ClientSize.Height - ResizeBorder;

        if (top && left) m.Result = (IntPtr)HtTopLeft;
        else if (top && right) m.Result = (IntPtr)HtTopRight;
        else if (bottom && left) m.Result = (IntPtr)HtBottomLeft;
        else if (bottom && right) m.Result = (IntPtr)HtBottomRight;
        else if (left) m.Result = (IntPtr)HtLeft;
        else if (right) m.Result = (IntPtr)HtRight;
        else if (top) m.Result = (IntPtr)HtTop;
        else if (bottom) m.Result = (IntPtr)HtBottom;
    }

    private void AddLog(string message, DeviceRow? target = null)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        if (target is null)
        {
            globalLogs.Add(line);
        }
        else
        {
            target.Logs.Add(line);
            if (target.Key != activeDeviceKey) return;
        }

        if (activityLogBox.TextLength > 0) activityLogBox.AppendText(Environment.NewLine);
        activityLogBox.AppendText(line);
        activityLogBox.SelectionStart = activityLogBox.TextLength;
        activityLogBox.ScrollToCaret();
    }

    private void RenderActiveLogs()
    {
        var active = GetActiveDevice();
        var lines = active is null
            ? globalLogs
            : globalLogs.Concat(active.Logs);
        activityLogBox.Text = string.Join(Environment.NewLine, lines);
        activityLogBox.SelectionStart = activityLogBox.TextLength;
        activityLogBox.ScrollToCaret();
    }

    private void UpdateCount() =>
        deviceCountLabel.Text = $"{rows.Count(row => row.State == "ONLINE")} online · {rows.Count(row => row.Selected)} auto";

    private async Task EnsureRequestedEmulatorStartedAsync(DeviceRow row)
    {
        if (!row.Selected || row.State != "OFFLINE" || !startRequestedKeys.Add(row.Key)) return;

        row.Profile.BlueStacksInstanceName ??= blueStacksInstances.ResolveInstanceName(row.Profile.Serials);
        var result = blueStacksInstances.Start(row.Profile.BlueStacksInstanceName);
        AddLog(result.Message, row);
        await Task.CompletedTask;
    }

    private void ReportAutoUnsupported(DeviceRow row)
    {
        if (!unsupportedAutoLoggedKeys.Add(row.Key)) return;
        AddLog("Giả lập đã kết nối; auto nhiệm vụ đang Unsupported vì chưa có connector game đã xác minh.", row);
    }

    private void SyncDeviceRows()
    {
        var previousRows = rows.ToArray();
        rows.Clear();
        foreach (var profile in deviceResearchService.Devices)
        {
            var row = previousRows.FirstOrDefault(candidate => ReferenceEquals(candidate.Profile, profile));
            if (row is null)
            {
                var activities = CreateDefaultActivities();
                var enabledActivities = profile.EnabledActivities.ToHashSet(StringComparer.Ordinal);
                foreach (var activity in activities) activity.Enabled = enabledActivities.Contains(activity.Title);
                row = new DeviceRow(profile, activities);
                if (profile.IsPresent)
                    row.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {row.Name} · {row.State} ({row.Game})");
            }
            rows.Add(row);
        }
    }

    private async Task RefreshDevicesAsync()
    {
        if (scanning) return;
        scanning = true;
        adbBadge.Text = "ADB · Đang quét";
        adbBadge.ForeColor = TextMuted;

        try
        {
            var found = (await new AdbDeviceService(AdbPath).DiscoverAsync()).ToArray();
            var observations = found.Select(device =>
            {
                var serials = device.Aliases.Split(" · ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                return new DeviceResearchObservation(
                    device.Key,
                    device.IdentityKind,
                    device.Key,
                    "BlueStacks · " + device.Serial,
                    serials,
                    device.State == "device" ? "ONLINE" : device.State.ToUpperInvariant(),
                    device.GameInstalled ? device.GameVersion ?? "Đã cài" : "Chưa cài",
                    blueStacksInstances.ResolveInstanceName(serials));
            }).ToArray();
            deviceResearchService.ApplySuccessfulDiscovery(observations);
            SyncDeviceRows();

            foreach (var row in rows.Where(item => item.Selected).ToArray())
            {
                if (row.State == "ONLINE")
                {
                    startRequestedKeys.Remove(row.Key);
                    ReportAutoUnsupported(row);
                }
                else if (row.State == "OFFLINE")
                {
                    await EnsureRequestedEmulatorStartedAsync(row);
                }
            }

            var previousActive = activeDeviceKey;
            if (activeDeviceKey is not null && rows.All(r => r.Key != activeDeviceKey))
            {
                activeDeviceKey = null;
                selectedConfigActivity = null;
            }

            if (previousActive != activeDeviceKey)
            {
                UpdateActiveDeviceBadge();
                leftListPanel.Invalidate();
                if (!showingActivities) RebuildMiscPanel();
                RenderActiveLogs();
            }

            deviceListPanel.Invalidate();
            UpdateCount();

            adbBadge.Text = $"ADB · {DateTime.Now:HH:mm:ss}";
            adbBadge.ForeColor = OnlineBlue;
            lastAdbError = null;

            var summary = $"{rows.Count(row => row.State == "ONLINE")} instance online.";
            if (summary != lastDeviceSummary)
            {
                AddLog("ADB: " + summary);
                lastDeviceSummary = summary;
            }
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or JsonException)
        {
            adbBadge.Text = "ADB chưa sẵn sàng";
            adbBadge.ForeColor = AccentRed;
            var error = ex.Message;
            if (error != lastAdbError)
            {
                AddLog("ADB chưa sẵn sàng: " + error);
                lastAdbError = error;
            }
        }
        finally
        {
            scanning = false;
        }
    }

    private sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.Selectable, true);
            Scroll += (_, _) => Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            if (FindForm() == Form.ActiveForm) Focus();
        }

        internal bool ScrollByDelta(int delta)
        {
            if (AutoScrollMinSize.Height <= ClientSize.Height || delta == 0) return false;
            var currentY = -AutoScrollPosition.Y;
            var nextY = ComputeNextScrollY(currentY, AutoScrollMinSize.Height, ClientSize.Height, delta);
            if (nextY == currentY) return true;
            AutoScrollPosition = new Point(-AutoScrollPosition.X, nextY);
            Invalidate();
            return true;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (ScrollByDelta(e.Delta))
            {
                if (e is HandledMouseEventArgs handled) handled.Handled = true;
                return;
            }

            base.OnMouseWheel(e);
        }
    }

    private static int ComputeNextScrollY(int currentY, int contentHeight, int viewportHeight, int delta)
    {
        var maxY = Math.Max(0, contentHeight - viewportHeight);
        var step = Math.Max(28, SystemInformation.MouseWheelScrollLines * 28 / 3);
        return Math.Clamp(currentY - Math.Sign(delta) * step, 0, maxY);
    }

    private sealed class MouseWheelFilter(MainForm owner) : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WmMouseWheel || Form.ActiveForm != owner) return false;

            var rawWParam = m.WParam.ToInt64();
            var delta = unchecked((short)((rawWParam >> 16) & 0xFFFF));
            if (delta == 0) return false;

            var cursor = Cursor.Position;
            if (IsInside(owner.deviceListPanel, cursor))
                return owner.deviceListPanel.ScrollByDelta(delta);

            if (owner.leftListPanel.Visible && IsInside(owner.leftListPanel, cursor))
                return owner.leftListPanel.ScrollByDelta(delta);

            if (owner.miscPanel.Visible && IsInside(owner.miscPanel, cursor))
                return ScrollPanel(owner.miscPanel, delta);

            return false;
        }

        private static bool IsInside(Control control, Point screenPoint) =>
            control.Visible && control.ClientRectangle.Contains(control.PointToClient(screenPoint));

        private static bool ScrollPanel(ScrollableControl panel, int delta)
        {
            var contentHeight = panel.DisplayRectangle.Height;
            if (contentHeight <= panel.ClientSize.Height) return false;
            var currentY = -panel.AutoScrollPosition.Y;
            var nextY = ComputeNextScrollY(currentY, contentHeight, panel.ClientSize.Height, delta);
            panel.AutoScrollPosition = new Point(-panel.AutoScrollPosition.X, nextY);
            return true;
        }
    }

    private sealed class TabButtonControl : Control
    {
        private bool isActive;

        public TabButtonControl(string text, bool active)
        {
            Text = text;
            isActive = active;
            AutoSize = false;
            Height = 28;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, 12, 0);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            Width = TextRenderer.MeasureText(text, Font).Width + 10;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool IsActive
        {
            get => isActive;
            set
            {
                if (isActive == value) return;
                isActive = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(PanelBg);
            var color = isActive ? AccentRed : TextPrimary;
            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                new Rectangle(0, 0, Width, Height - 4),
                color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            if (isActive)
            {
                using var pen = new Pen(AccentRed, 2);
                e.Graphics.DrawLine(pen, 2, Height - 2, Width - 3, Height - 2);
            }
        }
    }

    private sealed class DeviceRow(DeviceResearchRecord profile, List<ActivityItem> activities)
    {
        public DeviceResearchRecord Profile { get; } = profile;
        public bool Selected { get => Profile.AutoRequested; set => Profile.AutoRequested = value; }
        public string Key => Profile.Key;
        public string Name => Profile.DisplayName;
        public string Serials => string.Join(" · ", Profile.Serials);
        public string State => !Profile.IsPresent ? "OFFLINE" : Profile.LastKnownState;
        public string Game => Profile.Game;
        public List<ActivityItem> Activities { get; } = activities;
        public List<string> Logs { get; } = [];
    }

    private sealed class ActivityItem(string title, string statusBadge, string note)
    {
        public bool Enabled { get; set; }
        public string Title { get; } = title;
        public string StatusBadge { get; } = statusBadge;
        public string Note { get; } = note;
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkMenuColorTable()) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var rect = new Rectangle(Point.Empty, e.Item.Size);
            using var bg = new SolidBrush(e.Item.Selected ? RowSelectedBg : TitleBarBg);
            e.Graphics.FillRectangle(bg, rect);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = TextPrimary;
            base.OnRenderItemText(e);
        }
    }

    private sealed class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color MenuBorder => BorderColor;
        public override Color MenuItemBorder => BorderColor;
        public override Color MenuItemSelected => RowSelectedBg;
        public override Color ToolStripDropDownBackground => TitleBarBg;
        public override Color SeparatorDark => BorderColor;
        public override Color SeparatorLight => BorderColor;
    }
}
