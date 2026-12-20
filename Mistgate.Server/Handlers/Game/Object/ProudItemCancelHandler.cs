using Mistgate.Game.Objects;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Object;

/// <summary>CLIENT_GAME_PROUD_ITEM_CANCEL -> GAME_CLIENT_PROUD_ITEM_CANCEL: remove one's own showcase.</summary>
[Packet(PacketType.ClientGameProudItemCancel)]
public sealed class ProudItemCancelHandler(ProudItemRegistry showcases) : PacketHandler<CLIENT_GAME_PROUD_ITEM_CANCEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PROUD_ITEM_CANCEL req)
    {
        var reply = new GAME_CLIENT_PROUD_ITEM_CANCEL();

        var showcase = showcases.Find((long)req.ObjectUid);
        if (showcase is null || showcase.OwnerId != ctx.Session.CharacterId)
        {
            reply.Result = (uint)PacketError.ProudItemWrongObjectUid;
        }
        else
        {
            showcases.Remove(showcase.Uid);
        }

        await ctx.SendAsync(PacketType.GameClientProudItemCancel, reply);
    }
}
