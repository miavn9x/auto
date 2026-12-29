using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;

namespace AutoDock.DeviceResearch.Services;

public sealed class DeviceResearchService(DeviceResearchStore store)
{
    private DeviceResearchDocument document = new();

    public void Load() => document = store.Load();

    public IReadOnlyList<DeviceResearchRecord> Devices => document.Devices;
    public bool WasExcluded(string key) => document.ExcludedKeys.Contains(key);

    public void ApplySuccessfulDiscovery(IReadOnlyCollection<DeviceResearchObservation> observations)
    {
        foreach (var record in document.Devices) record.IsPresent = false;

        foreach (var observation in observations)
        {
            if (document.ExcludedKeys.Contains(observation.Key)) continue;

            var record = document.Devices.FirstOrDefault(candidate =>
                (candidate.IdentityKind == "LegacyKey" && candidate.Key == observation.Key) ||
                (string.Equals(candidate.EmulatorProvider, observation.EmulatorProvider, StringComparison.OrdinalIgnoreCase) &&
                 candidate.IdentityKind == observation.IdentityKind &&
                 candidate.IdentityValue == observation.IdentityValue));
            var identityConfirmed = record is not null;

            if (record is null)
            {
                var serialMatches = document.Devices.Where(candidate =>
                    string.Equals(candidate.EmulatorProvider, observation.EmulatorProvider, StringComparison.OrdinalIgnoreCase) &&
                    candidate.Serials.Intersect(observation.Serials, StringComparer.OrdinalIgnoreCase).Any()).ToArray();
                if (serialMatches.Length == 1) record = serialMatches[0];
            }

            if (record is null)
            {
                // Older builds stored only the ADB serial and could mislabel the
                // provider because two vendor ADB clients took turns restarting the
                // shared server. Let the first stable, provider-classified identity
                // upgrade that legacy row instead of creating an offline duplicate.
                var legacySerialMatches = document.Devices.Where(candidate =>
                    candidate.IdentityKind == "AdbSerial" &&
                    candidate.Serials.Intersect(observation.Serials, StringComparer.OrdinalIgnoreCase).Any()).ToArray();
                if (legacySerialMatches.Length == 1) record = legacySerialMatches[0];
            }

            if (record is null)
            {
                record = new DeviceResearchRecord
                {
                    Key = observation.Key,
                    IdentityKind = observation.IdentityKind,
                    IdentityValue = observation.IdentityValue,
                    Order = document.Devices.Count == 0 ? 0 : document.Devices.Max(item => item.Order) + 1,
                    FirstSeenUtc = DateTimeOffset.UtcNow
                };
                document.Devices.Add(record);
            }

            if (identityConfirmed || record.IdentityKind is "LegacyKey" or "AdbSerial")
            {
                record.Key = observation.Key;
                record.IdentityKind = observation.IdentityKind;
                record.IdentityValue = observation.IdentityValue;
            }
            record.DisplayName = observation.DisplayName;
            record.EmulatorProvider = observation.EmulatorProvider;
            record.Serials = observation.Serials;
            record.LastKnownState = observation.State;
            if (observation.State == "ONLINE") record.Game = observation.Game;
            // Discovery is authoritative: if this serial no longer maps to a unique
            // BlueStacks instance, discard the stale mapping so lifecycle actions
            // cannot target an old instance after switching emulator providers.
            record.BlueStacksInstanceName = observation.BlueStacksInstanceName;
            record.LdPlayerInstanceName = observation.LdPlayerInstanceName;
            record.LastSeenUtc = DateTimeOffset.UtcNow;
            record.IsPresent = true;
        }

        document.Devices = document.Devices.OrderBy(record => record.Order).ToList();
    }

    public void Remove(string key)
    {
        var record = document.Devices.FirstOrDefault(item => item.Key == key);
        if (record is null) return;
        document.Devices.Remove(record);
        document.ExcludedKeys.Add(key);
    }

    public void Move(string key, int direction)
    {
        var index = document.Devices.FindIndex(record => record.Key == key);
        var target = index + Math.Sign(direction);
        if (index < 0 || target < 0 || target >= document.Devices.Count) return;
        var record = document.Devices[index];
        document.Devices.RemoveAt(index);
        document.Devices.Insert(target, record);
        UpdateOrder();
    }

    public void Save()
    {
        UpdateOrder();
        document.SchemaVersion = DeviceResearchStore.CurrentSchemaVersion;
        store.Save(document);
    }

    private void UpdateOrder()
    {
        for (var index = 0; index < document.Devices.Count; index++)
            document.Devices[index].Order = index;
    }
}
