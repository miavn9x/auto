using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;
using AutoDock.DeviceResearch.Services;
using AutoDock.EmulatorControl.Services;
using AutoDock.EmulatorControl.Models;
using AutoDock.GameConnection.Services;

namespace AutoDock.DesktopUI;

internal sealed partial class MainForm
{
    private void RemoveDeviceRow(DeviceRow row)
    {
        CancelAccountConflictRestart(row);
        CancelLoginClaim(row);
        CancelHeroRecruitmentFreeRetry(row);
        deviceResearchService.Remove(row.Key);
        startRequestedKeys.Remove(row.Key);
        unsupportedAutoLoggedKeys.Remove(row.Key);
        unsupportedActivityLoggedKeys.RemoveWhere(key => key.StartsWith(row.Key + "|", StringComparison.Ordinal));
        dailyTaskPanelDispatchedKeys.Remove(row.Key);
        gameRecoveryStates.Remove(row.Key);
        rows.Remove(row);
        MarkListDirty();
        if (activeDeviceKey == row.Key) SelectActiveDevice(null);
        deviceListPanel.ClearHover();
        deviceListPanel.Invalidate();
        UpdateCount();
        AddLog($"Đã xóa giả lập: {row.Name}");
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
            AddLog($"Đã lưu {rows.Count} giả lập.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AddLog("Không lưu được danh sách giả lập: " + ex.Message);
            MessageBox.Show(this, "Không lưu được danh sách giả lập. File cũ vẫn được giữ.\n\n" + ex.Message,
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
                // Auto is an explicit per-launch opt-in. Keep child settings, but never
                // resume a master switch that was saved as enabled by a previous run.
                profile.AutoRequested = false;
                if (string.Equals(profile.EmulatorProvider, "BlueStacks", StringComparison.OrdinalIgnoreCase))
                    profile.BlueStacksInstanceName ??= blueStacksInstances.ResolveInstanceName(profile.Serials);
                else if (string.Equals(profile.EmulatorProvider, "LDPlayer", StringComparison.OrdinalIgnoreCase))
                    profile.BlueStacksInstanceName = null;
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

    private void UpdateSaveButton() => titleBar?.SetSaveDirty(listDirty);

    private async Task HandleAutoRequestChangedAsync(DeviceRow row)
    {
        if (!row.Selected)
        {
            startRequestedKeys.Remove(row.Key);
            unsupportedAutoLoggedKeys.Remove(row.Key);
            unsupportedActivityLoggedKeys.RemoveWhere(key => key.StartsWith(row.Key + "|", StringComparison.Ordinal));
            dailyTaskPanelDispatchedKeys.Remove(row.Key);
            gameRecoveryStates.Remove(row.Key);
            CancelAccountConflictRestart(row);
            CancelLoginClaim(row);
            CancelHeroRecruitmentFreeRetry(row);
            ClearLoginLogs(row);
            row.RuntimeStatus = null;
            AddLog($"Đã tắt công tắc tự động của {row.Name}; giữ nguyên cấu hình chức năng.", row);
            return;
        }

        // A new explicit auto request overrides a previous manual-stop intent.
        // Otherwise EnsureRequestedEmulatorStartedAsync returns before issuing Start.
        row.UserStopIntent = false;
        AddLog($"Đã bật công tắc tự động của {row.Name}.", row);
        if (row.State == "ONLINE")
        {
            await QueueRuntimeCheckAsync(row);
            await DispatchEnabledActivitiesAsync(row);
            return;
        }
        if (row.State == "OFFLINE")
        {
            await EnsureRequestedEmulatorStartedAsync(row);
            return;
        }
        AddLog($"Chưa xác định được trạng thái giả lập ({row.State}); chưa mở để tránh nhầm máy.", row);
    }

    private void OpenDeviceMenu(DeviceRow row, Point screenLocation)
    {
        var menu = new ContextMenuStrip
        {
            BackColor = DarkPalette.TitleBarBg,
            ForeColor = DarkPalette.TextPrimary,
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
        var result = await StartEmulatorInstanceAsync(row);
        AddLog(result.Message, row);
        if (result.Succeeded && row.Selected) startRequestedKeys.Add(row.Key);
        if (result.Succeeded) await RefreshDevicesAsync();
    }

    private async Task StopEmulatorAsync(DeviceRow row)
    {
        if (row.Selected)
        {
            row.Selected = false;
            row.UserStopIntent = true;
            MarkListDirty();
            UpdateCount();
            startRequestedKeys.Remove(row.Key);
            CancelAccountConflictRestart(row);
        }
        deviceListPanel.Invalidate();
        var result = await StopEmulatorInstanceAsync(row);
        AddLog(result.Message, row);
        if (result.Succeeded) await RefreshDevicesAsync();
    }

    private async Task RestartEmulatorAsync(DeviceRow row)
    {
        if (row.Selected) startRequestedKeys.Add(row.Key);
        var result = await RestartEmulatorInstanceAsync(row);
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

}
