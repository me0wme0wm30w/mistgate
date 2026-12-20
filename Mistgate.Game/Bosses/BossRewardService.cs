using Mistgate.Config;
using Mistgate.Game.Achievements;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Kills;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Bosses;

/// <summary>
/// Loot of a world / event boss kill goes by contribution, not by the last hit: each of the top
/// <see cref="ServerConfig.BossDropRanks"/> ranks gets one roll of the boss's drop, received by the rank's highest
/// contributor still in the zone (its party members there are told what it got). Every contributor then gets the result
/// (its rank, what it received, who landed the last hit), and the final ranking stays viewable in the zone until the
/// boss's appearance would have ended, at least <see cref="ServerConfig.BossResultMinutes"/>. Every contributor counts
/// the boss as defeated on its play-data counters.
/// </summary>
public sealed class BossRewardService(
    BossContributionService contributions,
    KillLootService loot,
    WorldBossService schedule,
    BossContributionRegistry results,
    WorldService world,
    PlayDataService playData,
    ServerConfig config)
{
    public bool Handles(MonsterEntity monster) => contributions.IsContributionBoss(monster);

    public async Task RewardAsync(PlayerEntity killer, Zone zone, MonsterEntity monster)
    {
        var standing = await contributions.RankAsync(monster);
        var rewards = new Dictionary<long, BossReward>();

        foreach (var unit in standing.Units.Take(Math.Max(0, config.BossDropRanks)))
        {
            var present = unit.Members
                .Select(member => world.Find(member.CharacterId))
                .OfType<PlayerEntity>()
                .Where(player => player.ZoneUid == zone.Uid)
                .ToList();

            if (present.Count == 0)
            {
                continue;
            }

            var receiver = present[0];
            if (await loot.DropAsync(receiver, monster, present) is { } bag)
            {
                rewards[receiver.CharacterId] = BossReward.From(bag);
            }
        }

        var minimum = DateTime.UtcNow.AddMinutes(config.BossResultMinutes);
        var expiresAt = schedule.LeavesAt(monster) is { } leavesAt && leavesAt > minimum ? leavesAt : minimum;
        var result = new BossFightResult(zone.Uid, standing, killer.Name, rewards, expiresAt);
        results.Record(result);

        await NotifyAsync(monster, result);
    }

    /// <summary>The kill result for every contributor online: its rank, what it received, who landed the last hit.</summary>
    private async Task NotifyAsync(MonsterEntity monster, BossFightResult result)
    {
        var defeated = result.Standing.Units
            .SelectMany(unit => unit.Members)
            .Select(member => playData.Batch(member.CharacterId, PlayDataEvents.WorldBossDefeated()))
            .ToList();
        await playData.RecordManyAsync(defeated);

        var bossType = schedule.BossType(monster.MonsterId);

        foreach (var unit in result.Standing.Units)
        {
            foreach (var member in unit.Members)
            {
                if (world.Find(member.CharacterId) is not { } player)
                {
                    continue;
                }

                var notice = new GAME_CLIENT_WORLD_BOSS_DROP_ITEM
                {
                    BossId = monster.MonsterId,
                    DropRank = unit.Rank,
                    LastAttackNickName = result.LastAttacker,
                    BossType = bossType,
                };

                if (result.RewardOf(member.CharacterId) is { } reward)
                {
                    notice.CostInfos.AddRange(reward.Costs.Select(cost => cost.Clone()));
                    notice.Dropitems.AddRange(reward.Items.Select(item => item.Clone()));
                    notice.RewardSimpleItemInfo.AddRange(reward.SimpleItems.Select(item => item.Clone()));
                }

                await player.SendToAsync(PacketType.GameClientWorldBossDropItem, notice);
            }
        }
    }

    /// <summary>
    /// The last kill's ranking with what each contributor received: characters on their own as single entries, parties
    /// as groups of their members. Without a viewable result, only the player's own empty entry.
    /// </summary>
    public GAME_CLIENT_BOSS_DROP_ITEM_LIST DropList(long characterId)
    {
        var reply = new GAME_CLIENT_BOSS_DROP_ITEM_LIST();

        if (contributions.LastResult(characterId) is not { } result)
        {
            reply.ContributeDropItem.Add(DropInfo(contributions.Own(null, characterId), null));
            return reply;
        }

        var totalDamage = result.Standing.TotalDamage;

        foreach (var unit in contributions.Listed(result.Standing))
        {
            if (!unit.IsParty)
            {
                var entry = BossContributionService.Entry(unit, totalDamage);
                reply.ContributeDropItem.Add(DropInfo(entry, result.RewardOf(unit.Leader.CharacterId)));
                continue;
            }

            var group = new BOSS_DROP_ITEM_GROUP_INFO();
            group.BossDropItemInfo.AddRange(unit.Members.Select(member =>
                DropInfo(BossContributionService.Entry(member, unit, totalDamage), result.RewardOf(member.CharacterId))));

            reply.ContributeDropGroupItem.Add(group);
        }

        return reply;
    }

    private static BOSS_DROP_ITEM_INFO DropInfo(_user_contribute_info entry, BossReward? reward)
    {
        var info = new BOSS_DROP_ITEM_INFO { UserContribute = entry, ContributeGrade = "" };

        if (reward is not null)
        {
            info.CostInfos.AddRange(reward.Costs.Select(cost => cost.Clone()));
            info.Dropitems.AddRange(reward.Items.Select(item => item.Clone()));
            info.SimpleDropItems.AddRange(reward.SimpleItems.Select(item => item.Clone()));
        }

        return info;
    }
}
