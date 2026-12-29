using System.Diagnostics;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using AutoDock.EmulatorControl.Models;
using AutoDock.GameConnection.Services;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("AutoDock.Tests")]

namespace AutoDock.EmulatorControl.Services;

public sealed class BlueStacksInstanceService
{
    private readonly string playerPath;
    private readonly string configPath;
    private readonly string? adbPath;
    private readonly Func<CancellationToken, Task<AdbProbeResult>> readAdbStatesAsync;
    private readonly Func<string, int[]> findRunningPlayerProcessIds;
    private readonly Func<int, CancellationToken, Task> terminatePlayerProcessAsync;
    private readonly TimeSpan stopConfirmationTimeout;
    private readonly TimeSpan stopPollInterval;

    public BlueStacksInstanceService() : this(null)
    {
    }

    public BlueStacksInstanceService(string? adbPath)
    {
        var installDirectory = ReadRegistryValue("InstallDir") ?? @"C:\Program Files\BlueStacks_nxt\";
        var dataDirectory = ReadRegistryValue("DataDir");
        playerPath = Path.Combine(installDirectory, "HD-Player.exe");
        configPath = FindConfigPath(dataDirectory, installDirectory);
        this.adbPath = string.IsNullOrWhiteSpace(adbPath) ? null : adbPath;
        readAdbStatesAsync = ReadAdbStatesAsync;
        findRunningPlayerProcessIds = FindRunningPlayerProcessIds;
        terminatePlayerProcessAsync = TerminatePlayerProcessAsync;
        stopConfirmationTimeout = TimeSpan.FromSeconds(25);
        stopPollInterval = TimeSpan.FromSeconds(1);
    }

    internal BlueStacksInstanceService(
        string playerPath,
        string configPath,
        Func<CancellationToken, Task<AdbProbeResult>> readAdbStatesAsync,
        Func<string, int[]> findRunningPlayerProcessIds,
        Func<int, CancellationToken, Task> terminatePlayerProcessAsync,
        TimeSpan stopConfirmationTimeout,
        TimeSpan stopPollInterval)
    {
        this.playerPath = playerPath;
        this.configPath = configPath;
        this.adbPath = null;
        this.readAdbStatesAsync = readAdbStatesAsync;
        this.findRunningPlayerProcessIds = findRunningPlayerProcessIds;
        this.terminatePlayerProcessAsync = terminatePlayerProcessAsync;
        this.stopConfirmationTimeout = stopConfirmationTimeout;
        this.stopPollInterval = stopPollInterval;
    }

    public string? ResolveInstanceName(IEnumerable<string> serials)
    {
        var instances = ReadInstances();
        var matches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var serial in serials)
        {
            var mapped = instances.Where(instance => SerialMapsToInstance(serial, instance)).ToArray();
            if (mapped.Length == 1) matches.Add(mapped[0].Name);
        }
        return matches.Count == 1 ? matches.Single() : null;
    }

    public EmulatorCommandResult Start(string? instanceName)
    {
        if (string.IsNullOrWhiteSpace(instanceName))
            return EmulatorCommandResult.Unsupported("Không ánh xạ được serial đã lưu tới một instance BlueStacks duy nhất.");

        try
        {
            if (!File.Exists(playerPath))
                return EmulatorCommandResult.Unsupported("Không tìm thấy HD-Player.exe trong thư mục BlueStacks.");
            if (!ReadInstances().Any(instance => instance.Name.Equals(instanceName, StringComparison.OrdinalIgnoreCase)))
                return EmulatorCommandResult.Unsupported("Instance không còn trong bluestacks.conf; chưa gửi lệnh mở.");

            var startInfo = new ProcessStartInfo(playerPath)
            {
                UseShellExecute = false,
                CreateNoWindow = false
            };
            startInfo.ArgumentList.Add("--instance");
            startInfo.ArgumentList.Add(instanceName);
            using var process = Process.Start(startInfo);
            if (process is null) return EmulatorCommandResult.Failed("BlueStacks không nhận lệnh mở instance.");
            return EmulatorCommandResult.Success($"Đã gửi lệnh mở instance {instanceName}; đang chờ ADB nhận thiết bị.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            return EmulatorCommandResult.Failed("Không mở được instance BlueStacks: " + ex.Message);
        }
    }

    public async Task<EmulatorCommandResult> StopAsync(
        string? instanceName,
        IEnumerable<string> serials,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(instanceName))
            return EmulatorCommandResult.Unsupported("Không ánh xạ được dòng này tới một instance BlueStacks duy nhất.");

        var targetSerials = serials.Where(serial => !string.IsNullOrWhiteSpace(serial))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (targetSerials.Count == 0)
            return EmulatorCommandResult.Unsupported("Dòng này chưa có serial ADB để xác nhận đúng instance.");

        int? targetedProcessId = null;
        int? terminatedProcessId = null;
        try
        {
            if (!File.Exists(playerPath))
                return EmulatorCommandResult.Unsupported("Không tìm thấy HD-Player.exe trong thư mục BlueStacks.");
            var instances = ReadInstances();
            var instance = instances.SingleOrDefault(candidate =>
                candidate.Name.Equals(instanceName, StringComparison.OrdinalIgnoreCase));
            if (instance is null)
                return EmulatorCommandResult.Unsupported("Instance không còn trong bluestacks.conf; chưa gửi lệnh tắt.");

            var mappedSerials = targetSerials.Where(serial =>
            {
                var mapped = instances.Where(candidate => SerialMapsToInstance(serial, candidate)).ToArray();
                return mapped.Length == 1 && mapped[0].Name.Equals(instanceName, StringComparison.OrdinalIgnoreCase);
            }).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (mappedSerials.Count == 0)
                return EmulatorCommandResult.Unsupported("Serial đã lưu không ánh xạ duy nhất tới instance này; chưa gửi lệnh tắt.");

            cancellationToken.ThrowIfCancellationRequested();
            var processIds = findRunningPlayerProcessIds(instanceName).Distinct().ToArray();
            var adbProbe = await readAdbStatesAsync(cancellationToken);
            var decision = BlueStacksStopPolicy.DecideBeforeStop(instanceName, mappedSerials, processIds, adbProbe);
            switch (decision.Action)
            {
                case StopAction.RejectAmbiguousProcesses:
                case StopAction.RejectNoProcessWithSerialPresent:
                case StopAction.RejectNoProcessAdbUnavailable:
                    return EmulatorCommandResult.Failed(decision.Message);
                case StopAction.AlreadyStopped:
                    return EmulatorCommandResult.Success(decision.Message);
                case StopAction.TerminateVerifiedProcess:
                    break;
                default:
                    return EmulatorCommandResult.Failed("Không xác định được hành động tắt giả lập an toàn.");
            }

            targetedProcessId = decision.ProcessId;
            await terminatePlayerProcessAsync(decision.ProcessId, cancellationToken);
            terminatedProcessId = decision.ProcessId;

            var deadline = DateTimeOffset.UtcNow.Add(stopConfirmationTimeout);
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var probe = await readAdbStatesAsync(cancellationToken);
                var confirmation = BlueStacksStopPolicy.EvaluateConfirmation(
                    instanceName,
                    decision.ProcessId,
                    mappedSerials,
                    probe,
                    DateTimeOffset.UtcNow >= deadline);
                if (confirmation.Outcome == StopConfirmationOutcome.ConfirmedStopped)
                    return EmulatorCommandResult.Success(confirmation.Message);
                if (confirmation.Outcome != StopConfirmationOutcome.WaitForConfirmation)
                    return EmulatorCommandResult.Failed(confirmation.Message);
                await Task.Delay(stopPollInterval, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            if (terminatedProcessId is int terminatedId)
            {
                return EmulatorCommandResult.Failed(
                    $"Đã dừng tiến trình HD-Player của {instanceName} (PID {terminatedId}) nhưng đã hủy trước khi ADB xác nhận serial đã ngắt.");
            }
            if (targetedProcessId is int targetedId)
            {
                return EmulatorCommandResult.Failed(
                    $"Đã hủy khi đang dừng tiến trình HD-Player của {instanceName} (PID {targetedId}); chưa xác nhận serial đã ngắt.");
            }
            return EmulatorCommandResult.Failed("Đã hủy chờ xác nhận trạng thái giả lập.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception or TimeoutException or ArgumentException)
        {
            if (terminatedProcessId is int terminatedId)
            {
                return EmulatorCommandResult.Failed(
                    $"Đã dừng tiến trình HD-Player của {instanceName} (PID {terminatedId}) nhưng chưa xác nhận được serial đã ngắt: {ex.Message}");
            }
            if (targetedProcessId is int targetedId)
            {
                return EmulatorCommandResult.Failed(
                    $"Không tắt được tiến trình HD-Player của {instanceName} (PID {targetedId}): {ex.Message}");
            }
            return EmulatorCommandResult.Failed("Không tắt được instance BlueStacks: " + ex.Message);
        }
    }

    public async Task<EmulatorCommandResult> RestartAsync(
        string? instanceName,
        IEnumerable<string> serials,
        CancellationToken cancellationToken = default)
    {
        var stopped = await StopAsync(instanceName, serials, cancellationToken);
        if (!stopped.Succeeded) return stopped;

        var started = Start(instanceName);
        return started.Succeeded
            ? EmulatorCommandResult.Success($"Đã gửi lệnh khởi động lại {instanceName}; đang chờ ADB nhận thiết bị.")
            : started;
    }

    private async Task<AdbProbeResult> ReadAdbStatesAsync(CancellationToken cancellationToken)
    {
        // Probe through the single primary ADB chosen by AutoDock instead of launching
        // BlueStacks' older HD-Adb client beside it; two client versions sharing port
        // 5037 otherwise keep killing/restarting the server and drop devices.
        var probeAdbPath = adbPath ?? Path.Combine(Path.GetDirectoryName(playerPath) ?? "", "HD-Adb.exe");
        if (!File.Exists(probeAdbPath))
            return AdbProbeResult.Failed("Không tìm thấy ADB để đọc trạng thái BlueStacks.");

        cancellationToken.ThrowIfCancellationRequested();
        Process? process = null;
        try
        {
            var startInfo = new ProcessStartInfo(probeAdbPath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add("devices");
            process = new Process { StartInfo = startInfo };
            process.Start();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
                var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
                await process.WaitForExitAsync(timeout.Token);
                var output = await stdout;
                var error = await stderr;
                if (process.ExitCode != 0)
                    return AdbProbeResult.Failed("ADB devices lỗi: " + error.Trim());
                return AdbProbeResult.Success(ParseAdbStates(output));
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return AdbProbeResult.TimedOut("ADB không phản hồi trong 5 giây.");
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception or ArgumentException)
        {
            return AdbProbeResult.Failed("Không đọc được trạng thái ADB: " + ex.Message);
        }
        finally
        {
            TerminateChildProcess(process);
        }
    }

    internal static Dictionary<string, string> ParseAdbStates(string output)
    {
        var states = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var connection in AdbDeviceService.ParseConnections(output))
            states[connection.Serial] = connection.State;
        return states;
    }

    private async Task TerminatePlayerProcessAsync(int processId, CancellationToken cancellationToken)
    {
        using var playerProcess = Process.GetProcessById(processId);
        if (!playerProcess.HasExited) playerProcess.Kill();
        await playerProcess.WaitForExitAsync(cancellationToken);
    }

    private static void TerminateChildProcess(Process? process)
    {
        if (process is null) return;
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(1000);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
        {
        }
        finally
        {
            process.Dispose();
        }
    }

    private IReadOnlyList<BlueStacksInstance> ReadInstances()
    {
        if (!File.Exists(configPath)) return [];

        var instances = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadLines(configPath))
        {
            if (!line.StartsWith("bst.instance.", StringComparison.Ordinal)) continue;
            var remainder = line[13..];
            var propertySeparator = remainder.IndexOf('.');
            if (propertySeparator <= 0) continue;
            var name = remainder[..propertySeparator];
            var assignment = remainder[(propertySeparator + 1)..];
            var valueSeparator = assignment.IndexOf('=');
            if (valueSeparator <= 0 || assignment[..valueSeparator] != "adb_port" ||
                !TryReadQuotedInt(line, out var port)) continue;
            instances[name] = port;
        }
        return instances.Select(pair => new BlueStacksInstance(pair.Key, pair.Value)).ToArray();
    }

    private int[] FindRunningPlayerProcessIds(string instanceName)
    {
        var expectedPlayerPath = Path.GetFullPath(playerPath);
        var processIds = new List<int>();
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(playerPath)))
        {
            using (process)
            {
                try
                {
                    var commandLine = NativeProcessCommandLine.Read(process.Id);
                    if (CommandLineTargetsInstance(commandLine, expectedPlayerPath, instanceName))
                        processIds.Add(process.Id);
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or NotSupportedException or ArgumentException)
                {
                    // An unreadable process is never treated as a match.
                }
            }
        }
        return processIds.ToArray();
    }

    private static bool CommandLineTargetsInstance(string commandLine, string expectedPlayerPath, string instanceName)
    {
        var arguments = NativeProcessCommandLine.SplitArguments(commandLine);
        if (arguments.Length < 3 ||
            !Path.GetFullPath(arguments[0]).Equals(expectedPlayerPath, StringComparison.OrdinalIgnoreCase))
            return false;

        for (var index = 0; index < arguments.Length - 1; index++)
        {
            if (arguments[index].Equals("--instance", StringComparison.OrdinalIgnoreCase) &&
                arguments[index + 1].Equals(instanceName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool SerialMapsToInstance(string serial, BlueStacksInstance instance)
    {
        return TryReadPort(serial, out var port, out var isEmulatorSerial) &&
            (instance.AdbPort == port || (isEmulatorSerial && instance.AdbPort == port + 1));
    }

    private static bool TryReadPort(string serial, out int port, out bool isEmulatorSerial)
    {
        port = 0;
        isEmulatorSerial = false;
        var value = serial.Trim();
        var emulatorPrefix = "emulator-";
        if (value.StartsWith(emulatorPrefix, StringComparison.OrdinalIgnoreCase))
        {
            isEmulatorSerial = true;
            return int.TryParse(value[emulatorPrefix.Length..], out port);
        }

        var colon = value.LastIndexOf(':');
        return colon >= 0 && int.TryParse(value[(colon + 1)..], out port);
    }

    private static bool TryReadQuotedInt(string line, out int value)
    {
        value = 0;
        var equals = line.IndexOf('=');
        if (equals < 0) return false;
        return int.TryParse(line[(equals + 1)..].Trim().Trim('"'), out value);
    }

    private static string? ReadRegistryValue(string name)
    {
        if (!OperatingSystem.IsWindows()) return null;

        foreach (var keyPath in new[] { @"SOFTWARE\BlueStacks_nxt", @"SOFTWARE\WOW6432Node\BlueStacks_nxt" })
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(keyPath);
                if (key?.GetValue(name) is string value && !string.IsNullOrWhiteSpace(value)) return value;
            }
            catch (Exception ex) when (ex is SecurityException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                // Try the other registry view / fallback install directory.
            }
        }
        return null;
    }

    private static string FindConfigPath(string? dataDirectory, string installDirectory)
    {
        var normalizedDataDirectory = dataDirectory?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var dataParentDirectory = string.IsNullOrWhiteSpace(normalizedDataDirectory)
            ? null
            : Directory.GetParent(normalizedDataDirectory)?.FullName;
        var candidates = new[]
        {
            string.IsNullOrWhiteSpace(normalizedDataDirectory) ? null : Path.Combine(normalizedDataDirectory, "bluestacks.conf"),
            string.IsNullOrWhiteSpace(dataParentDirectory) ? null : Path.Combine(dataParentDirectory, "bluestacks.conf"),
            Path.Combine(installDirectory, "bluestacks.conf"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "BlueStacks_nxt", "bluestacks.conf")
        };
        return candidates.FirstOrDefault(candidate => candidate is not null && File.Exists(candidate))
            ?? candidates.First(candidate => candidate is not null)!;
    }

    private static class NativeProcessCommandLine
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct UnicodeString
        {
            public ushort Length;
            public ushort MaximumLength;
            public IntPtr Buffer;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LocalFree(IntPtr memory);

        [DllImport("ntdll.dll")]
        private static extern int NtQueryInformationProcess(
            IntPtr process,
            int processInformationClass,
            IntPtr processInformation,
            int processInformationLength,
            out int returnLength);

        [DllImport("shell32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CommandLineToArgvW(string commandLine, out int argumentCount);

        public static string Read(int processId)
        {
            const uint processQueryLimitedInformation = 0x1000;
            const int processCommandLineInformation = 60;
            var process = OpenProcess(processQueryLimitedInformation, false, processId);
            if (process == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());

            try
            {
                _ = NtQueryInformationProcess(process, processCommandLineInformation, IntPtr.Zero, 0, out var requiredLength);
                if (requiredLength <= 0) throw new IOException("Không đọc được kích thước command line của HD-Player.");
                var buffer = Marshal.AllocHGlobal(requiredLength);
                try
                {
                    var status = NtQueryInformationProcess(process, processCommandLineInformation, buffer, requiredLength, out _);
                    if (status < 0) throw new IOException($"Windows không đọc được command line của HD-Player (0x{status:X8}).");
                    var commandLine = Marshal.PtrToStructure<UnicodeString>(buffer);
                    return Marshal.PtrToStringUni(commandLine.Buffer, commandLine.Length / sizeof(char)) ?? "";
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            finally
            {
                _ = CloseHandle(process);
            }
        }

        public static string[] SplitArguments(string commandLine)
        {
            var argumentVector = CommandLineToArgvW(commandLine, out var argumentCount);
            if (argumentVector == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                var arguments = new string[argumentCount];
                for (var index = 0; index < argumentCount; index++)
                    arguments[index] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(argumentVector, index * IntPtr.Size)) ?? "";
                return arguments;
            }
            finally
            {
                _ = LocalFree(argumentVector);
            }
        }
    }

    private sealed record BlueStacksInstance(string Name, int AdbPort);
}

internal enum AdbProbeStatus
{
    Succeeded,
    TimedOut,
    Failed
}

internal sealed record AdbProbeResult(
    AdbProbeStatus Status,
    IReadOnlyDictionary<string, string> States,
    string Diagnostic)
{
    private static readonly IReadOnlyDictionary<string, string> EmptyStates =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public bool Succeeded => Status == AdbProbeStatus.Succeeded;

    public static AdbProbeResult Success(IReadOnlyDictionary<string, string> states) =>
        new(AdbProbeStatus.Succeeded, states, string.Empty);

    public static AdbProbeResult TimedOut(string diagnostic) =>
        new(AdbProbeStatus.TimedOut, EmptyStates, diagnostic);

    public static AdbProbeResult Failed(string diagnostic) =>
        new(AdbProbeStatus.Failed, EmptyStates, diagnostic);
}

internal enum StopAction
{
    RejectAmbiguousProcesses,
    AlreadyStopped,
    RejectNoProcessWithSerialPresent,
    RejectNoProcessAdbUnavailable,
    TerminateVerifiedProcess
}

internal sealed record StopDecision(StopAction Action, int ProcessId, string Message);

internal enum StopConfirmationOutcome
{
    ConfirmedStopped,
    WaitForConfirmation,
    FailedStillPresent,
    FailedAdbUnavailable
}

internal sealed record StopConfirmationResult(StopConfirmationOutcome Outcome, string Message);

internal static class BlueStacksStopPolicy
{
    public static StopDecision DecideBeforeStop(
        string instanceName,
        IReadOnlyCollection<string> mappedSerials,
        IReadOnlyCollection<int> matchingProcessIds,
        AdbProbeResult adbProbe)
    {
        if (matchingProcessIds.Count > 1)
        {
            return new StopDecision(
                StopAction.RejectAmbiguousProcesses,
                0,
                $"Tìm thấy nhiều tiến trình HD-Player cho {instanceName}; không tắt để tránh nhầm instance.");
        }

        if (matchingProcessIds.Count == 1)
        {
            var processId = matchingProcessIds.First();
            return new StopDecision(
                StopAction.TerminateVerifiedProcess,
                processId,
                $"Xác minh được duy nhất tiến trình HD-Player của {instanceName} (PID {processId}); tiến hành dừng.");
        }

        if (!adbProbe.Succeeded)
        {
            return new StopDecision(
                StopAction.RejectNoProcessAdbUnavailable,
                0,
                $"Không tìm thấy tiến trình HD-Player khớp chính xác cho {instanceName} và ADB chưa xác nhận được trạng thái ({adbProbe.Diagnostic}); chưa tắt.");
        }

        if (mappedSerials.All(serial => !adbProbe.States.ContainsKey(serial)))
        {
            return new StopDecision(
                StopAction.AlreadyStopped,
                0,
                $"Instance {instanceName} đã tắt; ADB không còn serial của nó.");
        }

        return new StopDecision(
            StopAction.RejectNoProcessWithSerialPresent,
            0,
            $"ADB vẫn thấy {instanceName}, nhưng không tìm được tiến trình HD-Player khớp chính xác; chưa tắt.");
    }

    public static StopConfirmationResult EvaluateConfirmation(
        string instanceName,
        int processId,
        IReadOnlyCollection<string> mappedSerials,
        AdbProbeResult adbProbe,
        bool deadlineExpired)
    {
        if (adbProbe.Succeeded && mappedSerials.All(serial => !adbProbe.States.ContainsKey(serial)))
        {
            return new StopConfirmationResult(
                StopConfirmationOutcome.ConfirmedStopped,
                $"Đã tắt tiến trình đúng instance {instanceName} (PID {processId}); ADB xác nhận serial đã ngắt.");
        }

        if (!deadlineExpired)
            return new StopConfirmationResult(StopConfirmationOutcome.WaitForConfirmation, string.Empty);

        if (adbProbe.Succeeded)
        {
            return new StopConfirmationResult(
                StopConfirmationOutcome.FailedStillPresent,
                $"Đã dừng tiến trình HD-Player của {instanceName} (PID {processId}), nhưng ADB vẫn còn serial sau thời gian chờ xác nhận.");
        }

        return new StopConfirmationResult(
            StopConfirmationOutcome.FailedAdbUnavailable,
            $"Đã dừng tiến trình HD-Player của {instanceName} (PID {processId}), nhưng ADB không xác nhận được serial đã ngắt: {adbProbe.Diagnostic}");
    }
}
