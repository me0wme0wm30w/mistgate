using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildTournamentWorldwar;

/// <summary>
/// World-war (cross-server) variant, same tournament: CLIENT_GAME_REQ_GUILD_TOURNAMENT_SKILL_SUMMON_JOIN ->
/// GAME_CLIENT_ACK_GUILD_TOURNAMENT_SKILL_SUMMON_JOIN: join the guild's open summon (tournament skill type 3,
/// Warp_LimitTime s) = warp next to the summoner within Skill_WarpRadius.
/// </summary>
[Packet(PacketType.ClientGameReqGuildTournamentWorldwarSkillSummonJoin)]
public sealed class ReqGuildTournamentWorldwarSkillSummonJoinHandler(GuildTournamentSkillService skills)
    : PacketHandler<CLIENT_GAME_REQ_GUILD_TOURNAMENT_SKILL_SUMMON_JOIN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_GUILD_TOURNAMENT_SKILL_SUMMON_JOIN req)
    {
        var error = await skills.SummonJoinAsync(ctx);

        await ctx.SendAsync(
            PacketType.GameClientAckGuildTournamentWorldwarSkillSummonJoin,
            new GAME_CLIENT_ACK_GUILD_TOURNAMENT_SKILL_SUMMON_JOIN { Result = (uint)error });
    }
}
