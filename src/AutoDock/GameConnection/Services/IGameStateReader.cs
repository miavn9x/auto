using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using AutoDock.GameConnection.Models;
using AutoDock.DailyQuest.Models;

namespace AutoDock.GameConnection.Services;

public enum ReadStatus { Unsupported, Unavailable, Invalid, Read }

public sealed record GameReadResult(ReadStatus Status, GameState? State = null, string? Reason = null);

/// <summary>Reads one snapshot. No navigation, input or reward operations.</summary>
public interface IGameStateReader
{
    ValueTask<GameReadResult> ReadAsync(CancellationToken cancellationToken = default);
}

/// <summary>Default until the publisher's read channel is verified.</summary>
public sealed class UnverifiedGameStateReader : IGameStateReader
{
    public ValueTask<GameReadResult> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(new GameReadResult(ReadStatus.Unsupported,
            Reason: "Chưa xác minh được nguồn đọc tiến độ khi bảng nhiệm vụ đóng."));
    }
}

/// <summary>Consumes text supplied by the caller. No filesystem or network access.</summary>
public sealed class OfflineGameStateReader(string json) : IGameStateReader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) }
    };

    public ValueTask<GameReadResult> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = Parse();
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(result);
    }

    private GameReadResult Parse()
    {
        if (string.IsNullOrWhiteSpace(json))
            return new(ReadStatus.Invalid, Reason: "Thiếu dữ liệu mẫu.");

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                (root.TryGetProperty("sourceIsLive", out var live) && live.ValueKind != JsonValueKind.False))
                return new(ReadStatus.Invalid, Reason: "Chỉ nhận dữ liệu ngoại tuyến.");

            GameState? state;
            if (root.TryGetProperty("kind", out _))
            {
                var sample = root.Deserialize<ManualSample>(Options);
                if (sample is not { SchemaVersion: 1, Kind: "manual_daily_observation",
                        Use: "offline_only", SourceIsLive: false, GamePackage: "com.thegioinuoc.vn" }
                    || sample.ObservationEnd == default || sample.Quests.IsDefaultOrEmpty
                    || sample.Quests.Any(row => row is null || string.IsNullOrWhiteSpace(row.LocalRef)
                        || string.IsNullOrWhiteSpace(row.Label)))
                    return new(ReadStatus.Invalid, Reason: "Mẫu quan sát nhiệm vụ ngày không hợp lệ.");

                state = new GameState
                {
                    Source = GameSource.ManualObservation,
                    ObservedAt = sample.ObservationEnd,
                    PeriodKey = sample.PeriodId,
                    GameVersion = sample.GameVersion,
                    Activity = sample.Activity,
                    Quests = sample.Quests.Select(row => row.ToQuest()).ToImmutableArray()
                };
            }
            else
            {
                state = root.Deserialize<GameState>(Options);
                if (state?.Source != GameSource.Mock)
                    return new(ReadStatus.Unsupported, Reason: "Nguồn đọc này chưa được xác minh.");
            }

            if (state.ObservedAt == default || state.Quests.IsDefault ||
                state.Quests.Any(q => q is null || q.Reward is null || q.Progress is { IsValid: false }
                    || q.Actions.IsDefault || q.Actions.Any(a => a is null)))
                return new(ReadStatus.Invalid, Reason: "Thiếu thời điểm hoặc dữ liệu nhiệm vụ không hợp lệ.");
            return new(ReadStatus.Read, state);
        }
        catch (JsonException)
        {
            return new(ReadStatus.Invalid, Reason: "Không đọc được định dạng JSON của mẫu.");
        }
    }

    private sealed record ManualSample(
        int SchemaVersion, string Kind, string Use, bool? SourceIsLive, string GamePackage,
        string? GameVersion, string? PeriodId, DateTimeOffset ObservationEnd, ActivityState? Activity,
        ImmutableArray<ManualRow> Quests);

    private sealed record ManualRow(
        string LocalRef, string? GameQuestId, string Label, string? Verb, string? Unit,
        [property: JsonRequired] int Current, [property: JsonRequired] int Target,
        int? DisplayedExp, int? DisplayedActivityPoints, string? Marker, bool? RewardClaimed,
        QuestTimeWindow? TimeWindow)
    {
        public QuestState ToQuest() => new()
        {
            LocalRef = LocalRef,
            QuestId = GameQuestId,
            Title = Label,
            Category = QuestCategory.Daily,
            Status = Marker switch
            {
                "DONE" => QuestStatus.Completed,
                "Đi Đến" => QuestStatus.InProgress,
                _ => QuestStatus.Unknown
            },
            Progress = new(Current, Target),
            Reward = new(RewardClaimed switch
            {
                true => ClaimState.Claimed,
                false => ClaimState.Unclaimed,
                null => ClaimState.Unknown
            }),
            Verb = Verb,
            Unit = Unit,
            Marker = Marker,
            DisplayedExp = DisplayedExp,
            DisplayedActivityPoints = DisplayedActivityPoints,
            TimeWindow = TimeWindow
        };
    }
}
