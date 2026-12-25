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

    private async Task CheckGameRuntimeAsync(DeviceRow row)
    {
        if (!runtimeCheckInProgressKeys.Add(row.Key)) return;

        try
        {
            var snapshot = row.CurrentSerialAmbiguous
                ? new GameRuntimeSnapshot(GameRuntimeState.AmbiguousSerial, null, null, false,
                    "Có nhiều serial đang khớp hồ sơ này; bỏ qua để tránh kiểm tra nhầm giả lập.")
                : row.CurrentSerial is null
                    ? new GameRuntimeSnapshot(GameRuntimeState.Disconnected, null, null, false,
                        "Không có serial ADB hiện tại cho hồ sơ giả lập này.")
                    : await gameRuntimeMonitor.CheckAsync(row.CurrentSerial, row.GameInstalled);
            var recovery = row.Selected ? GetGameRecoveryState(row.Key) : null;
            if (row.Selected) ReportAutoUnsupported(row);

            if (recovery is { LastLaunchAccepted: true } &&
                snapshot.State == GameRuntimeState.Stopped && DateTimeOffset.UtcNow < recovery.RetryAfterUtc)
            {
                snapshot = snapshot with
                {
                    State = GameRuntimeState.Launching,
                    Message = "Android đã nhận lệnh mở game; đang chờ tiến trình khởi động."
                };
            }
            if (recovery is { ForegroundRequestAccepted: true } &&
                snapshot.State == GameRuntimeState.Running && !snapshot.IsForeground &&
                DateTimeOffset.UtcNow < recovery.ForegroundRetryAfterUtc)
            {
                snapshot = snapshot with
                {
                    State = GameRuntimeState.Launching,
                    Message = "Android đã nhận lệnh đưa game lên trước; đang chờ activity game."
                };
            }

            SetRuntimeStatus(row, snapshot);
            if (recovery is null) return;

            if (snapshot.State == GameRuntimeState.Running)
            {
                var runningSince = recovery.RunningSinceUtc ??= DateTimeOffset.UtcNow;
                if (DateTimeOffset.UtcNow - runningSince >= TimeSpan.FromMinutes(1))
                {
                    recovery.LaunchAttempts = 0;
                    recovery.RetryAfterUtc = DateTimeOffset.MinValue;
                    recovery.Exhausted = false;
                }
                if (recovery.LastAnrProcessId is not null && recovery.LastAnrProcessId != snapshot.ProcessId)
                    recovery.LastAnrProcessId = null;
                if (snapshot.IsForeground)
                {
                    recovery.ForegroundAttempts = 0;
                    recovery.ForegroundRetryAfterUtc = DateTimeOffset.MinValue;
                    recovery.ForegroundRequestAccepted = false;
                    recovery.ForegroundExhausted = false;
                }
                else if (!recovery.ForegroundExhausted)
                {
                    await BringGameToForegroundAsync(row, snapshot, recovery);
                }
                return;
            }

            recovery.RunningSinceUtc = null;
            if (snapshot.State == GameRuntimeState.Stopped)
                await RecoverStoppedGameAsync(row, snapshot, recovery);
            else if (snapshot.State == GameRuntimeState.AnrRecorded && snapshot.ProcessId is not null)
                await RecoverAnrGameAsync(row, snapshot, recovery);
        }
        finally
        {
            runtimeCheckInProgressKeys.Remove(row.Key);
        }
    }

    private async Task BringGameToForegroundAsync(
        DeviceRow row,
        GameRuntimeSnapshot snapshot,
        GameRecoveryState recovery)
    {
        if (DateTimeOffset.UtcNow < recovery.ForegroundRetryAfterUtc) return;
        if (recovery.ForegroundAttempts >= 3)
        {
            recovery.ForegroundExhausted = true;
            AddLog("Game còn chạy nền nhưng chưa lên trước sau 3 lệnh; giữ nguyên process và dừng thử đưa lên.", row);
            return;
        }

        recovery.ForegroundAttempts++;
        var result = await gameLauncher.OpenInstalledGameAsync(row.Profile.Serials);
        recovery.ForegroundRequestAccepted = result.Succeeded;
        recovery.ForegroundRetryAfterUtc = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(15);
        if (result.Succeeded)
        {
            row.RuntimeStatus = snapshot with
            {
                State = GameRuntimeState.Launching,
                Message = $"Đang đưa game lên trước (lần {recovery.ForegroundAttempts}/3)."
            };
            AddLog(row.RuntimeStatus.Message, row);
        }
        else
        {
            AddLog(result.Message, row);
            if (recovery.ForegroundAttempts >= 3)
            {
                recovery.ForegroundExhausted = true;
                AddLog("Không đưa được game lên trước sau 3 lần; giữ nguyên process.", row);
            }
        }
        deviceListPanel.Invalidate();
    }

    private async Task RecoverStoppedGameAsync(
        DeviceRow row,
        GameRuntimeSnapshot snapshot,
        GameRecoveryState recovery)
    {
        if (recovery.Exhausted) return;
        var now = DateTimeOffset.UtcNow;
        if (now < recovery.RetryAfterUtc) return;

        if (recovery.LaunchAttempts >= 3)
        {
            recovery.Exhausted = true;
            row.RuntimeStatus = snapshot with { Message = "Game vẫn tắt sau 3 lần mở lại; auto dừng thử để tránh vòng lặp." };
            deviceListPanel.Invalidate();
            AddLog(row.RuntimeStatus.Message, row);
            return;
        }

        recovery.LaunchAttempts++;
        var result = await gameLauncher.OpenInstalledGameAsync(row.Profile.Serials);
        recovery.LastLaunchAccepted = result.Succeeded;
        var retryDelay = recovery.LaunchAttempts switch
        {
            1 => TimeSpan.FromSeconds(result.Succeeded ? 12 : 5),
            2 => TimeSpan.FromSeconds(15),
            _ => TimeSpan.FromSeconds(30)
        };
        recovery.RetryAfterUtc = DateTimeOffset.UtcNow + retryDelay;

        if (result.Succeeded)
        {
            row.RuntimeStatus = snapshot with
            {
                State = GameRuntimeState.Launching,
                Message = $"Đang mở lại game (lần {recovery.LaunchAttempts}/3)."
            };
            AddLog(row.RuntimeStatus.Message, row);
        }
        else
        {
            row.RuntimeStatus = snapshot with { Message = result.Message };
            AddLog(result.Message, row);
            if (recovery.LaunchAttempts >= 3)
            {
                recovery.Exhausted = true;
                AddLog("Đã thử mở game 3 lần nhưng chưa được; dừng tự thử lại.", row);
            }
            else
            {
                AddLog($"Sẽ kiểm tra và thử lại sau {retryDelay.TotalSeconds:0} giây.", row);
            }
        }
        deviceListPanel.Invalidate();
    }

    private async Task RecoverAnrGameAsync(
        DeviceRow row,
        GameRuntimeSnapshot snapshot,
        GameRecoveryState recovery)
    {
        if (recovery.LastAnrProcessId == snapshot.ProcessId) return;
        recovery.LastAnrProcessId = snapshot.ProcessId;

        var result = await gameLauncher.RecoverAfterAnrAsync(row.Profile.Serials, snapshot.ProcessId!);
        AddLog(result.Message, row);
        recovery.LastLaunchAccepted = result.Succeeded;
        recovery.RetryAfterUtc = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(12);
        if (result.Succeeded)
        {
            row.RuntimeStatus = snapshot with
            {
                State = GameRuntimeState.Launching,
                Message = "Đã phục hồi game sau ANR; đang chờ tiến trình khởi động."
            };
            deviceListPanel.Invalidate();
        }
    }

    private GameRecoveryState GetGameRecoveryState(string key)
    {
        if (!gameRecoveryStates.TryGetValue(key, out var state))
        {
            state = new GameRecoveryState();
            gameRecoveryStates.Add(key, state);
        }
        return state;
    }

    private void SetRuntimeStatus(DeviceRow row, GameRuntimeSnapshot snapshot)
    {
        var previous = row.RuntimeStatus;
        row.RuntimeStatus = snapshot;
        deviceListPanel.Invalidate();

        if (previous is null || previous.State != snapshot.State || previous.IsForeground != snapshot.IsForeground)
            AddLog(snapshot.Message, row);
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

            var checks = rows.Select(async row =>
            {
                var matchingDevices = found.Where(device =>
                {
                    var aliases = device.Aliases.Split(" · ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    return row.Profile.Serials.Intersect(aliases, StringComparer.OrdinalIgnoreCase).Any();
                }).ToArray();
                row.CurrentSerialAmbiguous = matchingDevices.Length > 1;
                row.CurrentSerial = matchingDevices.Length == 1 && matchingDevices[0].State == "device"
                    ? matchingDevices[0].Serial
                    : null;
                if (row.State == "ONLINE")
                {
                    startRequestedKeys.Remove(row.Key);
                    await CheckGameRuntimeAsync(row);
                }
                else if (row.State == "OFFLINE")
                {
                    SetRuntimeStatus(row, new GameRuntimeSnapshot(
                        GameRuntimeState.Disconnected, null, null, false, "Giả lập đang offline hoặc mất ADB."));
                    await EnsureRequestedEmulatorStartedAsync(row);
                }
                else if (row.State == "UNRESPONSIVE")
                {
                    SetRuntimeStatus(row, new GameRuntimeSnapshot(
                        GameRuntimeState.AdbUnresponsive, null, null, false,
                        "ADB không phản hồi; giả lập có thể đang treo. Tạm dừng lệnh game."));
                }
                else
                {
                    SetRuntimeStatus(row, new GameRuntimeSnapshot(
                        GameRuntimeState.Disconnected, null, null, false, $"ADB chưa sẵn sàng: {row.State}."));
                }
            }).ToArray();
            await Task.WhenAll(checks);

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

            var onlineCount = rows.Count(row => row.State == "ONLINE");
            var unresponsiveCount = rows.Count(row => row.State == "UNRESPONSIVE");
            var summary = unresponsiveCount == 0
                ? $"{onlineCount} instance online."
                : $"{onlineCount} online · {unresponsiveCount} không phản hồi.";
            if (summary != lastDeviceSummary)
            {
                AddLog("ADB: " + summary);
                lastDeviceSummary = summary;
            }
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or JsonException)
        {
            adbBadge.Text = "ADB không phản hồi";
            adbBadge.ForeColor = AccentRed;
            var error = ex.Message;
            if (error != lastAdbError)
            {
                AddLog("ADB không phản hồi; giữ nguyên trạng thái gần nhất: " + error);
                lastAdbError = error;
            }
        }
        finally
        {
            scanning = false;
        }
    }

    private sealed class GameRecoveryState
    {
        public int LaunchAttempts { get; set; }
        public DateTimeOffset RetryAfterUtc { get; set; }
        public DateTimeOffset? RunningSinceUtc { get; set; }
        public bool LastLaunchAccepted { get; set; }
        public bool Exhausted { get; set; }
        public string? LastAnrProcessId { get; set; }
        public int ForegroundAttempts { get; set; }
        public DateTimeOffset ForegroundRetryAfterUtc { get; set; }
        public bool ForegroundRequestAccepted { get; set; }
        public bool ForegroundExhausted { get; set; }
    }
}
