using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Game.Rewards;
using Mistgate.Protocol;

namespace Mistgate.Game.UserEvents;

/// <summary>
/// Guild painting trades (user event): item-for-item offers between members of one guild. Both sides of a trade are
/// pieces of the painting behind an open painting event (USER_EVENT.EventContentsId -> USER_EVENT_PAINTING).
/// </summary>
public sealed class PaintingGuildTradeService(GuildService guilds, UserEventService events)
{
    public const int MaxOpenPerUser = 5;

    private DbSet<PaintingGuildTrade> Set => guilds.Db.Set<PaintingGuildTrade>();

    /// <summary>
    /// Why an offer of <paramref name="offeredItemIndex"/> cannot be put up, or <see cref="PacketError.None"/>. Counts
    /// must be positive and fit an int; whether the bag holds the offered count is checked when it is taken.
    /// </summary>
    public PacketError OfferError(CLIENT_GAME_PAINTING_GUILD_TRADE_REG offer, int offeredItemIndex)
    {
        if (EventError(offer.UserEventId) is var eventError && eventError != PacketError.None)
        {
            return eventError;
        }

        var pieces = Pieces(offer.UserEventId);
        var validCounts = IsCount(offer.RegItemCount) && IsCount(offer.ExchangeItemCount);
        var bothPieces = pieces.Contains(offeredItemIndex) && pieces.Contains(offer.ExchangeItemId);

        return validCounts && bothPieces ? PacketError.None : PacketError.PaintingGuildTradeInvalidExchange;
    }

    /// <summary>Whether trades of <paramref name="userEventId"/> may be offered or answered now.</summary>
    public PacketError EventError(int userEventId)
    {
        if (events.Event(userEventId) is not { } userEvent || Pieces(userEventId).Count == 0)
        {
            return PacketError.PaintingGuildTradeInvalidExchange;
        }

        return UserEventService.IsOpen(userEvent) ? PacketError.None : PacketError.PaintingGuildTradeExpireEvent;
    }

    private static bool IsCount(uint count) => count is > 0 and <= int.MaxValue;

    /// <summary>Item ids of the collection pieces of the event's painting (empty when the event is no painting event).</summary>
    private HashSet<long> Pieces(int userEventId)
    {
        var contentsId = events.Event(userEventId)?.Int("EventContentsId") ?? 0;
        var painting = contentsId > 0 ? guilds.Data.Table("USER_EVENT_PAINTING").Find("PaintingId", contentsId) : null;

        return painting is null ? [] : RewardService.Longs(painting, "PaintingCollectionItemId").ToHashSet();
    }

    public Task<PaintingGuildTrade?> FindAsync(long id) => Set.FirstOrDefaultAsync(trade => trade.Id == id);

    public Task<List<PaintingGuildTrade>> ListAsync(long guildId, int userEventId)
    {
        return Set
            .Where(trade => trade.GuildId == guildId && trade.UserEventId == userEventId && !trade.Complete)
            .OrderBy(trade => trade.Id)
            .ToListAsync();
    }

    public Task<int> OpenCountAsync(long characterId, int userEventId)
    {
        return Set.CountAsync(trade =>
            trade.OwnerCharacterId == characterId
            && trade.UserEventId == userEventId
            && !trade.Complete);
    }

    public PaintingGuildTrade Add(
        long guildId,
        int userEventId,
        long ownerId,
        int regItemId,
        int regCount,
        int exchangeItemId,
        int exchangeCount)
    {
        var trade = new PaintingGuildTrade
        {
            GuildId = guildId,
            UserEventId = userEventId,
            OwnerCharacterId = ownerId,
            RegItemId = regItemId,
            RegItemCount = regCount,
            ExchangeItemId = exchangeItemId,
            ExchangeItemCount = exchangeCount,
        };

        Set.Add(trade);

        return trade;
    }

    /// <summary>
    /// Withdraw an unanswered trade of <paramref name="ownerId"/> in one conditional delete. False when it was answered
    /// (or withdrawn) meanwhile: the answer wins and nothing comes back.
    /// </summary>
    public async Task<bool> TryWithdrawAsync(PaintingGuildTrade trade, long ownerId)
    {
        var deleted = await Set
            .Where(row => row.Id == trade.Id && row.OwnerCharacterId == ownerId && !row.Exchanged && !row.Complete)
            .ExecuteDeleteAsync();
        guilds.Db.Entry(trade).State = EntityState.Detached;

        return deleted == 1;
    }

    /// <summary>
    /// Mark an open trade answered by <paramref name="exchangerId"/> in one conditional update. False when it was
    /// withdrawn or answered meanwhile.
    /// </summary>
    public async Task<bool> TryClaimAsync(PaintingGuildTrade trade, long exchangerId)
    {
        var claimed = await Set
            .Where(row => row.Id == trade.Id && !row.Exchanged && !row.Complete)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Exchanged, true)
                .SetProperty(row => row.ExchangerCharacterId, exchangerId));
        if (claimed == 1)
        {
            trade.Exchanged = true;
            trade.ExchangerCharacterId = exchangerId;
            guilds.Db.Entry(trade).State = EntityState.Unchanged;
        }

        return claimed == 1;
    }

    /// <summary>Mark an answered trade collected in one conditional update. False when it was collected meanwhile.</summary>
    public async Task<bool> TryCompleteAsync(PaintingGuildTrade trade)
    {
        var completed = await Set
            .Where(row => row.Id == trade.Id && row.Exchanged && !row.Complete)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Complete, true));
        if (completed == 1)
        {
            trade.Complete = true;
            guilds.Db.Entry(trade).State = EntityState.Unchanged;
        }

        return completed == 1;
    }

    public static _painting_guild_trade_data View(PaintingGuildTrade trade)
    {
        return new _painting_guild_trade_data
        {
            PaintingGuildTradeUid = (ulong)trade.Id,
            RegCharUid = (ulong)trade.OwnerCharacterId,
            RegItemId = (uint)trade.RegItemId,
            RegItemCount = (uint)trade.RegItemCount,
            ExchangeItemId = (uint)trade.ExchangeItemId,
            ExchangeItemCount = (uint)trade.ExchangeItemCount,
            Complete = trade.Exchanged,
        };
    }

    public async Task<GAME_CLIENT_PAINTING_GUILD_TRADE_DATA_LIST> ListMessageAsync(long guildId, int userEventId)
    {
        var trades = await ListAsync(guildId, userEventId);

        var message = new GAME_CLIENT_PAINTING_GUILD_TRADE_DATA_LIST { UserEventId = userEventId };
        message.PaintingGuildTradeDataList.AddRange(trades.Select(View));

        return message;
    }
}
