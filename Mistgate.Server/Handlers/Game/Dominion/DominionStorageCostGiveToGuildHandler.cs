using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Dominion;

/// <summary>
/// CLIENT_GAME_DOMINION_STORAGE_COST_GIVE_TO_GUILD (60629) -> GAME_CLIENT_DOMINION_STORAGE_COST_GIVE_TO_GUILD. Owner
/// master pays dominion storage to another guild's funds.
/// </summary>
[Packet(PacketType.ClientGameDominionStorageCostGiveToGuild)]
public sealed class DominionStorageCostGiveToGuildHandler(DominionService dominions)
    : PacketHandler<CLIENT_GAME_DOMINION_STORAGE_COST_GIVE_TO_GUILD>
{
    private const int HistoryGiveToGuild = 10;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DOMINION_STORAGE_COST_GIVE_TO_GUILD req)
    {
        var reply = new GAME_CLIENT_DOMINION_STORAGE_COST_GIVE_TO_GUILD
        {
            DominionTid = req.DominionTid,
            TargetGuildUid = req.TargetGuildUid,
        };
        var cost = req.CostInfo ?? new _cost_info();

        var (dominion, guild, member, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            req.DominionTid,
            PacketError.MailDominionNotOwnGuild,
            PacketError.GuildNotMaster);
        var target = await dominions.Guilds.FindAsync((long)req.TargetGuildUid);

        if (error != PacketError.None)
        {
            reply.Result = GuildService.ErrorCode(error);
        }
        else if (target is null)
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotExistTargetGuild);
        }
        else if (cost.CurrentValue <= 0
                 || await dominions.AddCurrencyAsync(dominion.Id, cost.CostSubType, -cost.CurrentValue) is null)
        {
            reply.Result = GuildService.ErrorCode(PacketError.DominionStorageNotEnoughCost);
        }
        else
        {
            await dominions.Guilds.AddCurrencyAsync(target.Id, cost.CostSubType, cost.CurrentValue);

            var storage = await dominions.CurrencyAsync(dominion.Id, cost.CostSubType);
            storage.GivenToGuilds += cost.CurrentValue;

            dominions.History(dominion.Id, guild.Id, HistoryGiveToGuild, history =>
            {
                history.IsStorage = true;
                history.SenderId = member.CharacterId;
                history.SenderName = guild.MasterName;
                history.ReceiverName = target.Name;
                history.CostType = cost.CostSubType;
                history.CostValue = cost.CurrentValue;
            });

            await dominions.Guilds.SaveAsync();
        }

        var remaining = await dominions.CurrencyAsync(req.DominionTid, cost.CostSubType);
        reply.RemainCostInfo = new _cost_info { CostSubType = cost.CostSubType, CurrentValue = remaining.Amount };

        await ctx.SendAsync(PacketType.GameClientDominionStorageCostGiveToGuild, reply);
    }
}
