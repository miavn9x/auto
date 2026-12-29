namespace AutoDock.DeviceResearch.Models;

public sealed class DeviceResearchDocument
{
    public int SchemaVersion { get; set; } = 2;
    public List<DeviceResearchRecord> Devices { get; set; } = [];
    public HashSet<string> ExcludedKeys { get; set; } = new(StringComparer.Ordinal);
}
