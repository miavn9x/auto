using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AutoDock.V2.Tests;

internal static class Fixtures
{
    public static string PathOf(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    public static string MockJson() => File.ReadAllText(PathOf("MockGameState.json"));

    public static string OpenCodeEnvelopeJson() => File.ReadAllText(PathOf("OpenCode-Envelope.json"));

    public static string ManualJson() => File.ReadAllText(PathOf("NhiemVuNgay-2026-12-24.json"));

    public static string MutateManual(Action<JsonObject> change) => Mutate(ManualJson(), change);

    public static string MutateMock(Action<JsonObject> change) => Mutate(MockJson(), change);

    public static string Mutate(string json, Action<JsonObject> change)
    {
        var root = JsonNode.Parse(json)?.AsObject()
            ?? throw new InvalidOperationException("Fixture is not a JSON object.");
        change(root);
        return root.ToJsonString();
    }

    public static JsonArray Quests(JsonObject root) =>
        root["quests"]?.AsArray() ?? throw new InvalidOperationException("Missing quests array.");

    public static JsonObject Row(JsonObject root, string localRef) =>
        Quests(root).Select(n => n?.AsObject()).FirstOrDefault(r => (string?)r?["localRef"] == localRef)
            ?? throw new InvalidOperationException($"Missing row {localRef}.");
}

/// <summary>Builds mock envelopes (06-OpenCode-Research section 6.1) in memory.</summary>
internal static class Mock
{
    public const string Period = "daily-2026-12-24";
    public const string ObservedAt = "2026-12-24T16:00:00Z";
    public const string ServerTime = "2026-12-24T23:00:00+07:00";

    // Starts 20 seconds after ObservedAt so the default envelope is fresh.
    public static readonly DateTimeOffset Now = new(2026, 12, 24, 16, 0, 20, TimeSpan.Zero);

    public const string DefaultReward = """{ "claimState": "not_ready", "claimable": false, "claimKey": "ck-001" }""";
    public const string FreeAction = """[{ "actionId": "act-collect-once", "cost": "free", "supported": true }]""";

    public const string DefaultQuests = """
        [
          { "questId": "q-collect-01", "category": "daily", "title": "Thu thập mảnh vụn",
            "progress": { "current": 2, "target": 3 }, "status": "in_progress",
            "actions": [{ "actionId": "act-collect-once", "cost": "free", "supported": true }],
            "reward": { "claimState": "not_ready", "claimable": false, "claimKey": "ck-001" } }
        ]
        """;

    public static string Q(string value) => JsonSerializer.Serialize(value);

    public static string Envelope(
        string? quests = null,
        long sequence = 1,
        string observedAt = ObservedAt,
        string? serverTime = ServerTime,
        string periodKey = Period,
        string serverId = "sv-01",
        string characterId = "char-A",
        string sessionId = "sess-01",
        long generation = 1,
        string? gameVersion = "1.2.4",
        string? activity = null,
        string? source = "mock",
        bool includeSession = true)
    {
        var sb = new StringBuilder();
        sb.Append('{');
        if (source is not null) sb.Append($"\"source\": {Q(source)}, ");
        sb.Append($"\"observedAt\": {Q(observedAt)}, ");
        if (serverTime is not null) sb.Append($"\"serverTime\": {Q(serverTime)}, ");
        sb.Append($"\"periodKey\": {Q(periodKey)}, ");
        sb.Append($"\"sequence\": {sequence}, ");
        if (gameVersion is not null) sb.Append($"\"gameVersion\": {Q(gameVersion)}, ");
        if (includeSession)
            sb.Append($"\"session\": {{ \"serverId\": {Q(serverId)}, \"characterId\": {Q(characterId)}, " +
                $"\"sessionId\": {Q(sessionId)}, \"generation\": {generation} }}, ");
        if (activity is not null) sb.Append($"\"activity\": {activity}, ");
        sb.Append($"\"quests\": {quests ?? DefaultQuests}");
        sb.Append('}');
        return sb.ToString();
    }

    public static string Quest(
        string? questId = "q-test-01",
        string? category = "daily",
        string? status = "in_progress",
        string? progress = """{ "current": 2, "target": 3 }""",
        string? reward = DefaultReward,
        string? actions = FreeAction,
        string? title = "Nhiệm vụ mô phỏng",
        string? verb = null,
        string? occurrenceId = null)
    {
        var fields = new List<string>();
        if (questId is not null) fields.Add($"\"questId\": {Q(questId)}");
        if (occurrenceId is not null) fields.Add($"\"occurrenceId\": {Q(occurrenceId)}");
        if (category is not null) fields.Add($"\"category\": {Q(category)}");
        if (title is not null) fields.Add($"\"title\": {Q(title)}");
        if (verb is not null) fields.Add($"\"verb\": {Q(verb)}");
        if (status is not null) fields.Add($"\"status\": {Q(status)}");
        if (progress is not null) fields.Add($"\"progress\": {progress}");
        if (actions is not null) fields.Add($"\"actions\": {actions}");
        if (reward is not null) fields.Add($"\"reward\": {reward}");
        return "{ " + string.Join(", ", fields) + " }";
    }

    public static string Quests(params string[] quests) => "[ " + string.Join(", ", quests) + " ]";

    public static string Reward(string claimState = "not_ready", string claimable = "false", string? claimKey = null) =>
        $"{{ \"claimState\": {Q(claimState)}, \"claimable\": {claimable}" +
        (claimKey is null ? "" : $", \"claimKey\": {Q(claimKey)}") + " }";
}
