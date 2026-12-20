using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Domain.Characters;
using Mistgate.Game.Cluster;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Characters;

/// <summary>
/// Who is online / who is who: character lookup by id or name and delivery to online players. <see cref="Online"/> is this node's
/// world; in a cluster, <see cref="LocateAsync"/> / <see cref="LocateManyAsync"/> also see the players of the other nodes and the
/// character sends reach them through the cluster bus (Game.Cluster.ClusterDeliveryRegistry).
/// </summary>
public sealed class PresenceService(
    GameDbContext db, WorldService world, PresenceDirectoryRegistry directory, ILogger<PresenceService> log)
{
    /// <summary>Search fetches this many times the wanted count before ranking, so exact and prefix matches are not cut off.</summary>
    private const int SearchOverfetch = 2;

    private const int ExactMatch = 0;
    private const int PrefixMatch = 1;
    private const int ContainsMatch = 2;

    /// <summary>The character's player entity when it plays on this node.</summary>
    public PlayerEntity? Online(long characterId) => world.Find(characterId);

    /// <summary>Where a character plays, on this node or another one of the cluster (null = offline).</summary>
    public Task<PresenceEntry?> LocateAsync(long characterId) => directory.LocateAsync(characterId);

    /// <summary>The online ones among <paramref name="characterIds"/> (any node), by character id.</summary>
    public Task<Dictionary<long, PresenceEntry>> LocateManyAsync(IEnumerable<long> characterIds) =>
        directory.LocateManyAsync(characterIds);

    /// <summary>The presence entry of a character playing on this node (null = not here).</summary>
    public PresenceEntry? Here(long characterId) => directory.Local(characterId);

    /// <summary>The requesting player's world entity (null before it entered a zone).</summary>
    public PlayerEntity? Me(PacketContext ctx) => ctx.Session.CharacterId is { } characterId ? world.Find(characterId) : null;

    public Task<Character?> CharacterAsync(long id)
    {
        return db.Characters
            .AsNoTracking()
            .FirstOrDefaultAsync(character => character.Id == id && character.DeletedAt == null);
    }

    public Task<Character?> ByNameAsync(string name)
    {
        var trimmed = (name ?? "").Trim();

        return db.Characters
            .AsNoTracking()
            .FirstOrDefaultAsync(character => character.Name == trimmed && character.DeletedAt == null);
    }

    public Task<List<Character>> ManyAsync(IEnumerable<long> ids)
    {
        var wanted = ids.Distinct().ToList();

        return db.Characters
            .AsNoTracking()
            .Where(character => wanted.Contains(character.Id) && character.DeletedAt == null)
            .ToListAsync();
    }

    /// <summary>Characters whose name contains <paramref name="text"/> (case-insensitive), best matches first.</summary>
    public async Task<List<Character>> SearchAsync(string text, int max = 20, long excludeId = 0)
    {
        var searchText = (text ?? "").Trim();
        if (searchText.Length == 0)
        {
            return [];
        }

        var pattern = $"%{searchText.Replace("%", "").Replace("_", "")}%";
        var query = db.Characters
            .AsNoTracking()
            .Where(character => character.DeletedAt == null && character.Id != excludeId);

        // Name has the case-insensitive "NOCASE" collation: SQLite's LIKE honours it; on PostgreSQL it is a nondeterministic ICU
        // collation, which LIKE does not accept before PostgreSQL 18, so match the lower-cased name under a deterministic collation.
        if (db.Database.IsSqlite())
        {
            query = query.Where(character => EF.Functions.Like(character.Name, pattern));
        }
        else
        {
            var lowerPattern = pattern.ToLower();
            query = query.Where(character =>
                EF.Functions.Like(EF.Functions.Collate(character.Name.ToLower(), "und-x-icu"), lowerPattern));
        }

        var candidates = await query.Take(max * SearchOverfetch).ToListAsync();

        return candidates
            .OrderBy(character => MatchRank(character.Name, searchText))
            .ThenBy(character => character.Name)
            .Take(max)
            .ToList();
    }

    /// <summary>
    /// Every online player, or those playing on <paramref name="worldId"/> (the world whose zones they are in: home world,
    /// visited world on an expedition, the Domination server).
    /// </summary>
    public Task<List<PlayerEntity>> AllOnlineAsync(int? worldId = null)
    {
        var players = world.Online
            .Where(player => worldId is not { } wanted || PlayWorld(player) == wanted)
            .ToList();

        return Task.FromResult(players);
    }

    /// <summary>The world a player is on (falls back to its home world before the first zone enter).</summary>
    public static int PlayWorld(PlayerEntity player) => player.PlayWorldId != 0 ? player.PlayWorldId : player.WorldId;

    /// <summary>Players in the same zone as <paramref name="player"/> (excluding it).</summary>
    public IEnumerable<PlayerEntity> Nearby(PlayerEntity player) => world.Observers(player);

    /// <summary>Send to a character if it is online (on another node of a cluster: through the bus). Returns false when offline.</summary>
    public async Task<bool> SendAsync(long characterId, PacketType id, IMessage message)
    {
        if (world.Find(characterId) is not { } player)
        {
            return await world.Delivery.ForwardAsync(characterId, id, message);
        }

        await SendAsync(player, id, message);

        return true;
    }

    /// <summary>
    /// Send to every online character of <paramref name="characterIds"/>, in order: the ones here directly, the others (cluster)
    /// in one fan-out every node delivers to its own players.
    /// </summary>
    public async Task SendManyAsync(IEnumerable<long> characterIds, PacketType id, IMessage message)
    {
        var elsewhere = new List<long>();

        foreach (var characterId in characterIds)
        {
            if (world.Find(characterId) is { } player)
            {
                await SendAsync(player, id, message);
            }
            else
            {
                elsewhere.Add(characterId);
            }
        }

        await world.Delivery.FanOutAsync(elsewhere, id, message);
    }

    public async Task SendAsync(PlayerEntity to, PacketType id, IMessage message)
    {
        try
        {
            await to.Session.SendAsync((ushort)id, message.ToByteArray());
        }
        catch (Exception error)
        {
            log.LogDebug(error, "presence: send {Id} to {Name} failed", id, to.Name);
        }
    }

    private static int MatchRank(string name, string searchText)
    {
        if (name.Equals(searchText, StringComparison.OrdinalIgnoreCase))
        {
            return ExactMatch;
        }

        return name.StartsWith(searchText, StringComparison.OrdinalIgnoreCase) ? PrefixMatch : ContainsMatch;
    }
}
