namespace AutoDock.DesktopUI;

internal sealed partial class MainForm
{
    private static List<ActivityItem> CreateDefaultActivities() =>
    [
        new("Làm nhiệm vụ ngày", "N/A", "Chưa có executor nhiệm vụ đã xác minh"),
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
            activeDeviceBadge.ForeColor = DarkPalette.TextMuted;
            return;
        }

        activeDeviceBadge.Text = active.Name;
        activeDeviceBadge.ForeColor = DarkPalette.OnlineBlue;
    }

    private void SelectActiveDevice(string? key)
    {
        if (activeDeviceKey == key) return;
        activeDeviceKey = key;
        leftListPanel.ClearHover();
        UpdateActiveDeviceBadge();
        leftListPanel.Invalidate();
        if (activeLeftPanelTab == LeftPanelTab.Configuration) RebuildConfigurationPanel();
        RenderActiveLogs();
    }

    private async void OnDeviceRowClicked(DeviceRow row, Point location)
    {
        SelectActiveDevice(row.Key);

        if (location.X <= 32)
        {
            row.Selected = !row.Selected;
            MarkListDirty();
            UpdateCount();
            await HandleAutoRequestChangedAsync(row);
        }
        deviceListPanel.Invalidate();
    }

    private void OnDeviceMenuRequested(DeviceRow row, Point screenLocation)
    {
        SelectActiveDevice(row.Key);
        OpenDeviceMenu(row, screenLocation);
        deviceListPanel.Invalidate();
    }

    private void OnDeviceDeleteRequested(DeviceRow row)
    {
        SelectActiveDevice(row.Key);
        RemoveDeviceRow(row);
    }
}
