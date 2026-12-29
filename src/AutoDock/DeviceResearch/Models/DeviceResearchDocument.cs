using System.Text.Json.Serialization;

namespace AutoDock.DeviceResearch.Models;

public sealed class DeviceResearchDocument
{
    public int SchemaVersion { get; set; } = 2;
    public List<DeviceResearchRecord> Devices { get; set; } = [];

    // Session-only: deleting a row must not permanently hide an emulator that is
    // connected again on the next launch. Older files may still contain this
    // property; it is intentionally ignored during deserialization.
    [JsonIgnore]
    public HashSet<string> ExcludedKeys { get; set; } = new(StringComparer.Ordinal);
}
