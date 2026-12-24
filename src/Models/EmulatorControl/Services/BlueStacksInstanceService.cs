using System.Diagnostics;
using System.ComponentModel;
using Microsoft.Win32;
using AutoDock.EmulatorControl.Models;

namespace AutoDock.EmulatorControl.Services;

public sealed class BlueStacksInstanceService
{
    private readonly string playerPath;
    private readonly string configPath;

    public BlueStacksInstanceService()
    {
        var installDirectory = ReadRegistryValue("InstallDir") ?? @"C:\Program Files\BlueStacks_nxt\";
        var dataDirectory = ReadRegistryValue("DataDir");
        playerPath = Path.Combine(installDirectory, "HD-Player.exe");
        configPath = FindConfigPath(dataDirectory, installDirectory);
    }

    public string? ResolveInstanceName(IEnumerable<string> serials)
    {
        var instances = ReadInstances();
        var matches = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var serial in serials)
        {
            if (!TryReadPort(serial, out var port, out var isEmulatorSerial)) continue;
            foreach (var instance in instances)
            {
                if (instance.AdbPort == port || (isEmulatorSerial && instance.AdbPort == port + 1))
                    matches.Add(instance.Name);
            }
        }
        return matches.Count == 1 ? matches.Single() : null;
    }

    public EmulatorCommandResult Start(string? instanceName)
    {
        if (string.IsNullOrWhiteSpace(instanceName))
            return EmulatorCommandResult.Unsupported("Không ánh xạ được serial đã lưu tới một instance BlueStacks duy nhất.");
        if (!File.Exists(playerPath))
            return EmulatorCommandResult.Unsupported("Không tìm thấy HD-Player.exe trong thư mục BlueStacks.");
        if (!ReadInstances().Any(instance => instance.Name.Equals(instanceName, StringComparison.OrdinalIgnoreCase)))
            return EmulatorCommandResult.Unsupported("Instance không còn trong bluestacks.conf; chưa gửi lệnh mở.");

        try
        {
            var startInfo = new ProcessStartInfo(playerPath)
            {
                UseShellExecute = false,
                CreateNoWindow = false
            };
            startInfo.ArgumentList.Add("--instance");
            startInfo.ArgumentList.Add(instanceName);
            Process.Start(startInfo)?.Dispose();
            return EmulatorCommandResult.Success($"Đã gửi lệnh mở instance {instanceName}; đang chờ ADB nhận thiết bị.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            return EmulatorCommandResult.Failed("Không mở được instance BlueStacks: " + ex.Message);
        }
    }

    public EmulatorCommandResult Stop(string? instanceName) => EmulatorCommandResult.Unsupported(
        string.IsNullOrWhiteSpace(instanceName)
            ? "Không xác định được instance BlueStacks của dòng này."
            : "BlueStacks 5 không cung cấp lệnh stop theo instance đã xác minh; thao tác đang khóa để tránh tắt nhầm hoặc kill cưỡng bức.");

    public EmulatorCommandResult Restart(string? instanceName) => EmulatorCommandResult.Unsupported(
        string.IsNullOrWhiteSpace(instanceName)
            ? "Không xác định được instance BlueStacks của dòng này."
            : "Chưa có lệnh stop theo instance đã xác minh nên chưa thể khởi động lại an toàn.");

    private IReadOnlyList<BlueStacksInstance> ReadInstances()
    {
        if (!File.Exists(configPath)) return [];

        var instances = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadLines(configPath))
        {
            if (!line.StartsWith("bst.instance.", StringComparison.Ordinal)) continue;
            var remainder = line[13..];
            var propertySeparator = remainder.IndexOf('.');
            if (propertySeparator <= 0) continue;
            var name = remainder[..propertySeparator];
            var property = remainder[(propertySeparator + 1)..];
            if (property != "adb_port" || !TryReadQuotedInt(line, out var port)) continue;
            instances[name] = port;
        }
        return instances.Select(pair => new BlueStacksInstance(pair.Key, pair.Value)).ToArray();
    }

    private static bool TryReadPort(string serial, out int port, out bool isEmulatorSerial)
    {
        port = 0;
        isEmulatorSerial = false;
        var value = serial.Trim();
        var emulatorPrefix = "emulator-";
        if (value.StartsWith(emulatorPrefix, StringComparison.OrdinalIgnoreCase))
        {
            isEmulatorSerial = true;
            return int.TryParse(value[emulatorPrefix.Length..], out port);
        }

        var colon = value.LastIndexOf(':');
        return colon >= 0 && int.TryParse(value[(colon + 1)..], out port);
    }

    private static bool TryReadQuotedInt(string line, out int value)
    {
        value = 0;
        var equals = line.IndexOf('=');
        if (equals < 0) return false;
        return int.TryParse(line[(equals + 1)..].Trim().Trim('"'), out value);
    }

    private static string? ReadRegistryValue(string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt");
        return key?.GetValue(name) as string;
    }

    private static string FindConfigPath(string? dataDirectory, string installDirectory)
    {
        var candidates = new[]
        {
            string.IsNullOrWhiteSpace(dataDirectory) ? null : Path.Combine(dataDirectory, "bluestacks.conf"),
            Path.Combine(installDirectory, "bluestacks.conf"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "BlueStacks_nxt", "bluestacks.conf")
        };
        return candidates.FirstOrDefault(candidate => candidate is not null && File.Exists(candidate))
            ?? candidates.First(candidate => candidate is not null)!;
    }

    private sealed record BlueStacksInstance(string Name, int AdbPort);
}
