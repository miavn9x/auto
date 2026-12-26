using System.Collections.Immutable;
using System.Text.Json.Nodes;
using AutoDock.DailyQuest.Models;
using AutoDock.GameConnection.Models;
using AutoDock.GameConnection.Services;

namespace AutoDock.Tests;

internal static class GameStateReaderTests
{
    private static async Task<GameReadResult> ReadAsync(string json, CancellationToken ct = default) =>
        await new OfflineGameStateReader(json).ReadAsync(ct);

    [TestCase("R01")]
    public static async Task R01_UnverifiedReaderReportsUnsupported()
    {
        var result = await new UnverifiedGameStateReader().ReadAsync();
        Check.Equal(ReadStatus.Unsupported, result.Status, "status");
        Check.Null(result.State, "state");
        Check.True(!string.IsNullOrWhiteSpace(result.Reason), "reason must explain the missing source");
    }

    [TestCase("R02")]
    public static async Task R02_CancelledTokenThrowsBeforeParsing()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Check.ThrowsAsync<OperationCanceledException>(
            () => new UnverifiedGameStateReader().ReadAsync(cts.Token).AsTask(), "unverified reader");
        await Check.ThrowsAsync<OperationCanceledException>(
            () => new OfflineGameStateReader(Fixtures.MockJson()).ReadAsync(cts.Token).AsTask(), "offline reader, valid json");
        await Check.ThrowsAsync<OperationCanceledException>(
            () => new OfflineGameStateReader("not json").ReadAsync(cts.Token).AsTask(), "offline reader, invalid json");
    }

    [TestCase("R03")]
    public static async Task R03_MockFixtureParsesAllFields()
    {
        var result = await ReadAsync(Fixtures.MockJson());
        Check.Equal(ReadStatus.Read, result.Status, "status");
        var state = result.State ?? throw new Exception("state is null");
        Check.Equal(GameSource.Mock, state.Source, "source");
        Check.Equal(new DateTimeOffset(2026, 12, 24, 16, 0, 0, TimeSpan.Zero), state.ObservedAt, "observedAt");
        Check.Equal(TimeSpan.Zero, state.ObservedAt.Offset, "observedAt offset");
        Check.Equal(new DateTimeOffset(2026, 12, 24, 23, 0, 0, TimeSpan.FromHours(7)), state.ServerTime, "serverTime");
        Check.Equal(TimeSpan.FromHours(7), state.ServerTime!.Value.Offset, "serverTime offset");
        Check.Equal("daily-2026-12-24", state.PeriodKey, "periodKey");
        Check.Equal(1L, state.Sequence, "sequence");
        Check.Equal("1.2.4", state.GameVersion, "gameVersion");
        Check.Equal(new GameSession("sv-01", "char-A", "sess-01", 1), state.Session, "session");

        var daily = state.Activity?.Daily ?? throw new Exception("daily activity is null");
        Check.Equal(160, daily.Score, "daily score");
        Check.Sequence([20, 40, 60, 80, 100], daily.Thresholds, "daily thresholds");
        Check.Sequence([20, 40, 60, 80, 100], daily.Checked, "daily checked");
        Check.Null(daily.ClaimConfirmed, "daily claimConfirmed");
        Check.Equal(true, daily.ReachedLastThreshold, "daily reached last threshold");
        var weekly = state.Activity?.Weekly ?? throw new Exception("weekly activity is null");
        Check.Equal(960, weekly.Score, "weekly score");
        Check.Sequence([120, 240, 360, 480, 600], weekly.Thresholds, "weekly thresholds");
        Check.Sequence([120, 240, 360, 480, 600], weekly.Checked, "weekly checked");
        Check.Null(weekly.ClaimConfirmed, "weekly claimConfirmed");
        Check.Equal(true, weekly.ReachedLastThreshold, "weekly reached last threshold");

        Check.Equal(4, state.Quests.Length, "quests count");
        var quests = state.Quests.ToDictionary(q => q.QuestId ?? throw new Exception("fixture quest without id"));
        Check.Sequence(["q-collect-01", "q-complete-01", "q-claim-01", "q-factory-05"], quests.Keys, "quest ids");
        foreach (var quest in state.Quests)
        {
            Check.Null(quest.LocalRef, "mock localRef");
            Check.Null(quest.OccurrenceId, "mock occurrenceId");
            Check.Null(quest.Marker, "mock marker");
            Check.Null(quest.TimeWindow, "mock timeWindow");
        }

        var collect = quests["q-collect-01"];
        Check.Equal(QuestCategory.Daily, collect.Category, "collect category");
        Check.Equal(QuestStatus.InProgress, collect.Status, "collect status");
        Check.Equal("Thu thập mảnh vụn", collect.Title, "collect title");
        Check.Equal(2, collect.Progress?.Current, "collect current");
        Check.Equal(3, collect.Progress?.Target, "collect target");
        Check.Equal(1, collect.Progress?.Remaining, "collect remaining");
        Check.Equal("ck-001", collect.Reward.ClaimKey, "collect claimKey");
        Check.Equal(ClaimState.NotReady, collect.Reward.ClaimState, "collect claimState");
        Check.Equal(false, collect.Reward.Claimable, "collect claimable");
        var collectAction = collect.Actions.Single();
        Check.Equal("act-collect-once", collectAction.ActionId, "collect action id");
        Check.Equal(ActionCost.Free, collectAction.Cost, "collect action cost");
        Check.Equal(true, collectAction.Supported, "collect action supported");

        var complete = quests["q-complete-01"];
        Check.Equal(QuestStatus.Completed, complete.Status, "complete status");
        Check.Equal(0, complete.Progress?.Remaining, "complete remaining");
        Check.Equal(ClaimState.Unknown, complete.Reward.ClaimState, "complete claimState");
        Check.Null(complete.Reward.Claimable, "complete claimable");
        Check.Null(complete.Reward.ClaimKey, "complete claimKey");
        Check.True(complete.Actions.IsEmpty, "complete actions empty");

        var claim = quests["q-claim-01"];
        Check.Equal(ClaimState.Available, claim.Reward.ClaimState, "claim claimState");
        Check.Equal(true, claim.Reward.Claimable, "claim claimable");
        Check.Equal("ck-004", claim.Reward.ClaimKey, "claim claimKey");

        var factory = quests["q-factory-05"];
        Check.Equal("upgrade", factory.Verb, "factory verb");
        Check.Equal(0, factory.Progress?.Current, "factory current");
        Check.Equal(1, factory.Progress?.Target, "factory target");
        var factoryAction = factory.Actions.Single();
        Check.Equal(ActionCost.Unknown, factoryAction.Cost, "factory action cost");
        Check.Equal(false, factoryAction.Supported, "factory action supported");
    }

    [TestCase("R04")]
    public static async Task R04_OpenCodeEnvelopeFixtureParses()
    {
        var result = await ReadAsync(Fixtures.OpenCodeEnvelopeJson());
        Check.Equal(ReadStatus.Read, result.Status, "status");
        var state = result.State ?? throw new Exception("state is null");
        Check.Equal(GameSource.Mock, state.Source, "source");
        Check.Equal(new DateTimeOffset(2026, 12, 24, 16, 0, 0, TimeSpan.Zero), state.ObservedAt, "observedAt");
        Check.Equal(new DateTimeOffset(2026, 12, 24, 23, 0, 0, TimeSpan.FromHours(7)), state.ServerTime, "serverTime");
        Check.Equal("daily-2026-12-24", state.PeriodKey, "periodKey");
        Check.Equal(12L, state.Sequence, "sequence");
        Check.Null(state.GameVersion, "gameVersion");
        Check.Equal(new GameSession("sv-01", "char-A", "sess-01", 1), state.Session, "session");
        Check.Null(state.Activity, "activity");

        Check.Equal(2, state.Quests.Length, "quests count");
        var collect = state.Quests[0];
        Check.Equal("q-collect-01", collect.QuestId, "collect id");
        Check.Equal(QuestCategory.Unknown, collect.Category, "collect category stays unknown");
        Check.Equal("Thu thập mảnh vụn", collect.Title, "collect title");
        Check.Equal(2, collect.Progress?.Current, "collect current");
        Check.Equal(3, collect.Progress?.Target, "collect target");
        Check.Equal("act-collect-once", collect.Actions.Single().ActionId, "collect action id");
        Check.Equal(ActionCost.Free, collect.Actions.Single().Cost, "collect action cost");
        Check.Equal(true, collect.Actions.Single().Supported, "collect action supported");
        Check.Equal(ClaimState.NotReady, collect.Reward.ClaimState, "collect claimState");
        Check.Equal("ck-001", collect.Reward.ClaimKey, "collect claimKey");

        var factory = state.Quests[1];
        Check.Equal("q-factory-05", factory.QuestId, "factory id");
        Check.Equal(QuestCategory.Unknown, factory.Category, "factory category stays unknown");
        Check.Equal("Nâng cấp Nhà Máy Kim Loại lên cấp 5", factory.Title, "factory title");
        Check.Equal(0, factory.Progress?.Current, "factory current");
        Check.Equal(1, factory.Progress?.Target, "factory target");
        Check.Equal(ActionCost.Unknown, factory.Actions.Single().Cost, "factory action cost");
        Check.Equal(false, factory.Actions.Single().Supported, "factory action supported");
        Check.Equal(ClaimState.NotReady, factory.Reward.ClaimState, "factory claimState");
        Check.Null(factory.Reward.ClaimKey, "factory claimKey");
    }

    [TestCase("R05")]
    public static async Task R05_ManualFixtureMatchesEighteenQuestObservation()
    {
        var result = await ReadAsync(Fixtures.ManualJson());
        Check.Equal(ReadStatus.Read, result.Status, "status");
        var state = result.State ?? throw new Exception("state is null");
        Check.Equal(GameSource.ManualObservation, state.Source, "source");
        Check.Equal(new DateTimeOffset(2026, 12, 24, 23, 51, 51, TimeSpan.FromHours(7)), state.ObservedAt, "observedAt");
        Check.Equal(TimeSpan.FromHours(7), state.ObservedAt.Offset, "observedAt offset");
        Check.Equal("1.2.4", state.GameVersion, "gameVersion");
        Check.Null(state.PeriodKey, "periodId null stays unknown");
        Check.Null(state.Session, "session");
        Check.Null(state.Sequence, "sequence");

        var daily = state.Activity?.Daily ?? throw new Exception("daily activity is null");
        Check.Equal(160, daily.Score, "daily score");
        Check.Sequence([20, 40, 60, 80, 100], daily.Thresholds, "daily thresholds");
        Check.Sequence([20, 40, 60, 80, 100], daily.Checked, "daily checked");
        Check.Null(daily.ClaimConfirmed, "daily claimConfirmed");
        Check.Equal(true, daily.ReachedLastThreshold, "daily reached last threshold");
        var weekly = state.Activity?.Weekly ?? throw new Exception("weekly activity is null");
        Check.Equal(960, weekly.Score, "weekly score");
        Check.Sequence([120, 240, 360, 480, 600], weekly.Thresholds, "weekly thresholds");
        Check.Sequence([120, 240, 360, 480, 600], weekly.Checked, "weekly checked");
        Check.Null(weekly.ClaimConfirmed, "weekly claimConfirmed");
        Check.Equal(true, weekly.ReachedLastThreshold, "weekly reached last threshold");

        Check.Equal(18, state.Quests.Length, "quests count");
        Check.Sequence(
            Enumerable.Range(1, 18).Select(i => $"D{i:00}"),
            state.Quests.Select(q => q.LocalRef),
            "local refs D01..D18");
        var byRef = state.Quests.ToDictionary(q => q.LocalRef ?? throw new Exception("manual row without localRef"));
        Check.Sequence(
            ["participate", "start", "complete", "spend", "login", "recruit", "battle", "collect_idle_reward",
             "complete", "exchange", "purchase", "start", "challenge", "sweep", "complete", "complete_recruitment",
             "help_ally", "request_help"],
            state.Quests.Select(q => q.Verb),
            "verbs follow the observation exactly");

        foreach (var quest in state.Quests)
        {
            Check.Null(quest.QuestId, "local rows are not server quest ids");
            Check.Null(quest.OccurrenceId, "manual occurrenceId");
            Check.Equal(QuestCategory.Daily, quest.Category, "manual category");
            Check.True(quest.Actions.IsEmpty, "manual actions empty");
            Check.True(!string.IsNullOrWhiteSpace(quest.Title), "manual label");
            Check.True(quest.Reward.ClaimState == ClaimState.Unknown, "manual rewardClaimed null stays unknown");
            Check.Null(quest.Reward.Claimable, "manual claimable unknown");
            Check.Null(quest.Reward.ClaimKey, "manual claimKey unknown");
            Check.NotNull(quest.Progress, "manual progress");
            Check.True(quest.Progress!.IsValid, "manual progress valid");
            Check.True(quest.Progress.Current <= quest.Progress.Target, "manual progress never exceeds target");
        }

        var d01 = byRef["D01"];
        Check.Equal("Tham gia Tranh Đoạt Thành Trì 3 lần từ 20:00 đến 21:00 (UTC+9)", d01.Title, "D01 label");
        Check.Equal(QuestStatus.InProgress, d01.Status, "D01 status");
        Check.Equal("Đi Đến", d01.Marker, "D01 marker");
        Check.Equal("lần", d01.Unit, "D01 unit");
        Check.Equal(0, d01.Progress!.Current, "D01 current");
        Check.Equal(3, d01.Progress.Target, "D01 target");
        Check.Equal(300, d01.DisplayedExp, "D01 displayedExp");
        Check.Equal(10, d01.DisplayedActivityPoints, "D01 displayedActivityPoints");
        Check.Equal(new QuestTimeWindow("20:00", "21:00", "+09:00"), d01.TimeWindow, "D01 time window kept verbatim");

        foreach (var pendingRef in new[] { "D01", "D02", "D03", "D04" })
        {
            var pending = byRef[pendingRef];
            Check.Equal(QuestStatus.InProgress, pending.Status, $"{pendingRef} in progress");
            Check.Equal("Đi Đến", pending.Marker, $"{pendingRef} marker");
            Check.Equal(10, pending.DisplayedActivityPoints, $"{pendingRef} displayedActivityPoints");
            Check.True(pending.Progress!.Current < pending.Progress.Target, $"{pendingRef} has remaining work");
        }
        Check.Equal(0, byRef["D02"].Progress!.Current, "D02 current");
        Check.Equal(1, byRef["D02"].Progress!.Target, "D02 target");
        Check.Equal(0, byRef["D03"].Progress!.Current, "D03 current");
        Check.Equal(1, byRef["D03"].Progress!.Target, "D03 target");
        Check.Equal("spend", byRef["D04"].Verb, "D04 verb");
        Check.Equal("thể lực", byRef["D04"].Unit, "D04 unit");
        Check.Equal(0, byRef["D04"].Progress!.Current, "D04 current");
        Check.Equal(20, byRef["D04"].Progress!.Target, "D04 target");
        Check.Null(byRef["D02"].TimeWindow, "D02 has no time window");

        foreach (var doneRef in Enumerable.Range(5, 14).Select(i => $"D{i:00}"))
        {
            var done = byRef[doneRef];
            Check.Equal(QuestStatus.Completed, done.Status, $"{doneRef} completed");
            Check.Equal("DONE", done.Marker, $"{doneRef} marker");
            Check.Null(done.DisplayedActivityPoints, $"{doneRef} displayedActivityPoints null");
            Check.Equal(0, done.Progress!.Remaining, $"{doneRef} has no remaining work");
        }
        Check.Equal("login", byRef["D05"].Verb, "D05 verb");
        Check.Equal(100, byRef["D05"].DisplayedExp, "D05 displayedExp");
        Check.Equal(1, byRef["D05"].Progress!.Current, "D05 current");
        Check.Equal("exchange", byRef["D10"].Verb, "D10 verb");
        Check.Equal("purchase", byRef["D11"].Verb, "D11 verb");
        Check.Equal("complete_recruitment", byRef["D16"].Verb, "D16 verb");
        Check.Equal("help_ally", byRef["D17"].Verb, "D17 verb");
        Check.Equal("request_help", byRef["D18"].Verb, "D18 verb");
        Check.Equal(5, byRef["D18"].Progress!.Current, "D18 current");
        Check.Equal(5, byRef["D18"].Progress!.Target, "D18 target");
        Check.Equal(300, byRef["D18"].DisplayedExp, "D18 displayedExp");
    }

    [TestCase("R06")]
    public static async Task R06_ManualGuardFailuresAreInvalid()
    {
        var cases = new (string Name, string Json)[]
        {
            ("sourceIsLive=true", Fixtures.MutateManual(r => r["sourceIsLive"] = true)),
            ("sourceIsLive=\"false\"", Fixtures.MutateManual(r => r["sourceIsLive"] = "false")),
            ("sourceIsLive=null", Fixtures.MutateManual(r => r["sourceIsLive"] = null)),
            ("use=live", Fixtures.MutateManual(r => r["use"] = "live")),
            ("schemaVersion=2", Fixtures.MutateManual(r => r["schemaVersion"] = 2)),
            ("kind=other", Fixtures.MutateManual(r => r["kind"] = "observations")),
            ("gamePackage=other", Fixtures.MutateManual(r => r["gamePackage"] = "com.example.other")),
            ("observationEnd missing", Fixtures.MutateManual(r => r.Remove("observationEnd"))),
            ("observationEnd default", Fixtures.MutateManual(r => r["observationEnd"] = "0001-01-01T00:00:00+00:00")),
            ("observationEnd null", Fixtures.MutateManual(r => r["observationEnd"] = null)),
            ("observationEnd malformed", Fixtures.MutateManual(r => r["observationEnd"] = "not-a-date")),
            ("quests missing", Fixtures.MutateManual(r => r.Remove("quests"))),
            ("quests empty", Fixtures.MutateManual(r => r["quests"] = new JsonArray())),
            ("quests null", Fixtures.MutateManual(r => r["quests"] = null)),
            ("quest null item", Fixtures.MutateManual(r => r["quests"] = JsonNode.Parse("[null]"))),
            ("quest wrong type", Fixtures.MutateManual(r => r["quests"] = "oops")),
            ("label empty", Fixtures.MutateManual(r => Fixtures.Row(r, "D01")["label"] = "")),
            ("label whitespace", Fixtures.MutateManual(r => Fixtures.Row(r, "D01")["label"] = "   ")),
            ("label null", Fixtures.MutateManual(r => Fixtures.Row(r, "D01")["label"] = null)),
            ("localRef empty", Fixtures.MutateManual(r => Fixtures.Row(r, "D01")["localRef"] = "")),
            ("localRef whitespace", Fixtures.MutateManual(r => Fixtures.Row(r, "D01")["localRef"] = "   ")),
            ("localRef null", Fixtures.MutateManual(r => Fixtures.Row(r, "D01")["localRef"] = null)),
            ("current missing", Fixtures.MutateManual(r => Fixtures.Row(r, "D01").Remove("current"))),
            ("target missing", Fixtures.MutateManual(r => Fixtures.Row(r, "D01").Remove("target"))),
            ("current negative", Fixtures.MutateManual(r => Fixtures.Row(r, "D01")["current"] = -1)),
            ("target zero", Fixtures.MutateManual(r => Fixtures.Row(r, "D01")["target"] = 0)),
            ("current wrong type", Fixtures.MutateManual(r => Fixtures.Row(r, "D01")["current"] = "0")),
            ("rewardClaimed wrong type", Fixtures.MutateManual(r => Fixtures.Row(r, "D05")["rewardClaimed"] = "yes"))
        };

        foreach (var (name, json) in cases)
            Check.Equal(ReadStatus.Invalid, (await ReadAsync(json)).Status, name);
    }

    [TestCase("R07")]
    public static async Task R07_MalformedAndNonObjectInputsAreInvalid()
    {
        var inputs = new[]
        {
            "", "   ", "{", "not json", "{\"a\":}", "[]", "null", "123", "\"text\"", "true"
        };
        foreach (var json in inputs)
            Check.Equal(ReadStatus.Invalid, (await ReadAsync(json)).Status, $"input <{json}>");

        Check.Equal(ReadStatus.Invalid, (await ReadAsync(null!)).Status, "null json text");
    }

    [TestCase("R08")]
    public static async Task R08_SourcesWithoutKindAreClassifiedAfterRequiredShape()
    {
        var unsupported = new (string Name, string Json)[]
        {
            ("source=unknown with quests", "{\"source\":\"unknown\",\"quests\":[]}"),
            ("source=manual_observation without kind",
                "{\"source\":\"manual_observation\",\"observedAt\":\"2026-12-24T16:00:00Z\",\"quests\":[]}"),
            ("mock envelope without source", Fixtures.MutateMock(r => r.Remove("source")))
        };
        foreach (var (name, json) in unsupported)
            Check.Equal(ReadStatus.Unsupported, (await ReadAsync(json)).Status, name);

        // Quests is [JsonRequired] on GameState, so a shape that cannot even be bound is Invalid first.
        var invalid = new (string Name, string Json)[]
        {
            ("empty object", "{}"),
            ("source only without quests", "{\"source\":\"unknown\"}"),
            ("manual_observation without kind and without quests", "{\"source\":\"manual_observation\"}"),
            ("kind present but kind mismatch", Fixtures.MutateMock(r => r["kind"] = "manual_daily_observation")),
            ("kind manual with mock source", Fixtures.MutateMock(r =>
            {
                r["kind"] = "manual_daily_observation";
                r["source"] = "mock";
            }))
        };
        foreach (var (name, json) in invalid)
            Check.Equal(ReadStatus.Invalid, (await ReadAsync(json)).Status, name);
    }

    [TestCase("R09")]
    public static async Task R09_MockMissingOrInvalidCoreFieldsAreInvalid()
    {
        var cases = new (string Name, string Json)[]
        {
            ("observedAt missing", Fixtures.MutateMock(r => r.Remove("observedAt"))),
            ("observedAt default", Fixtures.MutateMock(r => r["observedAt"] = "0001-01-01T00:00:00+00:00")),
            ("observedAt null", Fixtures.MutateMock(r => r["observedAt"] = null)),
            ("quests missing", Fixtures.MutateMock(r => r.Remove("quests"))),
            ("quests null", Fixtures.MutateMock(r => r["quests"] = null)),
            ("quests wrong type", Fixtures.MutateMock(r => r["quests"] = "oops")),
            ("quest null item", Fixtures.MutateMock(r => r["quests"] = JsonNode.Parse("[null]"))),
            ("progress wrong type", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["progress"] = "2/3")),
            ("current missing", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["progress"]!.AsObject().Remove("current"))),
            ("target missing", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["progress"]!.AsObject().Remove("target"))),
            ("current negative", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["progress"]!["current"] = -1)),
            ("target zero", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["progress"]!["target"] = 0)),
            ("current fractional", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["progress"]!["current"] = 2.5)),
            ("reward explicit null", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["reward"] = null)),
            ("actions explicit null", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["actions"] = null)),
            ("action null item", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["actions"] = JsonNode.Parse("[null]"))),
            ("category unknown text", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["category"] = "not_a_category")),
            ("status done text", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["status"] = "done")),
            ("status numeric", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["status"] = 1)),
            ("category numeric", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["category"] = 1)),
            ("action cost unknown text", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["actions"]![0]!["cost"] = "cheap")),
            ("claimState unknown text", Fixtures.MutateMock(r => Fixtures.Quests(r)[0]!["reward"]!["claimState"] = "ready")),
            ("session wrong type", Fixtures.MutateMock(r => r["session"] = "sv-01/char-A")),
            ("source numeric", Fixtures.MutateMock(r => r["source"] = 1))
        };

        foreach (var (name, json) in cases)
            Check.Equal(ReadStatus.Invalid, (await ReadAsync(json)).Status, name);
    }

    [TestCase("R10")]
    public static async Task R10_MockOptionalProgressAndExtraFieldsParse()
    {
        var minimal = Mock.Quest(questId: "q-min", category: null, status: "in_progress",
            progress: "{ \"current\": 0, \"target\": 1 }", reward: null, actions: null, title: null);
        var empty = Mock.Quest(questId: "q-empty", category: null, status: null, progress: null, reward: null, actions: null, title: null);
        var overTarget = Mock.Quest(questId: "q-over", status: "completed", progress: "{ \"current\": 5, \"target\": 3 }");
        var nullProgress = Mock.Quest(questId: "q-noprog", progress: "null");
        var json = Fixtures.Mutate(Mock.Envelope(quests: Mock.Quests(minimal, empty, overTarget, nullProgress)), r =>
        {
            r["ignoredRoot"] = new JsonObject { ["x"] = 1 };
            Fixtures.Quests(r)[0]!["extraQuest"] = "kept out of model";
            Fixtures.Quests(r)[0]!["reward"] = JsonNode.Parse("""{ "claimState": "unknown", "claimable": null, "unknownReward": true }""");
            Fixtures.Quests(r)[0]!["actions"] = JsonNode.Parse("""[{ "actionId": "a", "cost": "free", "supported": true, "extra": 1 }]""");
        });

        var result = await ReadAsync(json);
        Check.Equal(ReadStatus.Read, result.Status, "status");
        var quests = result.State!.Quests.ToDictionary(q => q.QuestId!);
        Check.Equal(QuestCategory.Unknown, quests["q-min"].Category, "missing category defaults to unknown");
        Check.Equal(QuestStatus.InProgress, quests["q-min"].Status, "explicit status");
        Check.Equal("", quests["q-min"].Title, "missing title defaults to empty");
        Check.Equal(ActionCost.Free, quests["q-min"].Actions.Single().Cost, "action parsed despite extra field");
        Check.Equal(ClaimState.Unknown, quests["q-min"].Reward.ClaimState, "reward parsed despite extra field");

        Check.Equal(QuestCategory.Unknown, quests["q-empty"].Category, "empty category default");
        Check.Equal(QuestStatus.Unknown, quests["q-empty"].Status, "empty status default");
        Check.Null(quests["q-empty"].Progress, "empty progress null");
        Check.Equal(ClaimState.Unknown, quests["q-empty"].Reward.ClaimState, "missing reward defaults to unknown");
        Check.Null(quests["q-empty"].Reward.Claimable, "missing reward claimable null");
        Check.Null(quests["q-empty"].Reward.ClaimKey, "missing reward claimKey null");
        Check.True(quests["q-empty"].Actions.IsEmpty, "missing actions defaults to empty");

        Check.Equal(QuestStatus.Completed, quests["q-over"].Status, "over-target status");
        Check.Equal(5, quests["q-over"].Progress?.Current, "over-target current kept verbatim");
        Check.Equal(3, quests["q-over"].Progress?.Target, "over-target target kept verbatim");
        Check.Equal(0, quests["q-over"].Progress?.Remaining, "over-target remaining clamped");
        Check.Null(quests["q-noprog"].Progress, "explicit null progress");

        Check.Equal(ReadStatus.Read, (await ReadAsync(Fixtures.MutateMock(r =>
            Fixtures.Quests(r)[0]!.AsObject().Remove("reward")))).Status, "missing reward accepted as default");
        Check.Equal(ReadStatus.Read, (await ReadAsync(Fixtures.MutateMock(r =>
            Fixtures.Quests(r)[0]!.AsObject().Remove("actions")))).Status, "missing actions accepted as default");
    }

    [TestCase("R11")]
    public static async Task R11_ActivityThresholdBoundariesAndClaimSeparation()
    {
        Check.Equal(true, new ActivityTrack(100, [20, 100], [], null).ReachedLastThreshold, "uses max threshold, not order");
        Check.Equal(true, new ActivityTrack(150, [20, 40, 60, 80, 100], [20], null).ReachedLastThreshold, "score above last threshold");
        Check.Equal(false, new ActivityTrack(99, [20, 40, 60, 80, 100], [20, 40, 60, 80, 100], null).ReachedLastThreshold,
            "checked icons do not replace score");
        Check.Null(new ActivityTrack(99, [20, 100], [], null).ClaimConfirmed, "checked icons never set ClaimConfirmed");
        Check.Null(new ActivityTrack(-1, [20, 100], [20, 100], null).ReachedLastThreshold, "negative score unknown");
        Check.Null(new ActivityTrack(null, [20, 100], [20, 100], null).ReachedLastThreshold, "null score unknown");
        Check.Null(new ActivityTrack(100, [], [], null).ReachedLastThreshold, "empty thresholds unknown");
        Check.Null(new ActivityTrack(100, default, default, null).ReachedLastThreshold, "default thresholds unknown");
        Check.Null(new ActivityTrack(100, [0, 100], [], null).ReachedLastThreshold, "zero threshold unknown");
        Check.Null(new ActivityTrack(100, [-5, 100], [], null).ReachedLastThreshold, "negative threshold unknown");

        var sparseActivity = """{ "daily": { "score": null, "thresholds": [], "checked": [20, 100], "claimConfirmed": null }, "weekly": null }""";
        var result = await ReadAsync(Mock.Envelope(activity: sparseActivity));
        Check.Equal(ReadStatus.Read, result.Status, "sparse activity parses");
        var daily = result.State!.Activity?.Daily ?? throw new Exception("daily activity is null");
        Check.Null(daily.ReachedLastThreshold, "sparse daily unknown");
        Check.Null(daily.ClaimConfirmed, "sparse claimConfirmed");
        Check.Null(result.State.Activity?.Weekly, "null weekly stays null");

        var emptyActivity = await ReadAsync(Mock.Envelope(activity: "{}"));
        Check.Equal(ReadStatus.Read, emptyActivity.Status, "empty activity object parses");
        Check.Null(emptyActivity.State!.Activity?.Daily, "missing daily stays null");
    }

    [TestCase("R12")]
    public static async Task R12_SourceIsLiveEmptyQuestsAndRepeatability()
    {
        var withFalse = Fixtures.MutateMock(r => r["sourceIsLive"] = false);
        Check.Equal(ReadStatus.Read, (await ReadAsync(withFalse)).Status, "sourceIsLive=false allowed");

        foreach (var (name, json) in new (string, string)[]
        {
            ("sourceIsLive=true", Fixtures.MutateMock(r => r["sourceIsLive"] = true)),
            ("sourceIsLive=\"false\"", Fixtures.MutateMock(r => r["sourceIsLive"] = "false")),
            ("sourceIsLive=0", Fixtures.MutateMock(r => r["sourceIsLive"] = 0)),
            ("sourceIsLive=null", Fixtures.MutateMock(r => r["sourceIsLive"] = null))
        })
            Check.Equal(ReadStatus.Invalid, (await ReadAsync(json)).Status, name);

        var emptyQuests = await ReadAsync(Mock.Envelope(quests: "[]"));
        Check.Equal(ReadStatus.Read, emptyQuests.Status, "explicit empty quests array is readable");
        Check.True(emptyQuests.State!.Quests.IsEmpty, "quests empty, not default");

        var reader = new OfflineGameStateReader(Fixtures.MockJson());
        var first = await reader.ReadAsync();
        var second = await reader.ReadAsync();
        Check.Equal(ReadStatus.Read, first.Status, "first read");
        Check.Equal(ReadStatus.Read, second.Status, "second read");
        Check.Equal(first.State!.Quests.Length, second.State!.Quests.Length, "same quest count on repeat");

        var invalidReader = new OfflineGameStateReader("{");
        Check.Equal(ReadStatus.Invalid, (await invalidReader.ReadAsync()).Status, "invalid first");
        Check.Equal(ReadStatus.Invalid, (await invalidReader.ReadAsync()).Status, "invalid second");
    }

    [TestCase("R13")]
    public static async Task R13_StringEnumsUseSnakeCaseValues()
    {
        foreach (var (text, expected) in new (string, QuestCategory)[]
        {
            ("unknown", QuestCategory.Unknown), ("daily", QuestCategory.Daily), ("weekly", QuestCategory.Weekly),
            ("development", QuestCategory.Development), ("event", QuestCategory.Event)
        })
        {
            var result = await ReadAsync(Mock.Envelope(quests: Mock.Quests(Mock.Quest(category: text))));
            Check.Equal(ReadStatus.Read, result.Status, $"category {text}");
            Check.Equal(expected, result.State!.Quests.Single().Category, $"category {text} value");
        }

        foreach (var (text, expected) in new (string, QuestStatus)[]
        {
            ("unknown", QuestStatus.Unknown), ("in_progress", QuestStatus.InProgress),
            ("completed", QuestStatus.Completed), ("expired", QuestStatus.Expired)
        })
        {
            var result = await ReadAsync(Mock.Envelope(quests: Mock.Quests(Mock.Quest(status: text))));
            Check.Equal(ReadStatus.Read, result.Status, $"status {text}");
            Check.Equal(expected, result.State!.Quests.Single().Status, $"status {text} value");
        }

        foreach (var (text, expected) in new (string, ActionCost)[]
        {
            ("unknown", ActionCost.Unknown), ("free", ActionCost.Free), ("paid", ActionCost.Paid)
        })
        {
            var actions = "[ { \"actionId\": \"a\", \"cost\": \"" + text + "\" } ]";
            var result = await ReadAsync(Mock.Envelope(quests: Mock.Quests(Mock.Quest(actions: actions))));
            Check.Equal(ReadStatus.Read, result.Status, $"cost {text}");
            var action = result.State!.Quests.Single().Actions.Single();
            Check.Equal(expected, action.Cost, $"cost {text} value");
            Check.Equal(false, action.Supported, $"cost {text} supported defaults false");
        }

        foreach (var (text, expected) in new (string, ClaimState)[]
        {
            ("unknown", ClaimState.Unknown), ("not_ready", ClaimState.NotReady), ("available", ClaimState.Available),
            ("claimed", ClaimState.Claimed), ("auto_granted", ClaimState.AutoGranted), ("unclaimed", ClaimState.Unclaimed)
        })
        {
            var result = await ReadAsync(Mock.Envelope(quests: Mock.Quests(Mock.Quest(reward: Mock.Reward(claimState: text)))));
            Check.Equal(ReadStatus.Read, result.Status, $"claimState {text}");
            Check.Equal(expected, result.State!.Quests.Single().Reward.ClaimState, $"claimState {text} value");
        }
    }

    [TestCase("R14")]
    public static async Task R14_ManualRewardClaimedAndMarkerMapping()
    {
        var json = Fixtures.MutateManual(r =>
        {
            Fixtures.Row(r, "D05")["rewardClaimed"] = true;
            Fixtures.Row(r, "D06")["rewardClaimed"] = false;
            Fixtures.Row(r, "D08")["rewardClaimed"] = null;
            Fixtures.Row(r, "D01")["marker"] = "Khác";
        });
        var result = await ReadAsync(json);
        Check.Equal(ReadStatus.Read, result.Status, "status");
        var byRef = result.State!.Quests.ToDictionary(q => q.LocalRef!);
        Check.Equal(ClaimState.Claimed, byRef["D05"].Reward.ClaimState, "rewardClaimed true -> Claimed");
        Check.Equal(ClaimState.Unclaimed, byRef["D06"].Reward.ClaimState, "rewardClaimed false -> Unclaimed");
        Check.Equal(ClaimState.Unknown, byRef["D08"].Reward.ClaimState, "rewardClaimed explicit null -> Unknown");
        Check.Equal(ClaimState.Unknown, byRef["D07"].Reward.ClaimState, "missing rewardClaimed -> Unknown");
        Check.Equal(QuestStatus.Unknown, byRef["D01"].Status, "unknown marker text maps to Unknown status");
        Check.Equal("Khác", byRef["D01"].Marker, "marker kept verbatim");
        Check.Null(byRef["D05"].Reward.ClaimKey, "manual claimKey stays unknown");

        var dupRef = Fixtures.MutateManual(r => Fixtures.Row(r, "D02")["localRef"] = "D01");
        var dupRead = await ReadAsync(dupRef);
        Check.Equal(ReadStatus.Read, dupRead.Status, "duplicate localRef reaches the state machine");
    }
}
