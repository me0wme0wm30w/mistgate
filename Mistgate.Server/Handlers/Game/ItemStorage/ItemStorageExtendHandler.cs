using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ItemStorage;

/// <summary>
/// CLIENT_GAME_ITEM_STORAGE_EXTEND {extend_count, use_item_uid, use_item_count}: buy warehouse slots ->
/// GAME_CLIENT_ITEM_STORAGE_EXTEND.
/// </summary>
[Packet(PacketType.ClientGameItemStorageExtend)]
public sealed class ItemStorageExtendHandler(StorageService storage)
    : PacketHandler<CLIENT_GAME_ITEM_STORAGE_EXTEND>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_STORAGE_EXTEND req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var (result, added) = await storage.ExtendAsync(
            characterId,
            StorageKind.Warehouse,
            (int)Math.Min(req.ExtendCount, int.MaxValue),
            req.UseItemUid,
            req.UseItemCount,
            changes);
        if (result == ItemOpsService.Ok)
        {
            await storage.SaveChangesAsync();
        }

        var storageSize = await storage.SizeAsync(characterId, StorageKind.Warehouse);
        var reply = new GAME_CLIENT_ITEM_STORAGE_EXTEND
        {
            Result = (uint)result,
            ExtendCount = (uint)added,
            StorageCount = (uint)storageSize,
        };
        if (result == ItemOpsService.Ok)
        {
            reply.CostInfos.AddRange(changes.Costs);
            reply.DelItems.AddRange(changes.Stacks);
        }

        await ctx.SendAsync(PacketType.GameClientItemStorageExtend, reply);
    }
}
