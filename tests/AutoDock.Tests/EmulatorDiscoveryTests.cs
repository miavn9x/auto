using AutoDock.DeviceResearch.Persistence;
using AutoDock.DeviceResearch.Services;
using AutoDock.EmulatorControl.Services;
using AutoDock.GameConnection.Services;

namespace AutoDock.Tests;

internal static class EmulatorDiscoveryTests
{
    [TestCase("ED01")]
    public static void ED01_ParseConnectionsIgnoresAdbServerDiagnosticsAfterHeader()
    {
        var connections = AdbDeviceService.ParseConnections(
            "List of devices attached\n" +
            "adb server version (41) doesn't match this client (36); killing...\n" +
            "* daemon started successfully *\n" +
            "emulator-5554\tdevice product:SM-S9180 model:SM_S9180\n" +
            "127.0.0.1:5565\toffline\n" +
            "* daemon still not running error: cannot connect to daemon\n");

        Check.Sequence(
            ["emulator-5554:device", "127.0.0.1:5565:offline"],
            connections.Select(connection => $"{connection.Serial}:{connection.State}"),
            "only real device lines after the header are parsed");
    }

    [TestCase("ED02")]
    public static void ED02_ProviderClassifierPrefersRunningLdPlayerOverBlueStacksPortOverlap()
    {
        var ldMappings = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["emulator-5554"] = ["LDPlayer"]
        };
        var blueStacksCalls = 0;

        var classification = EmulatorProviderClassifier.Classify(
            ["emulator-5554"],
            ldMappings,
            serials =>
            {
                blueStacksCalls++;
                return serials.Contains("emulator-5554", StringComparer.OrdinalIgnoreCase) ? "Pie64" : null;
            });

        Check.Equal(EmulatorProviderClassifier.LdPlayer, classification.Provider, "LDPlayer metadata wins over BlueStacks port 5555 overlap");
        Check.Equal("LDPlayer", classification.LdPlayerInstanceName, "LDPlayer instance name is preserved");
        Check.Null(classification.BlueStacksInstanceName, "BlueStacks mapping is not attached to LDPlayer row");
        Check.Equal(0, blueStacksCalls, "BlueStacks resolver is not consulted after LDPlayer match");
    }

    [TestCase("ED03")]
    public static void ED03_ProviderClassifierUsesBlueStacksConfigWhenNotLdPlayer()
    {
        var classification = EmulatorProviderClassifier.Classify(
            ["emulator-5564"],
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase),
            _ => "Pie64_1");

        Check.Equal(EmulatorProviderClassifier.BlueStacks, classification.Provider, "BlueStacks instance metadata classifies its device");
        Check.Equal("Pie64_1", classification.BlueStacksInstanceName, "BlueStacks instance name is captured");
        Check.Null(classification.LdPlayerInstanceName, "LDPlayer mapping is empty");
    }

    [TestCase("ED04")]
    public static void ED04_ProviderClassifierLeavesUnmappedDeviceUnknown()
    {
        var classification = EmulatorProviderClassifier.Classify(
            ["emulator-5598"],
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase),
            _ => null);

        Check.Equal(EmulatorProviderClassifier.Unknown, classification.Provider, "unmapped serial is not guessed by ADB path");
        Check.Null(classification.LdPlayerInstanceName, "no LDPlayer instance");
        Check.Null(classification.BlueStacksInstanceName, "no BlueStacks instance");
    }

    [TestCase("ED05")]
    public static void ED05_DeviceResearchKeepsProviderRecordsSeparateForSameIdentity()
    {
        var root = Path.Combine(Path.GetTempPath(), "AutoDock.Tests." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var service = new DeviceResearchService(new DeviceResearchStore(
                Path.Combine(root, "device-research.json"),
                Path.Combine(root, "emulators.json")));
            service.Load();
            service.ApplySuccessfulDiscovery(
            [
                new DeviceResearchObservation(
                    "android-1", "AndroidId", "android-1", "LDPlayer · LDPlayer · emulator-5554",
                    EmulatorProviderClassifier.LdPlayer, ["emulator-5554"], "ONLINE", "1.2.4", null, "LDPlayer"),
                new DeviceResearchObservation(
                    "android-1", "AndroidId", "android-1", "BlueStacks · Pie64_1 · emulator-5564",
                    EmulatorProviderClassifier.BlueStacks, ["emulator-5564"], "ONLINE", "1.2.4", "Pie64_1", null)
            ]);

            Check.Equal(2, service.Devices.Count, "same identity from different providers must not merge records");
            Check.Sequence([EmulatorProviderClassifier.LdPlayer, EmulatorProviderClassifier.BlueStacks],
                service.Devices.Select(device => device.EmulatorProvider), "both provider rows are retained");
            Check.True(service.Devices.All(device => device.IsPresent), "both discovered rows are present");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [TestCase("ED06")]
    public static void ED06_LegacySchemaMigrationClearsStaleExclusionsAndDiagnosticRow()
    {
        var root = Path.Combine(Path.GetTempPath(), "AutoDock.Tests." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "device-research.json");
            File.WriteAllText(path,
                """
                {
                  "SchemaVersion": 1,
                  "Devices": [
                    {
                      "Key": "adb",
                      "IdentityKind": "AdbSerial",
                      "IdentityValue": "adb",
                      "DisplayName": "BlueStacks · adb",
                      "EmulatorProvider": "BlueStacks",
                      "Serials": ["adb"],
                      "LastKnownState": "SERVER"
                    },
                    {
                      "Key": "2da72e3c0b026062",
                      "IdentityKind": "AndroidId",
                      "IdentityValue": "2da72e3c0b026062",
                      "DisplayName": "LDPlayer · LDPlayer · emulator-5554",
                      "EmulatorProvider": "LDPlayer",
                      "Serials": ["emulator-5554"],
                      "LastKnownState": "OFFLINE"
                    }
                  ],
                  "ExcludedKeys": ["2da72e3c0b026062", "emulator-5564"]
                }
                """);
            var store = new DeviceResearchStore(path, Path.Combine(root, "emulators.json"));
            var loaded = store.Load();

            Check.Equal(DeviceResearchStore.CurrentSchemaVersion, loaded.SchemaVersion, "legacy document is migrated to current schema");
            Check.Equal(0, loaded.ExcludedKeys.Count, "legacy exclusions are cleared so connected emulators can appear");
            Check.Equal(1, loaded.Devices.Count, "diagnostic pseudo-device row is removed");
            Check.Equal("2da72e3c0b026062", loaded.Devices[0].Key, "real device record is preserved");
            Check.True(File.ReadAllText(path).Contains("\"SchemaVersion\": 2", StringComparison.Ordinal),
                "migrated schema version is persisted immediately");

            var service = new DeviceResearchService(store);
            service.Load();
            service.ApplySuccessfulDiscovery(
            [
                new DeviceResearchObservation(
                    "2da72e3c0b026062", "AndroidId", "2da72e3c0b026062", "LDPlayer · LDPlayer · emulator-5554",
                    EmulatorProviderClassifier.LdPlayer, ["emulator-5554"], "ONLINE", "1.2.4", null, "LDPlayer")
            ]);
            Check.True(service.Devices.Single().IsPresent, "previously excluded real emulator is discovered again");

            service.Remove("2da72e3c0b026062");
            service.Save();
            var reloaded = new DeviceResearchStore(path, Path.Combine(root, "emulators.json")).Load();
            Check.Equal(1, reloaded.ExcludedKeys.Count, "current-schema exclusions remain persistent after explicit remove");
            Check.True(reloaded.ExcludedKeys.Contains("2da72e3c0b026062"), "explicitly removed key stays excluded");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [TestCase("ED07")]
    public static void ED07_LegacyAdbSerialRowIsUpgradedToClassifiedProvider()
    {
        var root = Path.Combine(Path.GetTempPath(), "AutoDock.Tests." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "device-research.json");
            File.WriteAllText(path,
                """
                {
                  "SchemaVersion": 2,
                  "Devices": [
                    {
                      "Key": "emulator-5554",
                      "IdentityKind": "AdbSerial",
                      "IdentityValue": "emulator-5554",
                      "DisplayName": "BlueStacks · emulator-5554",
                      "EmulatorProvider": "BlueStacks",
                      "Serials": ["emulator-5554"],
                      "LastKnownState": "OFFLINE",
                      "EnabledActivities": ["Làm nhiệm vụ ngày"],
                      "BlueStacksInstanceName": "Pie64"
                    }
                  ],
                  "ExcludedKeys": []
                }
                """);
            var service = new DeviceResearchService(new DeviceResearchStore(path, Path.Combine(root, "emulators.json")));
            service.Load();
            service.ApplySuccessfulDiscovery(
            [
                new DeviceResearchObservation(
                    "2da72e3c0b026062", "AndroidId", "2da72e3c0b026062", "LDPlayer · LDPlayer · emulator-5554",
                    EmulatorProviderClassifier.LdPlayer, ["emulator-5554"], "ONLINE", "1.2.4", null, "LDPlayer")
            ]);

            var record = service.Devices.Single();
            Check.Equal("2da72e3c0b026062", record.Key, "legacy serial row adopts stable identity");
            Check.Equal(EmulatorProviderClassifier.LdPlayer, record.EmulatorProvider, "legacy mislabeled provider is corrected");
            Check.Null(record.BlueStacksInstanceName, "stale BlueStacks instance mapping is discarded");
            Check.Equal("LDPlayer", record.LdPlayerInstanceName, "LDPlayer instance mapping is recorded");
            Check.Sequence(["Làm nhiệm vụ ngày"], record.EnabledActivities, "user activity settings are preserved");
            Check.True(record.IsPresent, "corrected row is present online");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }
}
