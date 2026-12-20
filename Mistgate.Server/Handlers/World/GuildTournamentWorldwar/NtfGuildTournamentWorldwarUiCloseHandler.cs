using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournamentWorldwar;

/// <summary>
/// CLIENT_WORLD_NTF_GUILD_TOURNAMENT_WORLDWAR_UI_CLOSE (62016): the client closed the world-war UI. Officially it ends
/// the world server's push of world-war status (WORLD_CLIENT_NTF_GUILD_TOURNAMENT_WORLDWAR_INFO) to that session; this
/// server pushes none, so there is nothing to stop. The world war (cross-server guild tournament) exists in the
/// protocol only as packet ids: no messages of its own, the client neither sends nor handles them and no table defines
/// it. The request carries its guild-tournament twin's message (CLIENT_WORLD_NTF_GUILD_TOURNAMENT_UI_CLOSE) and the
/// reply goes out on the world-war ack id with the twin's reply message. No world war is scheduled (Game.GuildWars has
/// no world-war kind), so it answers as a world war that is not running.
/// </summary>
[NoServerEffect("UI-close notice; the world-war status push it would stop is never started (no world war runs).")]
[Packet(PacketType.ClientWorldNtfGuildTournamentWorldwarUiClose)]
public sealed class NtfGuildTournamentWorldwarUiCloseHandler : PacketHandler<CLIENT_WORLD_NTF_GUILD_TOURNAMENT_UI_CLOSE>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_WORLD_NTF_GUILD_TOURNAMENT_UI_CLOSE req)
    {
        return Task.CompletedTask;
    }
}
