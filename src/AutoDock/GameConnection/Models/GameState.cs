using System.Collections.Immutable;
using System.Text.Json.Serialization;
using AutoDock.DailyQuest.Models;

namespace AutoDock.GameConnection.Models;

// The host selects a session and period explicitly. A serial number is not a character ID.
public sealed record GameSession(string ServerId, string CharacterId, string SessionId, long Generation)
{
    public bool IsIdentified =>
        !string.IsNullOrWhiteSpace(ServerId) && !string.IsNullOrWhiteSpace(CharacterId) &&
        !string.IsNullOrWhiteSpace(SessionId) && Generation > 0;
}

public enum GameSource { Unknown, ManualObservation, Mock }

public sealed record ActivityTrack(
    int? Score,
    ImmutableArray<int> Thresholds,
    ImmutableArray<int> Checked,
    bool? ClaimConfirmed = null)
{
    // A checked icon is visual evidence only. Do not derive ClaimConfirmed from it.
    public bool? ReachedLastThreshold =>
        Score is >= 0 && !Thresholds.IsDefaultOrEmpty && Thresholds.All(t => t > 0)
            ? Score.Value >= Thresholds.Max()
            : null;
}

public sealed record ActivityState(ActivityTrack? Daily, ActivityTrack? Weekly);

// One complete snapshot. Sequence is scoped to the session generation and period.
public sealed record GameState
{
    public GameSource Source { get; init; }
    public DateTimeOffset ObservedAt { get; init; }
    public DateTimeOffset? ServerTime { get; init; }
    public GameSession? Session { get; init; }
    public string? PeriodKey { get; init; }
    public long? Sequence { get; init; }
    public string? GameVersion { get; init; }
    public ActivityState? Activity { get; init; }
    [JsonRequired]
    public ImmutableArray<QuestState> Quests { get; init; } = [];
}
