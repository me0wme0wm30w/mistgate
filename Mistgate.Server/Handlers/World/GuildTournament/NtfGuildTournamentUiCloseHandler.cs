using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournament;

/// <summary>
/// CLIENT_WORLD_NTF_GUILD_TOURNAMENT_UI_CLOSE -> no reply. The client closed the tournament UI. This server pushes live
/// tournament updates (status, scores, results) only to the players they concern (battlefield / everyone online for
/// status changes), not per open UI, so there is no subscription to drop; the close is logged.
/// </summary>
[Packet(PacketType.ClientWorldNtfGuildTournamentUiClose)]
public sealed class NtfGuildTournamentUiCloseHandler : PacketHandler<CLIENT_WORLD_NTF_GUILD_TOURNAMENT_UI_CLOSE>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_WORLD_NTF_GUILD_TOURNAMENT_UI_CLOSE req)
    {
        ctx.Log.LogDebug("guild tournament: UI closed by session {Session}", ctx.Session.Id);

        return Task.CompletedTask;
    }
}
