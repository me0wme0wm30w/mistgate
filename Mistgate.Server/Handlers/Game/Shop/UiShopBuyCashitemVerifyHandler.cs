using Mistgate.Game;
using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUY_CASHITEM_VERIFY {PayId} -> always approved ->
/// GAME_CLIENT_UI_SHOP_BUY_CASHITEM_VERIFY (+ cash bag push).
/// </summary>
[Packet(PacketType.ClientGameUiShopBuyCashitemVerify)]
public sealed class UiShopBuyCashitemVerifyHandler(CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_UI_SHOP_BUY_CASHITEM_VERIFY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUY_CASHITEM_VERIFY req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        // Payment is always approved (free). The order id echoes the pay id from START; the goods are already in the
        // cash bag.
        var orderId = string.IsNullOrEmpty(req.PayId) ? UnixTime.Now.ToString() : req.PayId;

        var reply = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_VERIFY
        {
            Result = 0,
            OrderId = orderId,
        };
        await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemVerify, reply);
        await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, await cashbag.CashbagDataAsync(characterId));
    }
}
