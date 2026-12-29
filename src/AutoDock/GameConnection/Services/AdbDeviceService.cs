namespace AutoDock.GameConnection.Services;

public sealed record AdbDevice(
    string Key, string IdentityKind, string Serial, string Aliases, string State, string? GameVersion, bool GameInstalled);
public sealed record AdbDeviceConnection(string Serial, string State);

/// <summary>Reads emulator and package diagnostics through the local ADB executable.</summary>
public sealed class AdbDeviceService(string adbPath)
{
    public const string GamePackage = "com.thegioinuoc.vn";
    private readonly AdbCommandRunner adb = new(adbPath);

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

        var results = await Task.WhenAll(devices.Select(async device =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (device.State != "device")
                return new AdbDevice(device.Serial, "AdbSerial", device.Serial, device.Serial, device.State, null, false);

            string[] details;
            try
            {
                details = await Task.WhenAll(
                    RunAsync(["-s", device.Serial, "shell", "settings", "get", "secure", "android_id"], cancellationToken),
                    RunAsync(["-s", device.Serial, "shell", "getprop", "ro.boot.serialno"], cancellationToken),
                    RunAsync(["-s", device.Serial, "shell", "dumpsys", "package", GamePackage], cancellationToken));
            }
            catch (TimeoutException)
            {
                return new AdbDevice(device.Serial, "AdbSerial", device.Serial, device.Serial, "unresponsive", null, false);
            }
            catch (IOException)
            {
                // A device can disappear after `adb devices` reports it. Keep the scan useful
                // for other instances and let DeviceResearch match this serial to its saved ID.
                return new AdbDevice(device.Serial, "AdbSerial", device.Serial, device.Serial, "offline", null, false);
            }
            var androidId = details[0].Trim();
            var bootSerial = details[1].Trim();
            var identityKind = !string.IsNullOrWhiteSpace(androidId) && androidId != "null" ? "AndroidId"
                : !string.IsNullOrWhiteSpace(bootSerial) ? "BootSerial" : "AdbSerial";
            var key = identityKind switch
            {
                "AndroidId" => androidId,
                "BootSerial" => bootSerial,
                _ => device.Serial
            };
            var package = details[2];
            var version = package.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .FirstOrDefault(line => line.StartsWith("versionName=", StringComparison.Ordinal))?
                .Split('=', 2).Last();
            return new AdbDevice(key, identityKind, device.Serial, device.Serial, device.State, version, version is not null);
        }));

        return results.GroupBy(device => device.Key, StringComparer.Ordinal)
            .Select(group =>
            {
                var online = group.FirstOrDefault(device => device.State == "device") ?? group.First();
                return online with { Aliases = string.Join(" · ", group.Select(device => device.Serial).Order(StringComparer.Ordinal)) };
            })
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

    private async Task<string> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var result = await adb.RunAsync(arguments, TimeSpan.FromSeconds(12), cancellationToken);
        if (result.ExitCode != 0) throw new IOException($"ADB lỗi: {result.Error.Trim()}");
        return result.Output;
    }
}
