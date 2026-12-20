using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Dominions;
using Mistgate.Game;
using Mistgate.Game.Dominions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Dominion;

/// <summary>
/// CLIENT_GAME_DOMINION_STORAGE_HISTORY (60633) -> GAME_CLIENT_DOMINION_STORAGE_HISTORY. Paged storage movements (newest
/// first).
/// </summary>
[Packet(PacketType.ClientGameDominionStorageHistory)]
public sealed class DominionStorageHistoryHandler(DominionService dominions)
    : PacketHandler<CLIENT_GAME_DOMINION_STORAGE_HISTORY>
{
    private const int PageSize = 20;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DOMINION_STORAGE_HISTORY req)
    {
        var reply = new GAME_CLIENT_DOMINION_STORAGE_HISTORY
        {
            DominionTid = req.DominionTid,
            HistoryGroupId = req.HistoryGroupId,
            HistorySubGroupId = req.HistorySubGroupId,
        };
        var page = req.CurPage <= 0 ? 1 : Math.Max(1, req.CurPage + (req.IsNextPage ? 1 : -1));

        var query = dominions.Guilds.Db.Set<DominionHistory>()
            .Where(history => history.DominionId == req.DominionTid && history.IsStorage);
        if (req.HistoryGroupId != 0)
        {
            query = query.Where(history => history.HistoryType == req.HistoryGroupId);
        }

        var entries = await query
            .OrderByDescending(history => history.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        reply.Page = page;
        reply.HistoryList.AddRange(entries.Select(ToView));

        await ctx.SendAsync(PacketType.GameClientDominionStorageHistory, reply);
    }

    private static _dominion_storage_history_info ToView(DominionHistory history)
    {
        var view = new _dominion_storage_history_info
        {
            HistoryUid = history.Id,
            HistoryIndex = history.HistoryType,
            HistoryTime = UnixTime.Seconds(history.CreatedAt),
            MemberUid = (ulong)history.SenderId,
            MemberName = history.SenderName,
        };

        if (history.ReceiverName.Length > 0)
        {
            view.ParamList.Add(new _history_param { OrderNum = 1, ParamType = 1, String = history.ReceiverName });
        }

        if (history.CostType != 0)
        {
            view.CostInfo.Add(new _reward_cost_info { CostType = history.CostType, Value = history.CostValue });
        }

        return view;
    }
}
