using System.Text.Json.Serialization;

namespace AutoDock.DeviceResearch.Models;

public sealed class DeviceResearchRecord
{
    public string Key { get; set; } = "";
    public string IdentityKind { get; set; } = "AdbSerial";
    public string IdentityValue { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string EmulatorProvider { get; set; } = "Unknown";
    public string[] Serials { get; set; } = [];
    public string LastKnownState { get; set; } = "OFFLINE";
    public string Game { get; set; } = "Chưa cài";
    public string[] EnabledActivities { get; set; } = [];
    public string[] EnabledDailyQuestIds { get; set; } = [];
    public string DailyQuestExecutionOrder { get; set; } = "Random";
    public bool UseFreeHeroRecruitment { get; set; }
    public bool CloseEventBanner { get; set; }
    public bool RestartAfterOtherDeviceLogin { get; set; }
    public int OtherDeviceLoginRestartDelayMinutes { get; set; } = 5;
    public string? BlueStacksInstanceName { get; set; }
    public string? LdPlayerInstanceName { get; set; }
    public bool AutoRequested { get; set; }
    public int Order { get; set; }
    public DateTimeOffset FirstSeenUtc { get; set; }
    public DateTimeOffset? LastSeenUtc { get; set; }

    [JsonIgnore]
    public bool IsPresent { get; set; }
}
