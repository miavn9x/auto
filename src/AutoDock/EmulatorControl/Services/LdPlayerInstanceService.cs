using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using AutoDock.EmulatorControl.Models;
using AutoDock.GameConnection.Services;

namespace AutoDock.EmulatorControl.Services;

/// <summary>Controls one LDPlayer instance only after its name maps to the requested ADB serial.</summary>
public sealed class LdPlayerInstanceService
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(120);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    private readonly string? consolePath;
    private readonly AdbDeviceService devices;

    public LdPlayerInstanceService(string adbPath)
    {
        devices = new AdbDeviceService(adbPath);
        var directory = Path.GetDirectoryName(adbPath);
        if (string.IsNullOrWhiteSpace(directory)) return;

        consolePath = new[] { "ldconsole.exe", "dnconsole.exe" }
            .Select(name => Path.Combine(directory, name))
            .FirstOrDefault(File.Exists);
    }

    public async Task<string?> ResolveInstanceNameAsync(
        IEnumerable<string> serials,
        CancellationToken cancellationToken = default)
    {
        var mappings = await ReadInstanceMappingsAsync(cancellationToken);
        return ResolveInstanceName(serials, mappings);
    }

    public async Task<IReadOnlyDictionary<string, string[]>> ReadInstanceMappingsAsync(
        CancellationToken cancellationToken = default)
    {
        if (consolePath is null) return new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        var names = await ListInstanceNamesAsync(cancellationToken);
        return await ReadMappingsForNamesAsync(names, cancellationToken);
    }

    internal async Task<IReadOnlyDictionary<string, string[]>> ReadRunningInstanceMappingsAsync(
        CancellationToken cancellationToken = default)
    {
        if (consolePath is null) return new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        string[] names;
        try
        {
            names = await ListRunningInstanceNamesAsync(cancellationToken);
        }
        catch (IOException)
        {
            // Older ldconsole builds may not support runninglist; fall back to all
            // configured instances so discovery remains usable.
            names = await ListInstanceNamesAsync(cancellationToken);
        }
        return await ReadMappingsForNamesAsync(names, cancellationToken);
    }

    private async Task<IReadOnlyDictionary<string, string[]>> ReadMappingsForNamesAsync(
        IEnumerable<string> names,
        CancellationToken cancellationToken)
    {
        var serialToNames = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
        {
            var serial = await ReadSerialAsync(name, cancellationToken);
            if (serial is null) continue;
            if (!serialToNames.TryGetValue(serial, out var matches))
            {
                matches = [];
                serialToNames.Add(serial, matches);
            }
            matches.Add(name);
        }

        return serialToNames.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToArray(),
            StringComparer.OrdinalIgnoreCase);
    }

    public static string? ResolveInstanceName(
        IEnumerable<string> serials,
        IReadOnlyDictionary<string, string[]> mappings)
    {
        var targets = serials.Where(serial => !string.IsNullOrWhiteSpace(serial))
            .Select(serial => serial.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (targets.Count == 0) return null;

        var matches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var target in targets)
        {
            if (!mappings.TryGetValue(target, out var names)) continue;
            if (names.Length != 1) return null;
            matches.Add(names[0]);
        }

        return matches.Count == 1 ? matches.Single() : null;
    }

    public async Task<EmulatorCommandResult> StartAsync(
        string? instanceName,
        IEnumerable<string> serials,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(instanceName) || consolePath is null)
            return EmulatorCommandResult.Unsupported("Không tìm thấy console LDPlayer hoặc instance chưa được ánh xạ.");

        var serialSet = serials.Where(serial => !string.IsNullOrWhiteSpace(serial))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (serialSet.Count == 0)
            return EmulatorCommandResult.Unsupported("Không có serial ADB để xác nhận đúng instance LDPlayer.");

        try
        {
            var mappedName = await ResolveInstanceNameAsync(serialSet, cancellationToken);
            if (!string.Equals(mappedName, instanceName, StringComparison.OrdinalIgnoreCase))
                return EmulatorCommandResult.Unsupported("Instance LDPlayer không còn ánh xạ duy nhất tới serial đã lưu; chưa gửi lệnh mở.");

            var current = await devices.FindKnownConnectionsAsync(serialSet, cancellationToken);
            if (current.Any(device => device.State == "device"))
                return EmulatorCommandResult.Success($"LDPlayer {instanceName} đã online qua ADB.");

            var result = await RunConsoleAsync(["launch", "--name", instanceName], cancellationToken);
            if (result.ExitCode != 0)
                return EmulatorCommandResult.Failed(FormatCommandError("Không mở được instance LDPlayer", result));

            var online = await WaitForStateAsync(serialSet, expectOnline: true, StartTimeout, cancellationToken);
            return online
                ? EmulatorCommandResult.Success($"LDPlayer {instanceName} đã online qua ADB.")
                : EmulatorCommandResult.Failed($"Đã gửi lệnh mở LDPlayer {instanceName}, nhưng ADB chưa xác nhận serial online sau {StartTimeout.TotalSeconds:0} giây.");
        }
        catch (OperationCanceledException)
        {
            return EmulatorCommandResult.Failed("Đã hủy thao tác mở LDPlayer.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception or TimeoutException or ArgumentException)
        {
            return EmulatorCommandResult.Failed("Không mở được LDPlayer: " + ex.Message);
        }
    }

    public async Task<EmulatorCommandResult> StopAsync(
        string? instanceName,
        IEnumerable<string> serials,
        CancellationToken cancellationToken = default)
    {
        var serialSet = serials.Where(serial => !string.IsNullOrWhiteSpace(serial))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(instanceName) || consolePath is null || serialSet.Count == 0)
            return EmulatorCommandResult.Unsupported("Không có instance LDPlayer và serial duy nhất để xác nhận; chưa gửi lệnh tắt.");

        try
        {
            var mappedName = await ResolveInstanceNameAsync(serialSet, cancellationToken);
            if (!string.Equals(mappedName, instanceName, StringComparison.OrdinalIgnoreCase))
                return EmulatorCommandResult.Unsupported("Instance LDPlayer không còn ánh xạ duy nhất tới serial đã lưu; chưa gửi lệnh tắt.");

            var result = await RunConsoleAsync(["quit", "--name", instanceName], cancellationToken);
            if (result.ExitCode != 0)
                return EmulatorCommandResult.Failed(FormatCommandError("Không tắt được instance LDPlayer", result));

            var stopped = await WaitForStateAsync(serialSet, expectOnline: false, StopTimeout, cancellationToken);
            return stopped
                ? EmulatorCommandResult.Success($"LDPlayer {instanceName} đã ngắt serial ADB.")
                : EmulatorCommandResult.Failed($"Đã gửi lệnh tắt LDPlayer {instanceName}, nhưng serial vẫn online sau {StopTimeout.TotalSeconds:0} giây.");
        }
        catch (OperationCanceledException)
        {
            return EmulatorCommandResult.Failed("Đã hủy thao tác tắt LDPlayer.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception or TimeoutException or ArgumentException)
        {
            return EmulatorCommandResult.Failed("Không tắt được LDPlayer: " + ex.Message);
        }
    }

    public async Task<EmulatorCommandResult> RestartAsync(
        string? instanceName,
        IEnumerable<string> serials,
        CancellationToken cancellationToken = default)
    {
        var serialSet = serials.ToArray();
        var stopped = await StopAsync(instanceName, serialSet, cancellationToken);
        if (!stopped.Succeeded) return stopped;
        return await StartAsync(instanceName, serialSet, cancellationToken);
    }

    private async Task<string[]> ListInstanceNamesAsync(CancellationToken cancellationToken)
    {
        if (consolePath is null) return [];
        var result = await RunConsoleAsync(["list"], cancellationToken);
        if (result.ExitCode != 0)
            throw new IOException(FormatCommandError("Không liệt kê được instance LDPlayer", result));

        return ParseInstanceNames(result.Output);
    }

    private async Task<string[]> ListRunningInstanceNamesAsync(CancellationToken cancellationToken)
    {
        if (consolePath is null) return [];
        var result = await RunConsoleAsync(["runninglist"], cancellationToken);
        if (result.ExitCode != 0)
            throw new IOException(FormatCommandError("Không liệt kê được instance LDPlayer đang chạy", result));

        return ParseInstanceNames(result.Output);
    }

    private static string[] ParseInstanceNames(string output) =>
        output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.Contains("failed", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private async Task<string?> ReadSerialAsync(string instanceName, CancellationToken cancellationToken)
    {
        if (consolePath is null) return null;
        var result = await RunConsoleAsync(["adb", "--name", instanceName, "--command", "get-serialno"], cancellationToken);
        if (result.ExitCode != 0) return null;

        return result.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .LastOrDefault(line => line.Length > 0 && !line.StartsWith('*'));
    }

    private async Task<bool> WaitForStateAsync(
        IReadOnlySet<string> serials,
        bool expectOnline,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var connections = await devices.FindKnownConnectionsAsync(serials, cancellationToken);
            var isOnline = connections.Any(device => device.State == "device");
            var isOffline = connections.All(device => device.State is "offline");
            if (expectOnline && isOnline) return true;
            if (!expectOnline && isOffline) return true;
            if (DateTimeOffset.UtcNow >= deadline) return false;
            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private async Task<ConsoleResult> RunConsoleAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (consolePath is null || !File.Exists(consolePath))
            throw new FileNotFoundException("Không tìm thấy ldconsole.exe/dnconsole.exe cạnh adb.exe của LDPlayer.", consolePath);

        var startInfo = new ProcessStartInfo(consolePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = startInfo };
        process.Start();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CommandTimeout);
        try
        {
            var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return new ConsoleResult(process.ExitCode, await outputTask, await errorTask);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { }
            throw;
        }
    }

    private static string FormatCommandError(string message, ConsoleResult result)
    {
        var detail = string.Join(" ", new[] { result.Error.Trim(), result.Output.Trim() }
            .Where(value => value.Length > 0));
        return detail.Length == 0 ? message + "." : message + ": " + detail;
    }

    private sealed record ConsoleResult(int ExitCode, string Output, string Error);
}
