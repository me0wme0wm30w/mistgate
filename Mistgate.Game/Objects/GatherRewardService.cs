using Mistgate.Game.Combat.Kills;
using Mistgate.Game.Costs;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.GameData;

namespace Mistgate.Game.Objects;

/// <summary>
/// What a finished gather on a world object gives: the object's FixedDropItemId plus one DROP_ITEM roll of its DropItemId
/// (energy capped at the LEVEL.MeditationMaxSpirit storage limit), or for a death drop object the goods it holds by the
/// rules of <see cref="DeathDropRegistry"/>. Saved.
/// </summary>
public sealed class GatherRewardService(
    GameTables data,
    RewardService rewards,
    MonsterDropService monsterDrops,
    DeathDropRegistry deathDrops)
{
    /// <summary>Energy storage limit when the LEVEL table has none (the live data uses this value at every level).</summary>
    private const long DefaultEnergyCap = 5_000_000;

    /// <summary>LEVEL rows are keyed ClassId * this + level.</summary>
    private const int LevelRowClassFactor = 1000;

    /// <summary>Energy storage limit (LEVEL.MeditationMaxSpirit).</summary>
    public long EnergyCap(PlayerEntity player)
    {
        var levelRow = data.Table("LEVEL").Find(
            "RowId",
            player.ClassId * LevelRowClassFactor + Math.Max(1, player.Level));
        var cap = levelRow?.Long("MeditationMaxSpirit") ?? 0;

        return cap > 0 ? cap : DefaultEnergyCap;
    }

    public async Task<RewardBag> GrantAsync(PlayerEntity player, WorldObject target)
    {
        var characterId = player.CharacterId;
        if (target.Drop is { } drop)
        {
            return await deathDrops.ClaimAsync(characterId, drop, rewards);
        }

        var bag = new RewardBag();

        if (target.Def.FixedDropItemId > 0)
        {
            await rewards.GrantAsync(characterId, target.Def.FixedDropItemId, 1, bag, RewardService.TypeItem);
        }

        if (target.Def.DropItemId > 0)
        {
            var (costs, items) = monsterDrops.Roll(target.Def.DropItemId, player.ClassId, player.Level);

            foreach (var (moneyType, amount) in costs)
            {
                var granted = amount;
                if (moneyType == MoneyId.Energy)
                {
                    var room = EnergyCap(player) - await rewards.BalanceAsync(characterId, MoneyId.Energy);
                    granted = Math.Min(amount, Math.Max(0, room));
                }

                await rewards.GrantAsync(characterId, moneyType, granted, bag, RewardService.TypeMoney);
            }

            foreach (var (itemId, count) in items)
            {
                await rewards.GrantAsync(characterId, itemId, count, bag, RewardService.TypeItem);
            }
        }

        await rewards.SaveAsync();

        return bag;
    }
}
