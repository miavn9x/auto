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
    private static readonly string[] LdPlayerRegistryKeys =
    [
        @"SOFTWARE\XuanZhi\LDPlayer9",
        @"SOFTWARE\WOW6432Node\XuanZhi\LDPlayer9",
        @"SOFTWARE\XuanZhi\LDPlayer",
        @"SOFTWARE\WOW6432Node\XuanZhi\LDPlayer",
        @"SOFTWARE\XuanZhi\ldmultiplay",
        @"SOFTWARE\WOW6432Node\XuanZhi\ldmultiplay"
    ];
    private static readonly string[] LdPlayerInstallSubdirectories =
    [
        Path.Combine("LDPlayer", "LDPlayer9"),
        Path.Combine("LDPlayer4.0", "LDPlayer")
    ];

    public static string Resolve(string? baseDirectory = null)
    {
        return ResolveCandidates(baseDirectory).FirstOrDefault() ?? DefaultBlueStacksAdbPath;
    }

    public static IReadOnlyList<string> ResolveCandidates(string? baseDirectory = null)
    {
        var candidates = new List<string>();
        var overridePath = Environment.GetEnvironmentVariable("AUTODOCK_ADB_PATH");
        if (!string.IsNullOrWhiteSpace(overridePath))
            candidates.Add(CleanPath(overridePath));

        var appDirectory = baseDirectory ?? AppContext.BaseDirectory;
        candidates.Add(Path.Combine(appDirectory, "adb.exe"));
        candidates.Add(Path.Combine(appDirectory, "HD-Adb.exe"));
        candidates.Add(Path.Combine(appDirectory, "platform-tools", "adb.exe"));

        // Prefer a current Android SDK client before vendor ADB binaries.
        // BlueStacks HD-Adb may be older than the SDK client and can kill/restart
        // the shared host ADB server when their protocol versions differ, making
        // an already visible BlueStacks serial disappear from discovery.
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
            candidates.Add(Path.Combine(localAppData, "Android", "Sdk", "platform-tools", "adb.exe"));
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrWhiteSpace(programFilesX86))
            candidates.Add(Path.Combine(programFilesX86, "Android", "android-sdk", "platform-tools", "adb.exe"));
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

        foreach (var installDirectory in ReadLdPlayerInstallDirectories())
            candidates.Add(Path.Combine(installDirectory, "adb.exe"));
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                foreach (var relativePath in LdPlayerInstallSubdirectories)
                    candidates.Add(Path.Combine(drive.RootDirectory.FullName, relativePath, "adb.exe"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // An unready or inaccessible drive must not stop discovery.
            }
        }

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

        return candidates.Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(candidate =>
            {
                try { return File.Exists(candidate); }
                catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
                { return false; }
            })
            .ToArray();
    }

    private static List<string> ReadLdPlayerInstallDirectories()
    {
        var directories = new List<string>();
        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            foreach (var keyName in LdPlayerRegistryKeys)
            {
                try
                {
                    using var key = root.OpenSubKey(keyName);
                    if (key?.GetValue("InstallDir") is not string directory || string.IsNullOrWhiteSpace(directory))
                        continue;

                    var cleaned = CleanPath(directory);
                    if (cleaned.Length > 0 && !directories.Contains(cleaned, StringComparer.OrdinalIgnoreCase))
                        directories.Add(cleaned);
                }
                catch (Exception ex) when (ex is SecurityException or IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    // A missing or unreadable registry key must not stop portable startup.
                }
            }
        }
        return directories;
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
