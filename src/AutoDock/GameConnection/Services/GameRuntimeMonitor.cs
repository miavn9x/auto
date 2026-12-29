using System.ComponentModel;

namespace AutoDock.GameConnection.Services;

public enum GameRuntimeState
{
    Running,
    Launching,
    Stopped,
    NotInstalled,
    Disconnected,
    AdbUnresponsive,
    AmbiguousSerial,
    AnrRecorded,
    Unknown
}

public sealed record GameRuntimeSnapshot(
    GameRuntimeState State,
    string? Serial,
    string? ProcessId,
    bool IsForeground,
    string Message);

/// <summary>Checks package process, foreground activity, ADB reachability, and a matching Android ANR record.</summary>
public sealed class GameRuntimeMonitor(string adbPath)
{
    private readonly AdbCommandRunner adb = new(adbPath);
    private readonly SemaphoreSlim gate = new(2, 2);

    public Task<GameRuntimeSnapshot> CheckAsync(
        string serial,
        bool gameInstalled,
        CancellationToken cancellationToken = default) =>
        CheckAsync(serial, gameInstalled, includeAnrCheck: true, cancellationToken);

    public async Task<GameRuntimeSnapshot> CheckAsync(
        string serial,
        bool gameInstalled,
        bool includeAnrCheck,
        CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (!gameInstalled)
                return Snapshot(GameRuntimeState.NotInstalled, serial, null, false,
                    $"Chưa cài game trên {serial}.");

            var process = await adb.RunAsync(
                ["-s", serial, "shell", "pidof", AdbDeviceService.GamePackage],
                TimeSpan.FromSeconds(5), cancellationToken);
            if (IsDeviceTransportError(process))
                return Snapshot(GameRuntimeState.Disconnected, serial, null, false,
                    $"Mất kết nối ADB tới {serial}: {process.Error.Trim()}");
            var processId = process.Output.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(value => value.All(char.IsDigit));
            if (string.IsNullOrWhiteSpace(processId))
                return Snapshot(GameRuntimeState.Stopped, serial, null, false,
                    $"Game đã thoát hoặc chưa chạy trên {serial}.");

            var activity = await adb.RunAsync(
                ["-s", serial, "shell", "dumpsys", "activity", "activities"],
                TimeSpan.FromSeconds(8), cancellationToken);
            if (IsDeviceTransportError(activity))
                return Snapshot(GameRuntimeState.Disconnected, serial, processId, false,
                    $"Mất kết nối ADB tới {serial}: {activity.Error.Trim()}");
            var resumedLine = activity.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(line => line.Contains("mResumedActivity:", StringComparison.Ordinal));
            var isForeground = resumedLine?.Contains(AdbDeviceService.GamePackage, StringComparison.OrdinalIgnoreCase) == true;

            var matchingAnr = false;
            if (includeAnrCheck)
            {
                var anr = await adb.RunAsync(
                    ["-s", serial, "shell", "dumpsys", "activity", "lastanr"],
                    TimeSpan.FromSeconds(5), cancellationToken);
                var anrPid = anr.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                    .Select(line => line.Trim())
                    .Where(line => line.StartsWith("PID:", StringComparison.OrdinalIgnoreCase))
                    .Select(line => line.Split(':', 2).Last().Trim())
                    .FirstOrDefault();
                matchingAnr = anr.Output.Contains(AdbDeviceService.GamePackage, StringComparison.OrdinalIgnoreCase) &&
                              anrPid == processId;
            }
            if (matchingAnr)
                return Snapshot(GameRuntimeState.AnrRecorded, serial, processId, isForeground,
                    $"Game bị treo (ANR) trên {serial}.");

            var foreground = isForeground ? "đang chạy" : "đang chạy nền";
            return Snapshot(GameRuntimeState.Running, serial, processId, isForeground,
                $"Game {foreground} trên {serial}.");
        }
        catch (TimeoutException ex)
        {
            return Snapshot(GameRuntimeState.AdbUnresponsive, null, null, false,
                "ADB không phản hồi; giả lập có thể đang treo: " + ex.Message);
        }
        catch (FileNotFoundException)
        {
            return Snapshot(GameRuntimeState.Unknown, null, null, false, "Không tìm thấy ADB của BlueStacks.");
        }
        catch (IOException ex)
        {
            return Snapshot(GameRuntimeState.Unknown, null, null, false, "Không đọc được trạng thái game: " + ex.Message);
        }
        catch (Win32Exception ex)
        {
            return Snapshot(GameRuntimeState.Unknown, null, null, false, "Không chạy được ADB: " + ex.Message);
        }
        finally
        {
            gate.Release();
        }
    }

    private static GameRuntimeSnapshot Snapshot(
        GameRuntimeState state,
        string? serial,
        string? processId,
        bool isForeground,
        string message) => new(state, serial, processId, isForeground, message);

    private static bool IsDeviceTransportError(AdbCommandResult result)
    {
        if (result.ExitCode == 0) return false;
        var error = result.Error + " " + result.Output;
        return error.Contains("device offline", StringComparison.OrdinalIgnoreCase) ||
               error.Contains("device not found", StringComparison.OrdinalIgnoreCase) ||
               error.Contains("no devices/emulators found", StringComparison.OrdinalIgnoreCase) ||
               error.Contains("unauthorized", StringComparison.OrdinalIgnoreCase);
    }
}
