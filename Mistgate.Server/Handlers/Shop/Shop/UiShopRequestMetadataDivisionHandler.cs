using Mistgate.Game.Shops;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Shop.Shop;

/// <summary>
/// CLIENT_SHOP_UI_SHOP_REQUEST_METADATA_DIVISION {JsonType} (no dedicated reply) -> answers with the simple goods
/// on/off
/// metadata in chunks.
/// </summary>
[Packet(PacketType.ClientShopUiShopRequestMetadataDivision)]
public sealed class UiShopRequestMetadataDivisionHandler(UiShopService uiShop)
    : PacketHandler<CLIENT_SHOP_UI_SHOP_REQUEST_METADATA_DIVISION>
{
    private const int GoodsPerPacket = 500;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_SHOP_UI_SHOP_REQUEST_METADATA_DIVISION req)
    {
        var goods = uiShop.AllUiGoods;

        // At least one (possibly empty) chunk is always sent so the client sees IsEnd.
        for (var offset = 0; offset < Math.Max(1, goods.Count); offset += GoodsPerPacket)
        {
            var reply = new SHOP_CLIENT_UI_SHOP_RESPONSE_METADATA_SIMPLE
            {
                Version = uiShop.Version,
                StoreType = req.JsonType,
                IsEnd = offset + GoodsPerPacket >= goods.Count,
            };
            reply.ShopGoods.AddRange(goods.Skip(offset).Take(GoodsPerPacket).Select(ToSimpleGoods));

            await ctx.SendAsync(PacketType.ShopClientUiShopResponseMetadataSimple, reply);
        }
    }

    private static UI_SHOP_GOODS_simple ToSimpleGoods(CsvRow row) =>
        new() { Goodsid = (uint)row.Int("GoodsId"), Onofftype = row.Int("OnOffType") };
}
