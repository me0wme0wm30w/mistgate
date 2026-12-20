using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Domain.Characters;
using Mistgate.Game.Achievements;
using Mistgate.Game.Buffs;
using Mistgate.Game.Quests;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Stats;

/// <summary>
/// Computes a character's stats from the live tables and pushes them to the client. Sources are collected by
/// <see cref="CharacterStatSources"/> (base LEVEL/CLASS, worn gear with smelting/refine/options/holes/jewels/sets, item
/// decks, pets, costumes, force/blood, mastery, potential, holy stuff, dragon bless, vehicles, scripture hall, heaven and
/// closed training, holy puzzle, divine dragon, item collections, guild develop), active buffs (Game.Buffs) plus granted skill passives
/// (SKILL_PASSIVE; always-on ones folded in, triggered ones exposed on <see cref="CharacterStats.ConditionalPassives"/>).
/// Final values follow STATUS_CALCULATE (CalculateType 1: Add * (10000 + Ratio) / 10000, clamped to ResultMIN/MAX and
/// STATUS_LIMIT); CLASS.IgnoreStatus stats are dropped. Combat point = sum(final * COMBATPOINT weight / 10000) + skill,
/// passive (SKILL_PASSIVE_BATTLEPOINT), pet skill, magic orb, holy stuff and holy puzzle points.
/// Call after the caller's changes are saved (the computation reads the database).
/// </summary>
public sealed class CharacterStatsService(GameDbContext db, StatTableRegistry tables, WorldService world, VitalsRegenRegistry regen,
    BuffRegistry buffs, PlayDataService playData, ILogger<CharacterStatsService> log)
{
    private const long RatioScale = 10000;
    private const int RatioCalculateType = 1;

    /// <summary>Untexted CastingCondition values already logged (once per value per process).</summary>
    private static readonly ConcurrentDictionary<int, byte> UnknownConditions = new();

    /// <summary>Compute the stats of a character (null when it does not exist).</summary>
    public async Task<CharacterStats?> ComputeAsync(long characterId)
    {
        var character = await CharacterAsync(characterId);

        return character is null ? null : await ComputeAsync(character);
    }

    public async Task<CharacterStats> ComputeAsync(Character character)
    {
        var accumulator = new StatAccumulator();
        await new CharacterStatSources(db, tables).CollectAsync(character, accumulator);

        // Active buffs: their status effects times stacks, plus the passives the buffs grant.
        buffs.CollectStats(character.Id, accumulator);

        var conditional = ApplyPassives(accumulator);

        var finalStats = Finalize(accumulator.Raw, character.ClassId);
        var weightedPoints = finalStats.Sum(stat => stat.Value * tables.CombatPointWeight(stat.Key, character.ClassId) / RatioScale);
        var combatPoint = accumulator.BonusCombatPoint + weightedPoints;

        var result = new CharacterStats(
            character.ClassId,
            character.Level,
            finalStats,
            (int)Math.Clamp(combatPoint, 0, int.MaxValue))
        {
            ConditionalPassives = conditional,
            Passives = new Dictionary<int, int>(accumulator.Passives),
        };
        buffs.RememberStats(character.Id, result);

        return result;
    }

    /// <summary>Wire form of a stat set (_stat_info {attribute_type = STATUS id, attribute_value}).</summary>
    public static IEnumerable<_stat_info> StatInfos(CharacterStats stats)
    {
        return stats.All
            .Where(stat => stat.Value != 0)
            .OrderBy(stat => stat.Key)
            .Select(stat => new _stat_info
            {
                AttributeType = stat.Key,
                AttributeValue = (int)Math.Clamp(stat.Value, int.MinValue, int.MaxValue),
            });
    }

    /// <summary>
    /// Recompute, persist Character.CombatPoint, clamp current HP/MP/vigor to the new maxima (or fill them when
    /// <paramref name="fillVitals"/>), update the live world entity; no stat packet is sent. Used by the login burst. A new
    /// highest power reaches the power play-data counter (a power not above the counter changes nothing).
    /// </summary>
    public async Task<CharacterStats?> RefreshAsync(long characterId, bool fillVitals = false)
    {
        var character = await CharacterAsync(characterId);
        if (character is null)
        {
            return null;
        }

        var stats = await ComputeAsync(character);
        character.CombatPoint = stats.CombatPoint;

        // Live HP (combat, regen), live mana and live rage are authoritative over the stored values.
        var live = world.Find(characterId);
        if (live is not null)
        {
            character.Vitals.Hp = live.Hp;
        }

        if (regen.Find(characterId) is { } entry)
        {
            character.Vitals.Mana = entry.Mana;
            character.Vitals.Rage = entry.Rage;
        }

        if (fillVitals)
        {
            character.Vitals.Hp = stats.MaxHp;
            character.Vitals.Mana = stats.MaxMana;
            character.Vitals.Vigor = Math.Max(character.Vitals.Vigor, stats.MaxVigor);
        }

        ClampVitals(character, stats);

        await playData.TrackAsync(null, characterId, PlayDataEvents.PowerReached(), stats.CombatPoint);
        await db.SaveChangesAsync();

        if (live is not null)
        {
            live.MaxHp = stats.MaxHp;
            if (fillVitals)
            {
                live.SetHp(stats.MaxHp);
            }
            else
            {
                live.CapHp(stats.MaxHp);
            }

            live.CombatPoint = stats.CombatPoint;
        }

        // the rage rule depends on where the character stands (Dead Valley has its own)
        var stageId = live?.StageId ?? character.Location.StageId;
        regen.Update(characterId, stats, character.Vitals.Mana, character.Vitals.Vigor, character.Vitals.Rage, stageId);

        return stats;
    }

    /// <summary>
    /// Recompute and push GAME_CLIENT_CHANGE_STAT (combat point + all stats) to the character's client. Call after
    /// equip/unequip, enhancement, force/mastery growth, level up... (after saving). Sends to the character's own
    /// session: <paramref name="ctx"/>'s when it belongs to that character, otherwise the one found in the world.
    /// </summary>
    public async Task<CharacterStats?> PushAsync(PacketContext? ctx, long characterId) => await PushAsync(ctx, characterId, false);

    /// <remarks>
    /// When the maxima moved (or the vitals were refilled) the new HP / mana and their maxima follow as CHANGE_INFO to the
    /// character and its observers: CHANGE_STAT alone leaves the bars on the old values. A background caller passes no
    /// <paramref name="ctx"/>; the level quests are then left to the next request-driven push.
    /// </remarks>
    public async Task<CharacterStats?> PushAsync(PacketContext? ctx, long characterId, bool fillVitals)
    {
        var maximaBefore = Maxima(characterId);
        var stats = await RefreshAsync(characterId, fillVitals);
        if (stats is null)
        {
            return null;
        }

        var message = new GAME_CLIENT_CHANGE_STAT { Combatpoint = stats.CombatPoint };
        message.StatInfos.AddRange(StatInfos(stats));

        if (SessionOf(ctx, characterId) is { } session)
        {
            await session.SendAsync((ushort)PacketType.GameClientChangeStat, message.ToByteArray());
        }

        if (world.Find(characterId) is { } live && (fillVitals || Maxima(characterId) != maximaBefore))
        {
            await regen.PushAsync(live);
        }

        // Level and combat-point quests complete server-side whenever either changes. Resolved from the request scope
        // because QuestService depends on this service through ProgressionService.
        if (ctx is not null)
        {
            await ctx.Services.GetRequiredService<QuestService>().CheckLevelMissionsAsync(ctx, characterId);
        }

        return stats;
    }

    /// <summary>The live max HP and max mana of an online character (zeros when unknown).</summary>
    private (int MaxHp, int MaxMana) Maxima(long characterId) =>
        (world.Find(characterId)?.MaxHp ?? 0, regen.Find(characterId)?.MaxMana ?? 0);

    /// <summary>The live session of a character: the context's when it is that character, else the world's.</summary>
    public Session? SessionOf(PacketContext? ctx, long characterId)
    {
        if (ctx is not null && ctx.Session.CharacterId == characterId)
        {
            return ctx.Session;
        }

        return world.Find(characterId)?.Session;
    }

    /// <summary>
    /// Granted passives: always-on ones (no type, no casting condition) fold into the totals; every triggered one (on attack,
    /// on hit, target HP threshold...) is returned for combat as a <see cref="ConditionalPassive"/>.
    /// </summary>
    private List<ConditionalPassive> ApplyPassives(StatAccumulator accumulator)
    {
        var conditional = new List<ConditionalPassive>();

        foreach (var (passiveId, grantedLevel) in accumulator.Passives)
        {
            if (tables.PassiveRow(passiveId) is not { } passive)
            {
                continue;
            }

            var maxLevel = passive.Int("PassiveMaxLv");
            var level = maxLevel > 0 ? Math.Min(grantedLevel, maxLevel) : grantedLevel;
            accumulator.BonusCombatPoint += tables.PassiveBattlePoint(passiveId, level);

            if (PassiveRows.IsAlwaysOn(passive))
            {
                accumulator.Add(PassiveRows.Effects(passive, level));
            }
            else
            {
                conditional.Add(Conditional(passive, passiveId, level));
            }
        }

        return conditional;
    }

    /// <summary>A triggered passive at its level; a casting condition without known behavior is logged once.</summary>
    private ConditionalPassive Conditional(CsvRow passive, int passiveId, int level)
    {
        var condition = passive.Int("CastingCondition");
        if (!Enum.IsDefined(typeof(PassiveCondition), condition) && UnknownConditions.TryAdd(condition, 0))
        {
            log.LogDebug("stats: SKILL_PASSIVE {Id} has untexted CastingCondition {Cond}; not handled", passiveId, condition);
        }

        return PassiveRows.Triggered(passive, passiveId, level);
    }

    private Dictionary<int, long> Finalize(Dictionary<int, long> raw, int classId)
    {
        var folded = tables.FoldedRatios;
        var finalStats = new Dictionary<int, long>();

        foreach (var (statId, rawValue) in raw)
        {
            if (folded.Contains(statId))
            {
                continue;
            }

            finalStats[statId] = FinalValue(statId, rawValue, raw);
        }

        foreach (var ignoredId in tables.IgnoredStatus(classId))
        {
            finalStats.Remove(ignoredId);
        }

        return finalStats;
    }

    private long FinalValue(int statId, long value, Dictionary<int, long> raw)
    {
        if (tables.Calc.TryGetValue(statId, out var rule))
        {
            if (rule.CalculateType == RatioCalculateType && rule.RatioId > 0 && rule.RatioId != statId)
            {
                value = value * (RatioScale + raw.GetValueOrDefault(rule.RatioId)) / RatioScale;
            }

            if (rule.Max > rule.Min)
            {
                value = Math.Clamp(value, rule.Min, rule.Max);
            }
        }

        if (tables.Limits.TryGetValue(statId, out var limit) && limit.Max > limit.Min)
        {
            value = Math.Clamp(value, limit.Min, limit.Max);
        }

        return value;
    }

    private static void ClampVitals(Character character, CharacterStats stats)
    {
        character.Vitals.Hp = Math.Clamp(character.Vitals.Hp, 0, stats.MaxHp);
        character.Vitals.Mana = Math.Clamp(character.Vitals.Mana, 0, stats.MaxMana);

        if (stats.MaxVigor > 0)
        {
            character.Vitals.Vigor = Math.Clamp(character.Vitals.Vigor, 0, stats.MaxVigor);
        }
    }

    private async Task<Character?> CharacterAsync(long id)
    {
        return db.Characters.Local.FirstOrDefault(character => character.Id == id)
            ?? await db.Characters.FirstOrDefaultAsync(character => character.Id == id && character.DeletedAt == null);
    }
}
