namespace AutoDock.DeviceResearch.Services;

public sealed record DeviceResearchObservation(
    string Key,
    string IdentityKind,
    string IdentityValue,
    string DisplayName,
    string EmulatorProvider,
    string[] Serials,
    string State,
    string Game,
    string? BlueStacksInstanceName,
    string? LdPlayerInstanceName);
