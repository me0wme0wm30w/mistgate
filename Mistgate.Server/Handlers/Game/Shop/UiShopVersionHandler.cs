using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_UI_SHOP_VERSION {CurrentVersion} -> SHOP_CLIENT_UI_SHOP_VERSION: shop data version = table revision.
/// </summary>
[Packet(PacketType.ClientGameUiShopVersion)]
public sealed class UiShopVersionHandler(UiShopService uiShop) : PacketHandler<CLIENT_GAME_UI_SHOP_VERSION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UI_SHOP_VERSION req)
    {
        var reply = new SHOP_CLIENT_UI_SHOP_VERSION
        {
            TapVersion = uiShop.Version,
            GoodsVersion = uiShop.Version,
            ItemPackageVersion = uiShop.Version,
        };

        await ctx.SendAsync(PacketType.ShopClientUiShopVersion, reply);
    }
}
