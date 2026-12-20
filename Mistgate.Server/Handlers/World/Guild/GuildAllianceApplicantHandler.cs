using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT -> WORLD_CLIENT_GUILD_ALLIANCE_APPLICANT. Ask another guild for an alliance.
/// </summary>
[Packet(PacketType.ClientWorldGuildAllianceApplicant)]
public sealed class GuildAllianceApplicantHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT>
{
    private const int DefaultMaxPendingApplications = 20;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT req)
    {
        var response = new WORLD_CLIENT_GUILD_ALLIANCE_APPLICANT { TargetGuildUid = req.TargetGuildUid };
        response.Result = await Apply(ctx, (long)req.TargetGuildUid);

        await ctx.SendAsync(PacketType.WorldClientGuildAllianceApplicant, response);
    }

    private async Task<int> Apply(PacketContext ctx, long targetId)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(me, "Can_Diplomacy"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        if (targetId == guild.Id || await guilds.FindAsync(targetId) is not { } target)
        {
            return GuildService.ErrorCode(PacketError.GuildNotExistTargetGuild);
        }

        var error = await ValidateRelationAsync(guild, target);
        if (error != PacketError.None)
        {
            return GuildService.ErrorCode(error);
        }

        diplomacy.Add(guild.Id, target.Id, GuildRelationKind.AllianceApplicant);
        await guilds.SaveAsync();

        return 0;
    }

    private async Task<PacketError> ValidateRelationAsync(Domain.Guilds.Guild guild, Domain.Guilds.Guild target)
    {
        if (await diplomacy.IsAlliedAsync(guild.Id, target.Id))
        {
            return PacketError.GuildAllianceAlreadyAlliance;
        }

        if (await diplomacy.FindAsync(guild.Id, target.Id, GuildRelationKind.AllianceApplicant) is not null)
        {
            return PacketError.GuildAllianceAlreadyApplicant;
        }

        if (await diplomacy.FindAsync(target.Id, guild.Id, GuildRelationKind.AllianceApplicant) is not null)
        {
            return PacketError.GuildAllianceAlreadyReceiveApplicant;
        }

        if (await diplomacy.HostilityAsync(guild.Id, target.Id) is not null)
        {
            return PacketError.GuildAllianceTargetHostility;
        }

        if (await diplomacy.CountFromAsync(guild.Id, GuildRelationKind.Alliance) >= guilds.MaxAlliance(guild.Level))
        {
            return PacketError.GuildAllianceCountMax;
        }

        var pendingApplications = await diplomacy.CountFromAsync(guild.Id, GuildRelationKind.AllianceApplicant);
        if (pendingApplications >= guilds.Info("GuildAllianceApplicantCount", DefaultMaxPendingApplications))
        {
            return PacketError.GuildAllianceApplicantCountMax;
        }

        return PacketError.None;
    }
}
