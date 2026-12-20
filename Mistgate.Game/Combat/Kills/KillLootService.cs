using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Kills;

/// <summary>
/// Loot of a monster kill: one roll of the monster's drop goes straight into the killer's bag (mailed when the bag is full);
/// the other sharers of the kill are told what it got. Returns what was granted (null when the roll dropped nothing).
/// </summary>
public sealed class KillLootService(MonsterDropService drops, RewardService rewards, ZoneLootRegistry received)
{
    public async Task<RewardBag?> DropAsync(PlayerEntity killer, MonsterEntity monster, IReadOnlyList<PlayerEntity> sharers)
    {
        var killerId = killer.CharacterId;

        var (costs, items) = drops.Roll(monster.Template.DropItemId, killer.ClassId, monster.Template.Level);
        if (costs.Count == 0 && items.Count == 0)
        {
            return null;
        }

        var bag = new RewardBag();

        foreach (var (type, amount) in costs)
        {
            await rewards.GrantAsync(killerId, type, amount, bag, RewardService.TypeMoney);
        }

        foreach (var (item, count) in items)
        {
            await rewards.GrantAsync(killerId, item, count, bag, RewardService.TypeItem);
        }

        await rewards.SaveAsync();
        received.AddLoot(killerId, killer.ZoneUid, bag);

        var drop = new GAME_CLIENT_DROP_ITEM
        {
            DropType = 0,
            DropPos = monster.Position,
            DropEntityType = EntityTypes.Monster,
            DropEntityUid = monster.Uid,
            DropEntityTid = (uint)monster.MonsterId,
        };

        drop.CostInfos.AddRange(bag.CostInfos);
        drop.Dropitems.AddRange(bag.ItemViews);
        await killer.SendToAsync(PacketType.GameClientDropItem, drop);

        await TellSharersAsync(killerId, sharers, bag);

        return bag;
    }

    private static async Task TellSharersAsync(long killerId, IReadOnlyList<PlayerEntity> sharers, RewardBag bag)
    {
        if (sharers.Count <= 1 || (bag.Granted.Count == 0 && bag.Mailed.Count == 0))
        {
            return;
        }

        var notice = new GAME_CLIENT_PARTY_MEMBER_ITEM_DROP { MemberUid = (ulong)killerId };
        notice.MemberDropItemList.AddRange(bag.Granted.Concat(bag.Mailed).Select(item => item.Clone()));

        foreach (var sharer in sharers.Where(sharer => sharer.CharacterId != killerId))
        {
            await sharer.SendToAsync(PacketType.GameClientPartyMemberItemDrop, notice);
        }
    }
}
