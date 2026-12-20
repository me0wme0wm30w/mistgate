using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front.Auth;

/// <summary>
/// CLIENT_FRONT_CANCEL_WAITING_INFO: leave the login queue. There is no login queue on this server; logged
/// (no reply id).
/// </summary>
[NoServerEffect("Leaves the login queue; this server admits logins immediately (no queue), so there is nothing to leave and the protocol has no reply id.")]
[Packet(PacketType.ClientFrontCancelWaitingInfo)]
public sealed class CancelWaitingInfoHandler : PacketHandler<CLIENT_FRONT_CANCEL_WAITING_INFO>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_FRONT_CANCEL_WAITING_INFO req)
    {
        ctx.Log.LogDebug("front: waiting cancel from session {Session}", ctx.Session.Id);

        return Task.CompletedTask;
    }
}
