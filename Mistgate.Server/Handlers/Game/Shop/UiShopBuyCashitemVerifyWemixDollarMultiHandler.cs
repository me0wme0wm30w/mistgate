using Mistgate.Game;
using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUY_CASHITEM_VERIFY_WEMIX_DOLLAR_MULTI {PayId} -> always approved ->
/// GAME_CLIENT_UI_SHOP_BUY_CASHITEM_VERIFY_WEMIX_DOLLAR_MULTI.
/// </summary>
[Packet(PacketType.ClientGameUiShopBuyCashitemVerifyWemixDollarMulti)]
public sealed class UiShopBuyCashitemVerifyWemixDollarMultiHandler(CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_UI_SHOP_BUY_CASHITEM_VERIFY_WEMIX_DOLLAR_MULTI>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUY_CASHITEM_VERIFY_WEMIX_DOLLAR_MULTI req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        // Payment is always approved (free). The order id echoes the pay id from START; the goods are already in the
        // cash bag.
        var orderId = string.IsNullOrEmpty(req.PayId) ? UnixTime.Now.ToString() : req.PayId;

        var reply = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_VERIFY_WEMIX_DOLLAR_MULTI
        {
            Result = 0,
            OrderId = orderId,
            WemixDollarAmount = 0,
        };
        await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemVerifyWemixDollarMulti, reply);
        await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, await cashbag.CashbagDataAsync(characterId));
    }
}
