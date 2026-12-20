using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_TREASURE_DATA: treasure state (GrowthKind.Treasure) is sent by the treasure handlers; no reply
/// id exists.
/// </summary>
[Packet(PacketType.ClientGameCharacterTreasureData)]
public sealed class CharacterTreasureDataHandler(CharacterService characters)
    : PacketHandler<CLIENT_GAME_CHARACTER_TREASURE_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_TREASURE_DATA req)
    {
        // The client has no reply id for this request: validate the session's character, nothing else to send.
        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is null)
        {
            ctx.Log.LogWarning("login data: {Request} for unknown character {Id}", ctx.Request, characterId);
        }
    }
}
