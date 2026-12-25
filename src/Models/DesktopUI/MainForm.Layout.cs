using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;
using AutoDock.DeviceResearch.Services;
using AutoDock.EmulatorControl.Services;
using AutoDock.V2.Services;

namespace AutoDock.App;

internal sealed partial class MainForm
{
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

        var minBtn = TitleIconButton("—", "Thu nhỏ xuống khay (auto tiếp tục chạy)");
        minBtn.Click += (_, _) => HideToBackground();

        var maxBtn = TitleIconButton("□", "Phóng to / Khôi phục");
        maxBtn.Click += (_, _) => ToggleMaximize();

        var closeBtn = TitleIconButton("✕", "Thoát AutoDock và dừng toàn bộ auto");
        closeBtn.Click += (_, _) => ExitFromBackground();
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
        toolTip.SetToolTip(deviceListPanel,
            "Checkbox cạnh giả lập là công tắc tổng: tắt sẽ dừng mọi auto; checkbox hoạt động bên dưới chỉ chạy khi công tắc tổng bật.");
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
        activitiesTab.Click += (_, _) => SwitchLeftTab(LeftPanelTab.Activities);
        configurationTab = new TabButtonControl("CẤU HÌNH", false);
        configurationTab.Click += (_, _) =>
        {
            selectedActivitySettingsTitle = null;
            SwitchLeftTab(LeftPanelTab.Configuration);
        };
        tabBar.Controls.Add(activitiesTab);
        tabBar.Controls.Add(configurationTab);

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
            if (hoveredActivityIndex != -1 || hoveredActivitySettingsIndex != -1)
            {
                hoveredActivityIndex = -1;
                hoveredActivitySettingsIndex = -1;
                leftListPanel.Cursor = Cursors.Default;
                leftListPanel.Invalidate();
            }
        };
        leftListPanel.MouseClick += LeftList_MouseClick;
        leftListPanel.Resize += (_, _) => leftListPanel.Invalidate();

        configurationPanel.Dock = DockStyle.Fill;
        configurationPanel.BackColor = PanelBg;
        configurationPanel.AutoScroll = true;
        configurationPanel.Visible = false;
        configurationPanel.MouseEnter += (_, _) =>
        {
            if (Form.ActiveForm == this) configurationPanel.Focus();
        };

        var leftContentHost = new Panel { Dock = DockStyle.Fill, BackColor = PanelBg, Margin = new Padding(0) };
        leftContentHost.Controls.Add(leftListPanel);
        leftContentHost.Controls.Add(configurationPanel);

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

    private void SwitchLeftTab(LeftPanelTab tab)
    {
        activeLeftPanelTab = tab;
        if (activitiesTab is not null) activitiesTab.IsActive = tab == LeftPanelTab.Activities;
        if (configurationTab is not null) configurationTab.IsActive = tab == LeftPanelTab.Configuration;
        hoveredActivityIndex = -1;
        hoveredActivitySettingsIndex = -1;
        leftListPanel.Cursor = Cursors.Default;
        leftListPanel.AutoScrollPosition = Point.Empty;
        leftListPanel.Visible = tab == LeftPanelTab.Activities;
        configurationPanel.Visible = tab == LeftPanelTab.Configuration;
        if (tab == LeftPanelTab.Activities)
        {
            leftListPanel.Invalidate();
        }
        else if (tab == LeftPanelTab.Configuration)
        {
            RebuildConfigurationPanel();
        }
    }

}
