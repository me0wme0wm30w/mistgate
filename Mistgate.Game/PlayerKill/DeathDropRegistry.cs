using System.Collections.Concurrent;
using Mistgate.Game.Objects;
using Mistgate.Game.Rewards;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// Who may pick up a death drop object and what they get: its owner at any time and in full; anyone else only once the
/// owner protection (PkDropObjectProtectionTimeSec) is over, for PkDropObjectNonOwnerRatio percent of the goods, and at
/// most DeathPenalty_Steal_GetObjectLimitCnt times per DeathPenalty_Steal_GetObjectLimitResetHour. The pickup counts are
/// kept in memory.
/// Restart: snapshot; drops still on the ground lie at the same spot with the same goods, owner and times (expired ones
/// are gone), and the pickup counts keep their window.
/// </summary>
public sealed class DeathDropRegistry(DeathPenaltyRulesRegistry rules, WorldService world, WorldObjectRegistry objects)
    : ISnapshotState<DeathDropSnapshot>
{
    private readonly ConcurrentDictionary<long, (DateTime Since, int Count)> _pickups = new();

    public string StateKey => "pk.death-drops";

    /// <summary>After the instances, so a drop inside a dungeon finds its zone again.</summary>
    public int RestoreOrder => 1;

    /// <summary>0, or the casting error refusing the pickup.</summary>
    public int Check(long characterId, DeathDrop drop, DateTime now)
    {
        if (drop.OwnerId == characterId)
        {
            return 0;
        }

        if (now < drop.ProtectedUntil)
        {
            return (int)PacketError.CastingDropObjectNotOwnership;
        }

        return PickupsOf(characterId, now) >= rules.PickupLimit ? (int)PacketError.CastingDropObjectStealLimitCount : 0;
    }

    /// <summary>The goods the picker gets (all for the owner, the non-owner share for anyone else); counts the pickup.</summary>
    public IReadOnlyList<(int Id, long Count)> Claim(long characterId, DeathDrop drop, DateTime now)
    {
        if (drop.OwnerId == characterId)
        {
            return drop.Goods;
        }

        var used = PickupsOf(characterId, now);
        _pickups[characterId] = (_pickups.TryGetValue(characterId, out var entry) && used > 0 ? entry.Since : now, used + 1);

        var percent = Math.Clamp(rules.NonOwnerPercent, 0, 100);

        return drop.Goods
            .Select(good => (good.Id, Count: good.Count * percent / 100))
            .Where(good => good.Count > 0)
            .ToList();
    }

    /// <summary>Grant what the picker gets (<see cref="Claim"/>) and save.</summary>
    public async Task<RewardBag> ClaimAsync(long characterId, DeathDrop drop, RewardService rewards)
    {
        var bag = new RewardBag();

        foreach (var (id, count) in Claim(characterId, drop, DateTime.UtcNow))
        {
            await rewards.GrantAsync(characterId, id, count, bag);
        }

        await rewards.SaveAsync();

        return bag;
    }

    /// <summary>Non-owner pickups in the current window.</summary>
    public int PickupsOf(long characterId, DateTime now)
    {
        if (!_pickups.TryGetValue(characterId, out var entry))
        {
            return 0;
        }

        return now - entry.Since < rules.PickupWindow ? entry.Count : 0;
    }

    public DeathDropSnapshot Capture()
    {
        var now = DateTime.UtcNow;

        var drops = world.Zones
            .SelectMany(zone => zone.Objects.Values
                .OfType<WorldObject>()
                .Where(placed => placed.Drop is { } drop && drop.ExpiresAt > now && placed.IsVisible)
                .Select(placed => new SavedDeathDrop(ZoneRef.Of(zone), placed.ObjectId, placed.Position, placed.Drop!)))
            .ToList();

        var pickups = _pickups.Select(entry => (entry.Key, entry.Value.Since, entry.Value.Count)).ToList();

        return new DeathDropSnapshot(drops, pickups);
    }

    public Task RestoreAsync(DeathDropSnapshot snapshot)
    {
        var now = DateTime.UtcNow;

        foreach (var saved in snapshot.Drops.Where(saved => saved.Drop.ExpiresAt > now))
        {
            if (saved.Zone.Resolve(world) is { } zone)
            {
                objects.PlaceDrop(zone, saved.ObjectId, saved.Position, saved.Drop);
            }
        }

        foreach (var (characterId, since, count) in snapshot.Pickups.Where(pickup => now - pickup.Since < rules.PickupWindow))
        {
            _pickups[characterId] = (since, count);
        }

        return Task.CompletedTask;
    }
}
