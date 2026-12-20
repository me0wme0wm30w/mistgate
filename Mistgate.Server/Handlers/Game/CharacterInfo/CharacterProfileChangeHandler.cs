using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.CharacterInfo;

/// <summary>
/// CLIENT_GAME_CHARACTER_PROFILE_CHANGE -> GAME_CLIENT_CHARACTER_PROFILE_CHANGE: set the profile text (max 100 chars).
/// </summary>
[Packet(PacketType.ClientGameCharacterProfileChange)]
public sealed class CharacterProfileChangeHandler(ProfileService profiles)
    : PacketHandler<CLIENT_GAME_CHARACTER_PROFILE_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_PROFILE_CHANGE req)
    {
        var text = req.Profile ?? "";
        var reply = new GAME_CLIENT_CHARACTER_PROFILE_CHANGE { Profile = text };

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else if (text.Length > ProfileService.MaxProfileLength)
        {
            reply.Result = (uint)PacketError.CommonTooLongString;
        }
        else
        {
            var profile = await profiles.GetAsync(characterId);
            profile.Profile = text;
            await profiles.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientCharacterProfileChange, reply);
    }
}
