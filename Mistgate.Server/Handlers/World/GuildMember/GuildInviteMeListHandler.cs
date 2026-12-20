using Mistgate.Domain.Guilds;
using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_INVITE_ME_LIST (60322) -> WORLD_CLIENT_GUILD_INVITE_ME_LIST. Guilds that invited the caller.
/// </summary>
[Packet(PacketType.ClientWorldGuildInviteMeList)]
public sealed class GuildInviteMeListHandler(
    GuildService guilds,
    GuildViewService guildViews,
    GuildMemberService members) : PacketHandler<CLIENT_WORLD_GUILD_INVITE_ME_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_INVITE_ME_LIST req)
    {
        var reply = new WORLD_CLIENT_GUILD_INVITE_ME_LIST();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var invites = await members.MyRequestsAsync(characterId, GuildJoinRequestKind.Invite);
            foreach (var invite in invites)
            {
                // An invite from a guild that no longer exists is dropped.
                if (await guilds.FindAsync(invite.GuildId) is not { } guild)
                {
                    members.RemoveRequest(invite);
                    continue;
                }

                reply.GuildList.Add(await guildViews.InfoAsync(guild));
                reply.ReqTime.Add(UnixTime.Seconds(invite.CreatedAt));
            }

            await guilds.SaveAsync();
        }

        await ctx.SendAsync(PacketType.WorldClientGuildInviteMeList, reply);
    }
}
