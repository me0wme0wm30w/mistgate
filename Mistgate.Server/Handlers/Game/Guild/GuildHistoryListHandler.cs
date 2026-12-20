using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_HISTORY_LIST (60366) -> GAME_CLIENT_GUILD_HISTORY_LIST. Paged guild history (newest first) per
/// history group.
/// </summary>
[Packet(PacketType.ClientGameGuildHistoryList)]
public sealed class GuildHistoryListHandler(GuildService guilds) : PacketHandler<CLIENT_GAME_GUILD_HISTORY_LIST>
{
    private const int PageSize = 20;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_HISTORY_LIST req)
    {
        var reply = new GAME_CLIENT_GUILD_HISTORY_LIST
        {
            HistoryGroupId = req.HistoryGroupId,
            HistorySubGroupId = req.HistorySubGroupId,
        };

        var guildId = req.GuildUid != 0
            ? (long)req.GuildUid
            : (await guilds.MineAsync(ctx.Session.CharacterId))?.Guild.Id ?? 0;
        var guild = await guilds.FindAsync(guildId);

        if (guild is null)
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotExistGuild);
        }
        else
        {
            var page = req.CurPage <= 0 ? 1 : Math.Max(1, req.CurPage + (req.IsNextPage ? 1 : -1));
            var history = HistoryQuery(guild.Id, req);

            var rows = await PageAsync(history, page);
            if (rows.Count == 0 && page > 1)
            {
                page--;
                rows = await PageAsync(history, page);
            }

            reply.GuildUid = (ulong)guild.Id;
            reply.Page = page;
            reply.HistoryList.AddRange(rows.Select(GuildViewService.HistoryView));
            reply.GuildShopRemainingTime = guild.ShopEndTime > UnixTime.Now
                ? (int)(guild.ShopEndTime - UnixTime.Now)
                : 0;
        }

        await ctx.SendAsync(PacketType.GameClientGuildHistoryList, reply);
    }

    private IQueryable<GuildHistory> HistoryQuery(long guildId, CLIENT_GAME_GUILD_HISTORY_LIST req)
    {
        var query = guilds.Db.Set<GuildHistory>().Where(history => history.GuildId == guildId);
        if (req.HistoryGroupId != 0)
        {
            query = query.Where(history => history.HistoryGroup == req.HistoryGroupId);
        }

        if (req.HistorySubGroupId != 0)
        {
            query = query.Where(history => history.HistorySubGroup == req.HistorySubGroupId);
        }

        return query;
    }

    private static Task<List<GuildHistory>> PageAsync(IQueryable<GuildHistory> query, int page) =>
        query.OrderByDescending(history => history.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
}
