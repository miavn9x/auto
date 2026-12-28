using AutoDock.DailyQuest.Models;
using AutoDock.DailyQuest.Services;

namespace AutoDock.Tests;

internal static class LoginQuestPlannerTests
{
    private static QuestReport Tracking(QuestPhase phase, string questId = "1001") =>
        new(
            SnapshotStatus.Tracking,
            "snapshot test",
            null,
            [new QuestAssessment(new QuestState
            {
                QuestId = questId,
                Category = QuestCategory.Daily,
                Status = phase == QuestPhase.InProgress ? QuestStatus.InProgress : QuestStatus.Completed
            }, phase, "test")]);

    [TestCase("LQ01")]
    public static void LQ01_UncheckedQuestCreatesNoPlan()
    {
        Check.Null(LoginQuestPlanner.Create(false, Tracking(QuestPhase.RewardAvailable)), "disabled login quest");
        Check.Null(LoginQuestPlanner.Create(false, new QuestReport(SnapshotStatus.Unsupported, "no reader"),
            DailyQuestPresenceStatus.Done), "disabled ignores presence");
    }

    [TestCase("LQ02")]
    public static void LQ02_LoginFlowCatalogMatchesVerifiedTask1001Route()
    {
        var flow = DailyQuestFlowCatalog.FindByQuestId("login");

        Check.NotNull(flow, "login flow");
        Check.Equal(1001, flow!.GameTaskId, "game task ID");
        Check.Equal(DailyQuestJumpModule.MainlineBattle, flow.JumpModule, "jump module");
        Check.Equal(0, (int)flow.JumpModule!.Value, "jump module numeric ID");
        Check.True(flow.CompletesOnGameLogin, "completes on game login");
        Check.True(flow.OpenDailyTaskPanelFirst, "opens daily panel first");
        Check.Equal(DailyQuestFlowCatalog.DailyTaskPanelTabIndex, flow.DailyTaskPanelTabIndex, "daily tab index");
        Check.True(flow.MissingAfterObservedMeansCompleted, "missing after observed means completed");
    }

    [TestCase("LQ03")]
    public static void LQ03_ClaimableLoginTaskPlansDailyPanelRouteFirst()
    {
        var available = LoginQuestPlanner.Create(true, Tracking(QuestPhase.RewardAvailable));
        var unclaimed = LoginQuestPlanner.Create(true, Tracking(QuestPhase.CompletedUnclaimed));

        Check.NotNull(available, "reward available plan");
        Check.Equal(LoginQuestPlanStatus.ClaimReward, available!.Status, "reward available status");
        Check.Equal(1001, available.TaskId, "task id");
        Check.True(available.OpenDailyTaskPanelFirst, "must open daily panel first");
        Check.Equal(1, available.DailyTaskPanelTabIndex, "daily tab index");

        Check.NotNull(unclaimed, "completed unclaimed plan");
        Check.Equal(LoginQuestPlanStatus.ClaimReward, unclaimed!.Status, "completed unclaimed status");
        Check.True(unclaimed.OpenDailyTaskPanelFirst, "unclaimed must open daily panel first");
        Check.Equal(1, unclaimed.DailyTaskPanelTabIndex, "unclaimed daily tab index");
    }

    [TestCase("LQ04")]
    public static void LQ04_CompletedLoginTaskNeedsNoMoreAction()
    {
        var confirmed = LoginQuestPlanner.Create(true, Tracking(QuestPhase.RewardConfirmed));
        var unknown = LoginQuestPlanner.Create(true, Tracking(QuestPhase.CompletedRewardUnknown));

        Check.NotNull(confirmed, "confirmed plan");
        Check.Equal(LoginQuestPlanStatus.Completed, confirmed!.Status, "confirmed status");
        Check.NotNull(unknown, "unknown reward plan");
        Check.Equal(LoginQuestPlanStatus.Completed, unknown!.Status, "unknown reward is not claimable");
    }

    [TestCase("LQ05")]
    public static void LQ05_InProgressLoginTaskAwaitsObservedLoginSnapshot()
    {
        var plan = LoginQuestPlanner.Create(true, Tracking(QuestPhase.InProgress));

        Check.NotNull(plan, "in-progress plan");
        Check.Equal(LoginQuestPlanStatus.AwaitingObservation, plan!.Status, "in-progress status");
        Check.Equal(1001, plan.TaskId, "in-progress task id");
    }

    [TestCase("LQ06")]
    public static void LQ06_PresenceDoneCompletesLoginTaskWithoutRow()
    {
        var unsupported = LoginQuestPlanner.Create(true, new QuestReport(SnapshotStatus.Unsupported, "no reader"),
            DailyQuestPresenceStatus.Done);
        var trackingWithoutRow = LoginQuestPlanner.Create(true,
            new QuestReport(SnapshotStatus.Tracking, "snapshot test", null, []),
            DailyQuestPresenceStatus.Done);

        Check.NotNull(unsupported, "unsupported report with presence done");
        Check.Equal(LoginQuestPlanStatus.Completed, unsupported!.Status, "presence done completes");
        Check.NotNull(trackingWithoutRow, "tracking report with presence done");
        Check.Equal(LoginQuestPlanStatus.Completed, trackingWithoutRow!.Status, "missing row with presence done completes");
    }

    [TestCase("LQ07")]
    public static void LQ07_MissingOrUnsynchronizedLoginSnapshotIsSkipped()
    {
        var noRow = LoginQuestPlanner.Create(true,
            new QuestReport(SnapshotStatus.Tracking, "snapshot test", null, []));
        var unsupported = LoginQuestPlanner.Create(true, new QuestReport(SnapshotStatus.Unsupported, "no reader"));
        var presentButMissing = LoginQuestPlanner.Create(true,
            new QuestReport(SnapshotStatus.Tracking, "snapshot test", null, []),
            DailyQuestPresenceStatus.Present);

        Check.NotNull(noRow, "missing row plan");
        Check.Equal(LoginQuestPlanStatus.Skipped, noRow!.Status, "missing row without presence");
        Check.NotNull(unsupported, "unsupported plan");
        Check.Equal(LoginQuestPlanStatus.Skipped, unsupported!.Status, "unsupported report");
        Check.NotNull(presentButMissing, "present but absent plan");
        Check.Equal(LoginQuestPlanStatus.Skipped, presentButMissing!.Status, "present without row is not complete");
    }

    [TestCase("LQ08")]
    public static void LQ08_UnverifiedPhasesOrOtherTaskAreSkipped()
    {
        var evidence = LoginQuestPlanner.Create(true, Tracking(QuestPhase.AwaitingEvidence));
        var review = LoginQuestPlanner.Create(true, Tracking(QuestPhase.NeedsReview));
        var otherTask = LoginQuestPlanner.Create(true, Tracking(QuestPhase.RewardAvailable, "1002"));

        Check.Equal(LoginQuestPlanStatus.Skipped, evidence!.Status, "awaiting evidence status");
        Check.Equal(LoginQuestPlanStatus.Skipped, review!.Status, "needs review status");
        Check.Equal(LoginQuestPlanStatus.Skipped, otherTask!.Status, "other task status");
    }
}
