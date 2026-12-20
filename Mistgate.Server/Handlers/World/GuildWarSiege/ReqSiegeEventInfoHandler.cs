using Mistgate.Game;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarSiege;

/// <summary>
/// CLIENT_WORLD_REQ_SIEGE_EVENT_INFO (60606) -> WORLD_CLIENT_ACK_SIEGE_EVENT_INFO. The siege eve events of every castle's
/// current siege cycle with their start and end times (<see cref="SiegeEveRegistry"/>).
/// </summary>
[Packet(PacketType.ClientWorldReqSiegeEventInfo)]
public sealed class ReqSiegeEventInfoHandler(SiegeEveRegistry siegeEve) : PacketHandler<CLIENT_WORLD_REQ_SIEGE_EVENT_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_SIEGE_EVENT_INFO req)
    {
        var reply = new WORLD_CLIENT_ACK_SIEGE_EVENT_INFO();
        reply.SiegeEventInfoList.AddRange(siegeEve.Events(UnixTime.Now));

        await ctx.SendAsync(PacketType.WorldClientAckSiegeEventInfo, reply);
    }
}
