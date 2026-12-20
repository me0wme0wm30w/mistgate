using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.CharacterInfo;

/// <summary>
/// CLIENT_GAME_CHARACTER_CUSTOM_TITLE_SHOW: toggle custom title display (only with a title set); players who see the
/// character from then on get the title in its appear. The client takes no reply.
/// </summary>
[Packet(PacketType.ClientGameCharacterCustomTitleShow)]
public sealed class CharacterCustomTitleShowHandler(ProfileService profiles, FieldIdentityService fieldIdentity)
    : PacketHandler<CLIENT_GAME_CHARACTER_CUSTOM_TITLE_SHOW>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_CUSTOM_TITLE_SHOW req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var profile = await profiles.GetAsync(characterId);
        profile.CustomTitleShow = req.IsCustomTitleShow && profile.CustomTitle.Length > 0;

        await profiles.SaveAsync();
        fieldIdentity.CustomTitleChanged(profile);
    }
}
