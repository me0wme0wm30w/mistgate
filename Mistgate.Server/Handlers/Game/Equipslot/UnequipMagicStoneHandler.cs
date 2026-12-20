using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Equipslot;

/// <summary>
/// CLIENT_GAME_UNEQUIP_MAGIC_STONE {equip_slot}: empty a slot of the active magic stone deck (no reply in this client
/// build).
/// </summary>
[Packet(PacketType.ClientGameUnequipMagicStone)]
public sealed class UnequipMagicStoneHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_UNEQUIP_MAGIC_STONE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UNEQUIP_MAGIC_STONE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int deck = await decks.ActiveAsync(characterId, BindingKind.MagicStoneDeck);
        await decks.DelAsync(characterId, BindingKind.MagicStoneDeck, deck, req.EquipSlot, 0);
        await stats.PushAsync(ctx, characterId);
    }
}
