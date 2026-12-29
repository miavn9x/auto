namespace AutoDock.EmulatorControl.Services;

/// <summary>Classifies an ADB device using vendor instance metadata instead of the ADB binary path.</summary>
internal static class EmulatorProviderClassifier
{
    internal const string LdPlayer = "LDPlayer";
    internal const string BlueStacks = "BlueStacks";
    internal const string Unknown = "Unknown";

    internal static (string Provider, string? LdPlayerInstanceName, string? BlueStacksInstanceName) Classify(
        IEnumerable<string> serials,
        IReadOnlyDictionary<string, string[]> ldPlayerRunningMappings,
        Func<IEnumerable<string>, string?> blueStacksResolver)
    {
        var serialList = serials.ToArray();
        var ldPlayerInstanceName = LdPlayerInstanceService.ResolveInstanceName(serialList, ldPlayerRunningMappings);
        if (ldPlayerInstanceName is not null)
            return (LdPlayer, ldPlayerInstanceName, null);

        // Only consult BlueStacks after LDPlayer's running instances. BlueStacks
        // adb_port values (for example 5555) can otherwise claim an LDPlayer serial
        // such as emulator-5554 purely because the numeric port overlaps.
        var blueStacksInstanceName = blueStacksResolver(serialList);
        if (blueStacksInstanceName is not null)
            return (BlueStacks, null, blueStacksInstanceName);

        return (Unknown, null, null);
    }
}
