using Microsoft.EntityFrameworkCore;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front;

/// <summary>
/// CLIENT_FRONT_CHARACTER_INFO -> FRONT_CLIENT_CHARACTER_INFO: the account's characters on every world (with their
/// world id).
/// </summary>
[Packet(PacketType.ClientFrontCharacterInfo)]
public sealed class CharacterInfoHandler(GameDbContext db) : PacketHandler<CLIENT_FRONT_CHARACTER_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_FRONT_CHARACTER_INFO req)
    {
        var reply = new FRONT_CLIENT_CHARACTER_INFO();

        if (ctx.Session.AccountId is { } accountId)
        {
            var characters = await db.Characters.AsNoTracking()
                .Where(character => character.AccountId == accountId && character.DeletedAt == null)
                .OrderBy(character => character.WorldId)
                .ThenBy(character => character.Slot)
                .ToListAsync();

            reply.InfoList.AddRange(characters.Select(character => new _front_character_info
            {
                WorldId = character.WorldId,
                ClassId = character.ClassId,
                Name = character.Name,
                Level = character.Level,
            }));
        }

        await ctx.SendAsync(reply);
    }
}
