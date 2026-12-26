namespace AutoDock.DeviceResearch.Services;

public sealed record DeviceResearchObservation(
    string Key,
    string IdentityKind,
    string IdentityValue,
    string DisplayName,
    string[] Serials,
    string State,
    string Game,
    string? BlueStacksInstanceName);
