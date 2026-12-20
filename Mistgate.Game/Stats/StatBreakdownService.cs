using Microsoft.EntityFrameworkCore;
using Mistgate.Game.Buffs;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Stats;

/// <summary>
/// Per-source split of a character's stats for the stat detail popup (CLIENT_GAME_STAT_CONTENTS_LIST): each requested
/// STATUS id comes back as one _stat_contents_info {stat_id, stat_contents_id = <see cref="StatSourceId"/>, stat_value}
/// per source that raises it. The sources are tagged by <see cref="CharacterStatSources"/> (and
/// <see cref="ItemStatSource"/>), buffs count as <see cref="StatSourceId.Buff"/>, and always-on passives (PassiveType 0,
/// no casting condition) go to the source that granted them. Each share is scaled by the stat's STATUS_CALCULATE ratio, as
/// the total is; clamps (ResultMIN/MAX, STATUS_LIMIT) are not split, and the client shows max(sum of rows, its own total)
/// anyway. Not attributed (no row): vehicles and vehicle gear (no STATUS_INFO row names mounts). Triggered passives are not
/// in the totals either (combat applies them), so they have no row.
/// </summary>
public sealed class StatBreakdownService(GameDbContext db, StatTableRegistry tables, BuffRegistry buffs)
{
    /// <summary>STATUS_CALCULATE ratios are out of this many.</summary>
    private const long RatioScale = 10000;

    /// <summary>STATUS_CALCULATE.CalculateType that scales a stat by another stat's ratio.</summary>
    private const int RatioCalculateType = 1;

    private const int PassiveAbilitySlots = 2;

    /// <summary>Rows for the requested STATUS ids (null when the character does not exist).</summary>
    public async Task<List<_stat_contents_info>?> RowsAsync(long characterId, IEnumerable<int> statusIds)
    {
        var shares = await SharesAsync(characterId);
        if (shares is null)
        {
            return null;
        }

        var (classId, raw, bySource) = shares.Value;
        var ignored = tables.IgnoredStatus(classId).ToHashSet();
        var rows = new List<_stat_contents_info>();

        foreach (var statusId in statusIds.Distinct().Where(id => !ignored.Contains(id)))
        {
            var scale = Scale(statusId, raw);

            var sourceRows = bySource
                .Where(entry => entry.Key.StatusId == statusId && entry.Key.Source > 0)
                .Select(entry => (entry.Key.Source, Value: entry.Value * scale / RatioScale))
                .Where(share => share.Value != 0)
                .OrderBy(share => share.Source)
                .Select(share => new _stat_contents_info
                {
                    StatId = statusId,
                    StatContentsId = share.Source,
                    StatValue = (int)Math.Clamp(share.Value, int.MinValue, int.MaxValue),
                });

            rows.AddRange(sourceRows);
        }

        return rows;
    }

    /// <summary>Raw per-source sums: the stat sources, active buffs and the always-on passives they grant.</summary>
    public async Task<(
        int ClassId,
        IReadOnlyDictionary<int, long> Raw,
        IReadOnlyDictionary<(int Source, int StatusId), long> BySource)?> SharesAsync(long characterId)
    {
        var character = await db.Characters
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == characterId && candidate.DeletedAt == null);

        if (character is null)
        {
            return null;
        }

        var accumulator = new StatAccumulator { BySource = [] };
        await new CharacterStatSources(db, tables).CollectAsync(character, accumulator);

        accumulator.Source = StatSourceId.Buff;
        buffs.CollectStats(character.Id, accumulator);

        foreach (var (passiveId, level) in accumulator.Passives.ToList())
        {
            AddAlwaysOnPassive(accumulator, passiveId, level);
        }

        return (character.ClassId, accumulator.Raw, accumulator.BySource!);
    }

    private long Scale(int statusId, IReadOnlyDictionary<int, long> raw)
    {
        var scalesByRatio = tables.Calc.TryGetValue(statusId, out var rule)
            && rule.CalculateType == RatioCalculateType
            && rule.RatioId > 0
            && rule.RatioId != statusId;

        return scalesByRatio ? RatioScale + raw.GetValueOrDefault(rule!.RatioId) : RatioScale;
    }

    /// <summary>Credits an always-on passive's abilities to the source that granted it.</summary>
    private void AddAlwaysOnPassive(StatAccumulator accumulator, int passiveId, int level)
    {
        var passive = tables.PassiveRow(passiveId);
        if (passive is null || passive.Int("PassiveType") != 0 || passive.Int("CastingCondition") != 0)
        {
            return;
        }

        var maxLevel = passive.Int("PassiveMaxLv");
        var effectiveLevel = maxLevel > 0 ? Math.Min(level, maxLevel) : level;

        accumulator.Source = accumulator.PassiveSources.GetValueOrDefault(passiveId);

        for (var slot = 1; slot <= PassiveAbilitySlots; slot++)
        {
            var baseValue = passive.Long($"AbilityValue_{slot}");
            var perLevel = passive.Long($"LevelUpAbilityValue_{slot}");

            accumulator.Add(passive.Int($"AbilityType_{slot}"), baseValue + perLevel * (effectiveLevel - 1));
        }
    }
}
