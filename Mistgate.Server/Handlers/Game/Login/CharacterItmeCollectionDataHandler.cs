using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_ITME_COLLECTION_DATA -> registered item collection slots (ItemCollectionEntry).
/// </summary>
[Packet(PacketType.ClientGameCharacterItmeCollectionData)]
public sealed class CharacterItmeCollectionDataHandler(GameDbContext db, GameTables data)
    : PacketHandler<CLIENT_GAME_CHARACTER_ITME_COLLECTION_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_ITME_COLLECTION_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_ITME_COLLECTION_DATA { IsEnd = true };

        if (ctx.Session.CharacterId is { } characterId)
        {
            var entries = await db.Set<ItemCollectionEntry>()
                .AsNoTracking()
                .Where(entry => entry.CharacterId == characterId)
                .ToListAsync();

            foreach (var collection in entries.GroupBy(entry => entry.CollectionId))
            {
                var definition = data.Table("ITEM_COLLECTION").Find("CollectionId", collection.Key);
                var info = new _item_collection_info
                {
                    CollectionId = collection.Key,
                    PhaseGroupId = definition?.Int("PhaseGroupId") ?? 0,
                };
                info.CollectSlotList.AddRange(collection.Select(entry => entry.Slot).Distinct().OrderBy(slot => slot));

                reply.CollectionInfoList.Add(info);
            }
        }

        await ctx.SendAsync(PacketType.GameClientCharacterItmeCollectionData, reply);
    }
}
