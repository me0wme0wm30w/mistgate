using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_CUSTOMIZE_CHANGE -> GAME_CLIENT_CUSTOMIZE_CHANGE: replace the character's face/body customization.
/// </summary>
[Packet(PacketType.ClientGameCustomizeChange)]
public sealed class CustomizeChangeHandler(CharacterService characters, GameDbContext db)
    : PacketHandler<CLIENT_GAME_CUSTOMIZE_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CUSTOMIZE_CHANGE req)
    {
        var reply = new GAME_CLIENT_CUSTOMIZE_CHANGE { CharacterUid = req.CharacterUid };
        var character = ctx.Session.CharacterId is { } characterId ? await characters.FindAsync(characterId) : null;

        // A zero CharacterUid means "the selected character".
        var isOtherCharacter = req.CharacterUid != 0 && (long)req.CharacterUid != character?.Id;

        if (character is null || isOtherCharacter)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else if (req.CustomizeList.Count == 0)
        {
            reply.Result = (int)PacketError.UserCustomizeElementVlaue;
        }
        else
        {
            character.Customization = req.CustomizeList
                .Select(entry => new CustomizeEntry { Type = entry.Type, Value = entry.Value })
                .ToList();
            await db.SaveChangesAsync();
        }

        await ctx.SendAsync(PacketType.GameClientCustomizeChange, reply);
    }
}
