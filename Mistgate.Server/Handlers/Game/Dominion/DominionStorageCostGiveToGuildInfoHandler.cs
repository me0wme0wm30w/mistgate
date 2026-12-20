using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Dominion;

/// <summary>
/// CLIENT_GAME_DOMINION_STORAGE_COST_GIVE_TO_GUILD_INFO (60630) -> GAME_CLIENT_DOMINION_STORAGE_COST_GIVE_TO_GUILD_INFO.
/// Storage balance and target guild summary.
/// </summary>
[Packet(PacketType.ClientGameDominionStorageCostGiveToGuildInfo)]
public sealed class DominionStorageCostGiveToGuildInfoHandler(DominionService dominions)
    : PacketHandler<CLIENT_GAME_DOMINION_STORAGE_COST_GIVE_TO_GUILD_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DOMINION_STORAGE_COST_GIVE_TO_GUILD_INFO req)
    {
        var reply = new GAME_CLIENT_DOMINION_STORAGE_COST_GIVE_TO_GUILD_INFO
        {
            DominionTid = req.DominionTid,
            StorageCostInfoMax = DominionService.StorageMax,
        };

        var balance = await dominions.CurrencyAsync(req.DominionTid, req.CostType);
        reply.StorageCostInfo = new _cost_info { CostSubType = req.CostType, CurrentValue = balance.Amount };

        if (await dominions.Guilds.FindAsync((long)req.TargetGuildUid) is { } guild)
        {
            var combatPoint = await dominions.Guilds.TotalCombatPointAsync(guild.Id);
            var guildFunds = await dominions.Guilds.CurrencyAsync(guild.Id, req.CostType);

            reply.TargetGuildInfo = new _dominion_storage_give_guild_info
            {
                GuildUid = (ulong)guild.Id,
                GuildName = guild.Name,
                GuildMasterName = guild.MasterName,
                TotalCombatPoint = combatPoint,
                RemainStorageCostValue = guildFunds.Amount,
            };
        }
        else
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotExistTargetGuild);
        }

        await dominions.Guilds.SaveAsync();

        await ctx.SendAsync(PacketType.GameClientDominionStorageCostGiveToGuildInfo, reply);
    }
}
