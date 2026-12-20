using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_COST_GIVE_TO_OTHER_GUILD (60636) -> GAME_CLIENT_GUILD_COST_GIVE_TO_OTHER_GUILD. Transfer guild
/// funds to other guilds.
/// </summary>
[Packet(PacketType.ClientGameGuildCostGiveToOtherGuild)]
public sealed class GuildCostGiveToOtherGuildHandler(GuildService guilds)
    : PacketHandler<CLIENT_GAME_GUILD_COST_GIVE_TO_OTHER_GUILD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_COST_GIVE_TO_OTHER_GUILD req)
    {
        var reply = new GAME_CLIENT_GUILD_COST_GIVE_TO_OTHER_GUILD();
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else if (!guilds.Can(member, "Can_Inventory"))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }
        else if (req.CostValue <= 0)
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildWrongData);
        }
        else
        {
            foreach (var targetUid in req.TargetGuildUidList.Distinct())
            {
                await GiveAsync(guild.Id, targetUid, req, reply);
            }

            if (reply.TargetGuildList.Count == 0)
            {
                reply.Result = GuildService.ErrorCode(PacketError.GuildNotEnoughCost);
            }

            await guilds.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientGuildCostGiveToOtherGuild, reply);
    }

    private async Task GiveAsync(
        long guildId,
        ulong targetUid,
        CLIENT_GAME_GUILD_COST_GIVE_TO_OTHER_GUILD req,
        GAME_CLIENT_GUILD_COST_GIVE_TO_OTHER_GUILD reply)
    {
        var target = (long)targetUid == guildId ? null : await guilds.FindAsync((long)targetUid);
        if (target is null)
        {
            reply.TargetGuildFailList.Add(new _guild_name_ui_info { GuildUid = targetUid });
            return;
        }

        if (await guilds.AddCurrencyAsync(guildId, req.CostType, -req.CostValue) is null)
        {
            reply.TargetGuildFailList.Add(GuildService.NameUi(target));
            return;
        }

        await guilds.AddCurrencyAsync(target.Id, req.CostType, req.CostValue);
        guilds.History(
            guildId,
            GuildService.HistoryCostGive,
            0,
            target.Name,
            req.CostValue,
            req.CostType,
            req.CostValue);
        reply.TargetGuildList.Add(GuildService.NameUi(target));
    }
}
