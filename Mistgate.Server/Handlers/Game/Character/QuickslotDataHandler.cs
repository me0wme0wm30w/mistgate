using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Character;

/// <summary>CLIENT_GAME_CHARACTER_QUICKSLOT_DATA -> GAME_CLIENT_CHARACTER_QUICKSLOT_DATA.</summary>
[Packet(PacketType.ClientGameCharacterQuickslotData)]
public sealed class QuickslotDataHandler(CharacterService characters)
    : PacketHandler<CLIENT_GAME_CHARACTER_QUICKSLOT_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_QUICKSLOT_DATA req)
    {
        var character = await Current.LoadAsync(ctx, characters);

        var reply = new GAME_CLIENT_CHARACTER_QUICKSLOT_DATA();
        if (character is not null)
        {
            reply.SlotInfos.AddRange(character.QuickSlots.Select(slot => new _quickslot_info
            {
                SlotIndex = slot.SlotIndex,
                ItemIndex = slot.ItemIndex,
            }));
        }

        await ctx.SendAsync(reply);
    }
}
