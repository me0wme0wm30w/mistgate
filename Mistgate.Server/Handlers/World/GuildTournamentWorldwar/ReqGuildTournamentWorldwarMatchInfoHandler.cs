using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournamentWorldwar;

/// <summary>
/// World-war (cross-server) variant, same tournament: CLIENT_WORLD_REQ_GUILD_TOURNAMENT_MATCH_INFO ->
/// WORLD_CLIENT_ACK_GUILD_TOURNAMENT_MATCH_INFO: status + bracket (entries in order, rounds won, called games).
/// </summary>
[Packet(PacketType.ClientWorldReqGuildTournamentWorldwarMatchInfo)]
public sealed class ReqGuildTournamentWorldwarMatchInfoHandler(
    GuildTournamentEntryService entries,
    GuildTournamentViewService views) : PacketHandler<CLIENT_WORLD_REQ_GUILD_TOURNAMENT_MATCH_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_GUILD_TOURNAMENT_MATCH_INFO req)
    {
        var reply = new WORLD_CLIENT_ACK_GUILD_TOURNAMENT_MATCH_INFO { GuildTournamentInfo = entries.TournamentInfo() };
        reply.GuildTournamentMatchGuildInfoList.AddRange(await views.MatchInfoAsync());

        await ctx.SendAsync(PacketType.WorldClientAckGuildTournamentWorldwarMatchInfo, reply);
    }
}
