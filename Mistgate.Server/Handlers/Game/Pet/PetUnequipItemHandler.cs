using Mistgate.Domain.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pet;

/// <summary>CLIENT_GAME_PET_UNEQUIP_ITEM {pet_tid, slot_id, item_uid} -> GAME_CLIENT_PET_UNEQUIP_ITEM.</summary>
[Packet(PacketType.ClientGamePetUnequipItem)]
public sealed class PetUnequipItemHandler(DeckService decks, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_PET_UNEQUIP_ITEM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PET_UNEQUIP_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        int result = await decks.DelAsync(characterId, BindingKind.PetEquip, req.PetTid, req.SlotId, req.ItemUid);

        var reply = new GAME_CLIENT_PET_UNEQUIP_ITEM { Result = result, PetTid = req.PetTid, SlotId = req.SlotId };
        await ctx.SendAsync(PacketType.GameClientPetUnequipItem, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
