using System.Collections.Immutable;

namespace AutoDock.DailyQuest.Models;

public sealed record DailyTaskInfoRequest;

public sealed record DispDailyTask(
    int Id = 0,
    int Progress = 0,
    int TargetProgress = 0,
    bool RewardClaimed = false);

public sealed record DailyTaskInfoResponse(
    ImmutableArray<DispDailyTask> DailyTask = default,
    int DailyActivity = 0,
    int WeeklyActivity = 0,
    ImmutableArray<int> DailyRewardClaimed = default,
    ImmutableArray<int> WeeklyRewardClaimed = default,
    int DailyResetTime = 0)
{
    public ImmutableArray<DispDailyTask> DailyTask { get; init; } = DailyTask.IsDefault ? [] : DailyTask;
    public ImmutableArray<int> DailyRewardClaimed { get; init; } = DailyRewardClaimed.IsDefault ? [] : DailyRewardClaimed;
    public ImmutableArray<int> WeeklyRewardClaimed { get; init; } = WeeklyRewardClaimed.IsDefault ? [] : WeeklyRewardClaimed;
}

public sealed record DrawDailyTaskRewardRequest(int Id = 0);

public sealed record DrawDailyTaskRewardResponse(int Activity = 0);

public sealed record ScDailyTaskUpdate(DispDailyTask? Task = null);

public sealed record ScDailyTaskReset(
    ImmutableArray<DispDailyTask> DailyTask = default,
    int DailyResetTime = 0)
{
    public ImmutableArray<DispDailyTask> DailyTask { get; init; } = DailyTask.IsDefault ? [] : DailyTask;
}

public sealed record ScDailyWeeklyReset;
