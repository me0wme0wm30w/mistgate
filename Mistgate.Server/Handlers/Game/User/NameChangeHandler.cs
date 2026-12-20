using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;
using CharacterRecord = Mistgate.Domain.Characters.Character;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>CLIENT_GAME_NAME_CHANGE -> GAME_CLIENT_NAME_CHANGE: rename the character (1..12 chars, unique).</summary>
[Packet(PacketType.ClientGameNameChange)]
public sealed class NameChangeHandler(CharacterService characters, GameDbContext db)
    : PacketHandler<CLIENT_GAME_NAME_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_NAME_CHANGE req)
    {
        var name = (req.NewName ?? "").Trim();
        var character = ctx.Session.CharacterId is { } characterId ? await characters.FindAsync(characterId) : null;

        var result = await ValidateAsync(character, name);

        if (result == 0)
        {
            character!.Name = name;
            await db.SaveChangesAsync();
        }

        var reply = new GAME_CLIENT_NAME_CHANGE { Result = result };
        await ctx.SendAsync(PacketType.GameClientNameChange, reply);
    }

    private async Task<int> ValidateAsync(CharacterRecord? character, string name)
    {
        if (character is null)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        if (name.Length == 0)
        {
            return (int)PacketError.CharacterCustomTitleChangeTooLongString;
        }

        if (name.Length > CharacterService.MaxNameLength)
        {
            return (int)PacketError.CommonTooLongString;
        }

        if (name.Any(letter => char.IsWhiteSpace(letter) || char.IsPunctuation(letter) || char.IsSymbol(letter)))
        {
            return (int)PacketError.CommonCanNotUseSpecialCharacter;
        }

        if (await db.Characters.AnyAsync(other => other.Name == name && other.Id != character.Id))
        {
            return (int)PacketError.LoginExitsNick;
        }

        return 0;
    }
}
