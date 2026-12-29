using System.Collections.Concurrent;
using System.Globalization;

namespace AutoDock.GameConnection.Services;

public sealed record AdbDevice(
    string Key, string IdentityKind, string Serial, string Aliases, string State, string? GameVersion, bool GameInstalled);
public sealed record AdbDeviceConnection(string Serial, string State);

/// <summary>Reads emulator and package diagnostics through the local ADB executable.</summary>
public sealed class AdbDeviceService(string adbPath)
{
    public const string GamePackage = "com.thegioinuoc.vn";
    private static readonly TimeSpan ProbeCacheLifetime = TimeSpan.FromMinutes(30);
    private readonly AdbCommandRunner adb = new(adbPath);
    private readonly ConcurrentDictionary<string, CachedProbe> probeCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim probeGate = new(2, 2);

    public async Task<IReadOnlyList<AdbDeviceConnection>> FindKnownConnectionsAsync(
        IReadOnlyCollection<string> knownSerials,
        CancellationToken cancellationToken = default)
    {
        var known = knownSerials.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var output = await RunAsync(["devices"], cancellationToken);
        return ParseConnections(output).Where(device => known.Contains(device.Serial)).ToArray();
    }

    public async Task<IReadOnlyList<AdbDevice>> DiscoverAsync(CancellationToken cancellationToken = default)
    {
        var devices = ParseConnections(await RunAsync(["devices"], cancellationToken));
        var groups = devices
            .GroupBy(device => NormalizeEndpoint(device.Serial), StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var results = await Task.WhenAll(groups.Select(async group =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entries = group.ToArray();
            var primary = entries
                .Where(device => device.State == "device")
                .OrderBy(device => device.Serial.StartsWith("emulator-", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(device => device.Serial, StringComparer.Ordinal)
                .FirstOrDefault()
                ?? entries.OrderBy(device => device.Serial, StringComparer.Ordinal).First();
            var aliases = string.Join(" · ", entries
                .Select(device => device.Serial)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(serial => serial, StringComparer.Ordinal));

            if (primary.State != "device")
                return new AdbDevice(primary.Serial, "AdbSerial", primary.Serial, aliases, primary.State, null, false);

            var endpoint = NormalizeEndpoint(primary.Serial);
            if (!TryGetCachedProbe(endpoint, out var probe))
            {
                await probeGate.WaitAsync(cancellationToken);
                try
                {
                    if (!TryGetCachedProbe(endpoint, out probe))
                    {
                        var hasStaleProbe = probeCache.TryGetValue(endpoint, out var staleProbe) && staleProbe is not null;
                        string[] identityDetails;
                        try
                        {
                            identityDetails = await Task.WhenAll(
                                RunAsync(["-s", primary.Serial, "shell", "settings", "get", "secure", "android_id"], cancellationToken),
                                RunAsync(["-s", primary.Serial, "shell", "getprop", "ro.boot.serialno"], cancellationToken));
                        }
                        catch (TimeoutException)
                        {
                            if (hasStaleProbe)
                                return StaleDevice(primary, aliases, staleProbe!);
                            return new AdbDevice(primary.Serial, "AdbSerial", primary.Serial, aliases, "unresponsive", null, false);
                        }
                        catch (IOException)
                        {
                            // A device can disappear after `adb devices` reports it. Keep the scan useful
                            // for other instances and let DeviceResearch match this serial to its saved ID.
                            if (hasStaleProbe)
                                return StaleDevice(primary, aliases, staleProbe!);
                            return new AdbDevice(primary.Serial, "AdbSerial", primary.Serial, aliases, "offline", null, false);
                        }

                        var androidId = identityDetails[0].Trim();
                        var bootSerial = identityDetails[1].Trim();
                        var identityKind = !string.IsNullOrWhiteSpace(androidId) && androidId != "null" ? "AndroidId"
                            : !string.IsNullOrWhiteSpace(bootSerial) ? "BootSerial" : "AdbSerial";
                        var key = identityKind switch
                        {
                            "AndroidId" => androidId,
                            "BootSerial" => bootSerial,
                            _ => primary.Serial
                        };
                        string? package = null;
                        try
                        {
                            package = await RunAsync(
                                ["-s", primary.Serial, "shell", "dumpsys", "package", GamePackage],
                                cancellationToken);
                        }
                        catch (Exception ex) when (ex is TimeoutException or IOException)
                        {
                            // Package metadata is optional. A slow dumpsys must never drop a
                            // reachable BlueStacks instance from discovery.
                        }
                        var version = package?.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                            .Select(line => line.Trim())
                            .FirstOrDefault(line => line.StartsWith("versionName=", StringComparison.Ordinal))?
                            .Split('=', 2).Last();
                        probe = new CachedProbe(identityKind, key, version, version is not null,
                            DateTimeOffset.UtcNow + CacheLifetime(endpoint));
                        probeCache[endpoint] = probe;
                    }
                }
                finally
                {
                    probeGate.Release();
                }
            }

            return new AdbDevice(probe.Key, probe.IdentityKind, primary.Serial, aliases, primary.State,
                probe.GameVersion, probe.GameInstalled);
        }));

        return DisambiguateSharedIdentities(results);
    }

    internal static string NormalizeEndpoint(string serial)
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

    internal static AdbDevice[] DisambiguateSharedIdentities(IReadOnlyList<AdbDevice> devices)
    {
        var counts = new Dictionary<(string Key, string IdentityKind), int>();
        foreach (var device in devices)
        {
            var identity = (device.Key, device.IdentityKind);
            counts[identity] = counts.GetValueOrDefault(identity) + 1;
        }

        var shared = counts.Where(pair => pair.Value > 1).Select(pair => pair.Key).ToHashSet();
        return devices.Select(device =>
                shared.Contains((device.Key, device.IdentityKind))
                    ? device with { Key = $"{device.Key}@{NormalizeEndpoint(device.Serial)}" }
                    : device)
            .OrderBy(device => device.Serial, StringComparer.Ordinal)
            .ToArray();
    }

    internal static AdbDeviceConnection[] ParseConnections(string output)
    {
        // Vendor ADB builds (for example HD-Adb and LDPlayer's adb) share port 5037
        // and can print server-version/daemon notices on the same stream. Only lines
        // after the devices header with a real ADB connection state are devices.
        var validStates = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "device", "offline", "unauthorized", "authorizing", "connecting",
            "recovery", "rescue", "sideload", "bootloader", "host", "no"
        };
        var connections = new List<AdbDeviceConnection>();
        var afterHeader = false;
        foreach (var rawLine in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (!afterHeader)
            {
                if (line.StartsWith("List of devices", StringComparison.Ordinal)) afterHeader = true;
                continue;
            }
            if (line.Length == 0 || line[0] == '*' || line.StartsWith("adb", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("error:", StringComparison.OrdinalIgnoreCase))
                continue;

            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || parts[0] == "List" || !validStates.Contains(parts[1])) continue;
            connections.Add(new AdbDeviceConnection(parts[0], parts[1]));
        }
        return connections.ToArray();
    }

    private static AdbDevice StaleDevice(AdbDeviceConnection primary, string aliases, CachedProbe staleProbe) =>
        new(staleProbe.Key, staleProbe.IdentityKind, primary.Serial, aliases, primary.State,
            staleProbe.GameVersion, staleProbe.GameInstalled);

    private bool TryGetCachedProbe(string endpoint, out CachedProbe probe)
    {
        if (probeCache.TryGetValue(endpoint, out probe!) && probe.ExpiresUtc > DateTimeOffset.UtcNow)
            return true;
        probe = null!;
        return false;
    }

    private static TimeSpan CacheLifetime(string endpoint)
    {
        var hash = 17;
        foreach (var character in endpoint)
            hash = unchecked(hash * 31 + character);
        var jitterSeconds = (hash & 0x7fffffff) % 300;
        return ProbeCacheLifetime + TimeSpan.FromSeconds(jitterSeconds);
    }

    private async Task<string> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var result = await adb.RunAsync(arguments, TimeSpan.FromSeconds(12), cancellationToken);
        if (result.ExitCode != 0) throw new IOException($"ADB lỗi: {result.Error.Trim()}");
        return result.Output;
    }

    private sealed record CachedProbe(
        string IdentityKind, string Key, string? GameVersion, bool GameInstalled, DateTimeOffset ExpiresUtc);
}
