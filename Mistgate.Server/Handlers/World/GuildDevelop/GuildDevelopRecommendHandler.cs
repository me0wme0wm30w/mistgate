using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildDevelop;

/// <summary>
/// CLIENT_WORLD_GUILD_DEVELOP_RECOMMEND (60364) -> WORLD_CLIENT_GUILD_DEVELOP_RECOMMEND. Mark a node as recommended;
/// members are notified.
/// </summary>
[Packet(PacketType.ClientWorldGuildDevelopRecommend)]
public sealed class GuildDevelopRecommendHandler(GuildService guilds, GuildDevelopService develop)
    : PacketHandler<CLIENT_WORLD_GUILD_DEVELOP_RECOMMEND>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_DEVELOP_RECOMMEND req)
    {
        var reply = new WORLD_CLIENT_GUILD_DEVELOP_RECOMMEND { Index = req.Index, IsRecommend = req.IsRecommend };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else if (member.Grade > GuildService.GradeVice)
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }
        else if (!develop.Exists(req.Index))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildWrongData);
        }
        else
        {
            if (req.IsRecommend)
            {
                guild.RecommendDevelopIndex = req.Index;
            }
            else if (guild.RecommendDevelopIndex == req.Index)
            {
                guild.RecommendDevelopIndex = 0;
            }

            await guilds.SaveAsync();

            var notify = new GAME_CLIENT_GUILD_DEVELOP_RECOMMEND_NOTIFY
            {
                RecommendId = req.Index,
                IsRecommend = req.IsRecommend,
            };
            await guilds.BroadcastAsync(guild.Id, PacketType.GameClientGuildDevelopRecommendNotify, notify);
        }

        await ctx.SendAsync(PacketType.WorldClientGuildDevelopRecommend, reply);
    }
}
