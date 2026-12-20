using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.CharacterInfo;

/// <summary>
/// CLIENT_GAME_CHARACTER_CUSTOM_TITLE_CHANGE: set the custom title (max 16 chars). The client takes no reply; the
/// title shows in character info and, while shown, in the appear other players receive.
/// </summary>
[Packet(PacketType.ClientGameCharacterCustomTitleChange)]
public sealed class CharacterCustomTitleChangeHandler(ProfileService profiles, FieldIdentityService fieldIdentity)
    : PacketHandler<CLIENT_GAME_CHARACTER_CUSTOM_TITLE_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_CUSTOM_TITLE_CHANGE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var title = (req.CustomTitle ?? "").Trim();
        if (title.Length > ProfileService.MaxCustomTitleLength)
        {
            ctx.Log.LogWarning("custom title too long ({Len}) from {Id}", title.Length, characterId);
            return;
        }

        var profile = await profiles.GetAsync(characterId);
        profile.CustomTitle = title;
        if (title.Length == 0)
        {
            profile.CustomTitleShow = false;
        }

        await profiles.SaveAsync();
        fieldIdentity.CustomTitleChanged(profile);
    }
}
