using System.Reflection;
using AutoDock.DailyQuest.Models;
using AutoDock.DailyQuest.Services;
using AutoDock.EmulatorControl.Services;
using AutoDock.GameConnection.Models;
using AutoDock.GameConnection.Services;

namespace AutoDock.Tests;

internal static class QuestStateMachineTests
{
    private static readonly GameSession SessionA = new("sv-01", "char-A", "sess-01", 1);
    private static readonly GameSession SessionB = new("sv-01", "char-B", "sess-02", 2);
    private static readonly DateTimeOffset Now = Mock.Now;

    private static QuestStateMachine Bound(GameSession? session = null, string? period = null) =>
        new(session ?? SessionA, period ?? Mock.Period);

    private static async Task<GameReadResult> ReadAsync(string json) =>
        await new OfflineGameStateReader(json).ReadAsync();

    private static async Task<QuestReport> ApplyAsync(QuestStateMachine machine, string json, DateTimeOffset? now = null) =>
        machine.Apply(await ReadAsync(json), now ?? Now);

    private static string State(long sequence, string quests, string observedAt = Mock.ObservedAt,
        string serverTime = Mock.ServerTime, string period = Mock.Period, string serverId = "sv-01",
        string characterId = "char-A", string sessionId = "sess-01", long generation = 1,
        string? gameVersion = "1.2.4", string? activity = null) =>
        Mock.Envelope(quests: quests, sequence: sequence, observedAt: observedAt, serverTime: serverTime,
            periodKey: period, serverId: serverId, characterId: characterId, sessionId: sessionId,
            generation: generation, gameVersion: gameVersion, activity: activity);

    private static string Snapshot(long sequence, string questJson, string observedAt = Mock.ObservedAt,
        string serverTime = Mock.ServerTime) =>
        State(sequence, Mock.Quests(questJson), observedAt, serverTime);

    private static string SnapshotMany(long sequence, string questArrayJson, string observedAt = Mock.ObservedAt,
        string serverTime = Mock.ServerTime) =>
        State(sequence, questArrayJson, observedAt, serverTime);

    private static string InProgress(string questId = "q-test-01", int current = 2, int target = 3,
        string? verb = null, string? actions = Mock.FreeAction, string? reward = Mock.DefaultReward) =>
        Mock.Quest(questId: questId, status: "in_progress",
            progress: $"{{ \"current\": {current}, \"target\": {target} }}",
            verb: verb, actions: actions, reward: reward);

    private static string Completed(string questId = "q-test-01", string claimState = "unknown",
        string claimable = "null", string? claimKey = null, string? category = "daily", string? occurrenceId = null) =>
        Mock.Quest(questId: questId, status: "completed", category: category, occurrenceId: occurrenceId,
            progress: """{ "current": 3, "target": 3 }""",
            reward: Mock.Reward(claimState, claimable, claimKey));

    // ---------- M01: unsupported / invalid / read-only surface ----------

    [TestCase("S01")]
    public static async Task S01_M01_UnverifiedReaderYieldsUnsupportedAndStaysUsable()
    {
        var unverified = await new UnverifiedGameStateReader().ReadAsync();
        foreach (var (name, machine) in new[] { ("unbound", new QuestStateMachine()), ("bound", Bound()) })
        {
            var report = machine.Apply(unverified, Now);
            Check.Equal(SnapshotStatus.Unsupported, report.Status, $"{name} status");
            Check.Null(report.Snapshot, $"{name} snapshot");
            Check.True(report.Rows.IsEmpty, $"{name} rows empty");
            Check.True(!string.IsNullOrWhiteSpace(report.Reason), $"{name} reason");
            Check.Equal(0, report.DailyCount, $"{name} daily count");
            Check.Equal(false, report.AllDailyCompleted, $"{name} all daily completed");
            Check.Null(report.DailyThresholdReached, $"{name} threshold reached");
        }

        var tracking = await ApplyAsync(Bound(), Snapshot(1, InProgress()));
        Check.Equal(SnapshotStatus.Tracking, tracking.Status, "bound machine still accepts a valid mock snapshot");
    }

    [TestCase("S02")]
    public static async Task S02_NonReadStatusesMapToSnapshotStatuses()
    {
        var machine = Bound();
        foreach (var (status, expected) in new[]
        {
            (ReadStatus.Unsupported, SnapshotStatus.Unsupported),
            (ReadStatus.Unavailable, SnapshotStatus.NeedsSync),
            (ReadStatus.Invalid, SnapshotStatus.Invalid)
        })
        {
            var report = machine.Apply(new GameReadResult(status, Reason: "lý do " + status), Now);
            Check.Equal(expected, report.Status, status.ToString());
            Check.Equal("lý do " + status, report.Reason, "reason propagated");
            Check.Null(report.Snapshot, "no snapshot");
            Check.True(report.Rows.IsEmpty, "no rows");
        }

        var nullState = machine.Apply(new GameReadResult(ReadStatus.Read, null, "thiếu state"), Now);
        Check.Equal(SnapshotStatus.Invalid, nullState.Status, "Read with null state -> Invalid");
        Check.Equal("thiếu state", nullState.Reason, "null state reason");
        await Task.CompletedTask;
    }

    [TestCase("S03")]
    public static void S03_ReadOnlyPublicSurface()
    {
        var readerMethods = typeof(IGameStateReader).GetMethods();
        Check.Equal(1, readerMethods.Length, "IGameStateReader method count");
        Check.Equal("ReadAsync", readerMethods[0].Name, "reader method name");

        var forbidden = new[] { "Send", "Tap", "Click", "Swipe", "Claim", "Execute", "Navigate", "Write", "SendAction", "Run", "Start" };
        // EmulatorControl.Start chỉ gửi lệnh mở đúng instance BlueStacks đã xác minh, không phải thao tác game/quest.
        var allowedEmulatorStart = (Type: typeof(BlueStacksInstanceService), Method: "Start");
        var assembly = typeof(QuestStateMachine).Assembly;
        foreach (var type in assembly.GetExportedTypes())
        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            Check.True(!forbidden.Contains(method.Name) || (type == allowedEmulatorStart.Type && method.Name == allowedEmulatorStart.Method),
                $"unexpected public method {type.Name}.{method.Name}");

        var machineMethods = typeof(QuestStateMachine)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check.Sequence(["Apply", "Stop"], machineMethods, "QuestStateMachine public methods");

        var readers = assembly.GetExportedTypes().Where(t => !t.IsInterface && typeof(IGameStateReader).IsAssignableFrom(t)).ToArray();
        Check.Sequence(["OfflineGameStateReader", "UnverifiedGameStateReader"], readers.Select(t => t.Name).OrderBy(n => n), "reader implementations");
        Check.Equal(1, typeof(UnverifiedGameStateReader).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Length, "unverified reader only implements ReadAsync");
    }

    // ---------- M02: duplicate, stale, out-of-order ----------

    [TestCase("S10")]
    public static async Task S10_M02_DuplicateAndOlderSequenceIgnored()
    {
        var machine = Bound();
        var baseline = await ApplyAsync(machine, Snapshot(12, InProgress(current: 2)));
        Check.Equal(SnapshotStatus.Tracking, baseline.Status, "baseline");
        Check.Equal(12L, baseline.Snapshot?.Sequence, "baseline seq");
        Check.True(!baseline.Rows.IsEmpty, "baseline rows");

        var duplicate = await ApplyAsync(machine, Snapshot(12, InProgress(current: 1), observedAt: "2026-12-24T16:00:05Z"));
        Check.Equal(SnapshotStatus.Ignored, duplicate.Status, "duplicate seq ignored");
        Check.Null(duplicate.Snapshot, "ignored carries no snapshot");
        Check.True(duplicate.Rows.IsEmpty, "ignored carries no rows");
        Check.True(!string.IsNullOrWhiteSpace(duplicate.Reason), "ignored reason");

        var older = await ApplyAsync(machine, Snapshot(11, InProgress(current: 1), observedAt: "2026-12-24T16:00:06Z"));
        Check.Equal(SnapshotStatus.Ignored, older.Status, "older seq ignored");

        var newer = await ApplyAsync(machine, Snapshot(13, Completed(), observedAt: "2026-12-24T16:00:07Z"));
        Check.Equal(SnapshotStatus.Tracking, newer.Status, "next seq accepted");
        Check.Equal(13L, newer.Snapshot?.Sequence, "new snapshot seq");
        Check.Equal(QuestPhase.CompletedRewardUnknown, newer.Rows.Single().Phase, "progress advanced from 2/3 to 3/3");
    }

    [TestCase("S11")]
    public static async Task S11_IgnoredDuplicateDoesNotMutateHistoryOrLatest()
    {
        var machine = Bound();
        Check.Equal(SnapshotStatus.Tracking, (await ApplyAsync(machine, Snapshot(12, InProgress(current: 2)))).Status, "baseline");

        var regressedDuplicate = await ApplyAsync(machine, Snapshot(12, Completed(), observedAt: "2026-12-24T16:00:05Z"));
        Check.Equal(SnapshotStatus.Ignored, regressedDuplicate.Status, "same seq with conflicting progress is ignored, not applied");

        var next = await ApplyAsync(machine, Snapshot(13, InProgress(current: 2), observedAt: "2026-12-24T16:00:06Z"));
        Check.Equal(SnapshotStatus.Tracking, next.Status, "history still holds seq 12 progress 2/3");
        Check.Equal(2, next.Rows.Single().Quest.Progress?.Current, "progress 2/3");
        Check.Equal(QuestPhase.InProgress, next.Rows.Single().Phase, "phase");
    }

    [TestCase("S12")]
    public static async Task S12_OutOfOrderObservedAtAndServerTimeIgnored()
    {
        var machine = Bound();
        await ApplyAsync(machine, Snapshot(12, InProgress(), observedAt: "2026-12-24T16:00:10Z", serverTime: "2026-12-24T23:00:10+07:00"));

        var earlierObserved = await ApplyAsync(machine, Snapshot(13, InProgress(), observedAt: "2026-12-24T16:00:09Z", serverTime: "2026-12-24T23:00:11+07:00"));
        Check.Equal(SnapshotStatus.Ignored, earlierObserved.Status, "higher seq with earlier observedAt ignored");

        var earlierServer = await ApplyAsync(machine, Snapshot(14, InProgress(), observedAt: "2026-12-24T16:00:11Z", serverTime: "2026-12-24T23:00:09+07:00"));
        Check.Equal(SnapshotStatus.Ignored, earlierServer.Status, "higher seq with earlier serverTime ignored");

        var equalTimes = await ApplyAsync(machine, Snapshot(13, InProgress(), observedAt: "2026-12-24T16:00:10Z", serverTime: "2026-12-24T23:00:10+07:00"));
        Check.Equal(SnapshotStatus.Tracking, equalTimes.Status, "higher seq with equal observedAt/serverTime accepted");
        Check.Equal(13L, equalTimes.Snapshot?.Sequence, "seq 13");
    }

    [TestCase("S13")]
    public static async Task S13_FreshnessBoundariesAndDefaultObservedAt()
    {
        async Task<SnapshotStatus> StatusAt(string observedAt, string serverTime, DateTimeOffset? now = null) =>
            (await ApplyAsync(Bound(), Snapshot(1, InProgress(), observedAt, serverTime), now)).Status;

        Check.Equal(SnapshotStatus.Tracking, await StatusAt("2026-12-24T16:00:20Z", "2026-12-24T23:00:20+07:00"), "observedAt == now accepted");
        Check.Equal(SnapshotStatus.Tracking, await StatusAt("2026-12-24T15:59:20Z", "2026-12-24T22:59:20+07:00"), "exactly 60s old accepted");
        Check.Equal(SnapshotStatus.Tracking, await StatusAt("2026-12-24T15:59:20.001Z", "2026-12-24T22:59:20+07:00"), "59.999s old accepted");
        Check.Equal(SnapshotStatus.NeedsSync, await StatusAt("2026-12-24T15:59:19.999Z", "2026-12-24T22:59:19+07:00"), "60.001s old rejected");
        Check.Equal(SnapshotStatus.NeedsSync, await StatusAt("2026-12-24T16:00:20.001Z", "2026-12-24T23:00:20+07:00"), "1ms in the future rejected");

        var defaultObserved = (await ApplyAsync(Bound(), Mock.Envelope(quests: Mock.Quests(InProgress()), observedAt: "0001-01-01T00:00:00+00:00")));
        Check.Equal(SnapshotStatus.Invalid, defaultObserved.Status, "default ObservedAt is invalid, not stale");
    }

    [TestCase("S14")]
    public static async Task S14_SequenceServerTimePeriodAndSessionShape()
    {
        var invalidTransport = new (string Name, string Json)[]
        {
            ("sequence missing", Fixtures.Mutate(Snapshot(2, InProgress()), r => r.Remove("sequence"))),
            ("sequence null", Fixtures.Mutate(Snapshot(2, InProgress()), r => r["sequence"] = null)),
            ("sequence negative", Fixtures.Mutate(Snapshot(2, InProgress()), r => r["sequence"] = -1)),
            ("sequence string", Fixtures.Mutate(Snapshot(2, InProgress()), r => r["sequence"] = "2")),
            ("serverTime missing", Fixtures.Mutate(Snapshot(2, InProgress()), r => r.Remove("serverTime"))),
            ("serverTime null", Fixtures.Mutate(Snapshot(2, InProgress()), r => r["serverTime"] = null)),
            ("periodKey missing", Fixtures.Mutate(Snapshot(2, InProgress()), r => r.Remove("periodKey"))),
            ("session missing", Fixtures.Mutate(Snapshot(2, InProgress()), r => r.Remove("session"))),
            ("session null", Fixtures.Mutate(Snapshot(2, InProgress()), r => r["session"] = null))
        };
        foreach (var (name, json) in invalidTransport)
        {
            var report = await ApplyAsync(Bound(), json);
            var expected = name == "sequence string" ? SnapshotStatus.Invalid : SnapshotStatus.NeedsSync;
            Check.Equal(expected, report.Status, name);
            Check.Null(report.Snapshot, $"{name}: no snapshot");
        }

        var zero = await ApplyAsync(Bound(), Snapshot(0, InProgress()));
        Check.Equal(SnapshotStatus.Tracking, zero.Status, "sequence 0 is valid");
        Check.Equal(0L, zero.Snapshot?.Sequence, "seq 0");
    }

    // ---------- M03/M04 + activity separation ----------

    [TestCase("S20")]
    public static async Task S20_M03_CompletedWithUnknownRewardStaysUnknown()
    {
        var unknown = await ApplyAsync(Bound(), Snapshot(1, Completed("q-test-01", "unknown", "null")));
        Check.Equal(SnapshotStatus.Tracking, unknown.Status, "tracking");
        var row = unknown.Rows.Single();
        Check.Equal(QuestPhase.CompletedRewardUnknown, row.Phase, "M03 phase");
        Check.Equal(ClaimState.Unknown, row.Quest.Reward.ClaimState, "claim state stays unknown");
        Check.Null(row.Quest.Reward.ClaimKey, "no claim key");
        Check.Equal(1, unknown.DailyCount, "daily count");
        Check.Equal(1, unknown.DailyCompleted, "daily completed");
        Check.Equal(true, unknown.AllDailyCompleted, "all daily completed");
        Check.Null(unknown.DailyThresholdReached, "no activity threshold is null");

        var notReady = await ApplyAsync(Bound(), Snapshot(1, Completed("q-test-01", "not_ready", "false")));
        Check.Equal(QuestPhase.CompletedRewardUnknown, notReady.Rows.Single().Phase, "not_ready + not claimable -> unknown reward");
    }

    [TestCase("S21")]
    public static async Task S21_M04_ClaimableIsDisplayOnlyNeverConfirmed()
    {
        foreach (var (name, quest, expected) in new (string, string, QuestPhase)[]
        {
            ("available+claimable=true", Completed("q-test-01", "available", "true", "ck-1"), QuestPhase.RewardAvailable),
            ("unclaimed+claimable=true", Completed("q-test-01", "unclaimed", "true"), QuestPhase.RewardAvailable),
            ("unclaimed+claimable=null", Completed("q-test-01", "unclaimed", "null"), QuestPhase.CompletedUnclaimed),
            ("unclaimed+claimable=false", Completed("q-test-01", "unclaimed", "false"), QuestPhase.CompletedUnclaimed),
            ("available+claimable=false", Completed("q-test-01", "available", "false"), QuestPhase.CompletedRewardUnknown),
            ("available+claimable=null", Completed("q-test-01", "available", "null"), QuestPhase.CompletedRewardUnknown)
        })
        {
            var report = await ApplyAsync(Bound(), Snapshot(1, quest));
            Check.Equal(SnapshotStatus.Tracking, report.Status, $"{name}: tracking");
            Check.Equal(expected, report.Rows.Single().Phase, $"{name}: phase");
            Check.True(report.Rows.All(r => r.Phase != QuestPhase.RewardConfirmed), $"{name}: never confirmed by display");
            Check.Equal(1, report.DailyCompleted, $"{name}: completion counted");
        }
    }

    [TestCase("S22")]
    public static async Task S22_RewardTransitionsAndRollbackConflicts()
    {
        var m1 = Bound();
        await ApplyAsync(m1, Snapshot(1, Completed("q-test-01", "unknown", "null")));
        var available = await ApplyAsync(m1, Snapshot(2, Completed("q-test-01", "available", "true", "ck-1")));
        Check.Equal(QuestPhase.RewardAvailable, available.Rows.Single().Phase, "unknown -> available allowed");
        var claimed = await ApplyAsync(m1, Snapshot(3, Completed("q-test-01", "claimed", "false", "ck-1")));
        Check.Equal(QuestPhase.RewardConfirmed, claimed.Rows.Single().Phase, "available -> claimed confirmed");
        var claimedAgain = await ApplyAsync(m1, Snapshot(4, Completed("q-test-01", "claimed", "null", "ck-1")));
        Check.Equal(QuestPhase.RewardConfirmed, claimedAgain.Rows.Single().Phase, "claimed repeat confirmed");
        var autoGranted = await ApplyAsync(m1, Snapshot(5, Completed("q-test-01", "auto_granted", "null")));
        Check.Equal(SnapshotStatus.Tracking, autoGranted.Status, "claimed -> auto_granted allowed");
        Check.Equal(QuestPhase.RewardConfirmed, autoGranted.Rows.Single().Phase, "auto_granted confirmed");
        Check.Equal(SnapshotStatus.NeedsSync, (await ApplyAsync(m1, Snapshot(6, Completed("q-test-01", "unclaimed", "null")))).Status, "claimed/auto_granted -> unclaimed rollback");
        Check.Equal(SnapshotStatus.NeedsSync, (await ApplyAsync(m1, Snapshot(6, Completed("q-test-01", "available", "true")))).Status, "claimed/auto_granted -> available rollback");
        Check.Equal(SnapshotStatus.NeedsSync, (await ApplyAsync(m1, Snapshot(6, Completed("q-test-01", "unknown", "null")))).Status, "claimed/auto_granted -> unknown rollback");

        var m2 = Bound();
        await ApplyAsync(m2, Snapshot(1, Completed("q-test-01", "unclaimed", "false")));
        var fromUnclaimed = await ApplyAsync(m2, Snapshot(2, Completed("q-test-01", "claimed", "false")));
        Check.Equal(QuestPhase.RewardConfirmed, fromUnclaimed.Rows.Single().Phase, "unclaimed -> claimed allowed");

        var auto = await ApplyAsync(Bound(), Snapshot(1, Completed("q-test-01", "auto_granted", "null")));
        Check.Equal(QuestPhase.RewardConfirmed, auto.Rows.Single().Phase, "auto_granted alone is confirmed");

        var claimedStillClaimable = await ApplyAsync(Bound(), Snapshot(1, Completed("q-test-01", "claimed", "true")));
        Check.Equal(SnapshotStatus.Tracking, claimedStillClaimable.Status, "contradictory data is still parsed");
        Check.Equal(QuestPhase.CompletedRewardUnknown, claimedStillClaimable.Rows.Single().Phase, "claimed+claimable=true is not confirmed");

        var autoStillClaimable = await ApplyAsync(Bound(), Snapshot(1, Completed("q-test-01", "auto_granted", "true")));
        Check.Equal(QuestPhase.CompletedRewardUnknown, autoStillClaimable.Rows.Single().Phase, "auto_granted+claimable=true is not confirmed");
    }

    [TestCase("S23")]
    public static async Task S23_ScoreThresholdIsSeparateFromAllQuestsDoneAndFromClaims()
    {
        const string activity = """
            {
              "daily": { "score": 160, "thresholds": [20, 40, 60, 80, 100], "checked": [20, 40, 60, 80, 100], "claimConfirmed": null },
              "weekly": { "score": 960, "thresholds": [120, 240, 360, 480, 600], "checked": [120, 240, 360, 480, 600], "claimConfirmed": null }
            }
            """;
        var partial = await ApplyAsync(Bound(), State(1, Mock.Quests(InProgress(current: 0, target: 3)), activity: activity));
        Check.Equal(SnapshotStatus.Tracking, partial.Status, "tracking");
        Check.Equal(true, partial.DailyThresholdReached, "threshold reached from score 160");
        Check.Equal(false, partial.AllDailyCompleted, "all daily quests not completed");
        Check.Equal(0, partial.DailyCompleted, "daily completed 0");
        Check.Null(partial.Snapshot!.Activity!.Daily!.ClaimConfirmed, "checked icons do not confirm claims");
        Check.Equal(5, partial.Snapshot.Activity.Daily.Checked.Length, "checked icons kept as data");

        var belowMax = activity.Replace("\"score\": 160", "\"score\": 99");
        var low = await ApplyAsync(Bound(), State(1, Mock.Quests(InProgress()), activity: belowMax));
        Check.Equal(false, low.DailyThresholdReached, "score below max with all ticks is not reached");

        var maxNoTicks = belowMax.Replace("\"score\": 99", "\"score\": 100").Replace("\"checked\": [20, 40, 60, 80, 100]", "\"checked\": []");
        var reached = await ApplyAsync(Bound(), State(1, Mock.Quests(InProgress()), activity: maxNoTicks));
        Check.Equal(true, reached.DailyThresholdReached, "score at max with no ticks is reached");

        var noDaily = """{ "weekly": { "score": 960, "thresholds": [120, 600], "checked": [], "claimConfirmed": null } }""";
        var missingDaily = await ApplyAsync(Bound(), State(1, Mock.Quests(InProgress()), activity: noDaily));
        Check.Null(missingDaily.DailyThresholdReached, "missing daily track is unknown");
    }

    // ---------- M08/M09: identity, generation, period, version ----------

    [TestCase("S30")]
    public static async Task S30_OtherIdentityGenerationOrPeriodNeedsSyncWithoutTouchingState()
    {
        var machine = Bound();
        Check.Equal(SnapshotStatus.Tracking, (await ApplyAsync(machine, Snapshot(1, InProgress(current: 1)))).Status, "baseline seq 1");

        var mismatches = new (string Name, string Json)[]
        {
            ("other server", State(2, Mock.Quests(InProgress(current: 1)), serverId: "sv-02")),
            ("other character", State(2, Mock.Quests(InProgress(current: 1)), characterId: "char-B")),
            ("other session", State(2, Mock.Quests(InProgress(current: 1)), sessionId: "sess-02")),
            ("other generation", State(2, Mock.Quests(InProgress(current: 1)), generation: 2)),
            ("other period", State(2, Mock.Quests(InProgress(current: 1)), period: "daily-2026-12-25")),
            ("missing session", Fixtures.Mutate(Snapshot(2, InProgress(current: 1)), r => r.Remove("session"))),
            ("null session", Fixtures.Mutate(Snapshot(2, InProgress(current: 1)), r => r["session"] = null))
        };
        foreach (var (name, json) in mismatches)
        {
            var report = await ApplyAsync(machine, json);
            Check.Equal(SnapshotStatus.NeedsSync, report.Status, name);
            Check.Null(report.Snapshot, $"{name}: no snapshot");
            Check.True(report.Rows.IsEmpty, $"{name}: no rows");
        }

        var valid = await ApplyAsync(machine, Snapshot(2, InProgress(current: 2), observedAt: "2026-12-24T16:00:05Z"));
        Check.Equal(SnapshotStatus.Tracking, valid.Status, "rejected snapshots did not consume seq 2");
        Check.Equal(2L, valid.Snapshot?.Sequence, "seq 2");
        Check.Equal(2, valid.Rows.Single().Quest.Progress?.Current, "progress 2/3");
    }

    [TestCase("S31")]
    public static async Task S31_NewCharacterOrGenerationUsesAFreshMachine()
    {
        var oldMachine = Bound();
        await ApplyAsync(oldMachine, Snapshot(1, InProgress(current: 2, target: 3)));

        var newMachine = Bound(SessionB);
        var firstForB = await ApplyAsync(newMachine, State(0, Mock.Quests(InProgress(current: 0, target: 1)),
            characterId: "char-B", sessionId: "sess-02", generation: 2));
        Check.Equal(SnapshotStatus.Tracking, firstForB.Status, "new generation starts at sequence 0");
        Check.Equal(QuestPhase.InProgress, firstForB.Rows.Single().Phase, "fresh history: 0/1 in progress");

        var oldRejectsB = await ApplyAsync(oldMachine, State(2, Mock.Quests(Completed()),
            characterId: "char-B", sessionId: "sess-02", generation: 2));
        Check.Equal(SnapshotStatus.NeedsSync, oldRejectsB.Status, "old machine rejects char-B");

        var oldStillTracks = await ApplyAsync(oldMachine, Snapshot(2, Completed()));
        Check.Equal(SnapshotStatus.Tracking, oldStillTracks.Status, "old machine still tracks its own character");
        Check.Equal(QuestPhase.CompletedRewardUnknown, oldStillTracks.Rows.Single().Phase, "2/3 -> 3/3 on old character");
    }

    [TestCase("S32")]
    public static async Task S32_M09_PeriodComesFromEnvelopeAndSwitchNeedsNewMachine()
    {
        // The simulated clock is injected; real DateTimeOffset.Now (25/12 local) is never consulted.
        var day1Now = new DateTimeOffset(2026, 12, 24, 17, 0, 10, TimeSpan.Zero);
        var oldMachine = Bound();
        var lateDay1 = await ApplyAsync(oldMachine,
            State(10, Mock.Quests(InProgress()), observedAt: "2026-12-24T16:59:50Z", serverTime: "2026-12-24T23:59:50+07:00"),
            now: new DateTimeOffset(2026, 12, 24, 16, 59, 55, TimeSpan.Zero));
        Check.Equal(SnapshotStatus.Tracking, lateDay1.Status, "old period tracked before rollover");

        var day2Envelope = State(11, Mock.Quests(InProgress(current: 0, target: 1)),
            observedAt: "2026-12-24T17:00:05Z", serverTime: "2026-12-25T00:00:05+07:00", period: "daily-2026-12-25");
        var rejected = await ApplyAsync(oldMachine, day2Envelope, now: day1Now);
        Check.Equal(SnapshotStatus.NeedsSync, rejected.Status, "old machine never auto-opens the new period");
        Check.Null(rejected.Snapshot, "no snapshot on period change");

        var newMachine = Bound(period: "daily-2026-12-25");
        var accepted = await ApplyAsync(newMachine, day2Envelope, now: day1Now);
        Check.Equal(SnapshotStatus.Tracking, accepted.Status, "new machine for the new period accepts from its own sequence");
        Check.Equal(11L, accepted.Snapshot?.Sequence, "new machine uses envelope sequence");

        var oldStillOwnPeriod = await ApplyAsync(oldMachine,
            State(11, Mock.Quests(InProgress(current: 3, target: 3)), observedAt: "2026-12-24T17:00:07Z", serverTime: "2026-12-25T00:00:07+07:00"),
            now: new DateTimeOffset(2026, 12, 24, 17, 0, 12, TimeSpan.Zero));
        Check.Equal(SnapshotStatus.Tracking, oldStillOwnPeriod.Status, "old machine remains bound to its own period key until stopped");
    }

    [TestCase("S33")]
    public static async Task S33_GameVersionChangeNeedsResync()
    {
        var machine = Bound();
        Check.Equal(SnapshotStatus.Tracking, (await ApplyAsync(machine, Snapshot(1, InProgress()))).Status, "baseline 1.2.4");

        var upgraded = await ApplyAsync(machine, State(2, Mock.Quests(InProgress()), gameVersion: "1.2.5"));
        Check.Equal(SnapshotStatus.NeedsSync, upgraded.Status, "version change needs re-sync");

        var versionDisappeared = await ApplyAsync(machine, State(2, Mock.Quests(InProgress()), gameVersion: null));
        Check.Equal(SnapshotStatus.NeedsSync, versionDisappeared.Status, "version disappearance needs re-sync");

        var freshForNewVersion = await ApplyAsync(Bound(), State(1, Mock.Quests(InProgress()), gameVersion: "1.2.5"));
        Check.Equal(SnapshotStatus.Tracking, freshForNewVersion.Status, "fresh machine accepts new version");

        var unknownVersion = Bound();
        Check.Equal(SnapshotStatus.Tracking, (await ApplyAsync(unknownVersion, State(1, Mock.Quests(InProgress()), gameVersion: null))).Status, "unknown version baseline allowed");
        var versionAppeared = await ApplyAsync(unknownVersion, State(2, Mock.Quests(InProgress()), gameVersion: "1.2.4"));
        Check.Equal(SnapshotStatus.NeedsSync, versionAppeared.Status, "null version -> known version needs re-sync");
    }

    [TestCase("S34")]
    public static void S34_SessionAndPeriodConstructorValidation()
    {
        Check.Throws<ArgumentNullException>(() => new QuestStateMachine(null!, Mock.Period), "null session");
        Check.Throws<ArgumentException>(() => new QuestStateMachine(SessionA, null!), "null period");
        Check.Throws<ArgumentException>(() => new QuestStateMachine(SessionA, ""), "empty period");
        Check.Throws<ArgumentException>(() => new QuestStateMachine(SessionA, "   "), "blank period");
        Check.Throws<ArgumentException>(() => new QuestStateMachine(new GameSession("", "char-A", "sess-01", 1), Mock.Period), "empty serverId");
        Check.Throws<ArgumentException>(() => new QuestStateMachine(new GameSession("  ", "char-A", "sess-01", 1), Mock.Period), "blank serverId");
        Check.Throws<ArgumentException>(() => new QuestStateMachine(new GameSession("sv-01", "", "sess-01", 1), Mock.Period), "empty characterId");
        Check.Throws<ArgumentException>(() => new QuestStateMachine(new GameSession("sv-01", "char-A", " ", 1), Mock.Period), "blank sessionId");
        Check.Throws<ArgumentException>(() => new QuestStateMachine(new GameSession("sv-01", "char-A", "sess-01", 0), Mock.Period), "generation 0");
        Check.Throws<ArgumentException>(() => new QuestStateMachine(new GameSession("sv-01", "char-A", "sess-01", -1), Mock.Period), "negative generation");
        Check.NotNull(new QuestStateMachine(SessionA, Mock.Period), "valid bound machine");
        Check.NotNull(new QuestStateMachine(), "unbound machine");
    }

    [TestCase("S35")]
    public static async Task S35_StopIsFinalAndDoesNotAdvanceState()
    {
        var fresh = Bound();
        fresh.Stop();
        fresh.Stop();
        var stopped = fresh.Apply(new GameReadResult(ReadStatus.Read), Now);
        Check.Equal(SnapshotStatus.Stopped, stopped.Status, "stopped before any snapshot");
        Check.Null(stopped.Snapshot, "stopped snapshot");
        Check.True(stopped.Rows.IsEmpty, "stopped rows");

        var offlineStopped = new QuestStateMachine();
        offlineStopped.Stop();
        Check.Equal(SnapshotStatus.Stopped, (await ApplyAsync(offlineStopped, Fixtures.ManualJson())).Status, "stopped offline machine ignores manual data");

        var tracking = Bound();
        await ApplyAsync(tracking, Snapshot(1, InProgress()));
        tracking.Stop();
        var afterStop = await ApplyAsync(tracking, Snapshot(2, Completed()));
        Check.Equal(SnapshotStatus.Stopped, afterStop.Status, "stopped while tracking");
        Check.Null(afterStop.Snapshot, "no snapshot after stop");
        Check.True(afterStop.Rows.IsEmpty, "no rows after stop");

        var restarted = Bound();
        var restartedReport = await ApplyAsync(restarted, Snapshot(2, Completed()));
        Check.Equal(SnapshotStatus.Tracking, restartedReport.Status, "new machine after restart has no old history");
    }

    [TestCase("S36")]
    public static async Task S36_BoundAndUnboundMachinesRejectMismatchedSourceShapes()
    {
        var unbound = new QuestStateMachine();
        Check.Equal(SnapshotStatus.NeedsSync, (await ApplyAsync(unbound, Snapshot(1, InProgress()))).Status, "mock on unbound machine needs a bound session");

        var manualUnbound = await ApplyAsync(unbound, Fixtures.ManualJson());
        Check.Equal(SnapshotStatus.Offline, manualUnbound.Status, "manual on unbound machine is offline");

        var bound = Bound();
        var manualBound = await ApplyAsync(bound, Fixtures.ManualJson());
        Check.Equal(SnapshotStatus.Invalid, manualBound.Status, "manual on session-bound machine is invalid");

        var after = await ApplyAsync(bound, Snapshot(1, InProgress()));
        Check.Equal(SnapshotStatus.Tracking, after.Status, "bound machine still accepts mock data");
    }

    // ---------- Classification: actions, verbs, consistency, categories ----------

    [TestCase("S40")]
    public static async Task S40_InProgressRequiresSupportedFreeActionForReview()
    {
        var cases = new (string Name, string? Actions, QuestPhase Expected)[]
        {
            ("free supported", Mock.FreeAction, QuestPhase.InProgress),
            ("two actions, one free supported",
                """[{ "actionId": "a", "cost": "paid", "supported": false }, { "actionId": "b", "cost": "free", "supported": true }]""",
                QuestPhase.InProgress),
            ("unknown cost", """[{ "actionId": "a", "cost": "unknown", "supported": true }]""", QuestPhase.NeedsReview),
            ("paid supported", """[{ "actionId": "a", "cost": "paid", "supported": true }]""", QuestPhase.NeedsReview),
            ("free unsupported", """[{ "actionId": "a", "cost": "free", "supported": false }]""", QuestPhase.NeedsReview),
            ("cost omitted", """[{ "actionId": "a", "supported": true }]""", QuestPhase.NeedsReview),
            ("supported omitted", """[{ "actionId": "a", "cost": "free" }]""", QuestPhase.NeedsReview),
            ("empty actions", "[]", QuestPhase.NeedsReview),
            ("blank actionId", """[{ "actionId": " ", "cost": "free", "supported": true }]""", QuestPhase.NeedsReview),
            ("null actionId", """[{ "actionId": null, "cost": "free", "supported": true }]""", QuestPhase.NeedsReview)
        };
        foreach (var (name, actions, expected) in cases)
        {
            var report = await ApplyAsync(Bound(), Snapshot(1, InProgress(actions: actions)));
            Check.Equal(SnapshotStatus.Tracking, report.Status, $"{name}: tracking");
            Check.Equal(expected, report.Rows.Single().Phase, $"{name}: phase");
        }

        var missingActions = await ApplyAsync(Bound(), Snapshot(1, InProgress(actions: null)));
        Check.Equal(SnapshotStatus.Tracking, missingActions.Status, "missing actions still parses");
        Check.Equal(QuestPhase.NeedsReview, missingActions.Rows.Single().Phase, "missing actions means no supported action");
    }

    [TestCase("S41")]
    public static async Task S41_ForbiddenVerbsNeedReviewEvenWithFreeAction()
    {
        foreach (var verb in new[] { "purchase", "spend", "exchange", "upgrade" })
        {
            var report = await ApplyAsync(Bound(), Snapshot(1, InProgress(verb: verb)));
            Check.Equal(SnapshotStatus.Tracking, report.Status, $"{verb}: tracking");
            Check.Equal(QuestPhase.NeedsReview, report.Rows.Single().Phase, $"{verb}: needs review");
        }
        foreach (var verb in new[] { "collect", "battle", "participate", "start", "login" })
        {
            var report = await ApplyAsync(Bound(), Snapshot(1, InProgress(verb: verb)));
            Check.Equal(QuestPhase.InProgress, report.Rows.Single().Phase, $"{verb}: in progress");
        }
        var noVerb = await ApplyAsync(Bound(), Snapshot(1, InProgress(verb: null)));
        Check.Equal(QuestPhase.InProgress, noVerb.Rows.Single().Phase, "no verb: in progress");
    }

    [TestCase("S42")]
    public static async Task S42_InconsistentStatusProgressAndRewardNeedEvidence()
    {
        var cases = new (string Name, string Quest, QuestPhase Expected)[]
        {
            ("status unknown",
                Mock.Quest(status: "unknown", progress: """{ "current": 2, "target": 3 }"""), QuestPhase.AwaitingEvidence),
            ("progress omitted",
                Mock.Quest(status: "in_progress", progress: null), QuestPhase.AwaitingEvidence),
            ("completed without progress",
                Mock.Quest(status: "completed", progress: null), QuestPhase.AwaitingEvidence),
            ("completed but 2/3",
                Mock.Quest(status: "completed", progress: """{ "current": 2, "target": 3 }"""), QuestPhase.AwaitingEvidence),
            ("in_progress but 3/3",
                Mock.Quest(status: "in_progress", progress: """{ "current": 3, "target": 3 }"""), QuestPhase.AwaitingEvidence),
            ("in_progress + claimable true",
                InProgress(reward: Mock.Reward("not_ready", "true")), QuestPhase.AwaitingEvidence),
            ("in_progress + available",
                InProgress(reward: Mock.Reward("available", "false")), QuestPhase.AwaitingEvidence),
            ("in_progress + claimed",
                InProgress(reward: Mock.Reward("claimed", "false")), QuestPhase.AwaitingEvidence),
            ("in_progress + auto_granted",
                InProgress(reward: Mock.Reward("auto_granted", "null")), QuestPhase.AwaitingEvidence),
            ("in_progress + unclaimed",
                InProgress(reward: Mock.Reward("unclaimed", "null")), QuestPhase.AwaitingEvidence),
            ("in_progress + unclaimed + claimable true",
                InProgress(reward: Mock.Reward("unclaimed", "true")), QuestPhase.AwaitingEvidence),
            ("in_progress + not_ready clean", InProgress(), QuestPhase.InProgress)
        };
        foreach (var (name, quest, expected) in cases)
        {
            var report = await ApplyAsync(Bound(), Snapshot(1, quest));
            Check.Equal(SnapshotStatus.Tracking, report.Status, $"{name}: tracking");
            Check.Equal(expected, report.Rows.Single().Phase, $"{name}: phase");
        }
    }

    [TestCase("S43")]
    public static async Task S43_CategoryExpiryAndCounts()
    {
        foreach (var category in new[] { "unknown", "weekly", "development", "event" })
        {
            var categoryReport = await ApplyAsync(Bound(), Snapshot(1, Completed(category: category)));

            Check.Equal(SnapshotStatus.Tracking, categoryReport.Status, $"{category}: tracking");
            Check.Equal(QuestPhase.Unclassified, categoryReport.Rows.Single().Phase, $"{category}: unclassified");
            Check.Equal(0, categoryReport.DailyCount, $"{category}: daily count 0");
            Check.Equal(0, categoryReport.DailyCompleted, $"{category}: daily completed 0");
            Check.Equal(false, categoryReport.AllDailyCompleted, $"{category}: not all complete");
        }
        var omittedCategory = await ApplyAsync(Bound(), Snapshot(1, Mock.Quest(category: null, status: "completed",
            progress: """{ "current": 1, "target": 1 }""")));
        Check.Equal(QuestPhase.Unclassified, omittedCategory.Rows.Single().Phase, "omitted category defaults to unknown/unclassified");

        var expired = await ApplyAsync(Bound(), Snapshot(1, Mock.Quest(questId: "q-test-01", status: "expired", progress: """{ "current": 0, "target": 1 }""", actions: null)));
        Check.Equal(QuestPhase.Expired, expired.Rows.Single().Phase, "expired phase");
        Check.Equal(1, expired.DailyCount, "expired daily count");
        Check.Equal(0, expired.DailyCompleted, "expired not completed");
        var expiredNoProgress = await ApplyAsync(Bound(), Snapshot(1, Mock.Quest(status: "expired", progress: null, actions: null)));
        Check.Equal(QuestPhase.Expired, expiredNoProgress.Rows.Single().Phase, "expired checked before progress");
        var weeklyExpired = await ApplyAsync(Bound(), Snapshot(1, Mock.Quest(category: "weekly", status: "expired", progress: """{ "current": 0, "target": 1 }""")));
        Check.Equal(QuestPhase.Unclassified, weeklyExpired.Rows.Single().Phase, "category checked before expiry");

        var mixed = Mock.Quests(
            Completed("q-done-unknown", "unknown", "null"),
            Completed("q-done-unclaimed", "unclaimed", "false"),
            Completed("q-done-available", "available", "true"),
            Completed("q-done-claimed", "claimed", "false"),
            Mock.Quest(questId: "q-expired", status: "expired", progress: """{ "current": 0, "target": 1 }""", actions: null, reward: Mock.Reward("unknown", "null")),
            Mock.Quest(questId: "q-awaiting", status: "completed", progress: """{ "current": 1, "target": 2 }"""),
            Mock.Quest(questId: "q-needs-review", status: "in_progress", progress: """{ "current": 0, "target": 1 }""", actions: """[{ "actionId": "a", "cost": "paid", "supported": true }]"""),
            InProgress(questId: "q-in-progress", current: 0, target: 1),
            Completed("q-weekly", category: "weekly")
        );
        var report = await ApplyAsync(Bound(), SnapshotMany(1, mixed));
        var rows = report.Rows.ToDictionary(r => r.Quest.QuestId!);
        Check.Equal(SnapshotStatus.Tracking, report.Status, "mixed tracking");
        Check.Equal(8, report.DailyCount, "mixed daily count");
        Check.Equal(4, report.DailyCompleted, "mixed daily completed: unknown, unclaimed, available, claimed");
        Check.Equal(false, report.AllDailyCompleted, "mixed not all completed");
        Check.Equal(QuestPhase.CompletedRewardUnknown, rows["q-done-unknown"].Phase, "done unknown");
        Check.Equal(QuestPhase.CompletedUnclaimed, rows["q-done-unclaimed"].Phase, "done unclaimed");
        Check.Equal(QuestPhase.RewardAvailable, rows["q-done-available"].Phase, "done available");
        Check.Equal(QuestPhase.RewardConfirmed, rows["q-done-claimed"].Phase, "done claimed");
        Check.Equal(QuestPhase.Expired, rows["q-expired"].Phase, "expired");
        Check.Equal(QuestPhase.AwaitingEvidence, rows["q-awaiting"].Phase, "awaiting evidence");
        Check.Equal(QuestPhase.NeedsReview, rows["q-needs-review"].Phase, "needs review");
        Check.Equal(QuestPhase.InProgress, rows["q-in-progress"].Phase, "in progress");
        Check.Equal(QuestPhase.Unclassified, rows["q-weekly"].Phase, "weekly unclassified");
    }

    // ---------- Batch validation and conflict atomicity ----------

    [TestCase("S44")]
    public static async Task S44_BatchQuestIdValidationAndAtomicity()
    {
        var duplicateIds = Mock.Quests(
            Mock.Quest(questId: "q-same"),
            Mock.Quest(questId: "q-same"));
        Check.Equal(SnapshotStatus.Invalid, (await ApplyAsync(Bound(), SnapshotMany(1, duplicateIds))).Status, "duplicate (questId, occurrenceId) invalid");

        var duplicateOccurrence = Mock.Quests(
            Mock.Quest(questId: "q-same", occurrenceId: "occ-1"),
            Mock.Quest(questId: "q-same", occurrenceId: "occ-1"));
        Check.Equal(SnapshotStatus.Invalid, (await ApplyAsync(Bound(), SnapshotMany(1, duplicateOccurrence))).Status, "duplicate explicit occurrence invalid");

        foreach (var (name, questId) in new (string, string?)[] { ("blank", " "), ("empty", ""), ("missing", null) })
        {
            var json = Snapshot(1, Mock.Quest(questId: questId));
            Check.Equal(SnapshotStatus.Invalid, (await ApplyAsync(Bound(), json)).Status, $"{name} questId invalid");
        }

        var distinct = Mock.Quests(
            Mock.Quest(questId: "q-same", occurrenceId: "occ-1"),
            Mock.Quest(questId: "q-same", occurrenceId: "occ-2"),
            Mock.Quest(questId: "q-same"));
        var distinctReport = await ApplyAsync(Bound(), SnapshotMany(1, distinct));
        Check.Equal(SnapshotStatus.Tracking, distinctReport.Status, "same questId with different occurrences is valid: " + distinctReport.Reason);
        Check.Equal(3, distinctReport.Rows.Length, "three rows tracked");

        var atomicMachine = Bound();
        await ApplyAsync(atomicMachine, Snapshot(1, InProgress(questId: "q-a", current: 1, target: 3)));
        var badBatch = SnapshotMany(2, Mock.Quests(
            InProgress(questId: "q-a", current: 2, target: 3),
            InProgress(questId: "q-a", current: 2, target: 3)), observedAt: "2026-12-24T16:00:05Z");
        Check.Equal(SnapshotStatus.Invalid, (await ApplyAsync(atomicMachine, badBatch)).Status, "batch with duplicate id invalid");

        var retry = await ApplyAsync(atomicMachine, Snapshot(2, InProgress(questId: "q-a", current: 1, target: 3), observedAt: "2026-12-24T16:00:05Z"));
        Check.Equal(SnapshotStatus.Tracking, retry.Status, "invalid batch did not advance latest or history");
        Check.Equal(1, retry.Rows.Single().Quest.Progress?.Current, "progress still 1/3");
        Check.Equal(2L, retry.Snapshot?.Sequence, "seq 2 retry accepted");
    }

    [TestCase("S45")]
    public static async Task S45_ConflictsRequireSyncAndUnknownCategoryMayBecomeKnown()
    {
        var machine = Bound();
        Check.Equal(SnapshotStatus.Tracking, (await ApplyAsync(machine, Snapshot(1, InProgress(current: 2, target: 3)))).Status, "baseline");

        var conflicts = new (string Name, string Quest)[]
        {
            ("progress decrease", InProgress(current: 1, target: 3)),
            ("target change", InProgress(current: 2, target: 4)),
            ("progress removed", Mock.Quest(progress: null)),
            ("category daily -> weekly", Mock.Quest(category: "weekly")),
            ("category daily -> unknown", Mock.Quest(category: "unknown"))
        };
        foreach (var (name, quest) in conflicts)
        {
            var report = await ApplyAsync(machine, Snapshot(2, quest));
            Check.Equal(SnapshotStatus.NeedsSync, report.Status, name);
            Check.Null(report.Snapshot, $"{name}: no snapshot");
        }
        var valid = await ApplyAsync(machine, Snapshot(2, InProgress(current: 2, target: 3)));
        Check.Equal(SnapshotStatus.Tracking, valid.Status, "rejected conflicts did not consume seq 2");

        var completedMachine = Bound();
        await ApplyAsync(completedMachine, Snapshot(1, Completed()));
        var reopened = await ApplyAsync(completedMachine, Snapshot(2, Mock.Quest(status: "in_progress", progress: """{ "current": 3, "target": 3 }""")));
        Check.Equal(SnapshotStatus.NeedsSync, reopened.Status, "completed -> in_progress conflict");
        var progressRollbackAfterDone = await ApplyAsync(completedMachine, Snapshot(2, Mock.Quest(status: "completed", progress: """{ "current": 2, "target": 3 }""")));
        Check.Equal(SnapshotStatus.NeedsSync, progressRollbackAfterDone.Status, "completed progress 3/3 -> 2/3 conflict");

        var unknownCategory = Bound();
        Check.Equal(SnapshotStatus.Tracking, (await ApplyAsync(unknownCategory, Snapshot(1, Mock.Quest(category: "unknown")))).Status, "unknown category baseline");
        var becameDaily = await ApplyAsync(unknownCategory, Snapshot(2, Mock.Quest(category: "daily")));
        Check.Equal(SnapshotStatus.Tracking, becameDaily.Status, "unknown category -> daily allowed");
        Check.Equal(QuestPhase.InProgress, becameDaily.Rows.Single().Phase, "now classified as daily");

        var noProgress = Bound();
        Check.Equal(SnapshotStatus.Tracking, (await ApplyAsync(noProgress, Snapshot(1, Mock.Quest(questId: "q-test-01", status: "in_progress", progress: null)))).Status, "missing progress baseline");
        Check.Equal(QuestPhase.AwaitingEvidence, (await ApplyAsync(noProgress, Snapshot(2, Mock.Quest(questId: "q-test-01", status: "in_progress", progress: null)))).Rows.Single().Phase, "still awaiting evidence");
        var progressArrived = await ApplyAsync(noProgress, Snapshot(3, InProgress(current: 1, target: 3)));
        Check.Equal(SnapshotStatus.Tracking, progressArrived.Status, "progress added after null allowed");
        Check.Equal(QuestPhase.InProgress, progressArrived.Rows.Single().Phase, "progress arrived");
    }

    [TestCase("S46")]
    public static async Task S46_ConflictingBatchIsAtomic()
    {
        var machine = Bound();
        var baseline = await ApplyAsync(machine, SnapshotMany(1, Mock.Quests(
            InProgress(questId: "q-a", current: 1, target: 3),
            InProgress(questId: "q-b", current: 1, target: 3))));
        Check.Equal(SnapshotStatus.Tracking, baseline.Status, "baseline: " + baseline.Reason);

        var conflictingBatch = SnapshotMany(2, Mock.Quests(
            InProgress(questId: "q-a", current: 2, target: 3),
            InProgress(questId: "q-b", current: 0, target: 3)), observedAt: "2026-12-24T16:00:05Z");
        Check.Equal(SnapshotStatus.NeedsSync, (await ApplyAsync(machine, conflictingBatch)).Status, "second row conflict rejects whole batch");

        var retry = await ApplyAsync(machine, SnapshotMany(2, Mock.Quests(
            InProgress(questId: "q-a", current: 1, target: 3),
            InProgress(questId: "q-b", current: 1, target: 3)), observedAt: "2026-12-24T16:00:05Z"));
        Check.Equal(SnapshotStatus.Tracking, retry.Status, "first row's valid advance was not committed");
        Check.True(retry.Rows.All(r => r.Quest.Progress?.Current == 1), "both rows still at 1");

        var next = await ApplyAsync(machine, SnapshotMany(3, Mock.Quests(
            InProgress(questId: "q-a", current: 2, target: 3),
            InProgress(questId: "q-b", current: 2, target: 3)), observedAt: "2026-12-24T16:00:06Z"));
        Check.Equal(SnapshotStatus.Tracking, next.Status, "next valid batch tracks");
        Check.True(next.Rows.All(r => r.Quest.Progress?.Current == 2), "both rows now at 2");
    }

    [TestCase("S47")]
    public static async Task S47_OccurrencesOfSameQuestAreTrackedSeparately()
    {
        var machine = Bound();
        var baseline = await ApplyAsync(machine, SnapshotMany(1, Mock.Quests(
            Mock.Quest(questId: "q-same", occurrenceId: "occ-1", progress: """{ "current": 2, "target": 3 }"""),
            Mock.Quest(questId: "q-same", occurrenceId: "occ-2", progress: """{ "current": 0, "target": 1 }"""))));
        Check.Equal(SnapshotStatus.Tracking, baseline.Status, "two occurrences tracked: " + baseline.Reason);

        var next = await ApplyAsync(machine, SnapshotMany(2, Mock.Quests(
            Mock.Quest(questId: "q-same", occurrenceId: "occ-1", progress: """{ "current": 2, "target": 3 }"""),
            Completed(questId: "q-same"))));
        // The second row has no occurrenceId, so it is a separate key from occ-1 and occ-2.
        Check.Equal(SnapshotStatus.Tracking, next.Status, "occurrence without id is a separate key: " + next.Reason);
        Check.Equal(2, next.Rows.Length, "current snapshot has occ-1 and the null occurrence");
        var explicitNext = await ApplyAsync(machine, SnapshotMany(3, Mock.Quests(
            Mock.Quest(questId: "q-same", occurrenceId: "occ-1", progress: """{ "current": 2, "target": 3 }"""),
            Mock.Quest(questId: "q-same", occurrenceId: "occ-2", status: "completed", progress: """{ "current": 1, "target": 1 }"""))));
        Check.Equal(SnapshotStatus.Tracking, explicitNext.Status, "occ-2 can complete while occ-1 stays in progress");
        var rows = explicitNext.Rows.ToDictionary(r => (r.Quest.QuestId!, r.Quest.OccurrenceId));
        Check.Equal(QuestPhase.InProgress, rows[("q-same", "occ-1")].Phase, "occ-1 still in progress");
        Check.Equal(QuestPhase.CompletedRewardUnknown, rows[("q-same", "occ-2")].Phase, "occ-2 completed");
    }

    // ---------- Manual observation fixture and edge data ----------

    [TestCase("S50")]
    public static async Task S50_ManualFixtureIsOfflineReportWithExpectedPhases()
    {
        var machine = new QuestStateMachine();
        var report = await ApplyAsync(machine, Fixtures.ManualJson());
        Check.Equal(SnapshotStatus.Offline, report.Status, "offline status");
        Check.True(!string.IsNullOrWhiteSpace(report.Reason), "offline reason");
        Check.NotNull(report.Snapshot, "snapshot included");
        Check.Equal(18, report.DailyCount, "daily count");
        Check.Equal(14, report.DailyCompleted, "14 completed");
        Check.Equal(false, report.AllDailyCompleted, "not all 18 completed");
        Check.Equal(true, report.DailyThresholdReached, "daily threshold reached from score 160");
        Check.Equal(18, report.Rows.Length, "18 rows");
        Check.Null(report.Snapshot!.Activity?.Daily?.ClaimConfirmed, "daily claim unknown");
        Check.Null(report.Snapshot.Activity?.Weekly?.ClaimConfirmed, "weekly claim unknown");
        Check.Null(report.Snapshot.PeriodKey, "period unknown");
        Check.Null(report.Snapshot.Session, "session unknown");
        Check.Null(report.Snapshot.Sequence, "sequence absent");

        var byRef = report.Rows.ToDictionary(r => r.Quest.LocalRef!);
        foreach (var pendingRef in new[] { "D01", "D02", "D03", "D04" })
        {
            Check.Equal(QuestPhase.NeedsReview, byRef[pendingRef].Phase, $"{pendingRef} needs review");
            Check.True(!string.IsNullOrWhiteSpace(byRef[pendingRef].Reason), $"{pendingRef} has a reason");
        }
        foreach (var doneRef in Enumerable.Range(5, 14).Select(i => $"D{i:00}"))
        {
            Check.Equal(QuestPhase.CompletedRewardUnknown, byRef[doneRef].Phase, $"{doneRef} completed reward unknown");
            Check.True(byRef[doneRef].Phase != QuestPhase.RewardConfirmed, $"{doneRef} not confirmed");
        }
        Check.True(report.Rows.All(r => r.Quest.Reward.ClaimState == ClaimState.Unknown), "no reward claimed inferred");
        Check.Equal(new QuestTimeWindow("20:00", "21:00", "+09:00"), byRef["D01"].Quest.TimeWindow, "D01 time window preserved");

        var again = await ApplyAsync(machine, Fixtures.ManualJson());
        Check.Equal(SnapshotStatus.Offline, again.Status, "manual repeat stays offline");
        Check.Equal(18, again.DailyCount, "repeat daily count");
        Check.Equal(14, again.DailyCompleted, "repeat daily completed");
    }

    [TestCase("S51")]
    public static async Task S51_ManualValidationAndExplicitClaimStates()
    {
        var duplicateRef = Fixtures.MutateManual(r => Fixtures.Row(r, "D02")["localRef"] = "D01");
        Check.Equal(ReadStatus.Read, (await ReadAsync(duplicateRef)).Status, "reader passes duplicate localRef through");
        Check.Equal(SnapshotStatus.Invalid, (await ApplyAsync(new QuestStateMachine(), duplicateRef)).Status, "machine rejects duplicate localRef");

        var emptyManual = new GameState { Source = GameSource.ManualObservation, ObservedAt = Now, Quests = [] };
        Check.Equal(SnapshotStatus.Invalid,
            new QuestStateMachine().Apply(new GameReadResult(ReadStatus.Read, emptyManual), Now).Status,
            "manual with empty quests is invalid");

        var blankRefManual = new GameState
        {
            Source = GameSource.ManualObservation,
            ObservedAt = Now,
            Quests = [new QuestState { LocalRef = " ", Category = QuestCategory.Daily, Title = "x", Progress = new(0, 1) }]
        };
        Check.Equal(SnapshotStatus.Invalid,
            new QuestStateMachine().Apply(new GameReadResult(ReadStatus.Read, blankRefManual), Now).Status,
            "manual with blank localRef is invalid");

        var withClaims = Fixtures.MutateManual(r =>
        {
            Fixtures.Row(r, "D05")["rewardClaimed"] = true;
            Fixtures.Row(r, "D06")["rewardClaimed"] = false;
            Fixtures.Row(r, "D04")["rewardClaimed"] = true;
        });
        var report = await ApplyAsync(new QuestStateMachine(), withClaims);
        Check.Equal(SnapshotStatus.Offline, report.Status, "mutated manual observation stays offline");
        var byRef = report.Rows.ToDictionary(r => r.Quest.LocalRef!);
        Check.Equal(QuestPhase.RewardConfirmed, byRef["D05"].Phase, "DONE + rewardClaimed=true -> RewardConfirmed");
        Check.Equal(QuestPhase.CompletedUnclaimed, byRef["D06"].Phase, "DONE + rewardClaimed=false -> CompletedUnclaimed");
        Check.Equal(QuestPhase.AwaitingEvidence, byRef["D04"].Phase, "in-progress quest with claimed reward -> AwaitingEvidence");
        Check.Equal(18, report.DailyCount, "daily count");
        Check.Equal(14, report.DailyCompleted, "completed count still 14");
    }

    [TestCase("S52")]
    public static async Task S52_EmptyMockQuestsTracksWithZeroCounts()
    {
        var empty = await ApplyAsync(Bound(), State(1, "[]"));
        Check.Equal(SnapshotStatus.Tracking, empty.Status, "explicit empty quests is valid mock");
        Check.True(empty.Rows.IsEmpty, "no rows");
        Check.Equal(0, empty.DailyCount, "daily count 0");
        Check.Equal(0, empty.DailyCompleted, "daily completed 0");
        Check.Equal(false, empty.AllDailyCompleted, "no daily quests is not all complete");
        Check.Null(empty.DailyThresholdReached, "no activity threshold null");

        const string activity = """{ "daily": { "score": 160, "thresholds": [20, 40, 60, 80, 100], "checked": [20, 40, 60, 80, 100], "claimConfirmed": null } }""";
        var withActivity = await ApplyAsync(Bound(), State(1, "[]", activity: activity));
        Check.Equal(true, withActivity.DailyThresholdReached, "threshold can be reached with zero quests");
        Check.Equal(false, withActivity.AllDailyCompleted, "still not all daily quests complete");
    }

    [TestCase("S53")]
    public static async Task S53_MockFixtureDefaultReport()
    {
        var report = await ApplyAsync(Bound(), Fixtures.MockJson());
        Check.Equal(SnapshotStatus.Tracking, report.Status, "tracking");
        var rows = report.Rows.ToDictionary(r => r.Quest.QuestId!);
        Check.Equal(QuestPhase.InProgress, rows["q-collect-01"].Phase, "collect in progress");
        Check.Equal(QuestPhase.CompletedRewardUnknown, rows["q-complete-01"].Phase, "complete reward unknown");
        Check.Equal(QuestPhase.RewardAvailable, rows["q-claim-01"].Phase, "claim display only");
        Check.Equal(QuestPhase.NeedsReview, rows["q-factory-05"].Phase, "factory upgrade needs review");
        Check.Equal(4, report.DailyCount, "daily count");
        Check.Equal(2, report.DailyCompleted, "daily completed: q-complete-01 and q-claim-01");
        Check.Equal(false, report.AllDailyCompleted, "not all daily completed");
        Check.Equal(true, report.DailyThresholdReached, "threshold reached");
        Check.True(report.Rows.All(r => r.Phase != QuestPhase.RewardConfirmed), "nothing confirmed");
        Check.Equal(4, report.Snapshot?.Quests.Length, "snapshot preserved");
    }
}
