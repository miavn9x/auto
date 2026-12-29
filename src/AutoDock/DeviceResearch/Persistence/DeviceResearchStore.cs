using System.Text.Json;
using AutoDock.DeviceResearch.Models;

namespace AutoDock.DeviceResearch.Persistence;

public sealed class DeviceResearchStore
{
    public const int CurrentSchemaVersion = 2;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string path;
    private readonly string legacyPath;

    public DeviceResearchStore(string? path = null, string? legacyPath = null)
    {
        var appDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoDock");
        this.path = path ?? Path.Combine(appDirectory, "device-research.json");
        this.legacyPath = legacyPath ?? Path.Combine(appDirectory, "emulators.json");
    }

    public DeviceResearchDocument Load()
    {
        if (File.Exists(path))
        {
            var document = JsonSerializer.Deserialize<DeviceResearchDocument>(File.ReadAllText(path), JsonOptions)
                ?? throw new JsonException("Danh sách thiết bị đã lưu rỗng hoặc không hợp lệ.");
            if (document.SchemaVersion is not (1 or CurrentSchemaVersion))
                throw new JsonException($"Phiên bản danh sách {document.SchemaVersion} chưa được hỗ trợ.");
            document.Devices ??= [];
            document.ExcludedKeys ??= new HashSet<string>(StringComparer.Ordinal);
            if (document.SchemaVersion == 1)
            {
                // Version 1 was written while discovery still mixed vendor ADB
                // servers and parsed daemon notices as device lines. Those stale
                // exclusions hide emulators that are actually connected now, so
                // reset them once and drop obvious diagnostic pseudo-devices.
                document.ExcludedKeys.Clear();
                document.Devices.RemoveAll(record =>
                    string.Equals(record.Key, "adb", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(record.LastKnownState, "SERVER", StringComparison.OrdinalIgnoreCase) ||
                    record.Serials.Any(serial => string.Equals(serial, "adb", StringComparison.OrdinalIgnoreCase)));
                document.SchemaVersion = CurrentSchemaVersion;
                Save(document);
            }
            document.Devices = document.Devices
                .Where(record => !string.IsNullOrWhiteSpace(record.Key))
                .OrderBy(record => record.Order)
                .ToList();
            foreach (var record in document.Devices) record.IsPresent = false;
            return document;
        }

        if (!File.Exists(legacyPath)) return new DeviceResearchDocument();

        var legacy = JsonSerializer.Deserialize<List<LegacyProfile>>(
            File.ReadAllText(legacyPath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        var migrated = new DeviceResearchDocument();
        var order = 0;
        foreach (var old in legacy.Where(profile => !string.IsNullOrWhiteSpace(profile.Key)))
        {
            migrated.Devices.Add(new DeviceResearchRecord
            {
                Key = old.Key,
                IdentityKind = "LegacyKey",
                IdentityValue = old.Key,
                DisplayName = string.IsNullOrWhiteSpace(old.Name) ? "BlueStacks · " + old.Key : old.Name,
                Serials = SplitAliases(old.Serials),
                LastKnownState = "OFFLINE",
                Game = old.Game ?? "Chưa rõ",
                EnabledActivities = old.EnabledActivities ?? [],
                Order = order++,
                FirstSeenUtc = DateTimeOffset.UtcNow
            });
        }
        return migrated;
    }

    public void Save(DeviceResearchDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var directory = Path.GetDirectoryName(path)
            ?? throw new IOException("Không xác định được thư mục lưu danh sách.");
        Directory.CreateDirectory(directory);

        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, document, JsonOptions);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(path)) File.Replace(temporaryPath, path, destinationBackupFileName: null);
            else File.Move(temporaryPath, path);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private static string[] SplitAliases(string? aliases) => string.IsNullOrWhiteSpace(aliases)
        ? []
        : aliases.Split(" · ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private sealed record LegacyProfile(
        string Key, string? Name, string? Serials, string? Game, string[]? EnabledActivities);
}
