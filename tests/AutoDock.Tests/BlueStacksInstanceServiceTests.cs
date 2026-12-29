using AutoDock.EmulatorControl.Models;
using AutoDock.EmulatorControl.Services;

namespace AutoDock.Tests;

internal static class BlueStacksInstanceServiceTests
{
    private static readonly string[] ValidSerials = ["emulator-5554"];

    [TestCase("B01")]
    public static void B01_PolicyRejectsAmbiguousPlayerProcesses()
    {
        var decision = BlueStacksStopPolicy.DecideBeforeStop(
            "Pie64",
            ValidSerials,
            [1111, 2222],
            AdbProbeResult.TimedOut("ADB không phản hồi trong 5 giây."));

        Check.Equal(StopAction.RejectAmbiguousProcesses, decision.Action, "multiple matching processes must not choose one");
        Check.True(decision.Message.Contains("nhiều BlueStacks", StringComparison.Ordinal), "diagnostic mentions multiple processes");
    }

    [TestCase("B02")]
    public static void B02_PolicyAllowsVerifiedPidWhenAdbTimedOut()
    {
        var decision = BlueStacksStopPolicy.DecideBeforeStop(
            "Pie64",
            ValidSerials,
            [4321],
            AdbProbeResult.TimedOut("ADB không phản hồi trong 5 giây."));

        Check.Equal(StopAction.TerminateVerifiedProcess, decision.Action, "unique verified PID may be stopped despite ADB timeout");
        Check.Equal(4321, decision.ProcessId, "target PID is the verified process");
    }

    [TestCase("B03")]
    public static void B03_PolicyRejectsWhenNoPidAndAdbTimedOut()
    {
        var decision = BlueStacksStopPolicy.DecideBeforeStop(
            "Pie64",
            ValidSerials,
            [],
            AdbProbeResult.TimedOut("ADB không phản hồi trong 5 giây."));

        Check.Equal(StopAction.RejectNoProcessAdbUnavailable, decision.Action, "no process and unavailable ADB is not success");
        Check.True(decision.Message.Contains("ADB không phản hồi trong 5 giây.", StringComparison.Ordinal), "diagnostic preserves ADB timeout");
    }

    [TestCase("B04")]
    public static void B04_PolicyReportsAlreadyStoppedWhenAdbConfirmsAbsent()
    {
        var decision = BlueStacksStopPolicy.DecideBeforeStop(
            "Pie64",
            ValidSerials,
            [],
            States(("emulator-5556", "device")));

        Check.Equal(StopAction.AlreadyStopped, decision.Action, "no PID and no mapped serial is already stopped");
    }

    [TestCase("B05")]
    public static void B05_PolicyRejectsNoPidWhileAdbStillListsSerial()
    {
        var decision = BlueStacksStopPolicy.DecideBeforeStop(
            "Pie64",
            ValidSerials,
            [],
            States(("emulator-5554", "device")));

        Check.Equal(StopAction.RejectNoProcessWithSerialPresent, decision.Action, "ADB still lists serial without matching PID");
    }

    [TestCase("B06")]
    public static void B06_ConfirmationSucceedsWhenSerialDisappeared()
    {
        var result = BlueStacksStopPolicy.EvaluateConfirmation(
            "Pie64",
            4321,
            ValidSerials,
            States(("emulator-5556", "device")),
            deadlineExpired: true);

        Check.Equal(StopConfirmationOutcome.ConfirmedStopped, result.Outcome, "serial absent confirms stop");
        Check.True(result.Message.Contains("BlueStacks Pie64", StringComparison.Ordinal), "success message names the stopped instance");
    }

    [TestCase("B07")]
    public static void B07_ConfirmationFailsOnAdbTimeoutWithClearDiagnostic()
    {
        var result = BlueStacksStopPolicy.EvaluateConfirmation(
            "Pie64",
            4321,
            ValidSerials,
            AdbProbeResult.TimedOut("ADB không phản hồi trong 5 giây."),
            deadlineExpired: true);

        Check.Equal(StopConfirmationOutcome.FailedAdbUnavailable, result.Outcome, "ADB timeout after kill is not success");
        Check.True(result.Message.Contains("BlueStacks Pie64", StringComparison.Ordinal), "diagnostic names the stopped instance");
        Check.True(result.Message.Contains("ADB không phản hồi trong 5 giây.", StringComparison.Ordinal), "diagnostic preserves timeout cause");
    }

    [TestCase("B08")]
    public static void B08_ConfirmationFailsWhenSerialStillPresentAtDeadline()
    {
        var result = BlueStacksStopPolicy.EvaluateConfirmation(
            "Pie64",
            4321,
            ValidSerials,
            States(("emulator-5554", "device")),
            deadlineExpired: true);

        Check.Equal(StopConfirmationOutcome.FailedStillPresent, result.Outcome, "serial still listed at deadline is failure");
        Check.True(result.Message.Contains("vẫn còn serial", StringComparison.Ordinal), "diagnostic says serial remains");
    }

    [TestCase("B09")]
    public static async Task B09_StopKillsVerifiedPidDespiteInitialAdbTimeoutThenConfirms()
    {
        using var directory = new TestDirectory();
        var probes = 0;
        var terminated = new List<int>();
        var service = CreateService(
            directory,
            _ =>
            {
                var call = Interlocked.Increment(ref probes);
                return Task.FromResult(call == 1
                    ? AdbProbeResult.TimedOut("ADB không phản hồi trong 5 giây.")
                    : States());
            },
            findProcessIds: _ => [4321],
            terminate: (processId, _) =>
            {
                terminated.Add(processId);
                return Task.CompletedTask;
            });

        var result = await service.StopAsync("Pie64", ValidSerials);

        Check.True(result.Succeeded, "stop succeeds once ADB confirms serial disappeared");
        Check.Sequence([4321], terminated, "exact verified PID is terminated once");
        Check.True(probes >= 2, "ADB is probed again after termination");
        Check.True(result.Message.Contains("BlueStacks Pie64", StringComparison.Ordinal), "success message names the stopped instance");
    }

    [TestCase("B10")]
    public static async Task B10_StopReturnsFailedWhenAdbNeverConfirmsAfterKill()
    {
        using var directory = new TestDirectory();
        var terminated = new List<int>();
        var service = CreateService(
            directory,
            _ => Task.FromResult(AdbProbeResult.TimedOut("ADB không phản hồi trong 5 giây.")),
            findProcessIds: _ => [4321],
            terminate: (processId, _) =>
            {
                terminated.Add(processId);
                return Task.CompletedTask;
            });

        var result = await service.StopAsync("Pie64", ValidSerials);

        Check.True(!result.Succeeded, "stop must not claim success when ADB cannot confirm");
        Check.Sequence([4321], terminated, "verified PID was terminated exactly once");
        Check.True(result.Message.Contains("BlueStacks Pie64", StringComparison.Ordinal), "failure names the stopped instance");
        Check.True(result.Message.Contains("không phản hồi", StringComparison.Ordinal), "failure preserves ADB diagnostic");
    }

    [TestCase("B11")]
    public static async Task B11_StopDoesNotKillWhenNoPidAndAdbTimeout()
    {
        using var directory = new TestDirectory();
        var terminated = new List<int>();
        var service = CreateService(
            directory,
            _ => Task.FromResult(AdbProbeResult.TimedOut("ADB không phản hồi trong 5 giây.")),
            findProcessIds: _ => [],
            terminate: (processId, _) =>
            {
                terminated.Add(processId);
                return Task.CompletedTask;
            });

        var result = await service.StopAsync("Pie64", ValidSerials);

        Check.True(!result.Succeeded, "no verified PID and timeout is failure");
        Check.Equal(0, terminated.Count, "nothing is killed without verified PID");
        Check.True(result.Message.Contains("chưa tắt", StringComparison.Ordinal), "diagnostic says nothing was stopped");
    }

    [TestCase("B12")]
    public static async Task B12_StopReturnsFailedOnCanceledTokenWithoutKilling()
    {
        using var directory = new TestDirectory();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var terminated = new List<int>();
        var service = CreateService(
            directory,
            _ => Task.FromResult(States()),
            findProcessIds: _ => [4321],
            terminate: (processId, _) =>
            {
                terminated.Add(processId);
                return Task.CompletedTask;
            });

        var result = await service.StopAsync("Pie64", ValidSerials, cancellation.Token);

        Check.True(!result.Succeeded, "canceled stop is failure");
        Check.Equal(0, terminated.Count, "canceled before kill does not terminate");
        Check.True(result.Message.Contains("hủy", StringComparison.Ordinal), "failure mentions cancellation");
    }

    [TestCase("B13")]
    public static async Task B13_StopReportsCanceledAfterKillWithoutFalseConfirmation()
    {
        using var directory = new TestDirectory();
        using var cancellation = new CancellationTokenSource();
        var terminated = new List<int>();
        var service = CreateService(
            directory,
            _ => Task.FromResult(States(("emulator-5554", "device"))),
            findProcessIds: _ => [4321],
            terminate: (processId, _) =>
            {
                terminated.Add(processId);
                cancellation.Cancel();
                return Task.CompletedTask;
            });

        var result = await service.StopAsync("Pie64", ValidSerials, cancellation.Token);

        Check.True(!result.Succeeded, "cancellation after kill must not claim confirmed success");
        Check.Sequence([4321], terminated, "verified PID was stopped once");
        Check.True(result.Message.Contains("BlueStacks Pie64", StringComparison.Ordinal), "failure names the stopped instance");
        Check.True(result.Message.Contains("hủy", StringComparison.Ordinal), "failure says confirmation was canceled");
    }

    [TestCase("B14")]
    public static async Task B14_StopRejectsUnmappedSerialBeforeKilling()
    {
        using var directory = new TestDirectory();
        var terminated = new List<int>();
        var service = CreateService(
            directory,
            _ => Task.FromResult(States()),
            findProcessIds: _ => [4321],
            terminate: (processId, _) =>
            {
                terminated.Add(processId);
                return Task.CompletedTask;
            });

        var result = await service.StopAsync("Pie64", ["emulator-5556"]);

        Check.True(!result.Succeeded, "serial not mapping to instance is rejected");
        Check.Equal(0, terminated.Count, "unmapped serial never kills a process");
        Check.True(result.Message.Contains("Không xác định được", StringComparison.Ordinal), "diagnostic explains mapping rejection");
    }

    [TestCase("B15")]
    public static async Task B15_RestartReturnsStopFailureWithoutStarting()
    {
        using var directory = new TestDirectory();
        var terminated = new List<int>();
        var service = CreateService(
            directory,
            _ => Task.FromResult(AdbProbeResult.TimedOut("ADB không phản hồi trong 5 giây.")),
            findProcessIds: _ => [4321],
            terminate: (processId, _) =>
            {
                terminated.Add(processId);
                return Task.CompletedTask;
            });

        var result = await service.RestartAsync("Pie64", ValidSerials);

        Check.True(!result.Succeeded, "restart fails when stop cannot confirm");
        Check.Sequence([4321], terminated, "stop killed verified PID once");
        Check.True(result.Message.Contains("ADB không phản hồi", StringComparison.Ordinal), "restart returns stop diagnostic unchanged");
        Check.True(!result.Message.Contains("khởi động lại", StringComparison.Ordinal), "restart does not start after failed stop");
    }

    [TestCase("B16")]
    public static void B16_ParseAdbStatesIgnoresHeaderAndDaemonLines()
    {
        var states = BlueStacksInstanceService.ParseAdbStates(
            "* daemon not running; starting now at tcp:5037\n" +
            "List of devices attached\n" +
            "emulator-5554\tdevice\n" +
            "127.0.0.1:5555\toffline\n");

        Check.Equal(2, states.Count, "two device lines parsed");
        Check.Equal("device", states["emulator-5554"], "emulator state parsed");
        Check.Equal("offline", states["127.0.0.1:5555"], "host serial state parsed");
    }

    [TestCase("B17")]
    public static void B17_ResolveInstanceNameRequiresUniqueMapping()
    {
        using var directory = new TestDirectory(
            "bst.instance.Pie64.adb_port=\"5555\"\n" +
            "bst.instance.Nougat64.adb_port=\"5557\"\n");
        var service = CreateService(
            directory,
            _ => Task.FromResult(States()),
            findProcessIds: _ => []);

        Check.Equal("Pie64", service.ResolveInstanceName(["emulator-5554"]), "emulator-5554 maps to port 5555 instance");
        Check.Equal("Nougat64", service.ResolveInstanceName(["emulator-5556"]), "emulator-5556 maps to port 5557 instance");
        Check.Null(service.ResolveInstanceName(["emulator-5558"]), "serial without unique port mapping resolves null");
    }

    [TestCase("B18")]
    public static void B18_ParseConfigReadsPortsAndRunningStatus()
    {
        var instances = BlueStacksInstanceService.ParseConfig(
        [
            "bst.instance.Pie64.adb_port=\"5555\"",
            "bst.instance.Pie64.status.adb_port=\"5555\"",
            "bst.instance.Pie64.status.session_id=\"33\"",
            "bst.instance.Pie64_1.adb_port=\"5565\"",
            "bst.instance.Pie64_1.status.adb_port=\"5565\"",
            "bst.instance.Pie64_1.status.session_id=\"45\"",
            "bst.instance.Stopped.adb_port=\"5595\"",
            "bst.instance.Stopped.status.session_id=\"0\""
        ]);

        Check.Equal(3, instances.Length, "all configured instances with a valid ADB port are parsed");
        var pie64 = instances.Single(instance => instance.Name == "Pie64");
        Check.Equal(5555, pie64.AdbPort, "primary instance port is parsed");
        Check.True(pie64.IsRunning, "active status port/session marks instance running");
        var pie64_1 = instances.Single(instance => instance.Name == "Pie64_1");
        Check.Equal(5565, pie64_1.AdbPort, "cloned instance port is parsed");
        Check.True(pie64_1.IsRunning, "second active instance is running");
        var stopped = instances.Single(instance => instance.Name == "Stopped");
        Check.Equal(5595, stopped.AdbPort, "stopped instance port is parsed");
        Check.True(!stopped.IsRunning, "zero session id marks instance not running");
    }

    [TestCase("B19")]
    public static void B19_SelectMissingRunningInstancesSkipsMappedAndStopped()
    {
        var instances = BlueStacksInstanceService.ParseConfig(
        [
            "bst.instance.Pie64.adb_port=\"5555\"",
            "bst.instance.Pie64.status.adb_port=\"5555\"",
            "bst.instance.Pie64.status.session_id=\"33\"",
            "bst.instance.Pie64_1.adb_port=\"5565\"",
            "bst.instance.Pie64_1.status.adb_port=\"5565\"",
            "bst.instance.Pie64_1.status.session_id=\"45\"",
            "bst.instance.Pie64_2.adb_port=\"5575\"",
            "bst.instance.Pie64_2.status.adb_port=\"5575\"",
            "bst.instance.Pie64_2.status.session_id=\"9\"",
            "bst.instance.Stopped.adb_port=\"5595\"",
            "bst.instance.Stopped.status.session_id=\"0\""
        ]);

        var missing = BlueStacksInstanceService.SelectMissingRunningInstances(
            instances, ["emulator-5554", "127.0.0.1:5555"]);

        Check.Sequence(["Pie64_1", "Pie64_2"],
            missing.Select(instance => instance.Name).ToArray(),
            "already mapped running instance and stopped instance are skipped");
    }

    [TestCase("B20")]
    public static void B20_ConfigCacheReloadsWhenConfigChanges()
    {
        using var directory = new TestDirectory(
            "bst.instance.Pie64.adb_port=\"5555\"\n");
        var service = CreateService(
            directory,
            _ => Task.FromResult(States()),
            findProcessIds: _ => []);

        Check.Equal("Pie64", service.ResolveInstanceName(["emulator-5554"]), "initial config maps primary instance");
        File.WriteAllText(
            directory.ConfigPath,
            "bst.instance.Pie64.adb_port=\"5555\"\n" +
            "bst.instance.Pie64_1.adb_port=\"5565\"\n");
        Check.Equal("Pie64_1", service.ResolveInstanceName(["emulator-5564"]), "updated config is reloaded despite cache");
    }

    private static BlueStacksInstanceService CreateService(
        TestDirectory directory,
        Func<CancellationToken, Task<AdbProbeResult>> readAdbStates,
        Func<string, int[]>? findProcessIds = null,
        Func<int, CancellationToken, Task>? terminate = null)
    {
        return new BlueStacksInstanceService(
            directory.PlayerPath,
            directory.ConfigPath,
            readAdbStates,
            findProcessIds ?? (_ => [4321]),
            terminate ?? ((_, _) => Task.CompletedTask),
            TimeSpan.FromMilliseconds(150),
            TimeSpan.FromMilliseconds(15));
    }

    private static AdbProbeResult States(params (string Serial, string State)[] entries)
    {
        var states = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (serial, state) in entries)
            states[serial] = state;
        return AdbProbeResult.Success(states);
    }

    private sealed class TestDirectory : IDisposable
    {
        private readonly string root;

        public TestDirectory(string config = "bst.instance.Pie64.adb_port=\"5555\"\n")
        {
            root = Path.Combine(Path.GetTempPath(), "AutoDock.Tests." + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            PlayerPath = Path.Combine(root, "HD-Player.exe");
            ConfigPath = Path.Combine(root, "bluestacks.conf");
            File.WriteAllBytes(PlayerPath, []);
            File.WriteAllText(ConfigPath, config);
        }

        public string PlayerPath { get; }
        public string ConfigPath { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
