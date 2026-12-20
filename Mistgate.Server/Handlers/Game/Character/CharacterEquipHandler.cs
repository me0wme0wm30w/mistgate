using Mistgate.Game.Characters;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Character;

/// <summary>
/// CLIENT_GAME_CHARACTER_EQUIP -> GAME_CLIENT_CHANGE_STAT. GAME_CLIENT_CHARACTER_EQUIP is not sent: the client has no
/// receiver for it (worn items reach the client through the inventory's is_equip flags).
/// </summary>
[Packet(PacketType.ClientGameCharacterEquip)]
public sealed class CharacterEquipHandler(CharacterService characters, CharacterStatsService stats)
    : PacketHandler<_packet_c_characterEquip>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_characterEquip req)
    {
        var character = await Current.LoadAsync(ctx, characters);

        // Stats / combat point, now that the client knows what is worn.
        if (character is not null)
        {
            await stats.PushAsync(ctx, character.Id);
        }
    }
}
