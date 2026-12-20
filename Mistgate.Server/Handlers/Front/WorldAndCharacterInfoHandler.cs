using Microsoft.EntityFrameworkCore;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front;

/// <summary>CLIENT_FRONT_WORLD_AND_CHARACTER_INFO -> every world + the account's characters on all of them.</summary>
[Packet(PacketType.ClientFrontWorldAndCharacterInfo)]
public sealed class WorldAndCharacterInfoHandler(GameDbContext db, WorldRegistry worlds, WorldService world)
    : PacketHandler<CLIENT_FRONT_WORLD_AND_CHARACTER_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_FRONT_WORLD_AND_CHARACTER_INFO req)
    {
        var reply = new FRONT_CLIENT_WORLD_AND_CHARACTER_INFO { AccountUid = (ulong)(ctx.Session.AccountId ?? 0) };
        reply.WorldList.AddRange(FrontViews.Worlds(worlds, world));

        if (ctx.Session.AccountId is { } accountId)
        {
            var characters = await db.Characters.AsNoTracking()
                .Where(character => character.AccountId == accountId && character.DeletedAt == null)
                .OrderBy(character => character.WorldId)
                .ThenBy(character => character.Slot)
                .ToListAsync();

            reply.CharacterList.AddRange(characters.Select(FrontViews.WorldCharacter));
        }

        await ctx.SendAsync(reply);
    }
}
