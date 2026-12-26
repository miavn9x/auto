using System.Collections.Immutable;
using AutoDock.DailyQuest.Models;
using AutoDock.GameConnection.Models;
using AutoDock.GameConnection.Services;

namespace AutoDock.DailyQuest.Services;

public enum SnapshotStatus { Unsupported, Invalid, NeedsSync, Ignored, Offline, Tracking, Stopped }
public enum QuestPhase
{
    Unclassified, InProgress, NeedsReview, AwaitingEvidence, CompletedRewardUnknown,
    RewardAvailable, RewardConfirmed, Expired, CompletedUnclaimed
}

public sealed record QuestAssessment(QuestState Quest, QuestPhase Phase, string Reason);

public sealed record QuestReport(
    SnapshotStatus Status, string Reason, GameState? Snapshot = null,
    ImmutableArray<QuestAssessment> Rows = default)
{
    public ImmutableArray<QuestAssessment> Rows { get; init; } = Rows.IsDefault ? [] : Rows;
    public int DailyCount => Rows.Count(r => r.Quest.Category == QuestCategory.Daily);
    public int DailyCompleted => Rows.Count(r => r.Quest.Category == QuestCategory.Daily &&
        r.Phase is QuestPhase.CompletedRewardUnknown or QuestPhase.CompletedUnclaimed
            or QuestPhase.RewardAvailable or QuestPhase.RewardConfirmed);
    public bool AllDailyCompleted => DailyCount > 0 && DailyCompleted == DailyCount;
    public bool? DailyThresholdReached => Snapshot?.Activity?.Daily?.ReachedLastThreshold;
}

/// <summary>
/// Read-only reducer for one session generation and one period. Call serially per character.
/// Manual observations are evaluated separately and never advance the mock sequence.
/// </summary>
public sealed class QuestStateMachine
{
    private readonly GameSession? session;
    private readonly string? periodKey;
    private readonly Dictionary<(string, string?), QuestState> history = new();
    private GameState? latest;
    private bool stopped;

    public QuestStateMachine() { }

    public QuestStateMachine(GameSession session, string periodKey)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsIdentified || string.IsNullOrWhiteSpace(periodKey))
            throw new ArgumentException("Cần định danh phiên và kỳ từ nguồn.");
        this.session = session;
        this.periodKey = periodKey;
    }

    public void Stop() => stopped = true;

    public QuestReport Apply(GameReadResult input, DateTimeOffset now)
    {
        if (stopped) return new(SnapshotStatus.Stopped, "Phiên đã dừng.");
        if (input.Status != ReadStatus.Read || input.State is not { } state)
            return new(input.Status switch
            {
                ReadStatus.Unsupported => SnapshotStatus.Unsupported,
                ReadStatus.Unavailable => SnapshotStatus.NeedsSync,
                _ => SnapshotStatus.Invalid
            }, input.Reason ?? "Không có dữ liệu hợp lệ.");

        if (state.Quests.IsDefault || state.ObservedAt == default ||
            state.Quests.Any(q => q is null || q.Reward is null || q.Progress is { IsValid: false } ||
                q.Actions.IsDefault || q.Actions.Any(a => a is null)))
            return new(SnapshotStatus.Invalid, "Dữ liệu nhiệm vụ không hợp lệ.");

        if (state.Source == GameSource.ManualObservation)
        {
            if (session is not null || state.Quests.IsEmpty ||
                state.Quests.Any(q => string.IsNullOrWhiteSpace(q.LocalRef)) ||
                state.Quests.Select(q => q.LocalRef).Distinct().Count() != state.Quests.Length)
                return new(SnapshotStatus.Invalid, "Mẫu ngoại tuyến cần mã dòng riêng và bộ phân tích độc lập.");
            return Report(state, SnapshotStatus.Offline, "Quan sát ngoại tuyến, không phải tiến độ hiện tại.");
        }

        if (state.Source != GameSource.Mock)
            return new(SnapshotStatus.Unsupported, "Chưa xác minh được nguồn đọc.");
        if (session is null || state.Session != session || state.PeriodKey != periodKey ||
            state.Sequence is not >= 0 || state.ServerTime is null ||
            (latest is not null && latest.GameVersion != state.GameVersion))
            return new(SnapshotStatus.NeedsSync, "Kiểm tra nhân vật, phiên, kỳ, phiên bản và thứ tự bản tin.");
        if (state.ObservedAt > now || now - state.ObservedAt > TimeSpan.FromSeconds(60))
            return new(SnapshotStatus.NeedsSync, "Thời điểm quan sát không hợp lệ hoặc đã quá 60 giây.");
        if (latest is not null && (state.Sequence <= latest.Sequence ||
            state.ObservedAt < latest.ObservedAt || state.ServerTime < latest.ServerTime))
            return new(SnapshotStatus.Ignored, "Bản tin lặp hoặc đến muộn.");

        // Validate the entire batch before changing any history, even on partial conflicts.
        var ids = new HashSet<(string, string?)>();
        foreach (var quest in state.Quests)
        {
            if (string.IsNullOrWhiteSpace(quest.QuestId) || !ids.Add((quest.QuestId, quest.OccurrenceId)))
                return new(SnapshotStatus.Invalid, "Thiếu hoặc trùng mã nhiệm vụ trong cùng lần xuất hiện.");

            if (history.TryGetValue((quest.QuestId, quest.OccurrenceId), out var previous)
                && Conflicts(previous, quest))
                return new(SnapshotStatus.NeedsSync, "Tiến độ lùi hoặc dữ liệu cũ và mới mâu thuẫn.");
        }

        foreach (var quest in state.Quests)
            history[(quest.QuestId!, quest.OccurrenceId)] = quest;
        latest = state;
        return Report(state, SnapshotStatus.Tracking, "Đang theo dõi dữ liệu mô phỏng.");
    }

    private static bool Conflicts(QuestState previous, QuestState next) =>
        (previous.Progress is { } old && (next.Progress is not { } current ||
            current.Current < old.Current || current.Target != old.Target)) ||
        (previous.Status == QuestStatus.Completed && next.Status != QuestStatus.Completed) ||
        (previous.Category != QuestCategory.Unknown && next.Category != previous.Category) ||
        (IsClaimed(previous.Reward) && !IsClaimed(next.Reward));

    private static bool IsClaimed(QuestReward reward) =>
        reward.ClaimState is ClaimState.Claimed or ClaimState.AutoGranted;

    private static QuestReport Report(GameState snapshot, SnapshotStatus status, string reason) =>
        new(status, reason, snapshot, snapshot.Quests.Select(Assess).ToImmutableArray());

    private static QuestAssessment Assess(QuestState quest)
    {
        if (quest.Category != QuestCategory.Daily)
            return new(quest, QuestPhase.Unclassified, "Chưa xác định là nhiệm vụ ngày.");
        if (quest.Status == QuestStatus.Expired)
            return new(quest, QuestPhase.Expired, "Nhiệm vụ đã hết hạn.");

        var reward = quest.Reward;
        if (quest.Status == QuestStatus.Unknown || quest.Progress is not { } progress ||
            (progress.Remaining == 0) != (quest.Status == QuestStatus.Completed))
            return new(quest, QuestPhase.AwaitingEvidence, "Cần xác nhận trạng thái và tiến độ.");
        if (quest.Status == QuestStatus.Completed)
        {
            if (IsClaimed(reward) && reward.Claimable != true)
                return new(quest, QuestPhase.RewardConfirmed, "Nguồn xác nhận đã nhận hoặc tự trao.");
            if (reward.Claimable == true && reward.ClaimState is ClaimState.Available or ClaimState.Unclaimed)
                return new(quest, QuestPhase.RewardAvailable, "Có thể nhận. Chỉ hiển thị.");
            if (reward.ClaimState == ClaimState.Unclaimed)
                return new(quest, QuestPhase.CompletedUnclaimed, "Đã hoàn thành, chưa nhận quà.");
            return new(quest, QuestPhase.CompletedRewardUnknown, "Đã hoàn thành, chưa rõ trạng thái quà.");
        }

        if (IsClaimed(reward) || reward.ClaimState == ClaimState.Unclaimed ||
            reward.Claimable == true || reward.ClaimState == ClaimState.Available)
            return new(quest, QuestPhase.AwaitingEvidence, "Trạng thái quà mâu thuẫn với tiến độ.");

        if (quest.Verb is "purchase" or "spend" or "exchange" or "upgrade" ||
            !quest.Actions.Any(a => a.Supported && a.Cost == ActionCost.Free &&
                !string.IsNullOrWhiteSpace(a.ActionId)))
            return new(quest, QuestPhase.NeedsReview, "Cần người chơi kiểm tra hành động hoặc chi phí.");
        return new(quest, QuestPhase.InProgress, "Đang theo dõi tiến độ.");
    }
}
