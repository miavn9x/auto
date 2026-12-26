using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace AutoDock.DailyQuest.Models;

public enum QuestCategory { Unknown, Daily, Weekly, Development, Event }
public enum QuestStatus { Unknown, InProgress, Completed, Expired }
public enum ClaimState { Unknown, NotReady, Available, Claimed, AutoGranted, Unclaimed }
public enum ActionCost { Unknown, Free, Paid }

public sealed record QuestProgress([property: JsonRequired] int Current, [property: JsonRequired] int Target)
{
    public bool IsValid => Current >= 0 && Target > 0;
    public int? Remaining => IsValid ? Math.Max(0, Target - Current) : null;
}

// Text from the panel, not a schedule or a server clock.
public sealed record QuestTimeWindow(string Start, string End, string UtcOffset);

public sealed record QuestAction(string ActionId, ActionCost Cost = ActionCost.Unknown, bool Supported = false);

public sealed record QuestReward(
    ClaimState ClaimState = ClaimState.Unknown,
    bool? Claimable = null,
    string? ClaimKey = null);

public sealed record QuestState
{
    // LocalRef is only for offline rows such as D01. Never substitute it for QuestId.
    public string? LocalRef { get; init; }
    public string? QuestId { get; init; }
    public string? OccurrenceId { get; init; }
    public string Title { get; init; } = "";
    public QuestCategory Category { get; init; }
    public QuestStatus Status { get; init; }
    public QuestProgress? Progress { get; init; }
    public QuestReward Reward { get; init; } = new();
    public ImmutableArray<QuestAction> Actions { get; init; } = [];
    public string? Verb { get; init; }
    public string? Unit { get; init; }
    public string? Marker { get; init; }
    public int? DisplayedExp { get; init; }
    public int? DisplayedActivityPoints { get; init; }
    public QuestTimeWindow? TimeWindow { get; init; }
}
