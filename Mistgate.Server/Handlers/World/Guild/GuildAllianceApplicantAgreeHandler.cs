using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT_AGREE -> WORLD_CLIENT_GUILD_ALLIANCE_APPLICANT_AGREE. Accept / refuse a
/// received alliance request. Accepting is refused while either guild is hostile to the other or either one has its
/// alliances full.
/// </summary>
[Packet(PacketType.ClientWorldGuildAllianceApplicantAgree)]
public sealed class GuildAllianceApplicantAgreeHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT_AGREE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT_AGREE req)
    {
        var response = new WORLD_CLIENT_GUILD_ALLIANCE_APPLICANT_AGREE
        {
            TargetGuildUid = req.TargetGuildUid,
            IsAgree = req.IsAgree,
        };
        response.Result = await Agree(ctx, (long)req.TargetGuildUid, req.IsAgree);

        await ctx.SendAsync(PacketType.WorldClientGuildAllianceApplicantAgree, response);
    }

    private async Task<int> Agree(PacketContext ctx, long targetId, bool agree)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(me, "Can_Diplomacy"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        var application = await diplomacy.FindAsync(targetId, guild.Id, GuildRelationKind.AllianceApplicant);
        if (application is null)
        {
            return GuildService.ErrorCode(PacketError.GuildAllianceNotReceiveApplicant);
        }

        var target = await guilds.FindAsync(targetId);
        diplomacy.Remove(application);

        if (target is null)
        {
            await guilds.SaveAsync();
            return GuildService.ErrorCode(PacketError.GuildNotExistTargetGuild);
        }

        if (agree)
        {
            var error = await AllianceErrorAsync(guild, target);
            if (error != PacketError.None)
            {
                return GuildService.ErrorCode(error);
            }

            diplomacy.Add(guild.Id, target.Id, GuildRelationKind.Alliance);
            diplomacy.Add(target.Id, guild.Id, GuildRelationKind.Alliance);
        }

        await guilds.SaveAsync();

        await NotifyAsync(guild, target, agree);

        return 0;
    }

    /// <summary>Why the two guilds may not ally now: hostility either way, or either one's alliance count is full.</summary>
    private async Task<PacketError> AllianceErrorAsync(Domain.Guilds.Guild guild, Domain.Guilds.Guild target)
    {
        if (await diplomacy.HostilityAsync(guild.Id, target.Id) is not null)
        {
            return PacketError.GuildAllianceTargetHostility;
        }

        if (await diplomacy.CountFromAsync(guild.Id, GuildRelationKind.Alliance) >= guilds.MaxAlliance(guild.Level))
        {
            return PacketError.GuildAllianceCountMax;
        }

        var targetAlliances = await diplomacy.CountFromAsync(target.Id, GuildRelationKind.Alliance);
        if (targetAlliances >= guilds.MaxAlliance(target.Level))
        {
            return PacketError.GuildAllianceTargetAllianceCountMax;
        }

        return PacketError.None;
    }

    private async Task NotifyAsync(Domain.Guilds.Guild guild, Domain.Guilds.Guild target, bool agree)
    {
        var applicationRemoved = new GAME_CLIENT_GUILD_ALLIANCE_APPLICANT_DEL_NOTI
        {
            ApplicantGuildUid = (ulong)target.Id,
        };
        await guilds.BroadcastToManagersAsync(
            target.Id,
            "Can_Diplomacy",
            PacketType.GameClientGuildAllianceApplicantDelNoti,
            applicationRemoved);

        if (!agree) return;

        var allianceForUs = new GAME_CLIENT_GUILD_ALLIANCE_ADD_BROADCAST
        {
            TargetGuildUid = (ulong)target.Id,
            AllianceGuildName = target.Name,
            WorldId = (uint)target.WorldId,
        };
        await guilds.BroadcastAsync(guild.Id, PacketType.GameClientGuildAllianceAddBroadcast, allianceForUs);

        var allianceForTarget = new GAME_CLIENT_GUILD_ALLIANCE_ADD_BROADCAST
        {
            TargetGuildUid = (ulong)guild.Id,
            AllianceGuildName = guild.Name,
            WorldId = (uint)guild.WorldId,
        };
        await guilds.BroadcastAsync(target.Id, PacketType.GameClientGuildAllianceAddBroadcast, allianceForTarget);
    }
}
