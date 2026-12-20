using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_ITME_COLLECTION_COMPLATE_DATA -> collections whose every material slot
/// (ITEM_COLLECTION.ItemUseIdNN) is registered.
/// </summary>
[Packet(PacketType.ClientGameCharacterItmeCollectionComplateData)]
public sealed class CharacterItmeCollectionComplateDataHandler(GameDbContext db, GameTables data)
    : PacketHandler<CLIENT_GAME_CHARACTER_ITME_COLLECTION_COMPLATE_DATA>
{
    private const int MaterialSlotCount = 12;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_ITME_COLLECTION_COMPLATE_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_ITME_COLLECTION_COMPLATE_DATA { IsEnd = true };

        if (ctx.Session.CharacterId is { } characterId)
        {
            var entries = await db.Set<ItemCollectionEntry>()
                .AsNoTracking()
                .Where(entry => entry.CharacterId == characterId)
                .ToListAsync();

            foreach (var collection in entries.GroupBy(entry => entry.CollectionId))
            {
                if (IsComplete(collection.Key, collection))
                {
                    reply.ComplateCollectionIdList.Add(collection.Key);
                }
            }
        }

        await ctx.SendAsync(PacketType.GameClientCharacterItmeCollectionComplateData, reply);
    }

    private bool IsComplete(int collectionId, IEnumerable<ItemCollectionEntry> entries)
    {
        if (data.Table("ITEM_COLLECTION").Find("CollectionId", collectionId) is not { } definition)
        {
            return false;
        }

        var neededSlots = Enumerable.Range(1, MaterialSlotCount)
            .Count(slot => definition.Int($"ItemUseId{slot:00}") > 0);
        var registeredSlots = entries.Select(entry => entry.Slot).Distinct().Count();

        return neededSlots > 0 && registeredSlots >= neededSlots;
    }
}
