using Microsoft.Extensions.Logging;
using Mistgate.Domain.Content;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Combat.Kills;
using Mistgate.Game.Instances;
using Mistgate.Game.Rewards;

namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// What a Competitive Raid gives the raiders inside at its result: RewardExp and RewardCost01/02 to everyone, one roll of
/// each WinDropID (the winning team) or LoseDropID (the other team, and everyone when the time ran out). Each raider's
/// record (ContentKinds.CompeteRaid: wins, raids played, the latest raids) and the Competitive Raid play-data counters
/// (raids played, raids won; overall and per raid) count it. A raider who left before the result gets and counts
/// nothing.
/// </summary>
public sealed class CompeteRaidRewardService(
    RewardService rewards,
    MonsterDropService drops,
    ProgressionService progression,
    CharacterContextService contexts,
    ContentProgressService progress,
    PlayDataService playData,
    ILogger<CompeteRaidRewardService> log)
{
    private const int MaxLoggedRaids = 30;

    public async Task GrantAsync(CompeteRaid raid, InstanceZone instance)
    {
        List<CompeteRaider> inside;
        lock (raid)
        {
            inside = raid.Raiders
                .Where(raider => !raider.Left && !raider.Rewarded)
                .Where(raider => instance.Zone.Players.ContainsKey(raider.CharacterId))
                .ToList();

            inside.ForEach(raider => raider.Rewarded = true);
        }

        var bags = new Dictionary<long, RewardBag>();
        foreach (var raider in inside)
        {
            bags[raider.CharacterId] = await GrantOneAsync(raid, raider);
        }

        await rewards.SaveAsync();
        await progress.SaveAsync();

        foreach (var raider in inside)
        {
            await DeliverAsync(raid, raider, bags[raider.CharacterId]);
        }
    }

    private async Task<RewardBag> GrantOneAsync(CompeteRaid raid, CompeteRaider raider)
    {
        var def = raid.Def;
        var bag = new RewardBag();
        var won = raid.Winner != 0 && raider.Team == raid.Winner;

        foreach (var (costId, count) in def.RewardCosts)
        {
            await rewards.GrantAsync(raider.CharacterId, costId, count, bag, RewardService.TypeMoney);
        }

        var rolled = new List<(int ItemId, int Count)>();
        foreach (var dropId in won ? def.WinDrops : def.LoseDrops)
        {
            var (costs, items) = drops.Roll(dropId, raider.ClassId, raider.Level);

            foreach (var (costType, amount) in costs)
            {
                await rewards.GrantAsync(raider.CharacterId, costType, amount, bag, RewardService.TypeMoney);
            }

            foreach (var (itemId, count) in items)
            {
                await rewards.GrantAsync(raider.CharacterId, itemId, count, bag, RewardService.TypeItem);
                rolled.Add((itemId, count));
            }
        }

        lock (raid)
        {
            raider.Drops = rolled;
        }

        await RecordAsync(raid, raider, won);

        return bag;
    }

    private async Task RecordAsync(CompeteRaid raid, CompeteRaider raider, bool won)
    {
        var record = await progress.GetAsync(raider.CharacterId, ContentKinds.CompeteRaid, raid.Def.DungeonId);
        var now = UnixTime.Now;
        var mvp = raid.MvpId == raider.CharacterId ? 1 : 0;
        var entry = $"{now}:{(won ? 1 : 0)}:{raider.PvpKills}:{mvp}";

        record.Value += won ? 1 : 0;
        record.Value2++;
        record.Time = now;
        record.Data = string.Join(';', record.Data
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Append(entry)
            .TakeLast(MaxLoggedRaids));
        ContentProgressService.Touch(record);
    }

    /// <summary>The raider's EXP, the granted rewards pushed, and the play-data counters.</summary>
    private async Task DeliverAsync(CompeteRaid raid, CompeteRaider raider, RewardBag bag)
    {
        var won = raid.Winner != 0 && raider.Team == raid.Winner;
        await playData.RecordAsync(null, raider.CharacterId, PlayDataEvents.CompeteRaidPlayed(raid.Def.DungeonId, won));

        if (contexts.For(null, raider.CharacterId, log) is not { } ctx)
        {
            return;
        }

        if (raid.Def.RewardExp > 0)
        {
            await progression.AddExpAsync(ctx, raider.CharacterId, raid.Def.RewardExp);
        }

        await RewardPush.SendAsync(ctx, bag);
    }
}
