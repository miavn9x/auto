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

}
