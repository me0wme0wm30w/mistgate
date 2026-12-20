using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Dominions;
using Mistgate.Game;
using Mistgate.Game.Dominions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_HISTORY_LIST -> WORLD_CLIENT_DOMINION_HISTORY_LIST_START, WORLD_CLIENT_DOMINION_HISTORY_LIST,
/// _END. Newest first, paged by end_history_uid.
/// </summary>
[Packet(PacketType.ClientWorldDominionHistoryList)]
public sealed class DominionHistoryListHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_HISTORY_LIST>
{
    private const int PageSize = 30;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_HISTORY_LIST req)
    {
        var start = new WORLD_CLIENT_DOMINION_HISTORY_LIST_START
        {
            DominionTid = req.DominionTid,
            EndHistoryUid = req.EndHistoryUid,
        };
        await ctx.SendAsync(PacketType.WorldClientDominionHistoryListStart, start);

        var entries = await LoadPageAsync((int)req.DominionTid, req.EndHistoryUid);
        var lastUid = entries.Count > 0 ? (ulong)entries[^1].Id : 0;

        var page = new WORLD_CLIENT_DOMINION_HISTORY_LIST { DominionTid = req.DominionTid, EndHistoryUid = lastUid };
        foreach (var entry in entries)
        {
            page.HistoryList.Add(await ToInfoAsync(entry));
        }

        await ctx.SendAsync(PacketType.WorldClientDominionHistoryList, page);

        var end = new WORLD_CLIENT_DOMINION_HISTORY_LIST_END { DominionTid = req.DominionTid, EndHistoryUid = lastUid };
        await ctx.SendAsync(PacketType.WorldClientDominionHistoryListEnd, end);
    }

    private Task<List<DominionHistory>> LoadPageAsync(int dominionId, ulong endHistoryUid)
    {
        var query = dominions.Guilds.Db.Set<DominionHistory>()
            .Where(history => history.DominionId == dominionId && !history.IsStorage);

        if (endHistoryUid > 0)
        {
            query = query.Where(history => history.Id < (long)endHistoryUid);
        }

        return query
            .OrderByDescending(history => history.Id)
            .Take(PageSize)
            .ToListAsync();
    }

    private async Task<_dominion_history_info> ToInfoAsync(DominionHistory history)
    {
        var guild = await dominions.Guilds.FindAsync(history.GuildId);

        return new _dominion_history_info
        {
            HistoryUid = (ulong)history.Id,
            GuildUid = (ulong)history.GuildId,
            DominionTid = history.DominionId,
            HistoryType = history.HistoryType,
            TaxRate = history.TaxRate,
            PrizeTid = history.PrizeTid,
            TitleTid = history.TitleTid,
            WantedTid = history.WantedTid,
            SendCharacterUid = (ulong)history.SenderId,
            SendCharacterName = history.SenderName,
            RecvCharacterUid = (ulong)history.ReceiverId,
            RecvCharacterName = history.ReceiverName,
            ImperialOrderTid = history.ImperialOrderTid,
            Regdate = (ulong)UnixTime.Seconds(history.CreatedAt),
            GuildName = guild?.Name ?? "",
        };
    }
}
