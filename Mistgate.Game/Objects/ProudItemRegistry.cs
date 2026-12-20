using System.Collections.Concurrent;
using Mistgate.Protocol;

namespace Mistgate.Game.Objects;

/// <summary>
/// "Proud item" showcases: a player places an item on the ground for others to look at and "wonder" (like). Objects
/// are transient (despawn after <see cref="Lifetime"/>); one per character.
/// Restart: transient; a showcase is display only and ends, as when its time runs out.
/// </summary>
public sealed class ProudItemRegistry
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<long, ProudItemShowcase> _byUid = new();

    /// <summary>Object uids live in their own range so they never collide with character ids.</summary>
    private long _nextUid = 9_000_000_000_000;

    public ProudItemShowcase? Find(long showcaseUid)
    {
        if (!_byUid.TryGetValue(showcaseUid, out var showcase))
        {
            return null;
        }

        if (showcase.DespawnAt > DateTime.UtcNow)
        {
            return showcase;
        }

        _byUid.TryRemove(showcaseUid, out _);

        return null;
    }

    public ProudItemShowcase? OfOwner(long ownerId)
    {
        return _byUid.Values.FirstOrDefault(showcase =>
            showcase.OwnerId == ownerId && showcase.DespawnAt > DateTime.UtcNow);
    }

    public ProudItemShowcase Place(
        long ownerId,
        string ownerName,
        long zoneUid,
        _vector3 position,
        _character_inven_item item)
    {
        if (OfOwner(ownerId) is { } previous)
        {
            _byUid.TryRemove(previous.Uid, out _);
        }

        var showcase = new ProudItemShowcase
        {
            Uid = Interlocked.Increment(ref _nextUid),
            OwnerId = ownerId,
            OwnerName = ownerName,
            ZoneUid = zoneUid,
            Position = position,
            Item = item,
        };

        _byUid[showcase.Uid] = showcase;

        return showcase;
    }

    public bool Remove(long showcaseUid) => _byUid.TryRemove(showcaseUid, out _);
}
