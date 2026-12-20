using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Dominion;

/// <summary>
/// CLIENT_GAME_DOMINION_STORAGE_COST_TAKE_OUT (60632) -> GAME_CLIENT_DOMINION_STORAGE_COST_TAKE_OUT. Owner master moves
/// dominion storage into the guild funds.
/// </summary>
[Packet(PacketType.ClientGameDominionStorageCostTakeOut)]
public sealed class DominionStorageCostTakeOutHandler(DominionService dominions)
    : PacketHandler<CLIENT_GAME_DOMINION_STORAGE_COST_TAKE_OUT>
{
    private const int HistoryTakeOut = 12;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DOMINION_STORAGE_COST_TAKE_OUT req)
    {
        var reply = new GAME_CLIENT_DOMINION_STORAGE_COST_TAKE_OUT { DominionTid = req.DominionTid };
        var cost = req.CostInfo ?? new _cost_info();

        var (dominion, guild, member, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            req.DominionTid,
            PacketError.MailDominionNotOwnGuild,
            PacketError.GuildNotMaster);

        if (error != PacketError.None)
        {
            reply.Result = GuildService.ErrorCode(error);
        }
        else if (cost.CurrentValue <= 0
                 || await dominions.AddCurrencyAsync(dominion.Id, cost.CostSubType, -cost.CurrentValue) is null)
        {
            reply.Result = GuildService.ErrorCode(PacketError.DominionStorageNotEnoughCost);
        }
        else
        {
            await dominions.Guilds.AddCurrencyAsync(guild.Id, cost.CostSubType, cost.CurrentValue);

            dominions.History(dominion.Id, guild.Id, HistoryTakeOut, history =>
            {
                history.IsStorage = true;
                history.SenderId = member.CharacterId;
                history.SenderName = guild.MasterName;
                history.ReceiverName = guild.Name;
                history.CostType = cost.CostSubType;
                history.CostValue = cost.CurrentValue;
            });

            await dominions.Guilds.SaveAsync();
        }

        var remaining = await dominions.CurrencyAsync(req.DominionTid, cost.CostSubType);
        reply.RemainCostInfo = new _cost_info { CostSubType = cost.CostSubType, CurrentValue = remaining.Amount };

        await ctx.SendAsync(PacketType.GameClientDominionStorageCostTakeOut, reply);
    }
}
