namespace AutoDock.DesktopUI;

internal sealed partial class MainForm
{
    private void AddLog(string message, DeviceRow? target = null) =>
        activityLogView.Append(message, target, activeDeviceKey);

    private void RenderActiveLogs() => activityLogView.Render(GetActiveDevice());

    private void UpdateCount() =>
        titleBar?.SetDeviceCount($"{rows.Count(row => row.State == "ONLINE")} online · {rows.Count(row => row.Selected)} auto");
}
