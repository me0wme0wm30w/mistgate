using Microsoft.EntityFrameworkCore;
using Mistgate.Game.Buffs;
using Mistgate.Game.Objects;
using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// PK_STEAL: a death on a stage with a steal group (from DeathPenalty_Steal_ReqLv, not during the no-drop state) rolls the
/// victim's grade row: money MoneyId with StealProbability (per 10000), StealMinCount..StealMaxCount x LevelParam / 100
/// of it; and for each of the two item slots with DropItemProbability a random bag stack of DropItemType / SubType and
/// grade DropItemGradeMin..Max, losing DropItemRatioMin..Max / 10000 of it (at least one). What is lost goes into a
/// DropItemGenObject drop object at the victim's feet (<see cref="DeathDrop"/>: owned by the killer of a player kill, else
/// by the victim) and the victim gets the no-drop state. The losses are shown on GAME_CLIENT_DIE.
/// </summary>
public sealed class DeathStealService(
    GameDbContext db,
    GameTables data,
    RewardService rewards,
    DeathPenaltyRulesRegistry rules,
    BuffRegistry buffs,
    WorldObjectRegistry objects)
{
    private const int ItemSlots = 2;
    private const double PerTenThousand = 10000.0;

    public async Task StealAsync(Zone zone, PlayerEntity victim, PlayerEntity? killer, StageDeathRule stage, _packet_game_client_die die)
    {
        var key = BuffRegistry.Player(victim.CharacterId);
        if (!stage.Steals || victim.Level < rules.StealRequiredLevel || (rules.NoDropBuffId > 0 && buffs.Has(key, rules.NoDropBuffId)))
        {
            return;
        }

        if (rules.StealRow(stage, victim.PkGrade) is not { } row)
        {
            return;
        }

        var bag = new RewardBag();
        var goods = new List<(int Id, long Count)>();

        await StealMoneyAsync(victim.CharacterId, row, bag, goods);

        for (var slot = 1; slot <= ItemSlots; slot++)
        {
            await StealItemAsync(victim.CharacterId, row, slot, bag, goods);
        }

        if (goods.Count == 0)
        {
            return;
        }

        await rewards.SaveAsync();

        die.Costinfo = bag.FirstCost;
        die.StealItemInfoList.AddRange(bag.StackViews);

        if (rules.NoDropBuffId > 0)
        {
            await buffs.AttachAsync(key, rules.NoDropBuffId, roll: false);
        }

        await DropAsync(zone, victim, killer, row.Int("DropItemGenObject"), goods);
    }

    private async Task StealMoneyAsync(long characterId, CsvRow row, RewardBag bag, List<(int Id, long Count)> goods)
    {
        var moneyId = row.Int("MoneyId");
        if (moneyId <= 0 || !Rolls(row.Int("StealProbability")))
        {
            return;
        }

        var min = row.Long("StealMinCount");
        var max = Math.Max(min, row.Long("StealMaxCount"));
        var amount = Random.Shared.NextInt64(min, max + 1) * Math.Max(1, row.Long("LevelParam")) / 100;
        var taken = Math.Min(amount, await rewards.BalanceAsync(characterId, moneyId));

        if (taken > 0 && await rewards.SpendAsync(characterId, moneyId, taken, bag))
        {
            goods.Add((moneyId, taken));
        }
    }

    private async Task StealItemAsync(long characterId, CsvRow row, int slot, RewardBag bag, List<(int Id, long Count)> goods)
    {
        var suffix = $"{slot:00}";
        if (!Rolls(row.Int($"DropItemProbability{suffix}")))
        {
            return;
        }

        var mainType = row.Int($"DropItemType{suffix}");
        var subType = row.Int($"DropItemSubType{suffix}");
        var gradeMin = row.Int($"DropItemGradeMin{suffix}");
        var gradeMax = row.Int($"DropItemGradeMax{suffix}");

        var stacks = await db.Items
            .Where(item => item.CharacterId == characterId && !item.IsEquipped && !item.IsLocked)
            .ToListAsync();
        var candidates = stacks
            .Where(item => data.Table("ITEM").Find("ItemId", item.ItemIndex) is { } def
                           && def.Int("MainType") == mainType
                           && def.Int("SubType") == subType
                           && def.Int("Grade") >= gradeMin
                           && def.Int("Grade") <= gradeMax)
            .ToList();

        if (candidates.Count == 0)
        {
            return;
        }

        var stack = candidates[Random.Shared.Next(candidates.Count)];
        var ratioMin = row.Int($"DropItemRatioMin{suffix}");
        var ratio = Random.Shared.Next(ratioMin, Math.Max(ratioMin, row.Int($"DropItemRatioMax{suffix}")) + 1);
        var count = (int)Math.Clamp(stack.StackCount * ratio / (long)PerTenThousand, 1, stack.StackCount);

        if (await rewards.SpendUidAsync(characterId, stack.Id, count, bag))
        {
            goods.Add((stack.ItemIndex, count));
        }
    }

    private async Task DropAsync(Zone zone, PlayerEntity victim, PlayerEntity? killer, int objectId, List<(int Id, long Count)> goods)
    {
        var now = DateTime.UtcNow;
        var drop = new DeathDrop(
            killer?.CharacterId ?? victim.CharacterId,
            now + rules.DropProtection,
            now + rules.DropLifetime,
            goods);

        if (objects.PlaceDrop(zone, objectId, victim.Position, drop) is { } placed)
        {
            await AoiVisibility.RefreshEntityAsync(zone, placed);
        }
    }

    private static bool Rolls(int perTenThousand) =>
        perTenThousand >= PerTenThousand || Random.Shared.NextDouble() * PerTenThousand < perTenThousand;
}
