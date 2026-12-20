using Mistgate.Game.Shops;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Shop.Shop;

/// <summary>
/// CLIENT_SHOP_UI_SHOP_REQUEST_METADATA_SIMPLE {StoreType} -> SHOP_CLIENT_UI_SHOP_RESPONSE_METADATA_SIMPLE: on/off
/// state of
/// every UI_SHOP_GOODS row, in chunks.
/// </summary>
[Packet(PacketType.ClientShopUiShopRequestMetadataSimple)]
public sealed class UiShopRequestMetadataSimpleHandler(UiShopService uiShop)
    : PacketHandler<CLIENT_SHOP_UI_SHOP_REQUEST_METADATA_SIMPLE>
{
    private const int GoodsPerPacket = 500;

    /// <summary>Store type 0 asks for every store; WorldType 0 goods are sold in every store.</summary>
    private const int AnyStore = 0;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_SHOP_UI_SHOP_REQUEST_METADATA_SIMPLE req)
    {
        var goods = uiShop.AllUiGoods
            .Where(row => req.StoreType == AnyStore
                          || row.Int("WorldType") == AnyStore
                          || row.Int("WorldType") == req.StoreType)
            .ToList();

        // At least one (possibly empty) chunk is always sent so the client sees IsEnd.
        for (var offset = 0; offset < Math.Max(1, goods.Count); offset += GoodsPerPacket)
        {
            var reply = new SHOP_CLIENT_UI_SHOP_RESPONSE_METADATA_SIMPLE
            {
                Version = uiShop.Version,
                StoreType = req.StoreType,
                IsEnd = offset + GoodsPerPacket >= goods.Count,
            };
            reply.ShopGoods.AddRange(goods.Skip(offset).Take(GoodsPerPacket).Select(ToSimpleGoods));

            await ctx.SendAsync(PacketType.ShopClientUiShopResponseMetadataSimple, reply);
        }
    }

    private static UI_SHOP_GOODS_simple ToSimpleGoods(CsvRow row) =>
        new()
        {
            Goodsid = (uint)row.Int("GoodsId"),
            Onofftype = row.Int("OnOffType"),
            Onofftimestart = ShopService.ParseTime(row["OnOfTimeStart"]),
            Onofftimeend = ShopService.ParseTime(row["OnOfTimeEnd"]),
        };
}
