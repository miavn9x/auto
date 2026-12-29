using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using AutoDock.DailyQuest.Models;
using AutoDock.DailyQuest.Services;
using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;
using AutoDock.DeviceResearch.Services;
using AutoDock.EmulatorControl.Models;
using AutoDock.EmulatorControl.Services;
using AutoDock.GameConnection.Services;

namespace AutoDock.DesktopUI;

internal sealed partial class MainForm
{
    private async Task EnsureRequestedEmulatorStartedAsync(DeviceRow row)
    {
        if (!row.Selected || row.State != "OFFLINE" || row.UserStopIntent || !startRequestedKeys.Add(row.Key)) return;

        var result = await StartEmulatorInstanceAsync(row);
        AddLog(result.Message, row);
        if (!result.Succeeded) startRequestedKeys.Remove(row.Key);
    }

    private static bool HasProvider(DeviceRow row, string provider) =>
        string.Equals(row.Profile.EmulatorProvider, provider, StringComparison.OrdinalIgnoreCase);

    private string? ResolveBlueStacksInstanceName(DeviceRow row)
    {
        if (!HasProvider(row, EmulatorProviderClassifier.BlueStacks))
        {
            row.Profile.BlueStacksInstanceName = null;
            return null;
        }

        var instanceName = blueStacksInstances.ResolveInstanceName(row.Profile.Serials);
        row.Profile.BlueStacksInstanceName = instanceName;
        return instanceName;
    }

    private async Task<string?> ResolveLdPlayerInstanceNameAsync(DeviceRow row)
    {
        if (!HasProvider(row, EmulatorProviderClassifier.LdPlayer))
        {
            row.Profile.LdPlayerInstanceName = null;
            return null;
        }

        try
        {
            var instanceName = await ldPlayerInstances.ResolveInstanceNameAsync(row.Profile.Serials);
            row.Profile.LdPlayerInstanceName = instanceName;
            return instanceName;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or
                                   InvalidOperationException or Win32Exception or ArgumentException)
        {
            row.Profile.LdPlayerInstanceName = null;
            return null;
        }
    }

    private async Task<EmulatorCommandResult> StartEmulatorInstanceAsync(DeviceRow row)
    {
        if (HasProvider(row, EmulatorProviderClassifier.LdPlayer))
        {
            var instanceName = await ResolveLdPlayerInstanceNameAsync(row);
            if (instanceName is null)
                return EmulatorCommandResult.Unsupported("Không xác định được giả lập LDPlayer; chưa mở.");
            return await EnqueueEmulatorOperationAsync(row,
                () => ldPlayerInstances.StartAsync(instanceName, row.Profile.Serials));
        }

        if (HasProvider(row, EmulatorProviderClassifier.BlueStacks))
        {
            var blueStacksName = ResolveBlueStacksInstanceName(row);
            if (blueStacksName is null)
                return EmulatorCommandResult.Unsupported("Không xác định được giả lập BlueStacks; chưa mở.");
            return await EnqueueEmulatorOperationAsync(row,
                () => Task.FromResult(blueStacksInstances.Start(blueStacksName)));
        }

        return EmulatorCommandResult.Unsupported("Không xác định được hãng giả lập; chưa mở.");
    }

    private async Task<EmulatorCommandResult> StopEmulatorInstanceAsync(DeviceRow row)
    {
        if (HasProvider(row, EmulatorProviderClassifier.LdPlayer))
        {
            var instanceName = await ResolveLdPlayerInstanceNameAsync(row);
            if (instanceName is null)
                return EmulatorCommandResult.Unsupported("Không xác định được giả lập LDPlayer; chưa tắt.");
            return await EnqueueEmulatorOperationAsync(row,
                () => ldPlayerInstances.StopAsync(instanceName, row.Profile.Serials));
        }

        if (HasProvider(row, EmulatorProviderClassifier.BlueStacks))
        {
            var blueStacksName = ResolveBlueStacksInstanceName(row);
            if (blueStacksName is null)
                return EmulatorCommandResult.Unsupported("Không xác định được giả lập BlueStacks; chưa tắt.");
            return await EnqueueEmulatorOperationAsync(row,
                () => blueStacksInstances.StopAsync(blueStacksName, row.Profile.Serials));
        }

        return EmulatorCommandResult.Unsupported("Không xác định được hãng giả lập; chưa tắt.");
    }

    private async Task<EmulatorCommandResult> RestartEmulatorInstanceAsync(DeviceRow row)
    {
        if (HasProvider(row, EmulatorProviderClassifier.LdPlayer))
        {
            var instanceName = await ResolveLdPlayerInstanceNameAsync(row);
            if (instanceName is null)
                return EmulatorCommandResult.Unsupported("Không xác định được giả lập LDPlayer; chưa khởi động lại.");
            return await EnqueueEmulatorOperationAsync(row,
                () => ldPlayerInstances.RestartAsync(instanceName, row.Profile.Serials));
        }

        if (HasProvider(row, EmulatorProviderClassifier.BlueStacks))
        {
            var blueStacksName = ResolveBlueStacksInstanceName(row);
            if (blueStacksName is null)
                return EmulatorCommandResult.Unsupported("Không xác định được giả lập BlueStacks; chưa khởi động lại.");
            return await EnqueueEmulatorOperationAsync(row,
                () => blueStacksInstances.RestartAsync(blueStacksName, row.Profile.Serials));
        }

        return EmulatorCommandResult.Unsupported("Không xác định được hãng giả lập; chưa khởi động lại.");
    }

    private Task<T> EnqueueEmulatorOperationAsync<T>(DeviceRow row, Func<Task<T>> operation) =>
        row.CurrentSerial is { Length: > 0 } serial
            ? deviceOperations.EnqueueAsync(serial, operation)
            : deviceOperations.EnqueueByDeviceKeyAsync(row.Key, operation);

    private void ReportAutoUnsupported(DeviceRow row)
    {
        if (!unsupportedAutoLoggedKeys.Add(row.Key)) return;
        var dailyQuestEnabled = IsLoginQuestSelected(row) && row.Activities.Any(activity =>
            activity.Title == "Làm nhiệm vụ ngày" && activity.Enabled);
        AddLog(dailyQuestEnabled
            ? "Nhiệm vụ Đăng nhập: đang kiểm tra..."
            : "Chức năng đã chọn chưa được hỗ trợ.", row);
    }

    private async Task DispatchEnabledActivitiesAsync(DeviceRow row)
    {
        if (shuttingDown || !row.Selected) return;
        if (!dailyTaskDispatchInFlightKeys.Add(row.Key))
        {
            AddLog("Làm nhiệm vụ ngày: đã có hàng đợi đang chạy; bỏ qua lần gọi trùng.", row);
            return;
        }

        try
        {
            await DispatchEnabledActivitiesCoreAsync(row);
        }
        finally
        {
            dailyTaskDispatchInFlightKeys.Remove(row.Key);
        }
    }

    private async Task DispatchEnabledActivitiesCoreAsync(DeviceRow row)
    {
        if (shuttingDown || !row.Selected) return;
        // Walk the visible activity order and dispatch only checked activities.
        // Daily activity performs bounded one-shot actions for selected tasks.
        foreach (var item in row.Activities)
        {
            if (shuttingDown || !row.Selected) return;
            if (!item.Enabled) continue;

            if (item.Title == "Làm nhiệm vụ ngày")
            {
                if (dailyTaskPanelDispatchedKeys.Contains(row.Key)) continue;

                var order = Enum.TryParse<DailyQuestExecutionOrder>(
                    row.Profile.DailyQuestExecutionOrder,
                    ignoreCase: true,
                    out var parsedOrder)
                    ? parsedOrder
                    : DailyQuestExecutionOrder.Random;
                var questQueue = DailyQuestExecutionQueue.Create(
                    masterEnabled: row.Selected && item.Enabled,
                    enabledQuestIds: row.Profile.EnabledDailyQuestIds,
                    completedQuestIds: null,
                    order: order);
                if (questQueue.Count == 0)
                {
                    dailyTaskPanelDispatchedKeys.Remove(row.Key);
                    unsupportedActivityLoggedKeys.Remove(row.Key + "|daily-waiting-for-serial");
                    continue;
                }

                var enabledChildIds = string.Join(", ", row.Profile.EnabledDailyQuestIds);
                AddLog($"Làm nhiệm vụ ngày: đã nạp {questQueue.Count} bước; checkbox con=[{enabledChildIds}], thứ tự={order}.", row);

                if (row.CurrentSerialAmbiguous || row.CurrentSerial is not { Length: > 0 } serial)
                {
                    var waitingKey = row.Key + "|daily-waiting-for-serial";
                    if (unsupportedActivityLoggedKeys.Add(waitingKey))
                        AddLog("Nhiệm vụ Đăng nhập: đang chờ giả lập.", row);
                    continue;
                }

                unsupportedActivityLoggedKeys.Remove(row.Key + "|daily-waiting-for-serial");
                dailyTaskPanelDispatchedKeys.Add(row.Key);
                while (questQueue.TryDequeue(out var flow) && flow is not null)
                {
                    if (shuttingDown || !row.Selected || !item.Enabled)
                    {
                        AddLog("Làm nhiệm vụ ngày: dừng hàng đợi vì công tắc tổng hoặc activity đã tắt.", row);
                        return;
                    }
                    if (!row.Profile.EnabledDailyQuestIds.Contains(flow.QuestId, StringComparer.Ordinal))
                    {
                        AddLog($"Làm nhiệm vụ ngày: bỏ bước {flow.QuestId} vì checkbox con đã tắt.", row);
                        continue;
                    }

                    switch (flow.QuestId)
                    {
                        case "login":
                            AddLog("Nhiệm vụ Đăng nhập: đang kiểm tra...", row);
                            await ClaimLoginTask1001ForActivityAsync(row, item, serial, requireMasterEnabled: true);
                            AddLog("Nhiệm vụ Đăng nhập: lượt xử lý đã trả về; tiếp tục hàng đợi.", row);
                            break;
                        case "summon-heroes":
                            var modeName = row.Profile.UseFreeHeroRecruitment ? "miễn phí" : "bằng thẻ";
                            AddLog($"Chiêu Mộ Anh Hùng: đang kiểm tra lượt {modeName}...", row);
                            var recruitmentOutcome = await RecruitHeroTask1002ForActivityAsync(
                                row, item, serial, requireMasterEnabled: true);
                            if (recruitmentOutcome is { FreeRetryRequired: true })
                                ScheduleHeroRecruitmentFreeRetry(row, item, serial, recruitmentOutcome);
                            break;
                        default:
                            var title = DailyQuestCatalog.All.FirstOrDefault(option => option.Id == flow.QuestId)?.Title
                                ?? flow.QuestId;
                            AddLog($"{title}: chưa được hỗ trợ; chuyển sang nhiệm vụ kế tiếp.", row);
                            break;
                    }
                }
                continue;
            }

            var unsupportedKey = row.Key + "|" + item.Title;
            if (unsupportedActivityLoggedKeys.Add(unsupportedKey))
                AddLog($"{item.Title}: chưa được hỗ trợ.", row);
        }
    }

    private async Task QueueRuntimeCheckAsync(DeviceRow row)
    {
        if (shuttingDown) return;
        var serial = row.CurrentSerial;
        if (serial is null)
        {
            await CheckGameRuntimeAsync(row);
            runtimeCheckCompletedUtc[row.Key] = DateTimeOffset.UtcNow;
            return;
        }
        if (!runtimeCheckQueuedKeys.Add(row.Key)) return;

        try
        {
            await deviceOperations.EnqueueAsync(serial, () => CheckGameRuntimeAsync(row, serial));
        }
        finally
        {
            runtimeCheckQueuedKeys.Remove(row.Key);
            runtimeCheckCompletedUtc[row.Key] = DateTimeOffset.UtcNow;
        }
    }

    private bool IsRuntimeCheckDue(string key) =>
        !runtimeCheckCompletedUtc.TryGetValue(key, out var completedUtc) ||
        DateTimeOffset.UtcNow - completedUtc >= RuntimeCheckInterval;

    private string BuildDeviceListSignature() => string.Join("\n", rows.Select(row =>
        $"{row.Key}|{row.Name}|{row.State}|{row.Serials}|{row.Game}|{row.RuntimeStatus}"));

    private async Task CheckGameRuntimeAsync(DeviceRow row, string? queuedSerial = null)
    {
        if (shuttingDown) return;
        if (queuedSerial is not null &&
            (row.CurrentSerialAmbiguous ||
             !string.Equals(row.CurrentSerial, queuedSerial, StringComparison.OrdinalIgnoreCase)))
            return;

        var recovery = row.Selected ? GetGameRecoveryState(row.Key) : null;
        var includeAnrCheck = recovery is null || recovery.LastAnrCheckUtc is null ||
            DateTimeOffset.UtcNow - recovery.LastAnrCheckUtc >= AnrCheckInterval;
        var snapshot = row.CurrentSerialAmbiguous
            ? new GameRuntimeSnapshot(GameRuntimeState.AmbiguousSerial, null, null, false,
                "Nhiều giả lập trùng hồ sơ; bỏ qua để tránh nhầm máy.")
            : row.CurrentSerial is null
                ? new GameRuntimeSnapshot(GameRuntimeState.Disconnected, null, null, false,
                    "Chưa có kết nối ADB cho giả lập này.")
                : await gameRuntimeMonitor.CheckAsync(row.CurrentSerial, row.GameInstalled, includeAnrCheck);
        if (shuttingDown) return;
        if (recovery is not null && includeAnrCheck && row.CurrentSerial is not null && !row.CurrentSerialAmbiguous &&
            snapshot.State is not (GameRuntimeState.Disconnected or GameRuntimeState.AdbUnresponsive or GameRuntimeState.Unknown))
            recovery.LastAnrCheckUtc = DateTimeOffset.UtcNow;
        if (row.Selected) ReportAutoUnsupported(row);

        if (recovery is { LastLaunchAccepted: true } &&
            snapshot.State == GameRuntimeState.Stopped && DateTimeOffset.UtcNow < recovery.RetryAfterUtc)
        {
            snapshot = snapshot with
            {
                State = GameRuntimeState.Launching,
                Message = "Đã gửi lệnh mở game; đang chờ game khởi động."
            };
        }
        if (recovery is { ForegroundRequestAccepted: true } &&
            snapshot.State == GameRuntimeState.Running && !snapshot.IsForeground &&
            DateTimeOffset.UtcNow < recovery.ForegroundRetryAfterUtc)
        {
            snapshot = snapshot with
            {
                State = GameRuntimeState.Launching,
                Message = "Đã gửi lệnh đưa game lên trước; đang chờ game hiện lên."
            };
        }

        SetRuntimeStatus(row, snapshot);
        if (row.Selected && snapshot.State == GameRuntimeState.Running && snapshot.IsForeground && row.Profile.RestartAfterOtherDeviceLogin)
            await ObserveAccountConflictAsync(row, snapshot);
        else if (row.AccountConflictRestartCancellation is not null)
            CancelAccountConflictRestart(row);
        if (shuttingDown) return;
        if (row.Selected && snapshot.State == GameRuntimeState.Running && snapshot.IsForeground && row.Profile.CloseEventBanner)
            await HandleEventBannerAsync(row, snapshot);
        if (shuttingDown) return;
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

    private async Task HandleEventBannerAsync(DeviceRow row, GameRuntimeSnapshot snapshot)
    {
        if (!row.Selected || !row.Profile.CloseEventBanner || snapshot.ProcessId is null || snapshot.Serial is null) return;
        if (row.EventBannerCheckProcessId != snapshot.ProcessId)
        {
            row.EventBannerCheckProcessId = snapshot.ProcessId;
            row.EventBannerHandledProcessId = null;
            row.EventBannerCheckUntilUtc = DateTimeOffset.UtcNow.AddSeconds(30);
            row.EventBannerLastMessage = null;
        }
        if (row.EventBannerHandledProcessId == snapshot.ProcessId ||
            DateTimeOffset.UtcNow > row.EventBannerCheckUntilUtc)
            return;

        var result = await gameEventBannerService.TryCloseAsync(snapshot.Serial);
        if (result.Status == EventBannerStatus.NotFound) return;

        if (result.Status is EventBannerStatus.Closed or EventBannerStatus.CouldNotConfirm)
            row.EventBannerHandledProcessId = snapshot.ProcessId;

        if (row.EventBannerLastMessage == result.Message) return;
        row.EventBannerLastMessage = result.Message;
        AddLog(result.Message, row);
    }

    private async Task ObserveAccountConflictAsync(DeviceRow row, GameRuntimeSnapshot snapshot)
    {
        if (!row.Selected || !row.Profile.RestartAfterOtherDeviceLogin ||
            snapshot.ProcessId is null || snapshot.Serial is null) return;
        if (row.AccountConflictHandledProcessId == snapshot.ProcessId) return;
        if (row.AccountConflictHandledProcessId is not null && row.AccountConflictHandledProcessId != snapshot.ProcessId)
            row.AccountConflictHandledProcessId = null;
        if (row.AccountConflictRestartCancellation is not null)
        {
            if (string.Equals(row.AccountConflictPendingProcessId, snapshot.ProcessId, StringComparison.Ordinal)) return;
            CancelAccountConflictRestart(row);
        }

        try
        {
            if (!await gameAccountConflictService.IsRestartDialogVisibleAsync(snapshot.Serial) ||
                !row.Selected || !row.Profile.RestartAfterOtherDeviceLogin) return;

            var cancellation = new CancellationTokenSource();
            row.AccountConflictRestartCancellation = cancellation;
            row.AccountConflictPendingProcessId = snapshot.ProcessId;
            var delayMinutes = Math.Clamp(row.Profile.OtherDeviceLoginRestartDelayMinutes, 1, 120);
            AddLog($"Phát hiện tài khoản đăng nhập nơi khác; sẽ bấm Khởi Động Lại sau {delayMinutes} phút nếu thông báo còn.", row);
            _ = RunAccountConflictRestartAsync(row, snapshot.Serial, snapshot.ProcessId, delayMinutes, cancellation);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            AddLog("Không kiểm tra được thông báo đăng nhập nơi khác: " + ex.Message, row);
        }
    }

    private async Task RunAccountConflictRestartAsync(
        DeviceRow row,
        string serial,
        string processId,
        int delayMinutes,
        CancellationTokenSource cancellation)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(delayMinutes), cancellation.Token);
            await deviceOperations.EnqueueAsync(serial, async () =>
            {
                if (cancellation.IsCancellationRequested ||
                    !row.Selected ||
                    !row.Profile.RestartAfterOtherDeviceLogin ||
                    !string.Equals(row.CurrentSerial, serial, StringComparison.OrdinalIgnoreCase) ||
                    row.CurrentSerialAmbiguous ||
                    !string.Equals(row.AccountConflictPendingProcessId, processId, StringComparison.Ordinal))
                    return;

                var current = await gameRuntimeMonitor.CheckAsync(serial, row.GameInstalled, cancellation.Token);
                if (current.State != GameRuntimeState.Running || !current.IsForeground || current.ProcessId != processId)
                {
                    AddLog("Bỏ qua khởi động lại: game hoặc màn hình đã thay đổi.", row);
                    return;
                }

                var result = await gameAccountConflictService.TryPressRestartAsync(serial, cancellation.Token);
                if (result.Status == AccountConflictStatus.RestartPressed)
                    row.AccountConflictHandledProcessId = processId;
                if (result.Status == AccountConflictStatus.NotFound)
                    AddLog("Bỏ qua khởi động lại: thông báo đăng nhập nơi khác đã biến mất.", row);
                else
                    AddLog(result.Message, row);
            }, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // The setting, delay, serial, or game session changed while the delayed action was pending.
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            AddLog("Không hoàn tất được khởi động lại sau thông báo đăng nhập nơi khác: " + ex.Message, row);
        }
        finally
        {
            if (ReferenceEquals(row.AccountConflictRestartCancellation, cancellation))
            {
                row.AccountConflictRestartCancellation = null;
                row.AccountConflictPendingProcessId = null;
            }
            cancellation.Dispose();
        }
    }

    private static void CancelAccountConflictRestart(DeviceRow row)
    {
        var cancellation = row.AccountConflictRestartCancellation;
        row.AccountConflictRestartCancellation = null;
        row.AccountConflictPendingProcessId = null;
        cancellation?.Cancel();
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
            AddLog("Game vẫn chạy nền sau 3 lần đưa lên trước; dừng thử.", row);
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
                AddLog("Không đưa được game lên trước sau 3 lần; dừng thử.", row);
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
            row.RuntimeStatus = snapshot with { Message = "Game vẫn tắt sau 3 lần mở lại; dừng tự thử." };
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
                AddLog("Đã thử mở game 3 lần nhưng chưa được; dừng tự thử.", row);
            }
            else
            {
                AddLog($"Sẽ thử lại sau {retryDelay.TotalSeconds:0} giây.", row);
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
                Message = "Đã khởi động lại game sau ANR; đang chờ game khởi động."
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
        var changed = previous is null || previous != snapshot;
        row.RuntimeStatus = snapshot;
        if (changed) deviceListPanel.Invalidate();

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
                    row.Logs.Add($"[{DateTime.Now:HH:mm:ss}] {row.Name} · {row.State} · {row.Game}");
            }
            rows.Add(row);
        }
    }

    private async Task RefreshDevicesAsync()
    {
        if (scanning || shuttingDown) return;
        scanning = true;
        titleBar?.SetAdbBadge("ADB · Đang quét", DarkPalette.TextMuted);


        try
        {
            // Use the single primary ADB for discovery. Vendor ADB binaries share
            // host port 5037; alternating LDPlayer adb (v41) and BlueStacks HD-Adb
            // (v36) makes each client kill/restart the server and devices vanish.
            var devices = await adbDevices.DiscoverAsync();
            if (shuttingDown) return;

            var onlineSerials = devices
                .Where(device => device.State == "device")
                .SelectMany(device => device.Aliases
                    .Split(" · ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Prepend(device.Serial))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (await blueStacksInstances.EnsureRunningInstancesConnectedAsync(onlineSerials))
            {
                devices = await adbDevices.DiscoverAsync();
                if (shuttingDown) return;
            }

            IReadOnlyDictionary<string, string[]> ldPlayerRunningMappings;
            if (ldPlayerInstances.IsAvailable)
            {
                try
                {
                    ldPlayerRunningMappings = await ldPlayerInstances.ReadRunningInstanceMappingsAsync();
                }
                catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or
                                           InvalidOperationException or Win32Exception or ArgumentException)
                {
                    ldPlayerRunningMappings = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                }
            }
            else
            {
                ldPlayerRunningMappings = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            }

            var found = devices.Select(device =>
            {
                var serials = device.Aliases.Split(" · ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var classification = EmulatorProviderClassifier.Classify(
                    serials, ldPlayerRunningMappings, blueStacksInstances.ResolveInstanceName);
                return (
                    Device: device,
                    Serials: serials,
                    Provider: classification.Provider,
                    LdPlayerInstanceName: classification.LdPlayerInstanceName,
                    BlueStacksInstanceName: classification.BlueStacksInstanceName);
            }).ToArray();

            var observations = found.Select(foundDevice =>
            {
                var device = foundDevice.Device;
                var displayName = foundDevice.Provider switch
                {
                    EmulatorProviderClassifier.LdPlayer => foundDevice.LdPlayerInstanceName is null
                        ? "LDPlayer · " + device.Serial
                        : $"LDPlayer · {foundDevice.LdPlayerInstanceName} · {device.Serial}",
                    EmulatorProviderClassifier.BlueStacks => foundDevice.BlueStacksInstanceName is null
                        ? "BlueStacks · " + device.Serial
                        : $"BlueStacks · {foundDevice.BlueStacksInstanceName} · {device.Serial}",
                    _ => "Android emulator · " + device.Serial
                };
                return new DeviceResearchObservation(
                    device.Key,
                    device.IdentityKind,
                    device.Key,
                    displayName,
                    foundDevice.Provider,
                    foundDevice.Serials,
                    device.State == "device" ? "ONLINE" : device.State.ToUpperInvariant(),
                    device.GameInstalled ? device.GameVersion ?? "Đã cài" : "Chưa cài",
                    foundDevice.BlueStacksInstanceName,
                    foundDevice.LdPlayerInstanceName);
            }).ToArray();
            deviceResearchService.ApplySuccessfulDiscovery(observations);
            var listSignatureBefore = BuildDeviceListSignature();
            SyncDeviceRows();

            var checks = rows.Select(async row =>
            {
                var matchingDevices = found.Where(foundDevice =>
                    string.Equals(foundDevice.Provider, row.Profile.EmulatorProvider, StringComparison.OrdinalIgnoreCase) &&
                    row.Profile.Serials.Intersect(foundDevice.Serials, StringComparer.OrdinalIgnoreCase).Any()).ToArray();
                row.CurrentSerialAmbiguous = matchingDevices.Length > 1;
                row.CurrentSerial = matchingDevices.Length == 1 && matchingDevices[0].Device.State == "device"
                    ? matchingDevices[0].Device.Serial
                    : null;
                if (row.State == "ONLINE")
                {
                    startRequestedKeys.Remove(row.Key);
                    // Deep process/activity/ANR inspection issues several costly dumpsys
                    // calls. Keep discovery light while the master auto switch is OFF.
                    if (row.Selected)
                    {
                        if (IsRuntimeCheckDue(row.Key))
                            await QueueRuntimeCheckAsync(row);
                        await DispatchEnabledActivitiesAsync(row);
                    }
                }
                else if (row.State == "OFFLINE")
                {
                    SetRuntimeStatus(row, new GameRuntimeSnapshot(
                        GameRuntimeState.Disconnected, null, null, false, "Giả lập mất kết nối ADB."));
                    await EnsureRequestedEmulatorStartedAsync(row);
                }
                else if (row.State == "UNRESPONSIVE")
                {
                    SetRuntimeStatus(row, new GameRuntimeSnapshot(
                        GameRuntimeState.AdbUnresponsive, null, null, false,
                        "ADB không phản hồi; tạm dừng thao tác game."));
                }
                else
                {
                    SetRuntimeStatus(row, new GameRuntimeSnapshot(
                        GameRuntimeState.Disconnected, null, null, false, $"ADB chưa sẵn sàng ({row.State})."));
                }
            }).ToArray();
            await Task.WhenAll(checks);
            if (shuttingDown) return;

            var previousActive = activeDeviceKey;
            if (activeDeviceKey is not null && rows.All(r => r.Key != activeDeviceKey))
            {
                activeDeviceKey = null;
            }

            if (previousActive != activeDeviceKey)
            {
                UpdateActiveDeviceBadge();
                leftListPanel.Invalidate();
                if (activeLeftPanelTab == LeftPanelTab.Configuration) RebuildConfigurationPanel();
                RenderActiveLogs();
            }

            if (BuildDeviceListSignature() != listSignatureBefore)
            {
                deviceListPanel.Invalidate();
                UpdateCount();
            }

            titleBar?.SetAdbBadge($"ADB · {DateTime.Now:HH:mm:ss}", DarkPalette.OnlineBlue);

            lastAdbError = null;

            var onlineCount = rows.Count(row => row.State == "ONLINE");
            var unresponsiveCount = rows.Count(row => row.State == "UNRESPONSIVE");
            var summary = unresponsiveCount == 0
                ? $"đã kết nối {onlineCount} giả lập."
                : $"đã kết nối {onlineCount} giả lập · {unresponsiveCount} không phản hồi.";
            if (summary != lastDeviceSummary)
            {
                AddLog("ADB: " + summary);
                lastDeviceSummary = summary;
            }
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or Win32Exception or JsonException)
        {
            titleBar?.SetAdbBadge("ADB không phản hồi", DarkPalette.AccentRed);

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
        public DateTimeOffset? LastAnrCheckUtc { get; set; }
    }
}
