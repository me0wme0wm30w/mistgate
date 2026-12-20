using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Sync;

/// <summary>
/// CLIENT_GAME_ERROR_STATE: the client reports an inconsistent state (diagnostics only). Logged; no reply id.
/// </summary>
[NoServerEffect("Client diagnostics report (e.g. type 5 from the RECONNECT_SYNC check); the client recovers by itself and there is no reply id.")]
[Packet(PacketType.ClientGameErrorState)]
public sealed class ErrorStateHandler : PacketHandler<CLIENT_GAME_ERROR_STATE>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_ERROR_STATE req)
    {
        ctx.Log.LogWarning(
            "client error state {Type} ({P1}, {P2}) from character {Id}",
            req.StateType,
            req.Param01,
            req.Param02,
            ctx.Session.CharacterId);

        return Task.CompletedTask;
    }
}
