using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Progress;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Characters;

/// <summary>Tutorial clears, map waypoints and play-data counters (PLAYDATA) of a character.</summary>
public sealed class ProgressService(GameDbContext db, GameTables data, ILogger<ProgressService> log)
{
    public Task<List<int>> TutorialsAsync(long characterId)
    {
        return db.Set<CharacterTutorial>()
            .Where(tutorial => tutorial.CharacterId == characterId)
            .Select(tutorial => tutorial.TutorialGroupId)
            .ToListAsync();
    }

    public bool TutorialExists(int groupId) => data.Table("TUTORIAL").Find("TutorialGroupId", groupId) is not null;

    /// <summary>Mark a tutorial group cleared. Returns false when it was already cleared.</summary>
    public async Task<bool> ClearTutorialAsync(long characterId, int groupId)
    {
        var alreadyCleared = await db.Set<CharacterTutorial>()
            .AnyAsync(tutorial => tutorial.CharacterId == characterId && tutorial.TutorialGroupId == groupId);

        if (alreadyCleared)
        {
            return false;
        }

        db.Set<CharacterTutorial>().Add(new CharacterTutorial { CharacterId = characterId, TutorialGroupId = groupId });
        await db.SaveChangesAsync();

        return true;
    }

    public Task<List<int>> WaypointsAsync(long characterId)
    {
        return db.Set<CharacterWaypoint>()
            .Where(waypoint => waypoint.CharacterId == characterId)
            .Select(waypoint => waypoint.WaypointId)
            .ToListAsync();
    }

    public CsvRow? Waypoint(int waypointId) => data.Table("WAYPOINT").Find("WayPointId", waypointId);

    public Task<bool> HasWaypointAsync(long characterId, int waypointId)
    {
        return db.Set<CharacterWaypoint>()
            .AnyAsync(waypoint => waypoint.CharacterId == characterId && waypoint.WaypointId == waypointId);
    }

    public async Task OpenWaypointAsync(long characterId, int waypointId)
    {
        if (await HasWaypointAsync(characterId, waypointId))
        {
            return;
        }

        db.Set<CharacterWaypoint>().Add(new CharacterWaypoint { CharacterId = characterId, WaypointId = waypointId });
        await db.SaveChangesAsync();
    }

    public Task<List<CharacterPlayData>> PlayDataAsync(long characterId)
    {
        return db.Set<CharacterPlayData>()
            .AsNoTracking()
            .Where(playData => playData.CharacterId == characterId)
            .ToListAsync();
    }

    public async Task<long> PlayDataCountAsync(long characterId, int playDataId)
    {
        var count = await db.Set<CharacterPlayData>()
            .AsNoTracking()
            .Where(playData => playData.CharacterId == characterId && playData.PlayDataId == playDataId)
            .Select(playData => (long?)playData.Count)
            .FirstOrDefaultAsync();

        return count ?? 0;
    }

    /// <summary>Add to a play counter (or set it with <paramref name="absolute"/>), save, and push the play-data sync.</summary>
    public async Task<long> AddPlayDataAsync(
        PacketContext? ctx,
        long characterId,
        int playDataId,
        long amount,
        bool absolute = false)
    {
        await AddPlayDataAsync(ctx, characterId, [new PlayDataChange(playDataId, amount, absolute)]);

        return await PlayDataCountAsync(characterId, playDataId);
    }

    /// <summary>
    /// Apply play-counter changes: a total adds the amount, an absolute counter keeps the highest value reached. Every
    /// change is one atomic statement in the database (concurrent counts of the same counter all stay), new counters are
    /// inserted together, and the changed counters are pushed in one play-data sync.
    /// </summary>
    public async Task AddPlayDataAsync(PacketContext? ctx, long characterId, IReadOnlyCollection<PlayDataChange> changes)
    {
        var wanted = changes
            .Where(change => change.Amount > 0)
            .GroupBy(change => change.PlayDataId)
            .Select(group => group.First().Absolute
                ? new PlayDataChange(group.Key, group.Max(change => change.Amount), true)
                : new PlayDataChange(group.Key, group.Sum(change => change.Amount), false))
            .ToList();
        if (wanted.Count == 0)
        {
            return;
        }

        var ids = wanted.Select(change => change.PlayDataId).ToList();
        var before = await PlayDataRows(characterId, ids).ToDictionaryAsync(row => row.PlayDataId, row => row.Count);

        var inserted = await InsertPlayDataAsync(characterId, wanted.Where(change => !before.ContainsKey(change.PlayDataId)).ToList());
        var stored = wanted
            .Where(change => !inserted.Contains(change.PlayDataId))
            .Where(change => !change.Absolute || !before.TryGetValue(change.PlayDataId, out var count) || count < change.Amount)
            .ToList();
        await UpdatePlayDataAsync(characterId, stored);

        var changed = wanted
            .Where(change => inserted.Contains(change.PlayDataId)
                || !change.Absolute
                || before.GetValueOrDefault(change.PlayDataId) < change.Amount)
            .Select(change => change.PlayDataId)
            .ToList();
        await SyncPlayDataAsync(ctx, characterId, changed);
    }

    private IQueryable<CharacterPlayData> PlayDataRows(long characterId, IReadOnlyCollection<int> ids)
    {
        return db.Set<CharacterPlayData>()
            .AsNoTracking()
            .Where(playData => playData.CharacterId == characterId && ids.Contains(playData.PlayDataId));
    }

    /// <summary>
    /// Insert the counters not stored yet: all in one save, else one by one. Returns the ids inserted; a counter another
    /// count stored first is left to be updated like a stored one, and a counter that cannot be stored is logged.
    /// </summary>
    private async Task<HashSet<int>> InsertPlayDataAsync(long characterId, IReadOnlyList<PlayDataChange> missing)
    {
        if (missing.Count == 0 || await TryInsertPlayDataAsync(characterId, missing) is null)
        {
            return missing.Select(change => change.PlayDataId).ToHashSet();
        }

        var inserted = new HashSet<int>();
        foreach (var change in missing)
        {
            if (await InsertOrFindAsync(characterId, change))
            {
                inserted.Add(change.PlayDataId);
            }
        }

        return inserted;
    }

    /// <summary>Insert one counter: true when inserted, false when it is stored already (or could not be, logged).</summary>
    private async Task<bool> InsertOrFindAsync(long characterId, PlayDataChange change)
    {
        var failure = await TryInsertPlayDataAsync(characterId, [change]);
        if (failure is null)
        {
            return true;
        }

        if (!await PlayDataRows(characterId, [change.PlayDataId]).AnyAsync())
        {
            log.LogWarning(failure, "play data: counter {Id} of character {Character} could not be stored", change.PlayDataId, characterId);
        }

        return false;
    }

    /// <summary>Save new counter rows; the failure when the save failed (nothing of it stays tracked).</summary>
    private async Task<DbUpdateException?> TryInsertPlayDataAsync(long characterId, IReadOnlyCollection<PlayDataChange> changes)
    {
        var rows = changes
            .Select(change => new CharacterPlayData { CharacterId = characterId, PlayDataId = change.PlayDataId, Count = change.Amount })
            .ToList();
        db.Set<CharacterPlayData>().AddRange(rows);

        try
        {
            await db.SaveChangesAsync();

            return null;
        }
        catch (DbUpdateException exception)
        {
            return exception;
        }
        finally
        {
            foreach (var row in rows)
            {
                db.Entry(row).State = EntityState.Detached;
            }
        }
    }

    /// <summary>
    /// Stored counters: totals add their amount, absolute counters rise to the value when it is higher. Counters an
    /// update found missing are inserted (or, stored meanwhile, updated) one by one.
    /// </summary>
    private async Task UpdatePlayDataAsync(long characterId, IReadOnlyCollection<PlayDataChange> stored)
    {
        foreach (var group in stored.GroupBy(change => (change.Absolute, change.Amount)))
        {
            var ids = group.Select(change => change.PlayDataId).ToList();
            var updated = await ExecuteUpdateAsync(characterId, ids, group.Key.Absolute, group.Key.Amount);
            if (updated >= ids.Count)
            {
                continue;
            }

            var present = await PlayDataRows(characterId, ids).Select(row => row.PlayDataId).ToListAsync();
            foreach (var change in group.Where(change => !present.Contains(change.PlayDataId)))
            {
                if (!await InsertOrFindAsync(characterId, change))
                {
                    await ExecuteUpdateAsync(characterId, [change.PlayDataId], change.Absolute, change.Amount);
                }
            }
        }
    }

    /// <summary>One atomic update of the counters <paramref name="ids"/>; returns the rows changed.</summary>
    private Task<int> ExecuteUpdateAsync(long characterId, IReadOnlyCollection<int> ids, bool absolute, long amount)
    {
        var now = DateTime.UtcNow;
        var rows = db.Set<CharacterPlayData>()
            .Where(playData => playData.CharacterId == characterId && ids.Contains(playData.PlayDataId));

        if (absolute)
        {
            return rows
                .Where(playData => playData.Count < amount)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(playData => playData.Count, amount)
                    .SetProperty(playData => playData.UpdatedAt, now));
        }

        return rows.ExecuteUpdateAsync(set => set
            .SetProperty(playData => playData.Count, playData => playData.Count + amount)
            .SetProperty(playData => playData.UpdatedAt, now));
    }

    /// <summary>The current value of the changed counters, in one play-data sync.</summary>
    private async Task SyncPlayDataAsync(PacketContext? ctx, long characterId, IReadOnlyCollection<int> changed)
    {
        if (ctx is null || changed.Count == 0)
        {
            return;
        }

        var rows = await PlayDataRows(characterId, changed).ToListAsync();
        var sync = new GAME_CLIENT_SYNC_PLAY_DATA();
        sync.PlayDataList.AddRange(rows.Select(row => new _character_play_data_info
        {
            PlayDataId = row.PlayDataId,
            Count = row.Count,
        }));
        await ctx.SendAsync(PacketType.GameClientSyncPlayData, sync);
    }
}
