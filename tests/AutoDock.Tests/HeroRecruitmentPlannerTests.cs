using System.Collections.Immutable;
using AutoDock.DailyQuest.Models;
using AutoDock.DailyQuest.Services;
using AutoDock.GameConnection.Models;

namespace AutoDock.Tests;

internal static class HeroRecruitmentPlannerTests
{
    private static QuestReport Tracking(QuestPhase phase, int current = 0, int target = 2) =>
        new(SnapshotStatus.Tracking, "snapshot test", new GameState
        {
            Source = GameSource.Mock,
            ObservedAt = DateTimeOffset.UtcNow,
            PeriodKey = "daily-test",
            Quests = [new QuestState
            {
                QuestId = "1002",
                Category = QuestCategory.Daily,
                Status = phase == QuestPhase.InProgress ? QuestStatus.InProgress : QuestStatus.Completed,
                Progress = new QuestProgress(current, target),
                Reward = new QuestReward(ClaimState.Unknown)
            }]
        }, [new QuestAssessment(new QuestState
        {
            QuestId = "1002",
            Category = QuestCategory.Daily,
            Status = phase == QuestPhase.InProgress ? QuestStatus.InProgress : QuestStatus.Completed,
            Progress = new QuestProgress(current, target),
            Reward = new QuestReward(ClaimState.Unknown)
        }, phase, "test")]);

    [TestCase("HR01")]
    public static void HR01_UncheckedQuestCreatesNoPlan()
    {
        var plan = HeroRecruitmentPlanner.Create(false, true, 2, 2, Tracking(QuestPhase.InProgress));
        Check.Null(plan, "unchecked quest plan");
    }

    [TestCase("HR08")]
    public static void HR08_HeroRecruitQuestMapsToVerifiedTaskAndJumpIds()
    {
        var flow = DailyQuestFlowCatalog.FindByQuestId("summon-heroes");

        Check.NotNull(flow, "hero recruit flow");
        Check.Equal(1002, flow!.GameTaskId, "game task ID");
        Check.Equal(DailyQuestJumpModule.HeroRecruit, flow.JumpModule, "game jump module");
        Check.Equal(3, (int)flow.JumpModule!.Value, "game jump module numeric ID");
    }

    [TestCase("HR02")]
    public static void HR02_FreeModeRequiresAndUsesExactlyTwoFreeAttempts()
    {
        var ready = HeroRecruitmentPlanner.Create(true, true, 2, 50, Tracking(QuestPhase.InProgress));
        var insufficient = HeroRecruitmentPlanner.Create(true, true, 1, 50, Tracking(QuestPhase.InProgress));
        var partial = HeroRecruitmentPlanner.Create(true, true, 1, 50,
            Tracking(QuestPhase.InProgress, current: 1, target: 2));

        Check.NotNull(ready, "free plan");
        Check.Equal(HeroRecruitmentPlanStatus.Ready, ready!.Status, "free plan status");
        Check.Equal(HeroRecruitmentMode.FreeAttempts, ready.Mode, "free plan mode");
        Check.Equal(2, ready.AttemptCount, "free attempts");
        Check.Equal(HeroRecruitmentPlanStatus.Skipped, insufficient!.Status, "insufficient free status");
        Check.Equal(0, insufficient.AttemptCount, "no partial free attempts");
        Check.Equal(HeroRecruitmentPlanStatus.Ready, partial!.Status, "partial free status");
        Check.Equal(1, partial.AttemptCount, "only remaining free attempt");
    }

    [TestCase("HR03")]
    public static void HR03_TicketModeRequiresAndUsesExactlyTwoTickets()
    {
        var ready = HeroRecruitmentPlanner.Create(true, false, 10, 2, Tracking(QuestPhase.InProgress));
        var insufficient = HeroRecruitmentPlanner.Create(true, false, 10, 1, Tracking(QuestPhase.InProgress));

        Check.NotNull(ready, "ticket plan");
        Check.Equal(HeroRecruitmentPlanStatus.Ready, ready!.Status, "ticket plan status");
        Check.Equal(HeroRecruitmentMode.SummonTickets, ready.Mode, "ticket plan mode");
        Check.Equal(2, ready.AttemptCount, "ticket attempts");
        Check.Equal(HeroRecruitmentPlanStatus.Skipped, insufficient!.Status, "insufficient ticket status");
        Check.Equal(0, insufficient.AttemptCount, "no partial ticket attempts");
    }

    [TestCase("HR04")]
    public static void HR04_DoneQuestDoesNotPlanMoreRecruitment()
    {
        var plan = HeroRecruitmentPlanner.Create(true, false, 0, 20,
            Tracking(QuestPhase.RewardConfirmed, current: 2, target: 99));

        Check.NotNull(plan, "done plan");
        Check.Equal(HeroRecruitmentPlanStatus.Completed, plan!.Status, "DONE has priority over target mismatch");
        Check.Equal(0, plan.AttemptCount, "completed quest has no attempts");
    }

    [TestCase("HR07")]
    public static void HR07_ClaimableRewardIsPlannedBeforeAnyRecruitment()
    {
        var plan = HeroRecruitmentPlanner.Create(true, false, 0, 20,
            Tracking(QuestPhase.RewardAvailable, current: 2, target: 2));

        Check.NotNull(plan, "claim plan");
        Check.Equal(HeroRecruitmentPlanStatus.ClaimReward, plan!.Status, "claim status");
        Check.Equal(0, plan.AttemptCount, "claim does not recruit again");
    }

    [TestCase("HR05")]
    public static void HR05_WrongTargetIsSkippedWithoutSpending()
    {
        var plan = HeroRecruitmentPlanner.Create(true, false, 0, 20,
            Tracking(QuestPhase.InProgress, current: 0, target: 5));

        Check.NotNull(plan, "mismatch plan");
        Check.Equal(HeroRecruitmentPlanStatus.Skipped, plan!.Status, "wrong target status");
        Check.Equal(0, plan.AttemptCount, "wrong target spends nothing");
    }

    [TestCase("HR06")]
    public static void HR06_UnsupportedSnapshotDoesNotPlanRecruitment()
    {
        var report = new QuestReport(SnapshotStatus.Unsupported, "no reader");
        var plan = HeroRecruitmentPlanner.Create(true, false, 0, 20, report);

        Check.NotNull(plan, "unsupported plan result");
        Check.Equal(HeroRecruitmentPlanStatus.Skipped, plan!.Status, "unsupported status");
        Check.Equal(0, plan.AttemptCount, "unsupported does not spend");
    }
}
