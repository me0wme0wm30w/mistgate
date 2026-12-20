using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR_MULTI {ProductInfoList} -> free orders, goods to the cash bag ->
/// GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR_MULTI.
/// </summary>
[Packet(PacketType.ClientGameUiShopBuyCashitemStartWemixDollarMulti)]
public sealed class UiShopBuyCashitemStartWemixDollarMultiHandler(UiShopService uiShop, CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR_MULTI>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR_MULTI req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var products = req.ProductInfoList;
        if (products.Count == 0 || products.Any(product => uiShop.UiGoods(product.ShopGoodsId) is null))
        {
            var refused = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR_MULTI
            {
                Result = (int)PacketError.ShopNotBuyId,
                GameResult = (int)PacketError.ShopNotBuyId,
            };
            await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemStartWemixDollarMulti, refused);
            return;
        }

        // Private server: no payment provider. The order is approved immediately and the goods land in the cash bag for
        // free.
        foreach (var product in products)
        {
            await cashbag.AddCashbagAsync(characterId, product.ShopGoodsId, product.Count);
        }

        var cashbagEntries = await cashbag.CashbagAsync(characterId);
        var payId = cashbagEntries.Max(entry => entry.Key);

        var reply = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_WEMIX_DOLLAR_MULTI
        {
            Result = 0,
            GameResult = 0,
            PayId = payId.ToString(),
            TxHash = payId.ToString("x"),
            TotalPrice = "0",
        };
        await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemStartWemixDollarMulti, reply);
        await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, await cashbag.CashbagDataAsync(characterId));
    }
}
