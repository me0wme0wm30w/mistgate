using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_EQUIP_MAGIC_STONE {equip_slot, equip_item_uid}: put a magic stone into the active magic stone deck (no
/// reply in this client build).
/// </summary>
[Packet(PacketType.ClientGameEquipMagicStone)]
public sealed class EquipMagicStoneHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_EQUIP_MAGIC_STONE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EQUIP_MAGIC_STONE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int deck = await decks.ActiveAsync(characterId, BindingKind.MagicStoneDeck);

        var (result, _) = await decks.SetAsync(
            characterId,
            BindingKind.MagicStoneDeck,
            deck,
            req.EquipSlot,
            req.EquipItemUid);
        if (result != ItemOpsService.Ok)
        {
            ctx.Log.LogDebug("equip magic stone failed: {Result}", result);
        }
        else
        {
            await stats.PushAsync(ctx, characterId);
        }
    }
}
