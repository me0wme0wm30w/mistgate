using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_CUSTOM_TITLE_SET (60551) -> WORLD_CLIENT_GUILD_MEMBER_CUSTOM_TITLE_SET. Set a member's
/// custom guild title.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberCustomTitleSet)]
public sealed class GuildMemberCustomTitleSetHandler(GuildService guilds)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_CUSTOM_TITLE_SET>
{
    private const int MaxTitleLength = 12;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_CUSTOM_TITLE_SET req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_CUSTOM_TITLE_SET
        {
            TargetUid = req.TargetUid,
            CustomTitle = req.CustomTitle,
        };

        reply.Result = await SetTitle(ctx, req, reply);

        await ctx.SendAsync(PacketType.WorldClientGuildMemberCustomTitleSet, reply);
    }

    private async Task<int> SetTitle(
        PacketContext ctx,
        CLIENT_WORLD_GUILD_MEMBER_CUSTOM_TITLE_SET req,
        WORLD_CLIENT_GUILD_MEMBER_CUSTOM_TITLE_SET reply)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        var target = await guilds.MemberAsync((long)req.TargetUid);
        if (target is null || target.GuildId != guild.Id)
        {
            return GuildService.ErrorCode(PacketError.GuildNotExistMember);
        }

        var isSelf = target.CharacterId == member.CharacterId;
        var canManage = guilds.Can(member, "Can_Member") && member.Grade < target.Grade;
        if (!isSelf && !canManage)
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        if (req.CustomTitle.Length > MaxTitleLength)
        {
            return GuildService.ErrorCode(PacketError.GuildWrongString);
        }

        target.CustomTitle = req.CustomTitle;
        await guilds.SaveAsync();

        if (!isSelf)
        {
            await guilds.SendAsync(target.CharacterId, PacketType.WorldClientGuildMemberCustomTitleSet, reply);
        }

        return 0;
    }
}
