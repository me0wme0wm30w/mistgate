using Mistgate.Game.Achievements;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_ITEM_COLLECTION_REGISTER {collection_id, collection_slot, resigter_item_uid}
/// -> GAME_CLIENT_ITEM_COLLECTION_REGISTER.
/// A registration that completes the collection counts on the codex play-data counter.
/// </summary>
[Packet(PacketType.ClientGameItemCollectionRegister)]
public sealed class ItemCollectionRegisterHandler(
    ItemCollectionService collections,
    CharacterStatsService stats,
    PlayDataService playData)
    : PacketHandler<CLIENT_GAME_ITEM_COLLECTION_REGISTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_COLLECTION_REGISTER req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        int result = await collections.RegisterAsync(
            characterId,
            req.CollectionId,
            req.CollectionSlot,
            req.ResigterItemUid,
            changes);
        if (result == ItemOpsService.Ok)
        {
            await collections.SaveAsync();
        }

        var (info, complete) = await collections.InfoAsync(characterId, req.CollectionId);
        if (result == ItemOpsService.Ok && complete)
        {
            await playData.RecordAsync(ctx, characterId, PlayDataEvents.CodexCompleted());
        }

        var reply = new GAME_CLIENT_ITEM_COLLECTION_REGISTER
        {
            Result = result,
            CollectionId = req.CollectionId,
            IsComplate = complete,
            CollectionInfo = info,
        };
        reply.UpdateStackItems.AddRange(changes.Stacks);

        await ctx.SendAsync(PacketType.GameClientItemCollectionRegister, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
