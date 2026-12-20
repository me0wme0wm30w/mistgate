using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ZoneEvent;

/// <summary>
/// CLIENT_GAME_ZONE_EVENT_NOTIFY {NotifyType} (no reply): client-side zone event acknowledgement; logged.
/// </summary>
[NoServerEffect("Acknowledges a step of a server-run zone event; no zone events are run here and there is no reply id.")]
[Packet(PacketType.ClientGameZoneEventNotify)]
public sealed class ZoneEventNotifyHandler : PacketHandler<CLIENT_GAME_ZONE_EVENT_NOTIFY>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_ZONE_EVENT_NOTIFY req)
    {
        ctx.Log.LogDebug("zone event notify {Type} from {Character}", req.NotifyType, ctx.Session.CharacterId);

        return Task.CompletedTask;
    }
}
