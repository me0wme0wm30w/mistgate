using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_CUSTOMIZE_DATA: appearance already travels in the lobby/appear packets; no reply id exists.
/// </summary>
[Packet(PacketType.ClientGameCharacterCustomizeData)]
public sealed class CharacterCustomizeDataHandler(CharacterService characters)
    : PacketHandler<CLIENT_GAME_CHARACTER_CUSTOMIZE_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_CUSTOMIZE_DATA req)
    {
        // The client has no reply id for this request: validate the session's character, nothing else to send.
        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is null)
        {
            ctx.Log.LogWarning("login data: {Request} for unknown character {Id}", ctx.Request, characterId);
        }
    }
}
