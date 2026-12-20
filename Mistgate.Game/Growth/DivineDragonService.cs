using Mistgate.Domain.Content;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Growth;

/// <summary>
/// Divine dragon holes. Opening a hole pays the tier's cost and material (or the replacement material), rolls the hole
/// level and one option. Re-opening or changing options produces an undecided result that must be accepted.
/// A hole is stored as Value = grade, Value2 = level, Time = tier id, Data = options. Opening a hole (inheriting) and
/// changing its options (enhancing) count on the dragon artifact play-data counters by the artifact grade.
/// </summary>
public sealed class DivineDragonService(
    GameTables data,
    RewardService rewards,
    ContentProgressService progress,
    RandomOptionService options,
    PlayDataService playData)
{
    private const int ChangeCostSlots = 2;

    public static _divine_dragon_info View(ContentProgress hole)
    {
        var view = new _divine_dragon_info
        {
            HoleId = (int)hole.Key,
            HoleGrade = (int)hole.Value,
            HoleCount = (int)hole.Value2,
        };

        view.RandomOptionList.AddRange(RandomOptionService.Decode(hole.Data));

        return view;
    }

    public async Task<List<_divine_dragon_info>> HolesAsync(long characterId)
    {
        var holes = await progress.ListAsync(characterId, ContentKinds.DivineDragon);

        return holes
            .Where(hole => hole.Value2 > 0)
            .OrderBy(hole => hole.Key)
            .Select(View)
            .ToList();
    }

    public async Task<ContentProgress?> UndecidedAsync(long characterId)
    {
        var undecided = await progress.ListAsync(characterId, ContentKinds.DivineUndecided);

        return undecided.FirstOrDefault(result => result.Value2 > 0);
    }

    /// <summary>Open (or re-open) a hole with tier <paramref name="tierId"/>; re-open results go to the undecided slot.</summary>
    public async Task<(int Result, bool Reopen, _divine_dragon_info? Info, RewardBag Bag)> OpenAsync(
        long characterId,
        int tierId,
        uint itemUseId)
    {
        var bag = new RewardBag();

        var tier = data.Table("DIVINE_DRAGON").Find("UniqueId", tierId);
        if (tier is null)
        {
            return ((int)PacketError.DivineDragonWrongTid, false, null, bag);
        }

        if (await UndecidedAsync(characterId) is not null)
        {
            return ((int)PacketError.DivineDragonExistUnappliedOption, false, null, bag);
        }

        var holeId = tier.Int("HoleId");
        var current = await progress.FindAsync(characterId, ContentKinds.DivineDragon, holeId);
        var reopen = current is not null && current.Value2 > 0;

        if (reopen && tier.Int("NeedItemGrade") < current!.Value)
        {
            return ((int)PacketError.DivineDragonCannotReopenLowGrade, true, null, bag);
        }

        var payError = await PayOpenCostAsync(characterId, tier, itemUseId, bag);
        if (payError != 0)
        {
            return (payError, reopen, null, bag);
        }

        var level = RollOpenLevel(tier, holeId);
        var rolledOptions = options.Roll(tier.Long("Open_RandomOptionGroupId"), 1);

        var kind = reopen ? ContentKinds.DivineUndecided : ContentKinds.DivineDragon;
        var target = await progress.GetAsync(characterId, kind, holeId);
        target.Value = tier.Int("NeedItemGrade");
        target.Value2 = Math.Max(1, level);
        target.Time = tierId;
        target.Data = RandomOptionService.Encode(rolledOptions);
        ContentProgressService.Touch(target);
        await playData.TrackAsync(null, characterId, PlayDataEvents.DragonArtifactInherited(tier.Int("NeedItemGrade")));
        await rewards.SaveAsync();

        return (0, reopen, View(target), bag);
    }

    /// <summary>Re-roll a hole's options (paying its level's change cost) into the undecided slot.</summary>
    public async Task<(int Result, _divine_dragon_info? Info, RewardBag Bag)> ChangeAsync(long characterId, int hole)
    {
        var bag = new RewardBag();

        var current = await progress.FindAsync(characterId, ContentKinds.DivineDragon, hole);
        if (current is null || current.Value2 == 0)
        {
            return ((int)PacketError.DivineDragonNotExistHole, null, bag);
        }

        if (await UndecidedAsync(characterId) is not null)
        {
            return ((int)PacketError.DivineDragonExistUnappliedOption, null, bag);
        }

        var tier = data.Table("DIVINE_DRAGON").Find("UniqueId", current.Time);
        if (tier is null)
        {
            return ((int)PacketError.DivineDragonWrongTid, null, bag);
        }

        var cost = data.Table("DIVINE_DRAGON_OPTION")
            .Where("HoleId", hole)
            .FirstOrDefault(row => row.Int("Open_Value") == current.Value2);

        if (cost is not null)
        {
            var payError = await PayChangeCostAsync(characterId, cost, bag);
            if (payError != 0)
            {
                return (payError, null, bag);
            }
        }

        var optionCount = Math.Max(1, RandomOptionService.Decode(current.Data).Count);
        var rolledOptions = options.Roll(tier.Long("Change_RandomOptionGroupId"), optionCount);

        var undecided = await progress.GetAsync(characterId, ContentKinds.DivineUndecided, hole);
        undecided.Value = current.Value;
        undecided.Value2 = current.Value2;
        undecided.Time = current.Time;
        undecided.Data = RandomOptionService.Encode(rolledOptions);
        ContentProgressService.Touch(undecided);
        await playData.TrackAsync(null, characterId, PlayDataEvents.DragonArtifactEnhanced((int)current.Value));
        await rewards.SaveAsync();

        return (0, View(undecided), bag);
    }

    /// <summary>Apply (accept) or discard the undecided result.</summary>
    public async Task<(int Result, _divine_dragon_info? Info)> AcceptAsync(long characterId, bool accept)
    {
        var undecided = await UndecidedAsync(characterId);
        if (undecided is null)
        {
            return ((int)PacketError.DivineDragonNotExistUnappliedOption, null);
        }

        var hole = await progress.GetAsync(characterId, ContentKinds.DivineDragon, undecided.Key);

        if (accept)
        {
            hole.Value = undecided.Value;
            hole.Value2 = undecided.Value2;
            hole.Time = undecided.Time;
            hole.Data = undecided.Data;
            ContentProgressService.Touch(hole);
        }

        undecided.Value2 = 0;
        undecided.Data = "";
        ContentProgressService.Touch(undecided);
        await progress.SaveAsync();

        return (0, View(hole));
    }

    /// <summary>Pays the tier's cost and its material (or the replacement material when that was chosen). 0 = paid.</summary>
    private async Task<int> PayOpenCostAsync(long characterId, CsvRow tier, uint itemUseId, RewardBag bag)
    {
        if (!await rewards.SpendAsync(characterId, tier.Long("NeedCostId"), tier.Long("NeedCostCount"), bag))
        {
            return (int)PacketError.DivineDragonNotEnoughCost;
        }

        var useReplacement = itemUseId != 0 && itemUseId == tier.Long("NeedReplaceItemUseId");
        var material = useReplacement ? tier.Long("NeedReplaceItemUseId") : tier.Long("NeedItemUseId");
        var materialCount = useReplacement ? tier.Long("NeedReplaceItemCount") : tier.Long("NeedItemCount");

        if (!await rewards.SpendAsync(characterId, material, materialCount, bag))
        {
            return (int)PacketError.DivineDragonNotEnoughItemCount;
        }

        return 0;
    }

    /// <summary>Hole level rolled from the tier's open group, kept inside the tier's range.</summary>
    private int RollOpenLevel(CsvRow tier, int holeId)
    {
        var levels = data.Table("DIVINE_DRAGON_OPTION")
            .Where("HoleId", holeId)
            .Where(row => row.Int("Open_GroupId") == tier.Int("Open_GroupId"))
            .ToList();

        var picked = RewardService.Pick(levels, row => row.Long("Open_Rate"));
        var minimum = tier.Int("Open_Min");
        var maximum = Math.Max(minimum, tier.Int("Open_Max"));

        return Math.Clamp(picked?.Int("Open_Value") ?? minimum, minimum, maximum);
    }

    private async Task<int> PayChangeCostAsync(long characterId, CsvRow cost, RewardBag bag)
    {
        for (var slot = 1; slot <= ChangeCostSlots; slot++)
        {
            var paid = await rewards.SpendAsync(
                characterId,
                cost.Long($"ChangeNeedCostId0{slot}"),
                cost.Long($"ChangeNeedCostCount0{slot}"),
                bag);

            if (!paid)
            {
                return (int)PacketError.DivineDragonNotEnoughCost;
            }
        }

        if (!await rewards.SpendAsync(characterId, cost.Long("ChangeNeedUseId"), cost.Long("ChangeNeedItemCount"), bag))
        {
            return (int)PacketError.DivineDragonNotEnoughItemCount;
        }

        return 0;
    }
}
