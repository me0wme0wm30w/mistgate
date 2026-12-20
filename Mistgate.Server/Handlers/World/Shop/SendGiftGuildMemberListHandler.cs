using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Shop;

/// <summary>
/// CLIENT_WORLD_SEND_GIFT_GUILD_MEMBER_LIST {GuildUid} -> WORLD_CLIENT_SEND_GIFT_GUILD_MEMBER_LIST: the members of the
/// caller's guild a shop gift can be sent to (everyone but the caller). GUILD_NOT_MEMBER when the caller has no guild.
/// </summary>
[Packet(PacketType.ClientWorldSendGiftGuildMemberList)]
public sealed class SendGiftGuildMemberListHandler(GuildService guilds, GuildViewService guildViews)
    : PacketHandler<CLIENT_WORLD_SEND_GIFT_GUILD_MEMBER_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_SEND_GIFT_GUILD_MEMBER_LIST req)
    {
        var reply = new WORLD_CLIENT_SEND_GIFT_GUILD_MEMBER_LIST { GuildUid = req.GuildUid, IsFullMemberList = true };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not { } mine)
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
            await ctx.SendAsync(PacketType.WorldClientSendGiftGuildMemberList, reply);

            return;
        }

        var (guild, me) = mine;
        reply.GuildUid = (ulong)guild.Id;

        var members = (await guilds.MembersAsync(guild.Id))
            .Where(member => member.CharacterId != me.CharacterId)
            .ToList();
        var characters = await guilds.CharactersAsync(members.Select(member => member.CharacterId));

        reply.MemberList.AddRange(
            members.Select(member => guildViews.MemberInfo(member, characters.GetValueOrDefault(member.CharacterId))));

        await ctx.SendAsync(PacketType.WorldClientSendGiftGuildMemberList, reply);
    }
}
