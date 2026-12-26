namespace AutoDock.EmulatorControl.Services;

/// <summary>Named step of one emulator startup pipeline.</summary>
public enum EmulatorStartupStage
{
    StartEmulator,
    WaitForAdbOnline,
    StartGame
}

/// <summary>Final result category of a queued startup pipeline.</summary>
public enum EmulatorStartupOutcome
{
    Completed,
    Failed,
    TimedOut,
    Canceled
}

/// <summary>Structured lifecycle event emitted by <see cref="EmulatorStartupQueue"/> for logging.</summary>
public enum EmulatorStartupEventKind
{
    Queued,
    Deduplicated,
    Waiting,
    StageStarted,
    StageCompleted,
    Completed,
    Failed,
    TimedOut,
    Canceled,
    QueueIdle
}

/// <summary>
/// One queue log event. TimestampUtc/WaitDuration use the injected TimeProvider/delay clock;
/// QueuePosition is 1-based while queued/running (0 when not applicable).
/// For Waiting events WaitDuration is the expected/remaining wait; for finished events it is the elapsed time.
/// The message is already human-readable Vietnamese and can be passed straight to the UI log.
/// </summary>
public sealed record EmulatorStartupLogEntry(
    DateTimeOffset TimestampUtc,
    string DeviceKey,
    EmulatorStartupEventKind Kind,
    EmulatorStartupStage? Stage,
    TimeSpan? WaitDuration,
    int QueuePosition,
    string Message);

/// <summary>Result returned by one startup callback.</summary>
public sealed record EmulatorStartupStepResult(bool Succeeded, string Message = "")
{
    public static EmulatorStartupStepResult Success(string message = "") => new(true, message);
    public static EmulatorStartupStepResult Failed(string message) => new(false, message);
}

/// <summary>Final outcome of a queued startup job, including the failing stage when relevant.</summary>
public sealed record EmulatorStartupResult(
    string DeviceKey,
    EmulatorStartupOutcome Outcome,
    EmulatorStartupStage? FailedStage = null,
    string Message = "")
{
    public bool Succeeded => Outcome == EmulatorStartupOutcome.Completed;
}

/// <summary>Timing configuration for <see cref="EmulatorStartupQueue"/>; all values are injectable for tests.</summary>
public sealed record EmulatorStartupOptions
{
    public static EmulatorStartupOptions Default { get; } = new();

    /// <summary>Minimum time between starts of two emulator startup pipelines.</summary>
    public TimeSpan EmulatorSpacing { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>Delay after ADB becomes online before the game launch callback is invoked.</summary>
    public TimeSpan GameStartDelayAfterAdbOnline { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Maximum time to wait for ADB to become online before timing out and releasing the queue.</summary>
    public TimeSpan AdbOnlineTimeout { get; init; } = TimeSpan.FromSeconds(120);

    /// <summary>Interval between ADB online probes while waiting.</summary>
    public TimeSpan AdbPollInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Maximum time the StartEmulator callback may take before the job times out and releases the queue.</summary>
    public TimeSpan StartEmulatorTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Maximum time the StartGame callback may take before the job times out and releases the queue.</summary>
    public TimeSpan StartGameTimeout { get; init; } = TimeSpan.FromSeconds(60);
}

/// <summary>One FIFO startup request; StartEmulator and StartGame callbacks are optional but at least one is required.</summary>
public sealed record EmulatorStartupRequest(
    string DeviceKey,
    Func<CancellationToken, Task<EmulatorStartupStepResult>>? StartEmulatorAsync = null,
    Func<CancellationToken, Task<bool>>? IsAdbOnlineAsync = null,
    Func<CancellationToken, Task<EmulatorStartupStepResult>>? StartGameAsync = null);
