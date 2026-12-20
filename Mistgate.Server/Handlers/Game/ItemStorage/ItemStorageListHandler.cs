using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ItemStorage;

/// <summary>
/// CLIENT_GAME_ITEM_STORAGE_LIST -> GAME_CLIENT_ITEM_STORAGE_LIST_START + _LIST (50 items per packet) + _END.
/// </summary>
[Packet(PacketType.ClientGameItemStorageList)]
public sealed class ItemStorageListHandler(StorageService storage)
    : PacketHandler<CLIENT_GAME_ITEM_STORAGE_LIST>
{
    private const int ItemsPerPacket = 50;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_STORAGE_LIST req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        uint size = (uint)await storage.SizeAsync(characterId, StorageKind.Warehouse);
        var items = await storage.ListAsync(characterId, StorageKind.Warehouse);

        await ctx.SendAsync(
            PacketType.GameClientItemStorageListStart,
            new GAME_CLIENT_ITEM_STORAGE_LIST_START { StorageSize = size });

        foreach (var chunk in items.Chunk(ItemsPerPacket))
        {
            var page = new GAME_CLIENT_ITEM_STORAGE_LIST { StorageSize = size };
            page.StorageItems.AddRange(chunk.Select(StorageService.View));
            await ctx.SendAsync(PacketType.GameClientItemStorageList, page);
        }

        await ctx.SendAsync(
            PacketType.GameClientItemStorageListEnd,
            new GAME_CLIENT_ITEM_STORAGE_LIST_END { StorageSize = size });
    }
}
