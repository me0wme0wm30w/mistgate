using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournament;

/// <summary>
/// CLIENT_WORLD_REQ_GUILD_TOURNAMENT_GUILD_SCORE_INFO -> WORLD_CLIENT_ACK_GUILD_TOURNAMENT_GUILD_SCORE_INFO: every
/// running match of my world with both scores.
/// </summary>
[Packet(PacketType.ClientWorldReqGuildTournamentGuildScoreInfo)]
public sealed class ReqGuildTournamentGuildScoreInfoHandler(WorldRegistry worlds, GuildTournamentViewService views)
    : PacketHandler<CLIENT_WORLD_REQ_GUILD_TOURNAMENT_GUILD_SCORE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_GUILD_TOURNAMENT_GUILD_SCORE_INFO req)
    {
        var reply = new WORLD_CLIENT_ACK_GUILD_TOURNAMENT_GUILD_SCORE_INFO();
        reply.GuildTournamentZoneScoreInfoList.AddRange(await views.ScoreInfoAsync(worlds.WorldOf(ctx.Session)));

        await ctx.SendAsync(PacketType.WorldClientAckGuildTournamentGuildScoreInfo, reply);
    }
}
