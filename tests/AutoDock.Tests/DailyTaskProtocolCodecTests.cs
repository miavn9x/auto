using AutoDock.DailyQuest.Models;
using AutoDock.DailyQuest.Services;

namespace AutoDock.Tests;

internal static class DailyTaskProtocolCodecTests
{
    [TestCase("TP01")]
    public static void TP01_DecodesObservedDailyTaskInfoResponseWireShape()
    {
        byte[] payload =
        [
            0x0A, 0x09,
                0x08, 0xE9, 0x07,
                0x10, 0x01,
                0x18, 0x01,
                0x20, 0x01,
            0x10, 0x0C,
            0x18, 0x1E,
            0x20, 0x05,
            0x22, 0x02, 0x00, 0x0A,
            0x2A, 0x01, 0x07,
            0x30, 0x90, 0x1C,
            0x98, 0x06, 0x01
        ];

        var response = DailyTaskProtocolCodec.DecodeDailyTaskInfoResponse(payload);

        Check.Equal(1, response.DailyTask.Length, "daily task count");
        var task = response.DailyTask[0];
        Check.Equal(1001, task.Id, "task id");
        Check.Equal(1, task.Progress, "task progress");
        Check.Equal(1, task.TargetProgress, "task target");
        Check.True(task.RewardClaimed, "task claimed flag");
        Check.Equal(12, response.DailyActivity, "daily activity");
        Check.Equal(30, response.WeeklyActivity, "weekly activity");
        Check.Sequence(new[] { 5, 0, 10 }, response.DailyRewardClaimed, "daily reward claimed (unpacked + packed)");
        Check.Sequence(new[] { 7 }, response.WeeklyRewardClaimed, "weekly reward claimed");
        Check.Equal(3600, response.DailyResetTime, "daily reset time");
    }

    [TestCase("TP02")]
    public static void TP02_DefaultMessagesEncodeAsEmptyPayloads()
    {
        Check.Sequence(Array.Empty<byte>(), DailyTaskProtocolCodec.EncodeDailyTaskInfoRequest(new DailyTaskInfoRequest()), "empty info request");
        Check.Sequence(Array.Empty<byte>(), DailyTaskProtocolCodec.EncodeDispDailyTask(new DispDailyTask()), "empty disp task");
        Check.Sequence(Array.Empty<byte>(), DailyTaskProtocolCodec.EncodeDailyTaskInfoResponse(new DailyTaskInfoResponse()), "empty info response");
        Check.Sequence(Array.Empty<byte>(), DailyTaskProtocolCodec.EncodeDrawDailyTaskRewardRequest(new DrawDailyTaskRewardRequest()), "empty reward request");
        Check.Sequence(Array.Empty<byte>(), DailyTaskProtocolCodec.EncodeDrawDailyTaskRewardResponse(new DrawDailyTaskRewardResponse()), "empty reward response");
        Check.Sequence(Array.Empty<byte>(), DailyTaskProtocolCodec.EncodeScDailyTaskUpdate(new ScDailyTaskUpdate()), "empty update");
        Check.Sequence(Array.Empty<byte>(), DailyTaskProtocolCodec.EncodeScDailyTaskReset(new ScDailyTaskReset()), "empty reset");
        Check.Sequence(Array.Empty<byte>(), DailyTaskProtocolCodec.EncodeScDailyWeeklyReset(new ScDailyWeeklyReset()), "empty weekly reset");
    }

    [TestCase("TP03")]
    public static void TP03_RoundTripsAllObservedMessageTypesIncludingNegativeInt32()
    {
        var response = new DailyTaskInfoResponse(
            [new DispDailyTask(1001, 1, 1, true), new DispDailyTask(1002, 0, 2, false)],
            12,
            30,
            [5, 0, 10],
            [7, -1],
            3600);
        var decodedResponse = DailyTaskProtocolCodec.DecodeDailyTaskInfoResponse(
            DailyTaskProtocolCodec.EncodeDailyTaskInfoResponse(response));

        Check.Equal(2, decodedResponse.DailyTask.Length, "roundtrip daily task count");
        Check.Equal(1001, decodedResponse.DailyTask[0].Id, "first task id");
        Check.True(decodedResponse.DailyTask[0].RewardClaimed, "first task claimed");
        Check.Equal(1002, decodedResponse.DailyTask[1].Id, "second task id");
        Check.Equal(2, decodedResponse.DailyTask[1].TargetProgress, "second task target");
        Check.Equal(12, decodedResponse.DailyActivity, "roundtrip daily activity");
        Check.Equal(30, decodedResponse.WeeklyActivity, "roundtrip weekly activity");
        Check.Sequence(new[] { 5, 0, 10 }, decodedResponse.DailyRewardClaimed, "roundtrip daily rewards");
        Check.Sequence(new[] { 7, -1 }, decodedResponse.WeeklyRewardClaimed, "roundtrip weekly rewards");
        Check.Equal(3600, decodedResponse.DailyResetTime, "roundtrip reset time");

        var request = DailyTaskProtocolCodec.DecodeDrawDailyTaskRewardRequest(
            DailyTaskProtocolCodec.EncodeDrawDailyTaskRewardRequest(new DrawDailyTaskRewardRequest(1001)));
        Check.Equal(1001, request.Id, "roundtrip reward request id");

        var rewardResponse = DailyTaskProtocolCodec.DecodeDrawDailyTaskRewardResponse(
            DailyTaskProtocolCodec.EncodeDrawDailyTaskRewardResponse(new DrawDailyTaskRewardResponse(-1)));
        Check.Equal(-1, rewardResponse.Activity, "roundtrip negative activity");
        Check.Sequence(
            new byte[] { 0x08, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x01 },
            DailyTaskProtocolCodec.EncodeDrawDailyTaskRewardResponse(new DrawDailyTaskRewardResponse(-1)),
            "negative int32 uses ten-byte varint");

        var update = DailyTaskProtocolCodec.DecodeScDailyTaskUpdate(
            DailyTaskProtocolCodec.EncodeScDailyTaskUpdate(new ScDailyTaskUpdate(new DispDailyTask(1001, 1, 1, true))));
        Check.NotNull(update.Task, "roundtrip update task");
        Check.Equal(1001, update.Task!.Id, "roundtrip update task id");
        Check.True(update.Task.RewardClaimed, "roundtrip update claimed");

        var reset = DailyTaskProtocolCodec.DecodeScDailyTaskReset(
            DailyTaskProtocolCodec.EncodeScDailyTaskReset(new ScDailyTaskReset([new DispDailyTask(1001, 0, 1)], 1800)));
        Check.Equal(1, reset.DailyTask.Length, "roundtrip reset task count");
        Check.Equal(1001, reset.DailyTask[0].Id, "roundtrip reset task id");
        Check.Equal(1800, reset.DailyResetTime, "roundtrip reset time");

        var emptyTaskUpdate = DailyTaskProtocolCodec.EncodeScDailyTaskUpdate(new ScDailyTaskUpdate(new DispDailyTask()));
        Check.Sequence(new byte[] { 0x0A, 0x00 }, emptyTaskUpdate, "present empty task field stays present");
        Check.NotNull(DailyTaskProtocolCodec.DecodeScDailyTaskUpdate(emptyTaskUpdate).Task, "empty task remains non-null");
    }

    [TestCase("TP04")]
    public static void TP04_UpdateMessageMergesRepeatedTaskSubmessages()
    {
        byte[] payload =
        [
            0x0A, 0x05, 0x08, 0xE9, 0x07, 0x10, 0x01,
            0x0A, 0x04, 0x18, 0x02, 0x20, 0x01
        ];

        var update = DailyTaskProtocolCodec.DecodeScDailyTaskUpdate(payload);

        Check.NotNull(update.Task, "merged task");
        Check.Equal(1001, update.Task!.Id, "merged id");
        Check.Equal(1, update.Task.Progress, "merged progress");
        Check.Equal(2, update.Task.TargetProgress, "merged target");
        Check.True(update.Task.RewardClaimed, "merged claimed flag");
        Check.Null(DailyTaskProtocolCodec.DecodeScDailyTaskUpdate([]).Task, "empty update has no task");
    }

    [TestCase("TP05")]
    public static void TP05_EmptyMessagesIgnoreValidUnknownFields()
    {
        Check.NotNull(DailyTaskProtocolCodec.DecodeDailyTaskInfoRequest([0x08, 0x01]), "empty request decode");
        Check.NotNull(DailyTaskProtocolCodec.DecodeScDailyWeeklyReset([0x0D, 0x00, 0x00, 0x00, 0x00]), "empty weekly reset decode");
    }

    [TestCase("TP06")]
    public static void TP06_MalformedWirePayloadsAreRejected()
    {
        Check.Throws<FormatException>(() => DailyTaskProtocolCodec.DecodeDrawDailyTaskRewardRequest([0x08, 0x80]), "truncated varint");
        Check.Throws<FormatException>(() => DailyTaskProtocolCodec.DecodeDailyTaskInfoResponse([0x0A, 0x03, 0x08, 0x01]), "truncated length-delimited field");
        Check.Throws<FormatException>(() => DailyTaskProtocolCodec.DecodeDailyTaskInfoResponse([0x0E, 0x01]), "unsupported wire type 6");
        Check.Throws<FormatException>(() => DailyTaskProtocolCodec.DecodeDailyTaskInfoResponse([0x0B]), "unsupported group wire type 3");
        Check.Throws<FormatException>(() => DailyTaskProtocolCodec.DecodeDispDailyTask([0x00]), "field number zero");
        Check.Throws<FormatException>(() => DailyTaskProtocolCodec.DecodeDailyTaskInfoResponse([0x12, 0x01, 0x00]), "wrong wire type for known field");
        Check.Throws<FormatException>(() => DailyTaskProtocolCodec.DecodeDailyTaskInfoResponse(
            [0x10, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x02]), "varint overflow");
        Check.Throws<FormatException>(() => DailyTaskProtocolCodec.DecodeDailyTaskInfoResponse([0x22, 0x02, 0x80, 0x80]), "truncated packed varint");
        Check.Throws<FormatException>(() => DailyTaskProtocolCodec.DecodeDailyTaskInfoResponse([0x0A, 0x01, 0x08]), "truncated nested task");
    }

    [TestCase("TP07")]
    public static void TP07_ContractExposesRewardResponseName()
    {
        Check.Equal("DailyTaskInfoRequest", DailyQuestProtocolContract.InitialStateRequest, "initial request name");
        Check.Equal("DailyTaskInfoResponse", DailyQuestProtocolContract.InitialStateResponse, "initial response name");
        Check.Equal("DrawDailyTaskRewardRequest", DailyQuestProtocolContract.RewardRequest, "reward request name");
        Check.Equal("DrawDailyTaskRewardResponse", DailyQuestProtocolContract.RewardResponse, "reward response name");
    }
}
