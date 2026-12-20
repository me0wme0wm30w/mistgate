using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_WEMIXPAY {ShopGoodsId} -> free order, goods to the cash bag ->
/// GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_WEMIXPAY.
/// </summary>
[Packet(PacketType.ClientGameUiShopBuyCashitemStartWemixpay)]
public sealed class UiShopBuyCashitemStartWemixpayHandler(UiShopService uiShop, CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_WEMIXPAY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_WEMIXPAY req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        if (uiShop.UiGoods(req.ShopGoodsId) is null)
        {
            var refused = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_WEMIXPAY
            {
                Result = (int)PacketError.ShopNotBuyId,
                GameResult = (int)PacketError.ShopNotBuyId,
            };
            await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemStartWemixpay, refused);
            return;
        }

        // Private server: no payment provider. The order is approved immediately and the goods land in the cash bag for
        // free.
        var payId = await cashbag.AddCashbagAsync(characterId, req.ShopGoodsId, 1);

        var reply = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_WEMIXPAY
        {
            Result = 0,
            GameResult = 0,
            PayId = payId.ToString(),
            Token = payId.ToString(),
            WebUrl = "",
            Language = "en",
        };
        await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemStartWemixpay, reply);
        await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, await cashbag.CashbagDataAsync(characterId));
    }
}
