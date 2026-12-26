using AutoDock.DailyQuest.Models;

namespace AutoDock.DailyQuest.Services;

public enum DailyQuestPresenceStatus
{
    Unknown,
    Present,
    Done,
    Ignored
}

/// <summary>
/// Tracks authoritative daily-task snapshots within a daily period. Missing on the first
/// snapshot is unknown; disappearance after observation can be treated as completion per flow.
/// </summary>
public sealed class DailyQuestPresenceTracker
{
    private readonly HashSet<(string PeriodKey, int TaskId)> previouslyObserved = [];
    private readonly HashSet<(string PeriodKey, int TaskId)> completed = [];

    public DailyQuestPresenceStatus Observe(
        DailyQuestFlow flow,
        string periodKey,
        IReadOnlySet<int> taskIds,
        bool isAuthoritative,
        bool isEnabled)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(taskIds);
        if (string.IsNullOrWhiteSpace(periodKey) || flow.GameTaskId is not { } taskId || !isEnabled)
            return DailyQuestPresenceStatus.Ignored;
        if (!isAuthoritative)
            return DailyQuestPresenceStatus.Unknown;

        var key = (periodKey, taskId);
        if (completed.Contains(key))
            return DailyQuestPresenceStatus.Done;
        if (taskIds.Contains(taskId))
        {
            previouslyObserved.Add(key);
            return DailyQuestPresenceStatus.Present;
        }

        if (flow.MissingAfterObservedMeansCompleted &&
            (previouslyObserved.Contains(key) || flow.CompletesOnGameLogin))
        {
            completed.Add(key);
            return DailyQuestPresenceStatus.Done;
        }

        return DailyQuestPresenceStatus.Unknown;
    }
}
