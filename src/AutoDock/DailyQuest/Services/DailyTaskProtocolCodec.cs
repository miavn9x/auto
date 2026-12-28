using System.Collections.Immutable;
using AutoDock.DailyQuest.Models;

namespace AutoDock.DailyQuest.Services;

/// <summary>
/// Pure protobuf wire codec for the daily-task messages statically observed in client 1.2.4.
/// It does not implement framing, transport, authentication, or server readback.
/// </summary>
public static class DailyTaskProtocolCodec
{
    private const int WireVarint = 0;
    private const int WireFixed64 = 1;
    private const int WireLengthDelimited = 2;
    private const int WireFixed32 = 5;

    public static byte[] EncodeDailyTaskInfoRequest(DailyTaskInfoRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return [];
    }

    public static DailyTaskInfoRequest DecodeDailyTaskInfoRequest(ReadOnlySpan<byte> payload)
    {
        SkipUnknownFields(payload);
        return new DailyTaskInfoRequest();
    }

    public static byte[] EncodeDispDailyTask(DispDailyTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        var buffer = new List<byte>();
        WriteInt32Field(buffer, 1, task.Id);
        WriteInt32Field(buffer, 2, task.Progress);
        WriteInt32Field(buffer, 3, task.TargetProgress);
        WriteBoolField(buffer, 4, task.RewardClaimed);
        return buffer.ToArray();
    }

    public static DispDailyTask DecodeDispDailyTask(ReadOnlySpan<byte> payload)
    {
        var id = 0;
        var progress = 0;
        var targetProgress = 0;
        var rewardClaimed = false;
        ParseDispDailyTask(payload, ref id, ref progress, ref targetProgress, ref rewardClaimed);
        return new DispDailyTask(id, progress, targetProgress, rewardClaimed);
    }

    public static byte[] EncodeDailyTaskInfoResponse(DailyTaskInfoResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var buffer = new List<byte>();
        foreach (var task in response.DailyTask)
            WriteMessageField(buffer, 1, EncodeDispDailyTask(task));
        WriteInt32Field(buffer, 2, response.DailyActivity);
        WriteInt32Field(buffer, 3, response.WeeklyActivity);
        WritePackedInt32Field(buffer, 4, response.DailyRewardClaimed);
        WritePackedInt32Field(buffer, 5, response.WeeklyRewardClaimed);
        WriteInt32Field(buffer, 6, response.DailyResetTime);
        return buffer.ToArray();
    }

    public static DailyTaskInfoResponse DecodeDailyTaskInfoResponse(ReadOnlySpan<byte> payload)
    {
        var dailyTask = ImmutableArray.CreateBuilder<DispDailyTask>();
        var dailyRewardClaimed = ImmutableArray.CreateBuilder<int>();
        var weeklyRewardClaimed = ImmutableArray.CreateBuilder<int>();
        var dailyActivity = 0;
        var weeklyActivity = 0;
        var dailyResetTime = 0;
        var reader = new ProtoReader(payload);
        while (!reader.IsEnd)
        {
            var (field, wireType) = reader.ReadTag();
            switch (field)
            {
                case 1:
                    ExpectWire(wireType, WireLengthDelimited, nameof(DailyTaskInfoResponse), field);
                    dailyTask.Add(DecodeDispDailyTask(reader.ReadBytes()));
                    break;
                case 2:
                    ExpectWire(wireType, WireVarint, nameof(DailyTaskInfoResponse), field);
                    dailyActivity = reader.ReadInt32();
                    break;
                case 3:
                    ExpectWire(wireType, WireVarint, nameof(DailyTaskInfoResponse), field);
                    weeklyActivity = reader.ReadInt32();
                    break;
                case 4:
                    ReadRepeatedInt32(ref reader, wireType, dailyRewardClaimed, nameof(DailyTaskInfoResponse), field);
                    break;
                case 5:
                    ReadRepeatedInt32(ref reader, wireType, weeklyRewardClaimed, nameof(DailyTaskInfoResponse), field);
                    break;
                case 6:
                    ExpectWire(wireType, WireVarint, nameof(DailyTaskInfoResponse), field);
                    dailyResetTime = reader.ReadInt32();
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        return new DailyTaskInfoResponse(
            dailyTask.ToImmutable(),
            dailyActivity,
            weeklyActivity,
            dailyRewardClaimed.ToImmutable(),
            weeklyRewardClaimed.ToImmutable(),
            dailyResetTime);
    }

    public static byte[] EncodeDrawDailyTaskRewardRequest(DrawDailyTaskRewardRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var buffer = new List<byte>();
        WriteInt32Field(buffer, 1, request.Id);
        return buffer.ToArray();
    }

    public static DrawDailyTaskRewardRequest DecodeDrawDailyTaskRewardRequest(ReadOnlySpan<byte> payload)
    {
        var id = 0;
        var reader = new ProtoReader(payload);
        while (!reader.IsEnd)
        {
            var (field, wireType) = reader.ReadTag();
            switch (field)
            {
                case 1:
                    ExpectWire(wireType, WireVarint, nameof(DrawDailyTaskRewardRequest), field);
                    id = reader.ReadInt32();
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        return new DrawDailyTaskRewardRequest(id);
    }

    public static byte[] EncodeDrawDailyTaskRewardResponse(DrawDailyTaskRewardResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var buffer = new List<byte>();
        WriteInt32Field(buffer, 1, response.Activity);
        return buffer.ToArray();
    }

    public static DrawDailyTaskRewardResponse DecodeDrawDailyTaskRewardResponse(ReadOnlySpan<byte> payload)
    {
        var activity = 0;
        var reader = new ProtoReader(payload);
        while (!reader.IsEnd)
        {
            var (field, wireType) = reader.ReadTag();
            switch (field)
            {
                case 1:
                    ExpectWire(wireType, WireVarint, nameof(DrawDailyTaskRewardResponse), field);
                    activity = reader.ReadInt32();
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        return new DrawDailyTaskRewardResponse(activity);
    }

    public static byte[] EncodeScDailyTaskUpdate(ScDailyTaskUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);
        var buffer = new List<byte>();
        if (update.Task is not null)
            WriteMessageField(buffer, 1, EncodeDispDailyTask(update.Task));
        return buffer.ToArray();
    }

    public static ScDailyTaskUpdate DecodeScDailyTaskUpdate(ReadOnlySpan<byte> payload)
    {
        var hasTask = false;
        var id = 0;
        var progress = 0;
        var targetProgress = 0;
        var rewardClaimed = false;
        var reader = new ProtoReader(payload);
        while (!reader.IsEnd)
        {
            var (field, wireType) = reader.ReadTag();
            switch (field)
            {
                case 1:
                    ExpectWire(wireType, WireLengthDelimited, nameof(ScDailyTaskUpdate), field);
                    hasTask = true;
                    ParseDispDailyTask(reader.ReadBytes(), ref id, ref progress, ref targetProgress, ref rewardClaimed);
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        return new ScDailyTaskUpdate(hasTask ? new DispDailyTask(id, progress, targetProgress, rewardClaimed) : null);
    }

    public static byte[] EncodeScDailyTaskReset(ScDailyTaskReset reset)
    {
        ArgumentNullException.ThrowIfNull(reset);
        var buffer = new List<byte>();
        foreach (var task in reset.DailyTask)
            WriteMessageField(buffer, 1, EncodeDispDailyTask(task));
        WriteInt32Field(buffer, 2, reset.DailyResetTime);
        return buffer.ToArray();
    }

    public static ScDailyTaskReset DecodeScDailyTaskReset(ReadOnlySpan<byte> payload)
    {
        var dailyTask = ImmutableArray.CreateBuilder<DispDailyTask>();
        var dailyResetTime = 0;
        var reader = new ProtoReader(payload);
        while (!reader.IsEnd)
        {
            var (field, wireType) = reader.ReadTag();
            switch (field)
            {
                case 1:
                    ExpectWire(wireType, WireLengthDelimited, nameof(ScDailyTaskReset), field);
                    dailyTask.Add(DecodeDispDailyTask(reader.ReadBytes()));
                    break;
                case 2:
                    ExpectWire(wireType, WireVarint, nameof(ScDailyTaskReset), field);
                    dailyResetTime = reader.ReadInt32();
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }

        return new ScDailyTaskReset(dailyTask.ToImmutable(), dailyResetTime);
    }

    public static byte[] EncodeScDailyWeeklyReset(ScDailyWeeklyReset reset)
    {
        ArgumentNullException.ThrowIfNull(reset);
        return [];
    }

    public static ScDailyWeeklyReset DecodeScDailyWeeklyReset(ReadOnlySpan<byte> payload)
    {
        SkipUnknownFields(payload);
        return new ScDailyWeeklyReset();
    }

    private static void ParseDispDailyTask(
        ReadOnlySpan<byte> payload,
        ref int id,
        ref int progress,
        ref int targetProgress,
        ref bool rewardClaimed)
    {
        var reader = new ProtoReader(payload);
        while (!reader.IsEnd)
        {
            var (field, wireType) = reader.ReadTag();
            switch (field)
            {
                case 1:
                    ExpectWire(wireType, WireVarint, nameof(DispDailyTask), field);
                    id = reader.ReadInt32();
                    break;
                case 2:
                    ExpectWire(wireType, WireVarint, nameof(DispDailyTask), field);
                    progress = reader.ReadInt32();
                    break;
                case 3:
                    ExpectWire(wireType, WireVarint, nameof(DispDailyTask), field);
                    targetProgress = reader.ReadInt32();
                    break;
                case 4:
                    ExpectWire(wireType, WireVarint, nameof(DispDailyTask), field);
                    rewardClaimed = reader.ReadBool();
                    break;
                default:
                    reader.Skip(wireType);
                    break;
            }
        }
    }

    private static void ReadRepeatedInt32(
        ref ProtoReader reader,
        int wireType,
        ImmutableArray<int>.Builder values,
        string message,
        int field)
    {
        if (wireType == WireVarint)
        {
            values.Add(reader.ReadInt32());
            return;
        }

        if (wireType != WireLengthDelimited)
            throw WrongWire(message, field, wireType, $"{WireVarint} hoặc {WireLengthDelimited}");

        var packed = reader.ReadBytes();
        var packedReader = new ProtoReader(packed);
        while (!packedReader.IsEnd)
            values.Add(packedReader.ReadInt32());
    }

    private static void SkipUnknownFields(ReadOnlySpan<byte> payload)
    {
        var reader = new ProtoReader(payload);
        while (!reader.IsEnd)
        {
            var (_, wireType) = reader.ReadTag();
            reader.Skip(wireType);
        }
    }

    private static void WriteTag(List<byte> buffer, int fieldNumber, int wireType) =>
        WriteVarint(buffer, (ulong)((fieldNumber << 3) | wireType));

    private static void WriteInt32Field(List<byte> buffer, int fieldNumber, int value)
    {
        if (value == 0) return;
        WriteTag(buffer, fieldNumber, WireVarint);
        WriteVarint(buffer, unchecked((ulong)(long)value));
    }

    private static void WriteBoolField(List<byte> buffer, int fieldNumber, bool value)
    {
        if (!value) return;
        WriteTag(buffer, fieldNumber, WireVarint);
        WriteVarint(buffer, 1);
    }

    private static void WriteMessageField(List<byte> buffer, int fieldNumber, byte[] payload)
    {
        WriteTag(buffer, fieldNumber, WireLengthDelimited);
        WriteVarint(buffer, (ulong)payload.Length);
        buffer.AddRange(payload);
    }

    private static void WritePackedInt32Field(List<byte> buffer, int fieldNumber, ImmutableArray<int> values)
    {
        if (values.Length == 0) return;
        var packed = new List<byte>();
        foreach (var value in values)
            WriteVarint(packed, unchecked((ulong)(long)value));
        WriteTag(buffer, fieldNumber, WireLengthDelimited);
        WriteVarint(buffer, (ulong)packed.Count);
        buffer.AddRange(packed);
    }

    private static void WriteVarint(List<byte> buffer, ulong value)
    {
        while (value >= 0x80)
        {
            buffer.Add((byte)((value & 0x7F) | 0x80));
            value >>= 7;
        }

        buffer.Add((byte)value);
    }

    private static void ExpectWire(int actual, int expected, string message, int field)
    {
        if (actual != expected)
            throw WrongWire(message, field, actual, expected.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private static FormatException WrongWire(string message, int field, int actual, string expected) =>
        new($"{message} field {field} có wire type {actual}, mong đợi {expected}.");

    private ref struct ProtoReader
    {
        private readonly ReadOnlySpan<byte> data;
        private int position;

        public ProtoReader(ReadOnlySpan<byte> data)
        {
            this.data = data;
            position = 0;
        }

        public bool IsEnd => position == data.Length;

        public (int Field, int WireType) ReadTag()
        {
            var tag = ReadVarint();
            if (tag > uint.MaxValue)
                throw new FormatException("Protobuf tag vượt quá 32 bit.");
            var field = (int)(tag >> 3);
            var wireType = (int)(tag & 7);
            if (field == 0)
                throw new FormatException("Protobuf field number 0 không hợp lệ.");
            if (wireType is not (WireVarint or WireFixed64 or WireLengthDelimited or WireFixed32))
                throw new FormatException($"Protobuf wire type {wireType} không được hỗ trợ.");
            return (field, wireType);
        }

        public ulong ReadVarint()
        {
            ulong result = 0;
            for (var shift = 0; shift < 64; shift += 7)
            {
                if (position >= data.Length)
                    throw new FormatException("Protobuf varint bị cắt cụt.");
                var value = data[position++];
                if (shift == 63 && value > 1)
                    throw new FormatException("Protobuf varint vượt quá 64 bit.");
                result |= (ulong)(value & 0x7F) << shift;
                if ((value & 0x80) == 0)
                    return result;
            }

            throw new FormatException("Protobuf varint quá dài.");
        }

        public int ReadInt32() => unchecked((int)ReadVarint());

        public bool ReadBool() => ReadVarint() != 0;

        public ReadOnlySpan<byte> ReadBytes()
        {
            var length = ReadVarint();
            if (length > (ulong)(data.Length - position))
                throw new FormatException("Trường length-delimited vượt quá payload.");
            var value = data.Slice(position, (int)length);
            position += (int)length;
            return value;
        }

        public void Skip(int wireType)
        {
            switch (wireType)
            {
                case WireVarint:
                    _ = ReadVarint();
                    break;
                case WireFixed64:
                    Require(8);
                    break;
                case WireLengthDelimited:
                    _ = ReadBytes();
                    break;
                case WireFixed32:
                    Require(4);
                    break;
                default:
                    throw new FormatException($"Protobuf wire type {wireType} không được hỗ trợ.");
            }
        }

        private void Require(int count)
        {
            if (data.Length - position < count)
                throw new FormatException("Trường protobuf bị cắt cụt.");
            position += count;
        }
    }
}
