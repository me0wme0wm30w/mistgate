using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_LIST (60308) -> WORLD_CLIENT_GUILD_MEMBER_LIST. Members of a guild (0 = mine) with online
/// state.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberList)]
public sealed class GuildMemberListHandler(GuildService guilds, GuildViewService guildViews)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_LIST req)
    {
        var guildId = req.GuildUid != 0
            ? (long)req.GuildUid
            : (await guilds.MineAsync(ctx.Session.CharacterId))?.Guild.Id ?? 0;
        var reply = new WORLD_CLIENT_GUILD_MEMBER_LIST { GuildUid = (ulong)guildId, IsFullMemberList = true };

        if (await guilds.FindAsync(guildId) is null)
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildNotExistGuild);
        }
        else
        {
            var members = await guilds.MembersAsync(guildId);
            var characters = await guilds.CharactersAsync(members.Select(member => member.CharacterId));
            var ordered = members
                .OrderBy(member => member.Grade)
                .ThenBy(member => member.JoinedAt);

            foreach (var member in ordered)
            {
                reply.MemberList.Add(guildViews.MemberInfo(member, characters.GetValueOrDefault(member.CharacterId)));
            }
        }

        await ctx.SendAsync(PacketType.WorldClientGuildMemberList, reply);
    }
}
