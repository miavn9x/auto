using System.ComponentModel;

namespace AutoDock.GameConnection.Services;

public sealed record GameLaunchResult(bool Succeeded, string Message, string? Serial);

/// <summary>Opens or recovers only the verified game activity on one saved ADB serial.</summary>
public sealed class GameLaunchService(string adbPath)
{
    private const string GameActivity = "com.cocos.game.AppActivity";
    private readonly AdbCommandRunner adb = new(adbPath);
    private readonly AdbDeviceService devices = new(adbPath);

    public async Task<GameLaunchResult> OpenInstalledGameAsync(
        IReadOnlyCollection<string> knownSerials,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var target = await ResolveInstalledTargetAsync(knownSerials, cancellationToken);
            if (target.Error is not null) return Failed(target.Error, target.Serial);
            return await StartComponentAsync(target.Serial!, cancellationToken);
        }
        catch (Exception ex) when (ex is FileNotFoundException or TimeoutException or IOException or Win32Exception)
        {
            return Failed("ADB không mở được game: " + ex.Message, null);
        }
    }

    public async Task<GameLaunchResult> RecoverAfterAnrAsync(
        IReadOnlyCollection<string> knownSerials,
        string expectedProcessId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var target = await ResolveInstalledTargetAsync(knownSerials, cancellationToken);
            if (target.Error is not null) return Failed(target.Error, target.Serial);

            var serial = target.Serial!;
            var current = await adb.RunAsync(
                ["-s", serial, "shell", "pidof", AdbDeviceService.GamePackage],
                TimeSpan.FromSeconds(5), cancellationToken);
            var currentPid = current.Output.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (currentPid != expectedProcessId)
                return Failed($"Game PID đã đổi trên {serial}; bỏ qua khởi động lại để tránh dừng tiến trình mới.", serial);

            var stop = await adb.RunAsync(
                ["-s", serial, "shell", "am", "force-stop", AdbDeviceService.GamePackage],
                TimeSpan.FromSeconds(6), cancellationToken);
            if (stop.ExitCode != 0)
                return Failed($"Android không dừng được game đang ANR trên {serial}: {stop.Error.Trim()}", serial);

            var result = await StartComponentAsync(serial, cancellationToken);
            return result.Succeeded
                ? result with { Message = $"Đã khởi động lại game sau ANR trên {serial}." }
                : result;
        }
        catch (Exception ex) when (ex is FileNotFoundException or TimeoutException or IOException or Win32Exception)
        {
            return Failed("ADB không phục hồi được game bị ANR: " + ex.Message, null);
        }
    }

    private async Task<(string? Serial, string? Error)> ResolveInstalledTargetAsync(
        IReadOnlyCollection<string> knownSerials,
        CancellationToken cancellationToken)
    {
        var connections = await devices.FindKnownConnectionsAsync(knownSerials, cancellationToken);
        var online = connections.Where(device => device.State == "device")
            .Select(device => device.Serial)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (online.Length == 0)
            return (null, "ADB chưa xác nhận serial online thuộc giả lập đã lưu; chưa mở game.");
        if (online.Length > 1)
            return (null, "Có nhiều serial online khớp giả lập đã lưu; chưa mở để tránh nhầm instance.");

        var serial = online[0];
        var package = await adb.RunAsync(
            ["-s", serial, "shell", "pm", "path", AdbDeviceService.GamePackage],
            TimeSpan.FromSeconds(6), cancellationToken);
        if (package.ExitCode != 0 || !package.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Any(line => line.TrimStart().StartsWith("package:", StringComparison.OrdinalIgnoreCase)))
        {
            return (serial, $"Không tìm thấy game ({AdbDeviceService.GamePackage}) trên {serial}.");
        }

        return (serial, null);
    }

    private async Task<GameLaunchResult> StartComponentAsync(string serial, CancellationToken cancellationToken)
    {
        var component = $"{AdbDeviceService.GamePackage}/{GameActivity}";
        var launch = await adb.RunAsync(
            ["-s", serial, "shell", "am", "start", "-W", "-n", component],
            TimeSpan.FromSeconds(20), cancellationToken);
        var activityConfirmed = launch.Output.Contains("Status: ok", StringComparison.OrdinalIgnoreCase) &&
                                launch.Output.Contains(component, StringComparison.OrdinalIgnoreCase);
        if (launch.ExitCode != 0 || !activityConfirmed)
        {
            var details = string.Join(" ", new[] { launch.Output.Trim(), launch.Error.Trim() }
                .Where(value => value.Length > 0));
            return Failed($"Android chưa xác nhận mở {component} trên {serial}. {details}".Trim(), serial);
        }

        return new GameLaunchResult(true, $"Đã mở game trên {serial} ({GameActivity}).", serial);
    }

    private static GameLaunchResult Failed(string message, string? serial) => new(false, message, serial);
}
