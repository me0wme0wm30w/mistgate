using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_COST_GIVE_LIMIT_INFO (60590) -> GAME_CLIENT_GUILD_COST_GIVE_LIMIT_INFO. How much of a guild cost
/// can be paid to the selected members: the guild balance split evenly between them.
/// </summary>
[Packet(PacketType.ClientGameGuildCostGiveLimitInfo)]
public sealed class GuildCostGiveLimitInfoHandler(GuildService guilds)
    : PacketHandler<CLIENT_GAME_GUILD_COST_GIVE_LIMIT_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_COST_GIVE_LIMIT_INFO req)
    {
        var reply = new GAME_CLIENT_GUILD_COST_GIVE_LIMIT_INFO { GuildCostType = req.GuildCostType };
        reply.TargetUserUidList.AddRange(req.TargetUserUidList);

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else if (!guilds.Can(member, "Can_Inventory"))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }
        else
        {
            var balance = (await guilds.CurrencyAsync(guild.Id, req.GuildCostType)).Amount;
            var targetCount = Math.Max(1, req.TargetUserUidList.Count);
            reply.LimitCostValue = (int)Math.Min(int.MaxValue, balance / targetCount);

            if (req.TargetUserUidList.Count > 0)
            {
                var firstTarget = await guilds.CharacterAsync((long)req.TargetUserUidList[0]);
                reply.TargetName = firstTarget?.Name ?? "";
            }
        }

        await ctx.SendAsync(PacketType.GameClientGuildCostGiveLimitInfo, reply);
    }
}
