using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT_CANCEL -> WORLD_CLIENT_GUILD_ALLIANCE_APPLICANT_CANCEL. Withdraw an alliance
/// request.
/// </summary>
[Packet(PacketType.ClientWorldGuildAllianceApplicantCancel)]
public sealed class GuildAllianceApplicantCancelHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT_CANCEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT_CANCEL req)
    {
        var response = new WORLD_CLIENT_GUILD_ALLIANCE_APPLICANT_CANCEL { TargetGuildUid = req.TargetGuildUid };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else if (!guilds.Can(me, "Can_Diplomacy"))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }
        else if (await diplomacy.FindAsync(guild.Id, (long)req.TargetGuildUid, GuildRelationKind.AllianceApplicant)
                 is not { } application)
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildAllianceNotApplicant);
        }
        else
        {
            diplomacy.Remove(application);
            await guilds.SaveAsync();

            var applicationRemoved = new GAME_CLIENT_GUILD_ALLIANCE_APPLICANT_DEL_NOTI
            {
                ApplicantGuildUid = (ulong)guild.Id,
            };
            await guilds.BroadcastToManagersAsync(
                application.TargetGuildId,
                "Can_Diplomacy",
                PacketType.GameClientGuildAllianceApplicantDelNoti,
                applicationRemoved);
        }

        await ctx.SendAsync(PacketType.WorldClientGuildAllianceApplicantCancel, response);
    }
}
