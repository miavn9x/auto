namespace AutoDock.DailyQuest.Models;

/// <summary>JumpModuleId values read from the installed game client 1.2.4.</summary>
public enum DailyQuestJumpModule
{
    MainlineBattle = 0,
    DailyTaskPanel = 9,
    HeroRecruit = 3,
    Arena = 5,
    AfkReward = 7,
    Gold = 8,
    ResidentOrders = 11,
    MainlineDungeon = 12,
    DiscountShopBuilding = 14,
    TradeShipBuilding = 25,
    AllianceOrders = 32,
    WorldPirate = 33,
    AllianceHelp = 22,
    AllianceHelpRequests = 23,
    TrialHeroExperience = 45,
    AllianceIntel = 64,
    CityWar = 44,
    CrossServerLeague = 66,
    MuseumExploration = 79
}

public sealed record DailyQuestFlow(
    string QuestId,
    int? GameTaskId,
    DailyQuestJumpModule? JumpModule,
    bool RequiresLeagueOpen = false,
    string? ActiveWindow = null,
    bool CompletesOnGameLogin = false,
    bool OpenDailyTaskPanelFirst = true,
    int DailyTaskPanelTabIndex = 1,
    bool MissingAfterObservedMeansCompleted = false);

/// <summary>Maps observed daily quest definitions to the client's native jump modules.</summary>
public static class DailyQuestFlowCatalog
{
    public const string ClientVersion = "1.2.4";

    /// <summary>JumpProxy module and TaskView controller index for the daily task tab.</summary>
    public const DailyQuestJumpModule DailyTaskPanelModule = DailyQuestJumpModule.DailyTaskPanel;
    public const int DailyTaskPanelTabIndex = 1;

    public static IReadOnlyList<DailyQuestFlow> All { get; } =
    [
        new("city-siege", 1015, DailyQuestJumpModule.CityWar, ActiveWindow: "20:00-21:00 UTC+9"),
        new("login", 1001, DailyQuestJumpModule.MainlineBattle,
            CompletesOnGameLogin: true,
            OpenDailyTaskPanelFirst: true,
            DailyTaskPanelTabIndex: DailyTaskPanelTabIndex,
            MissingAfterObservedMeansCompleted: true),
        new("summon-heroes", 1002, DailyQuestJumpModule.HeroRecruit),
        new("challenge-battle", 1003, DailyQuestJumpModule.MainlineDungeon),
        new("claim-challenge-idle-reward", 1004, DailyQuestJumpModule.AfkReward),
        new("arena-battle", 1005, DailyQuestJumpModule.Arena),
        new("exchange", 1006, DailyQuestJumpModule.Gold),
        new("discount-shop", 1007, DailyQuestJumpModule.DiscountShopBuilding),
        new("start-trade", 1008, DailyQuestJumpModule.TradeShipBuilding),
        new("ai-boss-challenge", 1009, DailyQuestJumpModule.TrialHeroExperience),
        new("pirate-fleets", 1010, DailyQuestJumpModule.WorldPirate),
        new("alliance-intel", 1011, DailyQuestJumpModule.AllianceIntel),
        new("alliance-city-recruit", 1012, DailyQuestJumpModule.AllianceOrders),
        new("alliance-help-complete", 1013, DailyQuestJumpModule.AllianceHelp),
        new("alliance-help-request", 1014, DailyQuestJumpModule.AllianceHelpRequests),
        new("adventure-treasure", 1016, DailyQuestJumpModule.MuseumExploration),
        new("arena-point-challenge", 1017, DailyQuestJumpModule.CrossServerLeague, RequiresLeagueOpen: true),
        new("shelter-merge-stamina", null, null)
    ];

    public static DailyQuestFlow? FindByQuestId(string questId) =>
        All.FirstOrDefault(flow => string.Equals(flow.QuestId, questId, StringComparison.Ordinal));

    public static DailyQuestFlow? FindByGameTaskId(int taskId) =>
        All.FirstOrDefault(flow => flow.GameTaskId == taskId);
}
