using System.Security;
using Microsoft.Win32;

namespace AutoDock.GameConnection.Services;

/// <summary>Finds a usable ADB executable without assuming one fixed installation path.</summary>
public static class AdbExecutableLocator
{
    private const string DefaultBlueStacksAdbPath = @"C:\Program Files\BlueStacks_nxt\HD-Adb.exe";
    private static readonly string[] BlueStacksRegistryKeys =
    [
        @"SOFTWARE\BlueStacks_nxt",
        @"SOFTWARE\WOW6432Node\BlueStacks_nxt"
    ];

    public static string Resolve(string? baseDirectory = null)
    {
        var candidates = new List<string>();
        var overridePath = Environment.GetEnvironmentVariable("AUTODOCK_ADB_PATH");
        if (!string.IsNullOrWhiteSpace(overridePath))
            candidates.Add(CleanPath(overridePath));

        var appDirectory = baseDirectory ?? AppContext.BaseDirectory;
        candidates.Add(Path.Combine(appDirectory, "adb.exe"));
        candidates.Add(Path.Combine(appDirectory, "HD-Adb.exe"));
        candidates.Add(Path.Combine(appDirectory, "platform-tools", "adb.exe"));

        var blueStacksInstallDirectory = ReadBlueStacksInstallDirectory();
        if (!string.IsNullOrWhiteSpace(blueStacksInstallDirectory))
        {
            candidates.Add(Path.Combine(blueStacksInstallDirectory, "HD-Adb.exe"));
            candidates.Add(Path.Combine(blueStacksInstallDirectory, "adb.exe"));
        }
        foreach (var installDirectory in new[]
                 {
                     @"C:\Program Files\BlueStacks_nxt",
                     @"C:\Program Files (x86)\BlueStacks_nxt"
                 })
        {
            candidates.Add(Path.Combine(installDirectory, "HD-Adb.exe"));
            candidates.Add(Path.Combine(installDirectory, "adb.exe"));
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
            candidates.Add(Path.Combine(localAppData, "Android", "Sdk", "platform-tools", "adb.exe"));
        foreach (var variable in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" })
        {
            var sdkDirectory = Environment.GetEnvironmentVariable(variable);
            if (!string.IsNullOrWhiteSpace(sdkDirectory))
                candidates.Add(Path.Combine(CleanPath(sdkDirectory), "platform-tools", "adb.exe"));
        }

        var path = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(path))
        {
            foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var cleaned = CleanPath(directory);
                if (cleaned.Length > 0) candidates.Add(Path.Combine(cleaned, "adb.exe"));
            }
        }

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (File.Exists(candidate)) return candidate;
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // Ignore malformed PATH entries and keep looking.
            }
        }

        return DefaultBlueStacksAdbPath;
    }

    private static string? ReadBlueStacksInstallDirectory()
    {
        foreach (var keyName in BlueStacksRegistryKeys)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(keyName);
                if (key?.GetValue("InstallDir") is string directory && !string.IsNullOrWhiteSpace(directory))
                    return CleanPath(directory);
            }
            catch (Exception ex) when (ex is SecurityException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                // A missing or unreadable registry key must not stop portable startup.
            }
        }
        return null;
    }

    private static string CleanPath(string value) => value.Trim().Trim('"');
}
