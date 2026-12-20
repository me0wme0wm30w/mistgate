using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_JOIN_TYPE -> WORLD_CLIENT_GUILD_JOIN_TYPE. Switch between free join and approval.
/// </summary>
[Packet(PacketType.ClientWorldGuildJoinType)]
public sealed class GuildJoinTypeHandler(GuildService guilds) : PacketHandler<CLIENT_WORLD_GUILD_JOIN_TYPE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_JOIN_TYPE req)
    {
        var response = new WORLD_CLIENT_GUILD_JOIN_TYPE { JoinType = req.JoinType };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else if (!guilds.Can(me, "Can_Member"))
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotAuthority);
        }
        else
        {
            guild.JoinType = (int)req.JoinType;
            await guilds.SaveAsync();
        }

        await ctx.SendAsync(PacketType.WorldClientGuildJoinType, response);
    }
}
