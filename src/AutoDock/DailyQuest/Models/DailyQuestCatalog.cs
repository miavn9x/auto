namespace AutoDock.DailyQuest.Models;

public sealed record DailyQuestOption(string Id, string Title);

/// <summary>Quest names manually observed in the game's Daily Quests list on 2026-12-25.</summary>
public static class DailyQuestCatalog
{
    public static IReadOnlyList<DailyQuestOption> All { get; } =
    [
        new("city-siege", "Tham gia Tranh Đoạt Thành Trì 3 lần từ 20:00 đến 21:00 (UTC+9)"),
        new("login", "Nhận thưởng đăng nhập vào trò chơi."),
        new("summon-heroes", "Chiêu Mộ Anh Hùng 2 lần."),
        new("challenge-battle", "Chiến đấu trong Thử Thách 1 lần"),
        new("claim-challenge-idle-reward", "Nhận thưởng Vắng Mặt Thử Thách 1 lần"),
        new("arena-battle", "Hoàn thành trận đấu Đấu Trường x3"),
        new("exchange", "Đổi x3"),
        new("discount-shop", "Mua hàng tại Cửa Hàng Giảm Giá x1"),
        new("start-trade", "Bắt đầu Giao Dịch x1"),
        new("ai-boss-challenge", "Thử Thách Boss AI x1"),
        new("pirate-fleets", "Quét 5 đội quân Cướp Biển trong Thế Giới"),
        new("alliance-intel", "Hoàn Thành Tình Báo Liên Minh x5"),
        new("alliance-city-recruit", "Hoàn thành Chiêu Mộ quân cho các thành phố Liên Minh 3 lần"),
        new("alliance-help-complete", "Hoàn thành Trợ Giúp đồng minh x1"),
        new("alliance-help-request", "Yêu Cầu Trợ Giúp từ đồng minh 5 lần"),
        new("adventure-treasure", "Bắt đầu Săn Kho Báu Phiêu Lưu x1"),
        new("arena-point-challenge", "Hoàn thành thử thách Đấu Điểm x1"),
        new("shelter-merge-stamina", "Tiêu hao Thể Lực x20 trong Hợp Nhất Nơi Trú Ẩn.")
    ];
}
