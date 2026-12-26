namespace AutoDock.DesktopUI;

/// <summary>Per-emulator recovery bookkeeping for the runtime monitor.</summary>
internal sealed class GameRecoveryState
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
