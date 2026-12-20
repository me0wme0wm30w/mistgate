using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildDevelop;

/// <summary>
/// CLIENT_WORLD_GUILD_DEVELOP_LIST (60359) -> WORLD_CLIENT_GUILD_DEVELOP_LIST. Nodes of one development tab
/// (GUILD_DEV_UI.ListId).
/// </summary>
[Packet(PacketType.ClientWorldGuildDevelopList)]
public sealed class GuildDevelopListHandler(GuildService guilds, GuildDevelopService develop)
    : PacketHandler<CLIENT_WORLD_GUILD_DEVELOP_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_DEVELOP_LIST req)
    {
        var reply = new WORLD_CLIENT_GUILD_DEVELOP_LIST { ListId = req.ListId };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            var developments = await develop.AllAsync(guild.Id);
            if (develop.Settle(developments).Count > 0)
            {
                await guilds.SaveAsync();
            }

            var nodes = develop.ListDevIds(req.ListId).Select(devId => develop.Simple(guild, devId, developments));
            reply.DevelopList.AddRange(nodes);
            reply.RecommendIndex = guild.RecommendDevelopIndex;
        }

        await ctx.SendAsync(PacketType.WorldClientGuildDevelopList, reply);
    }
}
