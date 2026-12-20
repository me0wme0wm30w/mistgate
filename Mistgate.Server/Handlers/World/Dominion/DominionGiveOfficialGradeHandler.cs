using Mistgate.Domain.Characters;
using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_GIVE_OFFICIAL_GRADE -> WORLD_CLIENT_DOMINION_GIVE_OFFICIAL_GRADE. The owner master appoints a
/// guild member to an official post (one holder per post); the member and the guild are notified.
/// </summary>
[Packet(PacketType.ClientWorldDominionGiveOfficialGrade)]
public sealed class DominionGiveOfficialGradeHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_GIVE_OFFICIAL_GRADE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_GIVE_OFFICIAL_GRADE req)
    {
        var response = new WORLD_CLIENT_DOMINION_GIVE_OFFICIAL_GRADE
        {
            DominionTid = req.DominionTid,
            OfficialTid = req.OfficialTid,
            TargetUserUid = req.TargetUserUid,
        };

        var (dominion, guild, me, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            req.DominionTid,
            PacketError.DominionOfficialGradeChagneFailNotMatchGuild,
            PacketError.DominionOfficialGradeChagneFailNotAuthority);
        var target = await dominions.CharacterAsync((long)req.TargetUserUid, req.TargetUserName);

        if (error == PacketError.None)
        {
            error = await ValidateTargetAsync(target, guild, me);
        }

        if (error == PacketError.None)
        {
            error = await AppointAsync(req, dominion, guild, target!, response);
        }

        if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
        }

        await ctx.SendAsync(PacketType.WorldClientDominionGiveOfficialGrade, response);
    }

    private async Task<PacketError> ValidateTargetAsync(
        Character? target,
        Domain.Guilds.Guild guild,
        Domain.Guilds.GuildMember me)
    {
        if (target is null)
        {
            return PacketError.DominionOfficialGradeChagneFailNotGuildMember;
        }

        var targetMember = await dominions.Guilds.MemberAsync(target.Id);
        if (targetMember is null || targetMember.GuildId != guild.Id)
        {
            return PacketError.DominionOfficialGradeChagneFailNotGuildMember;
        }

        if (target.Id == me.CharacterId)
        {
            return PacketError.DominionOfficialGradeChagneFailMaster;
        }

        return PacketError.None;
    }

    private async Task<PacketError> AppointAsync(
        CLIENT_WORLD_DOMINION_GIVE_OFFICIAL_GRADE req,
        Domain.Dominions.Dominion dominion,
        Domain.Guilds.Guild guild,
        Character target,
        WORLD_CLIENT_DOMINION_GIVE_OFFICIAL_GRADE response)
    {
        var guilds = dominions.Guilds;
        var posts = await dominions.AppointmentsAsync(dominion.Id, DominionAppointmentKind.OfficialGrade);

        if (posts.Any(post => post.Tid == req.OfficialTid && post.TargetId == target.Id))
        {
            return PacketError.DominionOfficialGradeChagneFailSameGrade;
        }

        // One holder per post and one post per member: clear both before appointing.
        var replaced = posts.Where(post => post.Tid == req.OfficialTid || post.TargetId == target.Id);
        foreach (var post in replaced)
        {
            dominions.Remove(post);
        }

        dominions.Appoint(dominion.Id, DominionAppointmentKind.OfficialGrade, req.OfficialTid, target.Id, target.Name);
        await guilds.SaveAsync();

        response.TargetUserUid = (ulong)target.Id;

        var targetNotify = new WORLD_CLIENT_DOMINION_GIVE_OFFICIAL_GRADE_TARGET_NOTIFY
        {
            DominionTid = dominion.Id,
            TargetUserUid = (ulong)target.Id,
            OfficialTid = req.OfficialTid,
            IsGive = true,
        };
        await guilds.SendAsync(target.Id, PacketType.WorldClientDominionGiveOfficialGradeTargetNotify, targetNotify);

        var guildNotify = new WORLD_CLIENT_DOMINION_CHANGE_OFFICIAL_GRADE_NOTIFY
        {
            DominionTid = dominion.Id,
            CharacterUid = (ulong)target.Id,
            CharacterName = target.Name,
            OfficialTid = req.OfficialTid,
            IsNew = true,
            GuildUid = (ulong)guild.Id,
            GuildName = guild.Name,
        };
        await guilds.BroadcastAsync(guild.Id, PacketType.WorldClientDominionChangeOfficialGradeNotify, guildNotify);

        return PacketError.None;
    }
}
