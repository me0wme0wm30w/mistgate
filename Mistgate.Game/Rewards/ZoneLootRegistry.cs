using System.Collections.Concurrent;
using Mistgate.Game.Runtime;
using Mistgate.Protocol;

namespace Mistgate.Game.Rewards;

/// <summary>
/// Kill loot and EXP each character received in its current zone, for the "received in this area" lists. A record belongs to
/// one zone: the first addition in another zone starts it over, and a read for another zone sees nothing.
/// Restart: snapshot; a player back in the same zone after a restart still sees what it received there.
/// </summary>
public sealed class ZoneLootRegistry : ISnapshotState<List<SavedZoneLoot>>
{
    private readonly ConcurrentDictionary<long, ZoneLoot> _byCharacter = new();

    public string StateKey => "rewards.zone-loot";

    public void AddLoot(long characterId, long zoneUid, RewardBag bag)
    {
        var loot = Current(characterId, zoneUid);

        lock (loot)
        {
            foreach (var cost in bag.GrantedCosts)
            {
                loot.Costs[cost.CostType] = loot.Costs.GetValueOrDefault(cost.CostType) + cost.Value;
            }

            foreach (var item in bag.Granted.Concat(bag.Mailed))
            {
                loot.Items[item.Itemindex] = loot.Items.GetValueOrDefault(item.Itemindex) + item.Itemcount;
            }
        }
    }

    public void AddExp(long characterId, long zoneUid, long exp)
    {
        var loot = Current(characterId, zoneUid);

        lock (loot)
        {
            loot.Exp += exp;
        }
    }

    /// <summary>Received items as (index, count), empty when nothing was received in <paramref name="zoneUid"/>.</summary>
    public List<_simple_item_info> Items(long characterId, long zoneUid)
    {
        if (Find(characterId, zoneUid) is not { } loot)
        {
            return [];
        }

        lock (loot)
        {
            return loot.Items
                .Select(item => new _simple_item_info { Itemindex = item.Key, Itemcount = item.Value })
                .ToList();
        }
    }

    public List<_simple_cost_info> Costs(long characterId, long zoneUid)
    {
        if (Find(characterId, zoneUid) is not { } loot)
        {
            return [];
        }

        lock (loot)
        {
            return loot.Costs
                .Select(cost => new _simple_cost_info { CostType = cost.Key, CostValue = cost.Value })
                .ToList();
        }
    }

    public long Exp(long characterId, long zoneUid)
    {
        if (Find(characterId, zoneUid) is not { } loot)
        {
            return 0;
        }

        lock (loot)
        {
            return loot.Exp;
        }
    }

    public void Forget(long characterId) => _byCharacter.TryRemove(characterId, out _);

    public List<SavedZoneLoot> Capture()
    {
        return _byCharacter
            .Select(entry => Save(entry.Key, entry.Value))
            .ToList();
    }

    public Task RestoreAsync(List<SavedZoneLoot> snapshot)
    {
        foreach (var saved in snapshot)
        {
            var loot = new ZoneLoot(saved.ZoneUid) { Exp = saved.Exp };

            foreach (var (costType, amount) in saved.Costs)
            {
                loot.Costs[costType] = amount;
            }

            foreach (var (itemIndex, count) in saved.Items)
            {
                loot.Items[itemIndex] = count;
            }

            _byCharacter[saved.CharacterId] = loot;
        }

        return Task.CompletedTask;
    }

    private static SavedZoneLoot Save(long characterId, ZoneLoot loot)
    {
        lock (loot)
        {
            return new SavedZoneLoot(characterId, loot.ZoneUid, new(loot.Costs), new(loot.Items), loot.Exp);
        }
    }

    private ZoneLoot? Find(long characterId, long zoneUid)
    {
        return _byCharacter.TryGetValue(characterId, out var loot) && loot.ZoneUid == zoneUid ? loot : null;
    }

    private ZoneLoot Current(long characterId, long zoneUid)
    {
        return _byCharacter.AddOrUpdate(
            characterId,
            _ => new ZoneLoot(zoneUid),
            (_, existing) => existing.ZoneUid == zoneUid ? existing : new ZoneLoot(zoneUid));
    }
}
