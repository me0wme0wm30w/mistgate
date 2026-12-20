namespace Mistgate.Domain.Guilds;

/// <summary>A guild (clan). Id is the guild_uid sent to the client.</summary>
public sealed class Guild
{
    public long Id { get; set; }
    public int WorldId { get; set; }
    public string Name { get; set; } = "";
    public int Mark { get; set; }
    public int MarkEdge { get; set; }

    /// <summary>Join type as sent by the client (0 = free join, otherwise approval required).</summary>
    public int JoinType { get; set; }

    public int Level { get; set; } = 1;
    public long Exp { get; set; }
    public string Pr { get; set; } = "";
    public string Notice { get; set; } = "";
    public long MasterId { get; set; }
    public string MasterName { get; set; } = "";
    public long JoinLimitCombatPoint { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // guild gift box (_guild_gift_box_info)
    public int GiftLevel { get; set; } = 1;
    public int GiftExp { get; set; }
    public int GiftBoxKey { get; set; }
    public long LastBoxOpenTime { get; set; }

    public int RecommendDevelopIndex { get; set; }
    public int Tendency { get; set; }

    // guild NPC shop (selling guild cost to the NPC)
    public int ShopState { get; set; }
    public int ShopSellCostType { get; set; }
    public int ShopSellCount { get; set; }
    public int ShopSellRemain { get; set; }
    public int ShopSellPrice { get; set; }
    public long ShopIncome { get; set; }
    public long ShopEndTime { get; set; }

    // war board command mark
    public int CommandMarkIdx { get; set; }
    public long CommandMarkTargetId { get; set; }
    public string CommandMarkTargetName { get; set; } = "";

    // guild expedition tickets (daily reset)
    public int ExpeditionTickets { get; set; } = 10;
    public DateTime ExpeditionTicketDate { get; set; } = DateTime.UtcNow.Date;

    /// <summary>
    /// Expedition opened with CLIENT_GAME_GUILD_EXPEDITION_CREATE (0 = none) and when it expires (unix seconds).
    /// </summary>
    public int ActiveExpeditionId { get; set; }

    public long ActiveExpeditionEndAt { get; set; }
}
