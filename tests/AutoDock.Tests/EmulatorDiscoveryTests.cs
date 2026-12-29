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
            service.ApplySuccessfulDiscovery(
            [
                new DeviceResearchObservation(
                    "2da72e3c0b026062", "AndroidId", "2da72e3c0b026062", "LDPlayer · LDPlayer · emulator-5554",
                    EmulatorProviderClassifier.LdPlayer, ["emulator-5554"], "ONLINE", "1.2.4", null, "LDPlayer")
            ]);
            Check.Equal(0, service.Devices.Count, "removal hides the row for the current app session");

            service.Save();
            var reloaded = new DeviceResearchStore(path, Path.Combine(root, "emulators.json")).Load();
            Check.Equal(0, reloaded.ExcludedKeys.Count, "removal exclusions do not persist across app reload");
            Check.True(!reloaded.ExcludedKeys.Contains("2da72e3c0b026062"), "removed key is not permanently excluded");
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

    [TestCase("ED08")]
    public static void ED08_PersistedSchema2ExclusionsAreIgnoredSoOnlineEmulatorAppears()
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
                  "Devices": [],
                  "ExcludedKeys": ["6bfab95209acc3b0", "emulator-5564", "127.0.0.1:5565"]
                }
                """);
            var store = new DeviceResearchStore(path, Path.Combine(root, "emulators.json"));
            var loaded = store.Load();
            Check.Equal(0, loaded.ExcludedKeys.Count, "persisted exclusion keys from older schema 2 files are ignored");

            var service = new DeviceResearchService(store);
            service.Load();
            service.ApplySuccessfulDiscovery(
            [
                new DeviceResearchObservation(
                    "6bfab95209acc3b0", "AndroidId", "6bfab95209acc3b0",
                    "BlueStacks · Pie64_1 · emulator-5564", EmulatorProviderClassifier.BlueStacks,
                    ["127.0.0.1:5565", "emulator-5564"], "ONLINE", "1.2.4", "Pie64_1", null)
            ]);

            var record = service.Devices.Single();
            Check.Equal("6bfab95209acc3b0", record.Key, "online emulator row is recreated despite old exclusion keys");
            Check.True(record.IsPresent, "online emulator is visible in the tool list");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [TestCase("ED09")]
    public static void ED09_DiscoveryMergesAliasAndInstanceRowsIntoOneOnlineRow()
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
                    "127.0.0.1:5565", "AdbSerial", "127.0.0.1:5565",
                    "BlueStacks · Pie64_1 · 127.0.0.1:5565",
                    EmulatorProviderClassifier.BlueStacks, ["127.0.0.1:5565"],
                    "OFFLINE", "Chua cai", "Pie64_1", null)
            ]);
            Check.Equal(1, service.Devices.Count, "offline TCP alias creates one row");
            service.Devices[0].EnabledActivities = ["DailyTask"];
            service.Devices[0].AutoRequested = true;

            service.ApplySuccessfulDiscovery(
            [
                new DeviceResearchObservation(
                    "emulator-5564", "AdbSerial", "emulator-5564",
                    "BlueStacks · Pie64_1 · emulator-5564",
                    EmulatorProviderClassifier.BlueStacks, ["emulator-5564"],
                    "OFFLINE", "Chua cai", "Pie64_1", null)
            ]);
            Check.Equal(1, service.Devices.Count, "emulator console alias updates the same row");

            service.ApplySuccessfulDiscovery(
            [
                new DeviceResearchObservation(
                    "6bfab95209acc3b0", "AndroidId", "6bfab95209acc3b0",
                    "BlueStacks · Pie64_1 · emulator-5564",
                    EmulatorProviderClassifier.BlueStacks,
                    ["127.0.0.1:5565", "emulator-5564"],
                    "ONLINE", "1.2.4", "Pie64_1", null)
            ]);

            var record = service.Devices.Single();
            Check.Equal("6bfab95209acc3b0", record.Key, "online AndroidId upgrades the merged row key");
            Check.Equal("ONLINE", record.LastKnownState, "merged row reflects online state");
            Check.True(record.IsPresent, "merged row is present in the tool list");
            Check.Equal("Pie64_1", record.BlueStacksInstanceName, "BlueStacks instance mapping is retained");
            Check.Sequence(["DailyTask"], record.EnabledActivities, "user activity settings survive alias upgrades");
            Check.True(record.AutoRequested, "auto flag survives alias upgrades");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [TestCase("ED10")]
    public static void ED10_RemovalHidesAliasesForSessionUntilRefresh()
    {
        var root = Path.Combine(Path.GetTempPath(), "AutoDock.Tests." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var service = new DeviceResearchService(new DeviceResearchStore(
                Path.Combine(root, "device-research.json"),
                Path.Combine(root, "emulators.json")));
            service.Load();
            var online = new DeviceResearchObservation(
                "6bfab95209acc3b0", "AndroidId", "6bfab95209acc3b0",
                "BlueStacks · Pie64_1 · emulator-5564",
                EmulatorProviderClassifier.BlueStacks,
                ["127.0.0.1:5565", "emulator-5564"],
                "ONLINE", "1.2.4", "Pie64_1", null);
            service.ApplySuccessfulDiscovery([online]);
            service.Remove(service.Devices.Single().Key);

            service.ApplySuccessfulDiscovery(
            [
                new DeviceResearchObservation(
                    "127.0.0.1:5565", "AdbSerial", "127.0.0.1:5565",
                    "BlueStacks · Pie64_1 · 127.0.0.1:5565",
                    EmulatorProviderClassifier.BlueStacks, ["127.0.0.1:5565"],
                    "OFFLINE", "Chua cai", "Pie64_1", null)
            ]);
            Check.Equal(0, service.Devices.Count, "removed row stays hidden under its TCP alias");

            service.ApplySuccessfulDiscovery([online]);
            Check.Equal(0, service.Devices.Count, "removed row stays hidden when AndroidId returns");

            service.ClearExcluded();
            service.ApplySuccessfulDiscovery([online]);
            Check.Equal(1, service.Devices.Count, "refresh clears session exclusion so the emulator reappears");
            Check.True(service.Devices.Single().IsPresent, "restored row is present");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [TestCase("ED11")]
    public static void ED11_LoadConsolidatesPersistedDuplicateRowsForSameInstance()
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
                      "Key": "127.0.0.1:5565",
                      "IdentityKind": "AdbSerial",
                      "IdentityValue": "127.0.0.1:5565",
                      "DisplayName": "BlueStacks · Pie64_1 · 127.0.0.1:5565",
                      "EmulatorProvider": "BlueStacks",
                      "Serials": ["127.0.0.1:5565"],
                      "LastKnownState": "OFFLINE",
                      "EnabledActivities": ["DailyTask"],
                      "BlueStacksInstanceName": "Pie64_1",
                      "Order": 0
                    },
                    {
                      "Key": "emulator-5564",
                      "IdentityKind": "AdbSerial",
                      "IdentityValue": "emulator-5564",
                      "DisplayName": "BlueStacks · Pie64_1 · emulator-5564",
                      "EmulatorProvider": "BlueStacks",
                      "Serials": ["emulator-5564"],
                      "LastKnownState": "ONLINE",
                      "CloseEventBanner": true,
                      "BlueStacksInstanceName": "Pie64_1",
                      "Order": 1
                    }
                  ],
                  "ExcludedKeys": []
                }
                """);
            var service = new DeviceResearchService(new DeviceResearchStore(
                path, Path.Combine(root, "emulators.json")));
            service.Load();

            var record = service.Devices.Single();
            Check.Equal("Pie64_1", record.BlueStacksInstanceName, "duplicate same-instance rows are merged on load");
            Check.Sequence(["DailyTask"], record.EnabledActivities, "activity settings from first duplicate are retained");
            Check.True(record.CloseEventBanner, "settings from second duplicate are retained");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }

    [TestCase("ED12")]
    public static void ED12_SharedIdentityDisambiguatesDistinctEndpoints()
    {
        Check.Equal("tcp:5555", AdbDeviceService.NormalizeEndpoint("emulator-5554"), "emulator console port maps to guest ADB port");
        Check.Equal("tcp:5555", AdbDeviceService.NormalizeEndpoint("127.0.0.1:5555"), "host TCP alias shares endpoint with emulator serial");
        Check.Equal("tcp:5555", AdbDeviceService.NormalizeEndpoint("localhost:5555"), "localhost alias shares endpoint");
        Check.Equal("tcp:5565", AdbDeviceService.NormalizeEndpoint("emulator-5564"), "second instance maps to next guest port");

        var devices = AdbDeviceService.DisambiguateSharedIdentities(
        [
            new AdbDevice("android-1", "AndroidId", "emulator-5554", "emulator-5554", "device", "1.2.4", true),
            new AdbDevice("android-1", "AndroidId", "emulator-5564", "emulator-5564", "device", "1.2.4", true),
            new AdbDevice("android-2", "AndroidId", "emulator-5574", "emulator-5574", "device", "1.2.4", true)
        ]);

        Check.Equal(3, devices.Length, "distinct clones are not collapsed by a shared Android ID");
        Check.Equal("android-1@tcp:5555", devices[0].Key, "first clone keeps a stable endpoint suffix");
        Check.Equal("android-1@tcp:5565", devices[1].Key, "second clone gets its own endpoint suffix");
        Check.Equal("android-2", devices[2].Key, "unique identity stays unchanged");
    }

    [TestCase("ED13")]
    public static void ED13_BlueStacksClonesWithDifferentInstancesStaySeparateAcrossReload()
    {
        var root = Path.Combine(Path.GetTempPath(), "AutoDock.Tests." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "device-research.json");
            var emulators = Path.Combine(root, "emulators.json");
            var service = new DeviceResearchService(new DeviceResearchStore(path, emulators));
            service.Load();
            const string rawAndroidId = "android-1";
            service.ApplySuccessfulDiscovery(
            [
                new DeviceResearchObservation(
                    rawAndroidId + "@tcp:5555", "AndroidId", rawAndroidId + "@tcp:5555",
                    "BlueStacks · Pie64 · emulator-5554", EmulatorProviderClassifier.BlueStacks,
                    ["emulator-5554"], "ONLINE", "1.2.4", "Pie64", null),
                new DeviceResearchObservation(
                    rawAndroidId + "@tcp:5565", "AndroidId", rawAndroidId + "@tcp:5565",
                    "BlueStacks · Pie64_1 · emulator-5564", EmulatorProviderClassifier.BlueStacks,
                    ["emulator-5564"], "ONLINE", "1.2.4", "Pie64_1", null)
            ]);

            Check.Equal(2, service.Devices.Count, "two BlueStacks clones with distinct instances both stay in the list");
            Check.True(service.Devices.All(record => record.IsPresent), "both clones are marked present");
            Check.Sequence(["Pie64", "Pie64_1"],
                service.Devices.Select(record => record.BlueStacksInstanceName!).ToArray(),
                "each clone retains its own BlueStacks instance name");

            service.Save();
            var reloaded = new DeviceResearchService(new DeviceResearchStore(path, emulators));
            reloaded.Load();
            Check.Equal(2, reloaded.Devices.Count, "reload does not merge BlueStacks clones with different instances");
            Check.Sequence(["Pie64", "Pie64_1"],
                reloaded.Devices.Select(record => record.BlueStacksInstanceName!).ToArray(),
                "saved clone instance names remain separate");
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        }
    }
}
