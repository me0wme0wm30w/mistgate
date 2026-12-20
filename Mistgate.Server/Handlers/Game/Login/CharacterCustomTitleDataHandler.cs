using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_CUSTOM_TITLE_DATA: the client has no reply id for this request; the custom title travels in
/// the character info. Make sure the profile row exists so later title edits have a home.
/// </summary>
[Packet(PacketType.ClientGameCharacterCustomTitleData)]
public sealed class CharacterCustomTitleDataHandler(ProfileService profiles)
    : PacketHandler<CLIENT_GAME_CHARACTER_CUSTOM_TITLE_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_CUSTOM_TITLE_DATA req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        await profiles.GetAsync(characterId);
        await profiles.SaveAsync();
    }
}
