using System.Collections.Concurrent;
using Mistgate.Game.Runtime;

namespace Mistgate.Game.Costs;

/// <summary>
/// Running item cooldowns per character: ITEM.CoolTime per item use group (ITEM.UseId: every variant of a potion shares
/// it) and ITEM_SUBCOOLTIME.SubCoolTime per consumable sub type (MainType * 1000 + SubType). In memory; the database copy
/// is InventoryItem.LastUsedTime (restored by <see cref="Restore"/> after a relog).
/// Restart: snapshot; running cooldowns (sub-type ones included) keep their end, finished ones are dropped.
/// </summary>
public sealed class ItemCooldownRegistry : ISnapshotState<List<(long CharacterId, long Key, DateTime End)>>
{
    /// <summary>Sub-type keys pack MainType * 1000 + SubType (negated so they never meet a use id).</summary>
    private const long SubTypeFactor = 1000L;

    private readonly ConcurrentDictionary<(long Cid, long Key), DateTime> _ends = new();

    public string StateKey => "items.cooldowns";

    public static long UseKey(int useId) => useId;

    public static long SubKey(int mainType, int subType) => -(mainType * SubTypeFactor + subType);

    public DateTime? EndOf(long characterId, long key)
    {
        return _ends.TryGetValue((characterId, key), out var end) && end > DateTime.UtcNow ? end : null;
    }

    public void Start(long characterId, long key, TimeSpan time)
    {
        if (time <= TimeSpan.Zero)
        {
            return;
        }

        var end = DateTime.UtcNow + time;
        _ends.AddOrUpdate((characterId, key), end, (_, previous) => previous > end ? previous : end);
    }

    /// <summary>Seed a cooldown from a stored last-use time (no-op when already over).</summary>
    public void Restore(long characterId, long key, DateTime lastUse, TimeSpan time)
    {
        var end = lastUse + time;
        if (end > DateTime.UtcNow)
        {
            _ends.AddOrUpdate((characterId, key), end, (_, previous) => previous > end ? previous : end);
        }
    }

    public List<(long CharacterId, long Key, DateTime End)> Capture()
    {
        var now = DateTime.UtcNow;

        return _ends
            .Where(entry => entry.Value > now)
            .Select(entry => (entry.Key.Cid, entry.Key.Key, entry.Value))
            .ToList();
    }

    public Task RestoreAsync(List<(long CharacterId, long Key, DateTime End)> snapshot)
    {
        var now = DateTime.UtcNow;

        foreach (var (characterId, key, end) in snapshot.Where(cooldown => cooldown.End > now))
        {
            _ends.AddOrUpdate((characterId, key), end, (_, previous) => previous > end ? previous : end);
        }

        return Task.CompletedTask;
    }

    /// <summary>Running sub-type cooldowns of a character: (MainType, SubType, end).</summary>
    public IEnumerable<(int MainType, int SubType, DateTime End)> SubCooldowns(long characterId)
    {
        var now = DateTime.UtcNow;
        foreach (var ((ownerId, key), end) in _ends)
        {
            if (ownerId == characterId && key < 0 && end > now)
            {
                yield return ((int)(-key / SubTypeFactor), (int)(-key % SubTypeFactor), end);
            }
        }
    }
}
