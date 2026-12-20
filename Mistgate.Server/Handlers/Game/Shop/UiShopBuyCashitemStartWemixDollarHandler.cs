using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR {ShopGoodsId} -> free order, goods to the cash bag ->
/// GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR.
/// </summary>
[Packet(PacketType.ClientGameUiShopBuyCashitemStartWemixDollar)]
public sealed class UiShopBuyCashitemStartWemixDollarHandler(UiShopService uiShop, CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        if (uiShop.UiGoods(req.ShopGoodsId) is null)
        {
            var refused = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR
            {
                Result = (int)PacketError.ShopNotBuyId,
                GameResult = (int)PacketError.ShopNotBuyId,
            };
            await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemStartWemixDollar, refused);
            return;
        }

        // Private server: no payment provider. The order is approved immediately and the goods land in the cash bag for
        // free.
        var payId = await cashbag.AddCashbagAsync(characterId, req.ShopGoodsId, 1);

        var reply = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR
        {
            Result = 0,
            GameResult = 0,
            PayId = payId.ToString(),
            TxHash = payId.ToString("x"),
            TotalPrice = "0",
        };
        await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemStartWemixDollar, reply);
        await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, await cashbag.CashbagDataAsync(characterId));
    }
}
