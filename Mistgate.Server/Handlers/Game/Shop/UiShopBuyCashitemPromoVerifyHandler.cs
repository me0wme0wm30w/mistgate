using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUY_CASHITEM_PROMO_VERIFY {ShopGoodsId} -> promo goods go to the cash bag for free ->
/// GAME_CLIENT_UI_SHOP_BUY_CASHITEM_PROMO_VERIFY.
/// </summary>
[Packet(PacketType.ClientGameUiShopBuyCashitemPromoVerify)]
public sealed class UiShopBuyCashitemPromoVerifyHandler(UiShopService uiShop, CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_UI_SHOP_BUY_CASHITEM_PROMO_VERIFY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUY_CASHITEM_PROMO_VERIFY req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        if (uiShop.UiGoods(req.ShopGoodsId) is null)
        {
            var refused = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_PROMO_VERIFY { Result = (int)PacketError.ShopNotBuyId };
            await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemPromoVerify, refused);
            return;
        }

        var payId = await cashbag.AddCashbagAsync(characterId, req.ShopGoodsId, 1);

        var reply = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_PROMO_VERIFY
        {
            Result = 0,
            PurchaseToken = req.PurchaseToken,
            OrderId = payId.ToString(),
        };
        await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemPromoVerify, reply);
        await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, await cashbag.CashbagDataAsync(characterId));
    }
}
