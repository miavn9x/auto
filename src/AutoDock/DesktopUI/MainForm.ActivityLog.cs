namespace AutoDock.DesktopUI;

internal sealed partial class MainForm
{
    private const string LoginLogMarker = "Nhiệm vụ Đăng nhập:";

    private static bool IsLoginLogMessage(string message) =>
        message.Contains(LoginLogMarker, StringComparison.Ordinal);

    private static bool IsLoginLogVisible(DeviceRow row) =>
        row.Selected &&
        IsLoginQuestSelected(row) &&
        row.Activities.Any(activity => activity.Title == "Làm nhiệm vụ ngày" && activity.Enabled);

    private void CancelLoginClaim(DeviceRow? row)
    {
        if (row is null) return;
        if (!loginClaimCancellations.Remove(row.Key, out var cancellation)) return;
        try
        {
            cancellation.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The claim already completed and released its cancellation source.
        }
    }

    private void ClearLoginLogs(DeviceRow? row)
    {
        if (row is null) return;
        var removed = row.Logs.RemoveAll(IsLoginLogMessage) > 0;
        if (activeDeviceKey == row.Key && (removed || !IsLoginLogVisible(row)))
            RenderActiveLogs();
    }

    private void AddLog(string message, DeviceRow? target = null)
    {
        if (target is not null && IsLoginLogMessage(message) && !IsLoginLogVisible(target))
            return;
        activityLogView.Append(message, target, activeDeviceKey);
    }

    private void RenderActiveLogs()
    {
        var active = GetActiveDevice();
        if (active is not null && !IsLoginLogVisible(active))
            active.Logs.RemoveAll(IsLoginLogMessage);
        activityLogView.Render(active);
    }

    private void UpdateCount() =>
        titleBar?.SetDeviceCount($"{rows.Count(row => row.State == "ONLINE")} online · {rows.Count(row => row.Selected)} auto");
}
