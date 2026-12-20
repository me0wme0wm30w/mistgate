using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Combat.Kills;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Instances;

/// <summary>
/// Instance dungeon clear (every DungeonBossMonsterId dead, else every monster): EXP RewardExp, RewardCost01/02, one roll of
/// each DropID (DROP_ITEM), first-clear rewards (FirstClearRewardType 4 = per-class item list), GAME_CLIENT_NOTIFY_STAGE_CLEAR
/// to everyone inside, then GAME_CLIENT_START_TIMER {exit delay, timer 3}; when it runs out everyone goes back
/// (InstanceExitService); guild cooperative missions and the stage clear play-data counters count the clear for everyone
/// inside. Logs under the InstanceService category.
/// </summary>
public sealed class InstanceClearService(
    InstanceRegistry instances,
    RewardService rewards,
    MonsterDropService drops,
    DungeonService dungeons,
    ProgressionService progression,
    CharacterContextService contexts,
    GuildCoopProgressService coopMissions,
    ILogger<InstanceClearService> log)
{
    private const int FirstClearRewardSlots = 5;
    private const int FirstClearPerClassItemList = 4;

    /// <summary>
    /// Kill hook (CombatService): clears the instance when its condition is met; a contest's instance hands the death to
    /// its contest (<see cref="IInstanceContest"/>).
    /// </summary>
    public async Task OnMonsterKilledAsync(Zone zone, MonsterEntity killed)
    {
        if (instances.ForZone(zone.Uid) is { Contest: { } contest } contestInstance)
        {
            await contest.OnMonsterKilledAsync(contestInstance, killed);
            return;
        }

        if (instances.ForZone(zone.Uid) is not { Cleared: false, Failed: false } instance)
        {
            return;
        }

        var monsters = zone.Monsters.Values.ToList();
        var bosses = monsters.Where(monster => instance.Def.BossIds.Contains(monster.MonsterId)).ToList();

        var cleared = instance.Def.Clear == InstanceClearCondition.BossKill && bosses.Count > 0
            ? bosses.All(boss => boss.Dead)
            : monsters.Count > 0 && monsters.All(monster => monster.Dead);

        if (cleared)
        {
            await ClearAsync(instance);
        }
    }

    /// <summary>The instance is cleared: rewards + NOTIFY_STAGE_CLEAR for everyone inside, then the exit countdown.</summary>
    public async Task ClearAsync(InstanceZone instance)
    {
        lock (instance.Sync)
        {
            if (instance.Cleared)
            {
                return;
            }

            instance.Cleared = true;
            instance.ExitAt = UnixTime.Now + instance.Def.ExitDelaySeconds;
        }

        var definition = instance.Def;
        var inside = instance.Zone.Players.Values.ToList();
        var rewardLines = new List<_user_raid_reward_info>();
        var bags = new Dictionary<long, RewardBag>();

        foreach (var player in inside)
        {
            var bag = new RewardBag();
            rewardLines.Add(await GrantAsync(definition, player, bag));
            bags[player.CharacterId] = bag;
        }

        await rewards.SaveAsync();
        await dungeons.SaveAsync();

        await AnnounceAsync(instance, inside, rewardLines, bags);

        var difficultyGroup = definition.Row.Int("LevelofdifficultyGroup");
        await coopMissions.OnDungeonClearedAsync(inside.Select(player => player.CharacterId), difficultyGroup);

        log.LogInformation(
            "instance {Uid}: dungeon {Dungeon} CLEARED by {Count} (exit in {Delay}s)",
            instance.Uid,
            definition.DungeonId,
            inside.Count,
            definition.ExitDelaySeconds);
    }

    /// <summary>One player's clear rewards (costs, drop rolls, first-clear items) into <paramref name="bag"/>; returns its reward line.</summary>
    private async Task<_user_raid_reward_info> GrantAsync(InstanceDef definition, PlayerEntity player, RewardBag bag)
    {
        var characterId = player.CharacterId;
        var line = new _user_raid_reward_info
        {
            UserUid = (ulong)characterId,
            Nickname = player.Name,
            ClassId = (uint)player.ClassId,
            Level = (uint)player.Level,
        };

        foreach (var (cost, count) in definition.RewardCosts)
        {
            await rewards.GrantAsync(characterId, cost, count, bag, RewardService.TypeMoney);
        }

        foreach (var dropId in definition.DropIds)
        {
            var (costs, items) = drops.Roll(dropId, player.ClassId, player.Level);

            foreach (var (type, amount) in costs)
            {
                await rewards.GrantAsync(characterId, type, amount, bag, RewardService.TypeMoney);
            }

            foreach (var (item, count) in items)
            {
                await rewards.GrantAsync(characterId, item, count, bag, RewardService.TypeItem);
                line.RandomRewardInfo.Add(new _raid_reward_info { ItemIndex = item, Count = count });
            }
        }

        var clears = await dungeons.RecordClearAsync(characterId, DungeonService.Instance, definition.DungeonId);
        if (clears == 1)
        {
            foreach (var (item, count) in FirstClearRewards(definition, player.ClassId))
            {
                await rewards.GrantAsync(characterId, item, count, bag);
                line.DefaultRewardInfo.Add(new _raid_reward_info { ItemIndex = item, Count = (int)count });
            }
        }

        return line;
    }

    /// <summary>EXP, NOTIFY_STAGE_CLEAR, the granted rewards and the exit countdown to everyone inside.</summary>
    private async Task AnnounceAsync(
        InstanceZone instance,
        IReadOnlyList<PlayerEntity> inside,
        List<_user_raid_reward_info> rewardLines,
        Dictionary<long, RewardBag> bags)
    {
        var definition = instance.Def;
        var firstCost = definition.RewardCosts.FirstOrDefault();

        var clear = new _packet_s_notify_stage_clear
        {
            RaidId = (uint)definition.DungeonId,
            RewardExp = (uint)Math.Min(uint.MaxValue, definition.RewardExp),
            RewardCostType = (uint)firstCost.CostId,
            RewardCostValue = (uint)firstCost.Count,
            EndTime = (uint)instance.ExitAt,
        };
        clear.UserRewardInfo.AddRange(rewardLines);

        foreach (var player in inside)
        {
            var context = contexts.For(null, player.CharacterId, log);
            if (context is null)
            {
                continue;
            }

            if (definition.RewardExp > 0)
            {
                await progression.AddExpAsync(context, player.CharacterId, definition.RewardExp);
            }

            await context.SendAsync(PacketType.GameClientNotifyStageClear, clear);
            await context.Services.GetRequiredService<PlayDataService>().StageClearedAsync(context, player.CharacterId, instance.StageId);

            if (bags.TryGetValue(player.CharacterId, out var bag))
            {
                await RewardPush.SendAsync(context, bag);
            }

            await InstanceTimerService.SendTimerAsync(context, InstanceTimerService.TimerExit, definition.ExitDelaySeconds);
        }
    }

    /// <summary>INSTANCE_DUNGEON_INFO.FirstClearRewardType&lt;n&gt; 4 = item list per class (class id order) x Value.</summary>
    private static IEnumerable<(int Item, long Count)> FirstClearRewards(InstanceDef definition, int classId)
    {
        for (var slot = 1; slot <= FirstClearRewardSlots; slot++)
        {
            if (definition.Row.Int($"FirstClearRewardType{slot}") != FirstClearPerClassItemList)
            {
                continue;
            }

            var classItems = RewardService.Longs(definition.Row, $"FirstClearRewardTypeSub{slot}");
            if (classItems.Length == 0)
            {
                continue;
            }

            var item = classItems[Math.Clamp(classId - 1, 0, classItems.Length - 1)];
            if (item > 0)
            {
                yield return ((int)item, Math.Max(1, definition.Row.Long($"FirstClearRewardValue{slot}")));
            }
        }
    }
}
