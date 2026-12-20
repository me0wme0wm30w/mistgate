using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_MAGIC_STONE_DECK_SET {deck_index, equip_slot, equip_item_uid} -> GAME_CLIENT_MAGIC_STONE_DECK_SET.
/// </summary>
[Packet(PacketType.ClientGameMagicStoneDeckSet)]
public sealed class MagicStoneDeckSetHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_MAGIC_STONE_DECK_SET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAGIC_STONE_DECK_SET req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var (result, previous) = await decks.SetAsync(
            characterId,
            BindingKind.MagicStoneDeck,
            req.DeckIndex,
            req.EquipSlot,
            req.EquipItemUid);

        await ctx.SendAsync(PacketType.GameClientMagicStoneDeckSet, new GAME_CLIENT_MAGIC_STONE_DECK_SET
        {
            Result = result,
            DeckIndex = req.DeckIndex,
            EquipSlot = req.EquipSlot,
            EquipItemUid = req.EquipItemUid,
            UnequipItemUid = (ulong)previous,
        });

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
