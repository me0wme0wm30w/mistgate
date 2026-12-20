using Mistgate.Config;
using Mistgate.Game.Buffs;
using Mistgate.Game.Characters;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Rewards;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Combat.Kills;

/// <summary>
/// EXP of a monster kill (handed to <see cref="ProgressionService"/>, which handles level-ups). Alone the killer gets the
/// monster's full EXP; in a party the total gets the party bonus and is split by level (member level / sum of levels).
/// Each share then gets the member's hunt EXP ratio, the level-gap penalty and the EXP booster. The operator EXP rate
/// (ServerConfig.ExpRatePercent, 100 = official) scales the monster's EXP first.
/// </summary>
public sealed class KillExpService(
    GameTables data,
    BuffRegistry buffs,
    CharacterStatsService stats,
    ExpBoosterRegistry booster,
    ProgressionService progression,
    ZoneLootRegistry received,
    ServerConfig config)
{
    private const long PercentScale = 100;

    /// <summary>Ratios and penalties are in 1/10000.</summary>
    private const int RatioScale = 10000;

    private const long ExpPerLevelFallback = 5L;

    public async Task ShareAsync(PacketContext ctx, PlayerEntity killer, MonsterEntity monster, IReadOnlyList<PlayerEntity> sharers)
    {
        var baseExp = monster.Template.Exp > 0
            ? monster.Template.Exp
            : Math.Max(1, monster.Template.Level * ExpPerLevelFallback);

        var total = baseExp * Math.Max(0, config.ExpRatePercent) / PercentScale;
        if (total <= 0)
        {
            return;
        }

        if (sharers.Count > 1)
        {
            total = total * (RatioScale + buffs.Data.PartyBonus(sharers.Count)) / RatioScale;
        }

        var levelSum = Math.Max(1, sharers.Sum(sharer => Math.Max(1, sharer.Level)));

        foreach (var sharer in sharers)
        {
            var share = sharers.Count == 1 ? total : Math.Max(1, total * Math.Max(1, sharer.Level) / levelSum);
            var huntRatio = await HuntExpRatioAsync(sharer, killer.CharacterId);

            var exp = Math.Max(1, share * (RatioScale + huntRatio) / RatioScale);
            exp = Math.Max(1, exp * (RatioScale - LevelGapPenalty(sharer.Level, monster.Template.Level)) / RatioScale);

            var bonus = await booster.OnKillAsync(sharer.CharacterId, exp);
            await progression.AddExpAsync(ctx, sharer.CharacterId, exp + bonus, bonus);
            received.AddExp(sharer.CharacterId, sharer.ZoneUid, exp + bonus);
        }
    }

    /// <summary>The killer's stats are computed fresh; other sharers use their last known stats when there are any.</summary>
    private async Task<long> HuntExpRatioAsync(PlayerEntity sharer, long killerId)
    {
        var sharerStats = sharer.CharacterId == killerId
            ? await stats.ComputeAsync(killerId)
            : buffs.LastStats(sharer.CharacterId) ?? await stats.ComputeAsync(sharer.CharacterId);

        return sharerStats?.Get(StatusId.RatioHuntExp) ?? 0;
    }

    /// <summary>Beyond a free level gap to the monster, each further level costs a share of the EXP, up to a cap.</summary>
    private int LevelGapPenalty(int playerLevel, int monsterLevel)
    {
        if (monsterLevel <= 0 || data.Table("EXP_PENALTY").Rows.FirstOrDefault() is not { } penalty)
        {
            return 0;
        }

        var levelsOver = Math.Abs(playerLevel - monsterLevel) - penalty.Int("LevelGap");
        if (levelsOver <= 0)
        {
            return 0;
        }

        var cap = Math.Max(0, penalty.Int("EXPPenaltyLimit"));

        return Math.Clamp(levelsOver * penalty.Int("EXPPenaltyPer"), 0, cap);
    }
}
