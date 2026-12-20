using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front;

/// <summary>CLIENT_FRONT_SERVER_INFO -> FRONT_CLIENT_SERVER_INFO_V3 (world list: every configured world).</summary>
[Packet(PacketType.ClientFrontServerInfo)]
public sealed class ServerInfoHandler(WorldRegistry worlds, WorldService world)
    : PacketHandler<CLIENT_FRONT_SERVER_INFO>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_FRONT_SERVER_INFO req)
    {
        var reply = new FRONT_CLIENT_SERVER_INFO_V3 { Result = 0 };
        reply.WorldList.AddRange(FrontViews.Worlds(worlds, world));

        return ctx.SendAsync(reply);
    }
}
