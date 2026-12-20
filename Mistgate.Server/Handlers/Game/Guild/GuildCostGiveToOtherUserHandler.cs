using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_COST_GIVE_TO_OTHER_USER (60637) -> GAME_CLIENT_GUILD_COST_GIVE_TO_OTHER_USER. Pay guild funds to
/// several players.
/// </summary>
[Packet(PacketType.ClientGameGuildCostGiveToOtherUser)]
public sealed class GuildCostGiveToOtherUserHandler(GuildService guilds, InventoryService inventory)
    : PacketHandler<CLIENT_GAME_GUILD_COST_GIVE_TO_OTHER_USER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_COST_GIVE_TO_OTHER_USER req)
    {
        var reply = new GAME_CLIENT_GUILD_COST_GIVE_TO_OTHER_USER { IsMyGuildMember = req.IsMyGuildMember };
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
            foreach (var targetUid in req.TargetUserUidList.Distinct())
            {
                await GiveAsync(guild.Id, targetUid, req, reply);
            }

            if (reply.TargetUserList.Count == 0)
            {
                reply.Result = GuildService.ErrorCode(PacketError.GuildNotEnoughCost);
            }

            await guilds.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientGuildCostGiveToOtherUser, reply);
    }

    private async Task GiveAsync(
        long guildId,
        ulong targetUid,
        CLIENT_GAME_GUILD_COST_GIVE_TO_OTHER_USER req,
        GAME_CLIENT_GUILD_COST_GIVE_TO_OTHER_USER reply)
    {
        var character = await guilds.CharacterAsync((long)targetUid);
        var entry = new _guild_cost_give_target_user_name
        {
            UserUid = targetUid,
            CharacterName = character?.Name ?? "",
        };
        var targetMember = character is null ? null : await guilds.MemberAsync(character.Id);

        var rejected = character is null
            || (req.IsMyGuildMember && targetMember?.GuildId != guildId)
            || await guilds.AddCurrencyAsync(guildId, req.CostType, -req.CostValue) is null;
        if (rejected)
        {
            reply.TargetUserFailList.Add(entry);
            return;
        }

        entry.CanRecvLimit = await inventory.AddCurrencyAsync(character!.Id, req.CostType, req.CostValue);
        if (targetMember?.GuildId == guildId)
        {
            targetMember.CostGiveCount++;
        }

        guilds.History(
            guildId,
            GuildService.HistoryCostGive,
            character.Id,
            character.Name,
            req.CostValue,
            req.CostType,
            req.CostValue);
        reply.TargetUserList.Add(entry);
    }
}
