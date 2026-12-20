using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_HYDRA {ShopGoodsId} -> free order, goods to the cash bag ->
/// GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_HYDRA.
/// </summary>
[Packet(PacketType.ClientGameUiShopBuyCashitemStartHydra)]
public sealed class UiShopBuyCashitemStartHydraHandler(UiShopService uiShop, CashbagService cashbag)
    : PacketHandler<CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_HYDRA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_BUY_CASHITEM_START_HYDRA req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        if (uiShop.UiGoods(req.ShopGoodsId) is null)
        {
            var refused = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_HYDRA
            {
                Result = (int)PacketError.ShopNotBuyId,
                GameResult = (int)PacketError.ShopNotBuyId,
            };
            await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemStartHydra, refused);
            return;
        }

        // Private server: no payment provider. The order is approved immediately and the goods land in the cash bag for
        // free.
        var payId = await cashbag.AddCashbagAsync(characterId, req.ShopGoodsId, 1);

        var reply = new GAME_CLIENT_UI_SHOP_BUY_CASHITEM_START_HYDRA
        {
            Result = 0,
            GameResult = 0,
            PayId = payId.ToString(),
            SignId = payId,
            SignAmount = 0,
        };
        await ctx.SendAsync(PacketType.GameClientUiShopBuyCashitemStartHydra, reply);
        await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, await cashbag.CashbagDataAsync(characterId));
    }
}
