using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_GET_CASHBAG_ITEM {PayId} -> deliver one pending cash-bag entry -> GAME_CLIENT_GET_CASHBAG_ITEM.
/// </summary>
[Packet(PacketType.ClientGameGetCashbagItem)]
public sealed class GetCashbagItemHandler(CashbagService cashbag) : PacketHandler<CLIENT_GAME_GET_CASHBAG_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GET_CASHBAG_ITEM req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var (result, bag) = await cashbag.TakeCashbagAsync(characterId, req.PayId);

        var reply = new GAME_CLIENT_GET_CASHBAG_ITEM
        {
            Result = (uint)result,
            PayId = req.PayId,
            PaySecondId = req.PaySecondId,
        };
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.UpdateItems.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientGetCashbagItem, reply);
    }
}
