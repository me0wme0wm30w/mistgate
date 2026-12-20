using Mistgate.Game.Objects;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Object;

/// <summary>
/// CLIENT_GAME_PROUD_ITEM_WONDER -> GAME_CLIENT_PROUD_ITEM_WONDER: "wonder" (like) a showcase once per viewer.
/// </summary>
[Packet(PacketType.ClientGameProudItemWonder)]
public sealed class ProudItemWonderHandler(ProudItemRegistry showcases) : PacketHandler<CLIENT_GAME_PROUD_ITEM_WONDER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PROUD_ITEM_WONDER req)
    {
        var reply = new GAME_CLIENT_PROUD_ITEM_WONDER();

        var showcase = showcases.Find((long)req.ObjectUid);
        if (showcase is null || ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (uint)PacketError.ProudItemWrongObjectUid;
        }
        else if (characterId == showcase.OwnerId || !showcase.Wonders.TryAdd(characterId, true))
        {
            reply.Result = (uint)PacketError.ProudItemWonderDelayTime;
        }
        else
        {
            reply.NickName = showcase.OwnerName;
            reply.ItemId = showcase.Item.ItemIndex;
        }

        await ctx.SendAsync(PacketType.GameClientProudItemWonder, reply);
    }
}
