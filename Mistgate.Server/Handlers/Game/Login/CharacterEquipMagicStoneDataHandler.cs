using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_EQUIP_MAGIC_STONE_DATA: magic stone decks are answered by GAME_CLIENT_MAGIC_STONE_DECK_LIST;
/// no reply id exists.
/// </summary>
[Packet(PacketType.ClientGameCharacterEquipMagicStoneData)]
public sealed class CharacterEquipMagicStoneDataHandler(CharacterService characters)
    : PacketHandler<CLIENT_GAME_CHARACTER_EQUIP_MAGIC_STONE_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_EQUIP_MAGIC_STONE_DATA req)
    {
        // The client has no reply id for this request: validate the session's character, nothing else to send.
        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is null)
        {
            ctx.Log.LogWarning("login data: {Request} for unknown character {Id}", ctx.Request, characterId);
        }
    }
}
