using System.Diagnostics;
using System.Text;

namespace AutoDock.V2.Services;

public sealed record AdbDevice(
    string Key, string IdentityKind, string Serial, string Aliases, string State, string? GameVersion, bool GameInstalled);

/// <summary>Reads emulator and package diagnostics through the local ADB executable.</summary>
public sealed class AdbDeviceService(string adbPath)
{
    public const string GamePackage = "com.thegioinuoc.vn";

    public async Task<IReadOnlyList<AdbDevice>> DiscoverAsync(CancellationToken cancellationToken = default)
    {
        var output = await RunAsync(["devices"], cancellationToken);
        var devices = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .SkipWhile(line => !line.StartsWith("List of devices", StringComparison.Ordinal))
            .Skip(1)
            .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length >= 2 && parts[0] != "*")
            .Select(parts => (Serial: parts[0], State: parts[1]))
            .ToArray();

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
            catch (Exception ex) when (ex is IOException or TimeoutException)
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

    private async Task<string> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(adbPath) || !File.Exists(adbPath))
            throw new FileNotFoundException("Không tìm thấy HD-Adb.exe/adb.exe.", adbPath);

        var start = new ProcessStartInfo(adbPath) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8 };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = new Process { StartInfo = start };
        process.Start();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var output = await stdout;
            var error = await stderr;
            if (process.ExitCode != 0) throw new IOException($"ADB lỗi: {error.Trim()}");
            return output;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw new TimeoutException("ADB không phản hồi trong 12 giây.");
        }
    }
}
