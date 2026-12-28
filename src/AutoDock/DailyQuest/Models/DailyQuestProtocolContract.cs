namespace AutoDock.DailyQuest.Models;

/// <summary>Protocol names and fields observed in the installed Cocos client.</summary>
public static class DailyQuestProtocolContract
{
    public const string InitialStateRequest = "DailyTaskInfoRequest";
    public const string InitialStateResponse = "DailyTaskInfoResponse";
    public const string RewardRequest = "DrawDailyTaskRewardRequest";
    public const string RewardResponse = "DrawDailyTaskRewardResponse";
    public const string TaskUpdatedEvent = "SCDailyTaskUpdate";
    public const string DailyResetEvent = "SCDailyTaskReset";
    public const string WeeklyResetEvent = "SCDailyWeeklyReset";

    public static IReadOnlyList<string> TaskFields { get; } =
        ["id", "progress", "targetProgress", "rewardClaimed"];

    public static IReadOnlyList<string> SnapshotFields { get; } =
        ["dailyTask", "dailyActivity", "dailyRewardClaimed", "dailyResetTime", "weeklyActivity", "weeklyRewardClaimed"];
}
