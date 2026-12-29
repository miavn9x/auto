// nv quay tuong 2
using AutoDock.DailyQuest.Models;

namespace AutoDock.DailyQuest.Services;

public enum HeroRecruitmentMode
{
    FreeAttempts,
    SummonTickets
}

public enum HeroRecruitmentPlanStatus
{
    Ready,
    ClaimReward,
    Completed,
    Skipped
}

public sealed record HeroRecruitmentPlan(
    HeroRecruitmentPlanStatus Status,
    HeroRecruitmentMode Mode,
    int AttemptCount,
    string Reason);

/// <summary>Plans exactly two hero recruits and never falls back to spending another resource.</summary>
public static class HeroRecruitmentPlanner
{
    private const string QuestId = "summon-heroes";
    private const int RequiredAttempts = 2;

    public static HeroRecruitmentPlan? Create(
        bool questEnabled,
        bool useFreeAttempts,
        int availableFreeAttempts,
        int availableSummonTickets,
        QuestReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (!questEnabled) return null;

        var mode = useFreeAttempts ? HeroRecruitmentMode.FreeAttempts : HeroRecruitmentMode.SummonTickets;
        if (report.Status != SnapshotStatus.Tracking)
            return Skipped(mode, report.Reason);

        var flow = DailyQuestFlowCatalog.FindByQuestId(QuestId);
        if (flow?.GameTaskId is not { } taskId || flow.JumpModule != DailyQuestJumpModule.HeroRecruit)
            return Skipped(mode, "Catalog chưa xác minh taskId/điều hướng Chiêu Mộ Anh Hùng.");

        var taskIdText = taskId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var task = report.Rows.FirstOrDefault(row => row.Quest.QuestId == taskIdText);
        if (task is null)
            return Skipped(mode, $"Snapshot không có taskId {taskId}; bỏ qua vì chưa xác nhận trạng thái.");

        if (task.Phase is QuestPhase.CompletedUnclaimed or QuestPhase.RewardAvailable)
            return new(HeroRecruitmentPlanStatus.ClaimReward, mode, 0,
                "Quest đã đủ tiến độ và còn thưởng chưa nhận; lập bước nhận thưởng trước.");

        if (task.Phase is QuestPhase.CompletedRewardUnknown or QuestPhase.RewardConfirmed)
            return new(HeroRecruitmentPlanStatus.Completed, mode, 0, "Nhiệm vụ đã DONE; không chiêu mộ thêm.");

        if (task.Phase != QuestPhase.InProgress || task.Quest.Progress is not { IsValid: true } progress)
            return Skipped(mode, "Trạng thái nhiệm vụ chưa đủ bằng chứng để chiêu mộ.");
        if (progress.Target != RequiredAttempts)
            return Skipped(mode, $"Target game trả {progress.Target}, yêu cầu đã xác minh là {RequiredAttempts}; bỏ qua.");
        var remainingAttempts = RequiredAttempts - progress.Current;
        if (remainingAttempts <= 0)
            return new(HeroRecruitmentPlanStatus.Completed, mode, 0, "Tiến độ đã đủ 2/2; không chiêu mộ thêm.");

        var available = useFreeAttempts ? availableFreeAttempts : availableSummonTickets;
        if (available < remainingAttempts)
        {
            var resource = useFreeAttempts ? "lượt miễn phí" : "thẻ chiêu mộ";
            return Skipped(mode,
                $"Còn thiếu {remainingAttempts} lượt nhưng chỉ có {Math.Max(0, available)} {resource}; bỏ qua nhiệm vụ.");
        }

        return new(HeroRecruitmentPlanStatus.Ready, mode, remainingAttempts,
            useFreeAttempts
                ? $"Đủ lượt miễn phí; lập kế hoạch chiêu mộ đúng {remainingAttempts} lần còn thiếu để đạt 2/2."
                : $"Đủ thẻ; lập kế hoạch dùng đúng {remainingAttempts} thẻ còn thiếu để đạt 2/2.");
    }

    private static HeroRecruitmentPlan Skipped(HeroRecruitmentMode mode, string reason) =>
        new(HeroRecruitmentPlanStatus.Skipped, mode, 0, reason);
}
