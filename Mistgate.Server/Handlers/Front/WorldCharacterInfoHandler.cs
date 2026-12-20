using Microsoft.EntityFrameworkCore;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front;

/// <summary>
/// CLIENT_FRONT_WORLD_CHARACTER_INFO (server select screen) -> the account's characters on every world (the list shows
/// them per world).
/// </summary>
[Packet(PacketType.ClientFrontWorldCharacterInfo)]
public sealed class WorldCharacterInfoHandler(GameDbContext db) : PacketHandler<CLIENT_FRONT_WORLD_CHARACTER_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_FRONT_WORLD_CHARACTER_INFO req)
    {
        var reply = new FRONT_CLIENT_WORLD_CHARACTER_INFO();

        if (ctx.Session.AccountId is { } accountId)
        {
            var characters = await db.Characters.AsNoTracking()
                .Where(character => character.AccountId == accountId && character.DeletedAt == null)
                .OrderBy(character => character.WorldId)
                .ThenBy(character => character.Slot)
                .ToListAsync();

            reply.CharacterInfo.AddRange(characters.Select(FrontViews.WorldCharacter));
        }

        await ctx.SendAsync(reply);
    }
}
