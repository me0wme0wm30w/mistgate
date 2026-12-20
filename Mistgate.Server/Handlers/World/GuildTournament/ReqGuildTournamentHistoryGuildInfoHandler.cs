using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournament;

/// <summary>
/// CLIENT_WORLD_REQ_GUILD_TOURNAMENT_HISTORY_GUILD_INFO -> WORLD_CLIENT_ACK_GUILD_TOURNAMENT_HISTORY_GUILD_INFO: past
/// champions (tournament number + guild).
/// </summary>
[Packet(PacketType.ClientWorldReqGuildTournamentHistoryGuildInfo)]
public sealed class ReqGuildTournamentHistoryGuildInfoHandler(GuildTournamentViewService views)
    : PacketHandler<CLIENT_WORLD_REQ_GUILD_TOURNAMENT_HISTORY_GUILD_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_GUILD_TOURNAMENT_HISTORY_GUILD_INFO req)
    {
        var reply = new WORLD_CLIENT_ACK_GUILD_TOURNAMENT_HISTORY_GUILD_INFO();
        reply.GuildTournamentHistoryGuildInfoList.AddRange(await views.HistoryAsync());

        await ctx.SendAsync(PacketType.WorldClientAckGuildTournamentHistoryGuildInfo, reply);
    }
}
