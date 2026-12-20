using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Shop.ItemStorage;

/// <summary>
/// CLIENT_SHOP_XDRACO_STORAGE_LIST -> SHOP_CLIENT_XDRACO_STORAGE_LIST_START + _LIST (50 per packet) + _END.
/// </summary>
[Packet(PacketType.ClientShopXdracoStorageList)]
public sealed class XdracoStorageListHandler(StorageService storage) : PacketHandler<CLIENT_SHOP_XDRACO_STORAGE_LIST>
{
    private const int ItemsPerPacket = 50;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_SHOP_XDRACO_STORAGE_LIST req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var size = (uint)await storage.SizeAsync(characterId, StorageKind.Xdraco);
        var items = await storage.ListAsync(characterId, StorageKind.Xdraco);

        var start = new SHOP_CLIENT_XDRACO_STORAGE_LIST_START { StorageSize = size };
        await ctx.SendAsync(PacketType.ShopClientXdracoStorageListStart, start);

        foreach (var chunk in items.Chunk(ItemsPerPacket))
        {
            var page = new SHOP_CLIENT_XDRACO_STORAGE_LIST { StorageSize = size };
            page.StorageItems.AddRange(chunk.Select(StorageService.View));
            await ctx.SendAsync(PacketType.ShopClientXdracoStorageList, page);
        }

        var end = new SHOP_CLIENT_XDRACO_STORAGE_LIST_END { StorageSize = size };
        await ctx.SendAsync(PacketType.ShopClientXdracoStorageListEnd, end);
    }
}
