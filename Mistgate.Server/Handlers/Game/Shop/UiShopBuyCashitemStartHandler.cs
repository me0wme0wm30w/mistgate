using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START {ShopGoodsId} -> free order, goods to the cash bag ->
/// GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START (+ cash bag push).
/// </summary>
[Packet(PacketType.ClientGameUiShopBuyCashitemStart)]
public sealed class UiShopBuyCashitemStartHandler(UiShopService uiShop, CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        if (uiShop.UiGoods(req.ShopGoodsId) is null)
        {
            var refused = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START
            {
                Result = (int)PacketError.ShopNotBuyId,
                GameResult = (int)PacketError.ShopNotBuyId,
            };
            await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemStart, refused);
            return;
        }

        // Private server: no payment provider. The order is approved immediately and the goods land in the cash bag for
        // free.
        var payId = await cashbag.AddCashbagAsync(characterId, req.ShopGoodsId, 1);

        var reply = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START
        {
            Result = 0,
            GameResult = 0,
            PayId = payId.ToString(),
            PaymentUrl = "",
            Token = payId.ToString(),
        };
        await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemStart, reply);
        await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, await cashbag.CashbagDataAsync(characterId));
    }
}
