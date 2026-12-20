using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using GuildMemberRecord = Mistgate.Domain.Guilds.GuildMember;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_PARTNER_MEMBET_SET (60552) -> WORLD_CLIENT_GUILD_PARTNER_MEMBET_SET. The master / vice master
/// picks a partner member (0 clears it); the new and old partner receive GAME_CLIENT_GUILD_PARTNER_MEMBET_INFO.
/// </summary>
[Packet(PacketType.ClientWorldGuildPartnerMembetSet)]
public sealed class GuildPartnerMembetSetHandler(GuildService guilds)
    : PacketHandler<CLIENT_WORLD_GUILD_PARTNER_MEMBET_SET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_PARTNER_MEMBET_SET req)
    {
        var reply = new WORLD_CLIENT_GUILD_PARTNER_MEMBET_SET { TargetPartnerMemberUid = req.TargetPartnerMemberUid };
        var targetId = (long)req.TargetPartnerMemberUid;

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            await Fail(ctx, reply, PacketError.GuildNotMember);
            return;
        }

        if (member.Grade > GuildService.GradeVice)
        {
            await Fail(ctx, reply, PacketError.GuildNotAuthority);
            return;
        }

        var guildMembers = await guilds.MembersAsync(guild.Id);
        var target = guildMembers.FirstOrDefault(other => other.CharacterId == targetId);

        if (targetId != 0 && CheckPartner(guildMembers, member, target, targetId) is { } error)
        {
            await Fail(ctx, reply, error);
            return;
        }

        var oldPartnerId = member.PartnerMemberId;
        member.PartnerMemberId = targetId;
        await guilds.SaveAsync();
        await Send(ctx, reply);

        await NotifyPartnersAsync(member, target, oldPartnerId, targetId);
    }

    private static PacketError? CheckPartner(
        List<GuildMemberRecord> guildMembers,
        GuildMemberRecord member,
        GuildMemberRecord? target,
        long targetId)
    {
        if (target is null || targetId == member.CharacterId) return PacketError.GuildCannotPartnerToTarget;

        var takenByOther = guildMembers.Any(
            other => other.PartnerMemberId == targetId && other.CharacterId != member.CharacterId);
        if (takenByOther) return PacketError.GuildTargetAlreadyExistPartnerMember;

        return null;
    }

    private async Task NotifyPartnersAsync(
        GuildMemberRecord member,
        GuildMemberRecord? target,
        long oldPartnerId,
        long targetId)
    {
        var partnerChanged = oldPartnerId != targetId;
        var info = new GAME_CLIENT_GUILD_PARTNER_MEMBET_INFO
        {
            DeletePartnerMemberUid = (ulong)(partnerChanged ? oldPartnerId : 0),
        };

        if (target is not null)
        {
            info.PartnerMemberInfo = new _guild_member_partner_info { MemberUid = (ulong)target.CharacterId };
            info.PartnerMemberInfo.AuthList.AddRange(guilds.Authorities(member));
            await guilds.SendAsync(target.CharacterId, PacketType.GameClientGuildPartnerMembetInfo, info);
        }

        if (oldPartnerId != 0 && partnerChanged)
        {
            await guilds.SendAsync(oldPartnerId, PacketType.GameClientGuildPartnerMembetInfo, info);
        }
    }

    private static Task Fail(PacketContext ctx, WORLD_CLIENT_GUILD_PARTNER_MEMBET_SET reply, PacketError error)
    {
        reply.Result = GuildService.ErrorCode(error);

        return Send(ctx, reply);
    }

    private static Task Send(PacketContext ctx, WORLD_CLIENT_GUILD_PARTNER_MEMBET_SET reply)
    {
        return ctx.SendAsync(PacketType.WorldClientGuildPartnerMembetSet, reply);
    }
}
