using System.Globalization;
using AutoDock.DeviceResearch.Models;
using AutoDock.DeviceResearch.Persistence;

namespace AutoDock.DeviceResearch.Services;

public sealed class DeviceResearchService(DeviceResearchStore store)
{
    private DeviceResearchDocument document = new();

    public void Load()
    {
        document = store.Load();
        ConsolidateDuplicateRecords();
    }

    public IReadOnlyList<DeviceResearchRecord> Devices => document.Devices;
    public bool WasExcluded(string key) => IsExcludedKey(key);
    public void ClearExcluded() => document.ExcludedKeys.Clear();

    public void ApplySuccessfulDiscovery(IReadOnlyCollection<DeviceResearchObservation> observations)
    {
        foreach (var record in document.Devices) record.IsPresent = false;

        foreach (var observation in observations)
        {
            if (IsObservationExcluded(observation)) continue;

            var exactMatches = document.Devices.Where(candidate =>
                !ConflictsByInstance(candidate, observation) &&
                ((candidate.IdentityKind == "LegacyKey" && candidate.Key == observation.Key) ||
                 (SameProvider(candidate.EmulatorProvider, observation.EmulatorProvider) &&
                  candidate.IdentityKind == observation.IdentityKind &&
                  candidate.IdentityValue == observation.IdentityValue))).ToArray();
            var serialMatches = document.Devices.Where(candidate =>
                !ConflictsByInstance(candidate, observation) &&
                SameProvider(candidate.EmulatorProvider, observation.EmulatorProvider) &&
                SerialsOverlap(candidate.Serials, observation.Serials)).ToArray();
            var instanceMatches = document.Devices.Where(candidate =>
                MatchesInstance(candidate, observation)).ToArray();
            // Older builds stored only the ADB serial and could mislabel the
            // provider because two vendor ADB clients took turns restarting the
            // shared server. Let the first stable, provider-classified identity
            // upgrade that legacy row instead of creating an offline duplicate.
            var legacySerialMatches = document.Devices.Where(candidate =>
                !ConflictsByInstance(candidate, observation) &&
                candidate.IdentityKind == "AdbSerial" &&
                SerialsOverlap(candidate.Serials, observation.Serials)).ToArray();

            var matches = new List<DeviceResearchRecord>();
            AddMatches(matches, exactMatches);
            AddMatches(matches, serialMatches);
            AddMatches(matches, instanceMatches);
            if (matches.Count == 0) AddMatches(matches, legacySerialMatches);

            var identityConfirmed = exactMatches.Length > 0;
            DeviceResearchRecord record;
            if (matches.Count == 0)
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
            else
            {
                record = matches[0];
                foreach (var duplicate in matches.Skip(1))
                {
                    MergeRecord(record, duplicate);
                    document.Devices.Remove(duplicate);
                }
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
        var record = document.Devices.FirstOrDefault(item =>
            string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase));
        if (record is null) return;
        document.Devices.Remove(record);
        ExcludeRecord(record);
        AddExcluded(key);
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

    private void ConsolidateDuplicateRecords()
    {
        var consolidated = new List<DeviceResearchRecord>();
        foreach (var record in document.Devices.OrderBy(item => item.Order).ToList())
        {
            var existing = consolidated.FirstOrDefault(candidate => AreLikelySameRecord(candidate, record));
            if (existing is null) consolidated.Add(record);
            else MergeRecord(existing, record);
        }
        document.Devices = consolidated;
    }

    private static bool ConflictsByInstance(DeviceResearchRecord candidate, DeviceResearchObservation observation) =>
        HasDifferentExplicitName(candidate.BlueStacksInstanceName, observation.BlueStacksInstanceName) ||
        HasDifferentExplicitName(candidate.LdPlayerInstanceName, observation.LdPlayerInstanceName);

    private static bool ConflictsByInstance(DeviceResearchRecord left, DeviceResearchRecord right) =>
        HasDifferentExplicitName(left.BlueStacksInstanceName, right.BlueStacksInstanceName) ||
        HasDifferentExplicitName(left.LdPlayerInstanceName, right.LdPlayerInstanceName);

    private static bool HasDifferentExplicitName(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right) &&
        !string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool AreLikelySameRecord(DeviceResearchRecord left, DeviceResearchRecord right)
    {
        if (!SameProvider(left.EmulatorProvider, right.EmulatorProvider)) return false;
        if (ConflictsByInstance(left, right)) return false;
        if (!string.IsNullOrWhiteSpace(left.IdentityValue) &&
            !string.IsNullOrWhiteSpace(right.IdentityValue) &&
            left.IdentityKind == right.IdentityKind &&
            string.Equals(left.IdentityValue, right.IdentityValue, StringComparison.Ordinal))
            return true;
        if (SerialsOverlap(left.Serials, right.Serials)) return true;
        return MatchesName(left.BlueStacksInstanceName, right.BlueStacksInstanceName) ||
               MatchesName(left.LdPlayerInstanceName, right.LdPlayerInstanceName);
    }

    private static void MergeRecord(DeviceResearchRecord target, DeviceResearchRecord duplicate)
    {
        if (duplicate.Order < target.Order) target.Order = duplicate.Order;
        if (duplicate.FirstSeenUtc != default &&
            (target.FirstSeenUtc == default || duplicate.FirstSeenUtc < target.FirstSeenUtc))
            target.FirstSeenUtc = duplicate.FirstSeenUtc;
        target.EnabledActivities = UnionValues(target.EnabledActivities, duplicate.EnabledActivities);
        target.EnabledDailyQuestIds = UnionValues(target.EnabledDailyQuestIds, duplicate.EnabledDailyQuestIds);
        target.UseFreeHeroRecruitment |= duplicate.UseFreeHeroRecruitment;
        target.CloseEventBanner |= duplicate.CloseEventBanner;
        target.RestartAfterOtherDeviceLogin |= duplicate.RestartAfterOtherDeviceLogin;
        if (target.OtherDeviceLoginRestartDelayMinutes == 5 &&
            duplicate.OtherDeviceLoginRestartDelayMinutes != 5)
            target.OtherDeviceLoginRestartDelayMinutes = duplicate.OtherDeviceLoginRestartDelayMinutes;
        if (target.DailyQuestExecutionOrder == "Random" &&
            !string.IsNullOrWhiteSpace(duplicate.DailyQuestExecutionOrder))
            target.DailyQuestExecutionOrder = duplicate.DailyQuestExecutionOrder;
        if (string.IsNullOrWhiteSpace(target.BlueStacksInstanceName))
            target.BlueStacksInstanceName = duplicate.BlueStacksInstanceName;
        if (string.IsNullOrWhiteSpace(target.LdPlayerInstanceName))
            target.LdPlayerInstanceName = duplicate.LdPlayerInstanceName;
        if ((string.IsNullOrWhiteSpace(target.Game) || target.Game == "Chua cai") &&
            !string.IsNullOrWhiteSpace(duplicate.Game))
            target.Game = duplicate.Game;
        if (duplicate.LastSeenUtc > target.LastSeenUtc) target.LastSeenUtc = duplicate.LastSeenUtc;
        target.AutoRequested |= duplicate.AutoRequested;
        target.IsPresent |= duplicate.IsPresent;
        if ((target.IdentityKind is "LegacyKey" or "AdbSerial") &&
            (duplicate.IdentityKind is not ("LegacyKey" or "AdbSerial")))
        {
            target.Key = duplicate.Key;
            target.IdentityKind = duplicate.IdentityKind;
            target.IdentityValue = duplicate.IdentityValue;
        }
    }

    private static string[] UnionValues(IEnumerable<string>? left, IEnumerable<string>? right)
    {
        var result = new List<string>();
        foreach (var value in (left ?? []).Concat(right ?? []))
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            if (!result.Contains(value, StringComparer.Ordinal)) result.Add(value);
        }
        return result.ToArray();
    }

    private static void AddMatches(
        List<DeviceResearchRecord> target,
        IEnumerable<DeviceResearchRecord> candidates)
    {
        foreach (var candidate in candidates)
        {
            if (!target.Contains(candidate)) target.Add(candidate);
        }
    }

    private bool IsObservationExcluded(DeviceResearchObservation observation)
    {
        if (IsExcludedKey(observation.Key) || IsExcludedKey(observation.IdentityValue)) return true;
        foreach (var serial in observation.Serials)
        {
            foreach (var alias in ExpandAliases(serial))
            {
                if (IsExcludedKey(alias)) return true;
            }
        }
        return false;
    }

    private void ExcludeRecord(DeviceResearchRecord record)
    {
        AddExcluded(record.Key);
        AddExcluded(record.IdentityValue);
        AddExcludedSerial(record.Key);
        foreach (var serial in record.Serials) AddExcludedSerial(serial);
    }

    private void AddExcludedSerial(string? value)
    {
        foreach (var alias in ExpandAliases(value)) AddExcluded(alias);
    }

    private void AddExcluded(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        var trimmed = value.Trim();
        if (!document.ExcludedKeys.Contains(trimmed)) document.ExcludedKeys.Add(trimmed);
    }

    private bool IsExcludedKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var trimmed = value.Trim();
        return document.ExcludedKeys.Any(item =>
            string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    private static bool SameProvider(string? left, string? right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static bool MatchesInstance(DeviceResearchRecord record, DeviceResearchObservation observation)
    {
        if (!SameProvider(record.EmulatorProvider, observation.EmulatorProvider)) return false;
        return MatchesName(record.BlueStacksInstanceName, observation.BlueStacksInstanceName) ||
               MatchesName(record.LdPlayerInstanceName, observation.LdPlayerInstanceName);
    }

    private static bool MatchesName(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left) &&
        !string.IsNullOrWhiteSpace(right) &&
        string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool SerialsOverlap(IEnumerable<string>? left, IEnumerable<string>? right)
    {
        var normalizedLeft = (left ?? [])
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(NormalizeSerial)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (normalizedLeft.Count == 0) return false;
        return (right ?? [])
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Any(value => normalizedLeft.Contains(NormalizeSerial(value)));
    }

    private static string NormalizeSerial(string serial)
    {
        var value = serial.Trim();
        const string emulatorPrefix = "emulator-";
        if (value.StartsWith(emulatorPrefix, StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(value.AsSpan(emulatorPrefix.Length), NumberStyles.None,
                CultureInfo.InvariantCulture, out var consolePort))
            return "tcp:" + (consolePort + 1).ToString(CultureInfo.InvariantCulture);

        var colon = value.LastIndexOf(':');
        if (colon > 0 &&
            int.TryParse(value.AsSpan(colon + 1), NumberStyles.None,
                CultureInfo.InvariantCulture, out var port))
        {
            var host = value[..colon];
            if (host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
                return "tcp:" + port.ToString(CultureInfo.InvariantCulture);
        }
        return value.ToLowerInvariant();
    }

    private static IEnumerable<string> ExpandAliases(string? serial)
    {
        if (string.IsNullOrWhiteSpace(serial)) yield break;
        var value = serial.Trim();
        yield return value;
        var normalized = NormalizeSerial(value);
        if (!normalized.StartsWith("tcp:", StringComparison.Ordinal) ||
            !int.TryParse(normalized.AsSpan(4), NumberStyles.None,
                CultureInfo.InvariantCulture, out var port))
            yield break;
        yield return "127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture);
        if (port >= 5555) yield return "emulator-" + (port - 1).ToString(CultureInfo.InvariantCulture);
    }
}
