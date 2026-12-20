using Mistgate.Game.Objects;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Object;

/// <summary>
/// CLIENT_GAME_PROUD_ITEM_INFO -> GAME_CLIENT_PROUD_ITEM_INFO: owner, item and despawn time of a showcase.
/// </summary>
[Packet(PacketType.ClientGameProudItemInfo)]
public sealed class ProudItemInfoHandler(ProudItemRegistry showcases) : PacketHandler<CLIENT_GAME_PROUD_ITEM_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PROUD_ITEM_INFO req)
    {
        var reply = new GAME_CLIENT_PROUD_ITEM_INFO { ObjectUid = req.ObjectUid };

        if (showcases.Find((long)req.ObjectUid) is not { } showcase)
        {
            reply.Result = (uint)PacketError.ProudItemWrongObjectUid;
        }
        else
        {
            reply.NickName = showcase.OwnerName;
            reply.InvenItem = showcase.Item;
            reply.DespawnTime = new DateTimeOffset(showcase.DespawnAt, TimeSpan.Zero).ToUnixTimeSeconds();
        }

        await ctx.SendAsync(PacketType.GameClientProudItemInfo, reply);
    }
}
