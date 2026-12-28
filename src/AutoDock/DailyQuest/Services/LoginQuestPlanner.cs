using AutoDock.DailyQuest.Models;

namespace AutoDock.DailyQuest.Services;

public enum LoginQuestPlanStatus
{
    ClaimReward,
    Completed,
    AwaitingObservation,
    Skipped
}

public sealed record LoginQuestPlan(
    LoginQuestPlanStatus Status,
    int TaskId,
    bool OpenDailyTaskPanelFirst,
    int DailyTaskPanelTabIndex,
    string Reason);

/// <summary>
/// Plans the login daily task 1001 from an already validated quest report.
/// It never sends game actions or treats a client flag as server proof.
/// </summary>
public static class LoginQuestPlanner
{
    private const string QuestId = "login";
    private const int TaskId = 1001;

    public static LoginQuestPlan? Create(
        bool questEnabled,
        QuestReport report,
        DailyQuestPresenceStatus presence = DailyQuestPresenceStatus.Unknown)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (!questEnabled) return null;

        var flow = DailyQuestFlowCatalog.FindByQuestId(QuestId);
        if (flow is null ||
            flow.GameTaskId != TaskId ||
            flow.JumpModule != DailyQuestJumpModule.MainlineBattle ||
            !flow.CompletesOnGameLogin ||
            !flow.OpenDailyTaskPanelFirst ||
            flow.DailyTaskPanelTabIndex != DailyQuestFlowCatalog.DailyTaskPanelTabIndex ||
            !flow.MissingAfterObservedMeansCompleted)
            return Skipped(flow, "Catalog chưa xác minh luồng đăng nhập task 1001.");

        if (presence == DailyQuestPresenceStatus.Done)
            return Completed(flow, "PresenceTracker xác nhận task 1001 đã hoàn thành trong kỳ hiện tại.");

        if (report.Status != SnapshotStatus.Tracking)
            return Skipped(flow, report.Reason);

        var task = report.Rows.FirstOrDefault(row => row.Quest.QuestId == TaskId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (task is null)
            return Skipped(flow, "Snapshot không có taskId 1001; cần DailyQuestPresenceTracker xác nhận trước khi kết luận.");

        if (task.Phase is QuestPhase.CompletedUnclaimed or QuestPhase.RewardAvailable)
            return new(
                LoginQuestPlanStatus.ClaimReward,
                TaskId,
                flow.OpenDailyTaskPanelFirst,
                flow.DailyTaskPanelTabIndex,
                "Task đăng nhập đã đủ tiến độ và còn thưởng chưa nhận; cần mở tab Nhiệm Vụ Hàng Ngày và đối soát readback server trước khi chốt.");

        if (task.Phase is QuestPhase.CompletedRewardUnknown or QuestPhase.RewardConfirmed)
            return Completed(flow, "Task đăng nhập đã hoàn thành; không lập thao tác thêm.");

        if (task.Phase == QuestPhase.InProgress)
            return new(
                LoginQuestPlanStatus.AwaitingObservation,
                TaskId,
                flow.OpenDailyTaskPanelFirst,
                flow.DailyTaskPanelTabIndex,
                "Task đăng nhập đang InProgress; không có hành động gameplay, chỉ chờ snapshot authoritative sau đăng nhập.");

        return Skipped(flow, "Trạng thái task 1001 chưa đủ bằng chứng để lập kế hoạch.");
    }

    private static LoginQuestPlan Completed(DailyQuestFlow flow, string reason) =>
        new(
            LoginQuestPlanStatus.Completed,
            TaskId,
            flow.OpenDailyTaskPanelFirst,
            flow.DailyTaskPanelTabIndex,
            reason);

    private static LoginQuestPlan Skipped(DailyQuestFlow? flow, string reason) =>
        new(
            LoginQuestPlanStatus.Skipped,
            flow?.GameTaskId ?? TaskId,
            flow?.OpenDailyTaskPanelFirst ?? false,
            flow?.DailyTaskPanelTabIndex ?? 0,
            reason);
}
