using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>CLIENT_GAME_SHOP_ITEM_DATA {ShopId} -> GAME_CLIENT_SHOP_ITEM_DATA: exchange list from SHOP_ITEM.</summary>
[Packet(PacketType.ClientGameShopItemData)]
public sealed class ShopItemDataHandler(ShopItemExchangeService exchange) : PacketHandler<CLIENT_GAME_SHOP_ITEM_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SHOP_ITEM_DATA req)
    {
        var reply = new GAME_CLIENT_SHOP_ITEM_DATA { ShopId = req.ShopId };
        reply.ShopItemList.AddRange(exchange.ShopItems(req.ShopId));

        await ctx.SendAsync(PacketType.GameClientShopItemData, reply);
    }
}
