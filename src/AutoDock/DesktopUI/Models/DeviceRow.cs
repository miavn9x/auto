using AutoDock.DeviceResearch.Models;
using AutoDock.GameConnection.Services;

namespace AutoDock.DesktopUI;

/// <summary>View-model row for one saved emulator profile plus its per-run runtime state.</summary>
internal sealed class DeviceRow(DeviceResearchRecord profile, List<ActivityItem> activities)
{
    public DeviceResearchRecord Profile { get; } = profile;
    public bool Selected { get => Profile.AutoRequested; set => Profile.AutoRequested = value; }
    public bool UserStopIntent { get; set; }
    public int StopObservationCount { get; set; }
    public DateTimeOffset? LastStopObservationTime { get; set; }
    public string Key => Profile.Key;
    public string Name => Profile.DisplayName;
    public string Serials => string.Join(" · ", Profile.Serials);
    public string State => !Profile.IsPresent ? "OFFLINE" : Profile.LastKnownState;
    public string Game => Profile.Game;
    public string? CurrentSerial { get; set; }
    public bool CurrentSerialAmbiguous { get; set; }
    public bool GameInstalled => !string.Equals(Profile.Game, "Chưa cài", StringComparison.OrdinalIgnoreCase);
    public GameRuntimeSnapshot? RuntimeStatus { get; set; }
    public string? EventBannerCheckProcessId { get; set; }
    public string? EventBannerHandledProcessId { get; set; }
    public string? EventBannerLastMessage { get; set; }
    public DateTimeOffset EventBannerCheckUntilUtc { get; set; }
    public string? AccountConflictPendingProcessId { get; set; }
    public string? AccountConflictHandledProcessId { get; set; }
    public CancellationTokenSource? AccountConflictRestartCancellation { get; set; }
    public List<ActivityItem> Activities { get; } = activities;
    public List<string> Logs { get; } = [];
}
