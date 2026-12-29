using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;
using AutoDock.DeviceResearch.Services;
using AutoDock.EmulatorControl.Services;
using AutoDock.GameConnection.Services;

namespace AutoDock.DesktopUI;

internal sealed partial class MainForm
{
    private Control BuildTitleBar()
    {
        var bar = new TitleBarControl(toolTip, () => DragWindow(this, null), ToggleMaximize)
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0)
        };
        bar.RefreshRequested += async () =>
        {
            deviceResearchService.ClearExcluded();
            await RefreshDevicesAsync();
        };
        bar.SaveRequested += SaveDeviceList;
        bar.MinimizeRequested += HideToBackground;
        bar.CloseRequested += ExitFromBackground;
        titleBar = bar;
        return bar;
    }

    private Control BuildDeviceSection()
    {
        var container = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = DarkPalette.PanelBg,
            Margin = new Padding(0, 0, 0, 6),
            Padding = new Padding(0)
        };

        deviceListPanel.Dock = DockStyle.Fill;
        deviceListPanel.BackColor = DarkPalette.PanelBg;
        deviceListPanel.AutoScroll = true;
        deviceListPanel.RowsProvider = () => rows;
        deviceListPanel.ActiveKeyProvider = () => activeDeviceKey;
        toolTip.SetToolTip(deviceListPanel,
            "Checkbox cạnh giả lập là công tắc tổng: tắt sẽ dừng mọi auto; checkbox hoạt động bên dưới chỉ chạy khi công tắc tổng bật.");
        deviceListPanel.RowClicked += OnDeviceRowClicked;
        deviceListPanel.MenuRequested += OnDeviceMenuRequested;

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
            BackColor = DarkPalette.WindowBg,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Left panel: ACTIVITIES / CẤU HÌNH tabs + list
        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = DarkPalette.PanelBg,
            Margin = new Padding(0, 0, 4, 0),
            Padding = new Padding(6, 4, 6, 6)
        };
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var leftHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            BackColor = DarkPalette.PanelBg,
            Margin = new Padding(0)
        };
        leftHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        leftHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var tabBar = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = DarkPalette.PanelBg,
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
        activeDeviceBadge.ForeColor = DarkPalette.TextMuted;
        activeDeviceBadge.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
        activeDeviceBadge.AutoEllipsis = true;
        activeDeviceBadge.Margin = new Padding(6, 0, 2, 0);

        leftHeader.Controls.Add(tabBar, 0, 0);
        leftHeader.Controls.Add(activeDeviceBadge, 1, 0);

        leftListPanel.Dock = DockStyle.Fill;
        leftListPanel.BackColor = DarkPalette.PanelBg;
        leftListPanel.AutoScroll = true;
        leftListPanel.ActivitiesProvider = () => ActiveActivities;
        leftListPanel.ActivityToggled += OnActivityToggled;
        leftListPanel.ActivitySettingsClicked += OnActivitySettingsClicked;

        configurationPanel.Dock = DockStyle.Fill;
        configurationPanel.BackColor = DarkPalette.PanelBg;
        configurationPanel.AutoScroll = true;
        configurationPanel.Visible = false;
        configurationPanel.MouseEnter += (_, _) =>
        {
            if (Form.ActiveForm == this) configurationPanel.Focus();
        };

        var leftContentHost = new Panel { Dock = DockStyle.Fill, BackColor = DarkPalette.PanelBg, Margin = new Padding(0) };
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
            BackColor = DarkPalette.PanelBg,
            Margin = new Padding(4, 0, 0, 0),
            Padding = new Padding(6, 4, 6, 6)
        };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var logHeader = new TabButtonControl("ACTIVITY LOG", true) { Cursor = Cursors.Default };
        right.Controls.Add(logHeader, 0, 0);

        activityLogView.Dock = DockStyle.Fill;
        activityLogView.Margin = new Padding(0, 4, 0, 0);
        right.Controls.Add(activityLogView, 0, 1);

        split.Controls.Add(left, 0, 0);
        split.Controls.Add(right, 1, 0);
        return split;
    }

    private void SwitchLeftTab(LeftPanelTab tab)
    {
        activeLeftPanelTab = tab;
        if (activitiesTab is not null) activitiesTab.IsActive = tab == LeftPanelTab.Activities;
        if (configurationTab is not null) configurationTab.IsActive = tab == LeftPanelTab.Configuration;
        leftListPanel.ClearHover();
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
