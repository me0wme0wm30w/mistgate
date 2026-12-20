using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Content;
using Mistgate.Domain.Costumes;
using Mistgate.Domain.Force;
using Mistgate.Domain.Growth;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Items;
using Mistgate.Domain.Mastery;
using Mistgate.Persistence;

namespace Mistgate.Game.Stats;

/// <summary>
/// Collects every persisted stat source of a character into a <see cref="StatAccumulator"/>. Each method names its tables;
/// values of growth tables are cumulative per level/grade, so only the current level's row counts. Each part sets
/// <see cref="StatAccumulator.Source"/> to its <see cref="StatSourceId"/> (vehicles stay unattributed, 0); the source is
/// 0 again when collection ends.
/// </summary>
public sealed class CharacterStatSources(GameDbContext db, StatTableRegistry tables)
{
    private const int MasteryCapStatusCount = 8;
    private const int CollectionItemSlotCount = 8;
    private const int CostumeAttributeCount = 2;
    private const int GuildDevelopAttributeCount = 2;

    /// <summary>GUILD_DEV_LEVEL attribute kind that raises the members' own stats.</summary>
    private const int GuildMemberStatusKind = 2;

    private readonly CharacterItemStats _items = new(db, tables, new ItemStatSource(tables));
    private readonly CharacterGrowthStats _growth = new(tables);
    private readonly CharacterContentStats _content = new(tables);

    public async Task CollectAsync(Character character, StatAccumulator accumulator)
    {
        accumulator.Source = StatSourceId.Level;
        AddBaseStats(character, accumulator);

        var growth = await db.Set<CharacterGrowth>()
            .AsNoTracking()
            .Where(row => row.CharacterId == character.Id)
            .ToListAsync();
        var bindings = await db.Set<CharacterSlotBinding>()
            .AsNoTracking()
            .Where(binding => binding.CharacterId == character.Id)
            .ToListAsync();
        var content = await db.Set<ContentProgress>()
            .AsNoTracking()
            .Where(progress => progress.CharacterId == character.Id)
            .ToListAsync();

        var equippedSlots = await _items.CollectAsync(character, growth, bindings, accumulator);

        accumulator.Source = StatSourceId.Skill;
        await SkillsAsync(character, accumulator);
        await ForceAndMasteryAsync(character, growth, accumulator);
        _growth.Collect(character, growth, equippedSlots, accumulator);
        _content.Collect(character, content, accumulator);

        accumulator.Source = StatSourceId.Codex;
        await CollectionsAsync(character, accumulator);

        accumulator.Source = StatSourceId.Wearable;
        await CostumesAsync(character, accumulator);

        accumulator.Source = StatSourceId.ClanTech;
        await GuildAsync(character, accumulator);

        accumulator.Source = 0;
    }

    /// <summary>Base stats: the LEVEL row plus the CLASS constants.</summary>
    private void AddBaseStats(Character character, StatAccumulator accumulator)
    {
        if (tables.LevelRow(character.ClassId, character.Level) is { } levelRow)
        {
            foreach (var (column, statusId) in StatTableRegistry.LevelColumns)
            {
                accumulator.Add(statusId, levelRow.Long(column));
            }
        }

        if (tables.ClassRow(character.ClassId) is { } classRow)
        {
            foreach (var (column, statusId) in StatTableRegistry.ClassColumns)
            {
                accumulator.Add(statusId, classRow.Long(column));
            }
        }
    }

    /// <summary>SKILL combat point, AutoLearnPassive and SKILL_SPECIAL_ABILITY passives by skill level.</summary>
    private async Task SkillsAsync(Character character, StatAccumulator accumulator)
    {
        var skills = await db.Skills.AsNoTracking().Where(skill => skill.CharacterId == character.Id).ToListAsync();

        foreach (var skill in skills)
        {
            accumulator.BonusCombatPoint += tables.SkillCombatPoint(skill.SkillIndex, skill.SkillLevel);

            if (tables.SkillRow(skill.SkillIndex) is { } skillRow)
            {
                foreach (var passiveId in StatTableRegistry.IdList(skillRow["AutoLearnPassive"]))
                {
                    accumulator.AddPassive(passiveId, skill.SkillLevel);
                }
            }

            foreach (var ability in tables.Match("SKILL_SPECIAL_ABILITY", ("SkillId", skill.SkillIndex)))
            {
                int maxLevel = ability.Int("SkillMaxLv");
                bool inRange = skill.SkillLevel >= ability.Int("SkillMinLv")
                               && (maxLevel == 0 || skill.SkillLevel <= maxLevel);
                if (!inRange)
                {
                    continue;
                }

                foreach (var passiveId in StatTableRegistry.IdList(ability["Passive"]))
                {
                    accumulator.AddPassive(passiveId, 1);
                }
            }
        }
    }

    /// <summary>
    /// Force (CHARACTER_FORCE_LEVEL), blood (CHARACTER_FORCE_BLOOD) and mastery (CHARACTER_MASTERY + _LEVEL_LIMIT).
    /// </summary>
    private async Task ForceAndMasteryAsync(Character character, List<CharacterGrowth> growth, StatAccumulator accumulator)
    {
        accumulator.Source = StatSourceId.InnerForce;
        await AddForceAsync(character, accumulator);

        accumulator.Source = StatSourceId.Constitution;
        var masteries = await db.Set<CharacterMastery>()
            .AsNoTracking()
            .Where(mastery => mastery.CharacterId == character.Id)
            .ToListAsync();

        foreach (var mastery in masteries)
        {
            accumulator.Add(tables.MasteryAttributes(character.ClassId, mastery.SlotIndex, mastery.MasteryCount));
        }

        var masteryLimit = growth.FirstOrDefault(row => row.Kind == GrowthKind.MasteryLimit);
        int limitGrade = Math.Max(1, masteryLimit?.Grade ?? 1);
        var limitRow = tables.First(
            "CHARACTER_MASTERY_LEVEL_LIMIT",
            ("ClassID", character.ClassId),
            ("StepGrade", limitGrade));

        accumulator.Add(StatTableRegistry.Pairs(
            limitRow,
            "CapStepStatus{0}",
            "CapStepStatus{0}Value",
            MasteryCapStatusCount));
    }

    private async Task AddForceAsync(Character character, StatAccumulator accumulator)
    {
        var forces = await db.Set<CharacterForce>()
            .AsNoTracking()
            .Where(force => force.CharacterId == character.Id)
            .ToListAsync();

        foreach (var force in forces)
        {
            accumulator.Add(tables.ForceAttributes(force.ForceId, force.Level));
        }

        var bloods = await db.Set<CharacterForceBlood>()
            .AsNoTracking()
            .Where(blood => blood.CharacterId == character.Id && blood.Level > 0)
            .ToListAsync();

        foreach (var blood in bloods)
        {
            var panel = tables.First("CHARACTER_FORCE", ("ForcePanelID", blood.ForceId));
            int bloodSetId = panel?.Int("BloodSetID") ?? 0;

            var bloodRow = tables.First("CHARACTER_FORCE_BLOOD", ("BloodSetID", bloodSetId), ("BloodLevel", blood.Level));
            if (bloodRow is null)
            {
                continue;
            }

            accumulator.Add(
                bloodRow.Int($"Blood{blood.BloodSlotId}_AttributeType"),
                bloodRow.Long($"Blood{blood.BloodSlotId}_AttributeValue"));
        }
    }

    /// <summary>ITEM_COLLECTION: completed collections give EffectAttributeType/Value.</summary>
    private async Task CollectionsAsync(Character character, StatAccumulator accumulator)
    {
        var entries = await db.Set<ItemCollectionEntry>()
            .AsNoTracking()
            .Where(entry => entry.CharacterId == character.Id)
            .ToListAsync();

        foreach (var collection in entries.GroupBy(entry => entry.CollectionId))
        {
            if (tables.First("ITEM_COLLECTION", ("CollectionId", collection.Key)) is not { } definition)
            {
                continue;
            }

            int classId = definition.Int("ClassId");
            if (classId > 0 && classId != character.ClassId)
            {
                continue;
            }

            var filledSlots = collection.Select(entry => entry.Slot).ToHashSet();
            bool complete = Enumerable.Range(1, CollectionItemSlotCount)
                .Where(slot => definition.Int($"ItemUseId{slot:00}") > 0)
                .All(filledSlots.Contains);

            if (complete)
            {
                accumulator.Add(definition.Int("EffectAttributeType"), definition.Long("EffectAttributeValue"));
            }
        }
    }

    /// <summary>COSTUME: owned costumes give Attribute01/02 (possession effect).</summary>
    private async Task CostumesAsync(Character character, StatAccumulator accumulator)
    {
        var ownedCostumeIds = await db.Set<CharacterCostume>()
            .AsNoTracking()
            .Where(costume => costume.CharacterId == character.Id)
            .Select(costume => costume.CostumeId)
            .ToListAsync();

        foreach (var costumeId in ownedCostumeIds.Distinct())
        {
            var costumeRow = tables.First("COSTUME", ("CostumeId", costumeId));
            accumulator.Add(StatTableRegistry.Pairs(
                costumeRow,
                "Attribute{0:00}Type",
                "Attribute{0:00}Value",
                CostumeAttributeCount));
        }
    }

    /// <summary>Guild develop: GUILD_DEV_LEVEL member-status attributes at the guild's develop level.</summary>
    private async Task GuildAsync(Character character, StatAccumulator accumulator)
    {
        var member = await db.Set<GuildMember>()
            .AsNoTracking()
            .FirstOrDefaultAsync(guildMember => guildMember.CharacterId == character.Id);
        if (member is null)
        {
            return;
        }

        var developments = await db.Set<GuildDevelop>()
            .AsNoTracking()
            .Where(develop => develop.GuildId == member.GuildId && develop.Level > 0)
            .ToListAsync();

        foreach (var develop in developments)
        {
            if (tables.First("GUILD_DEV_LEVEL", ("DevId", develop.DevId), ("Level", develop.Level)) is not { } row)
            {
                continue;
            }

            for (var n = 1; n <= GuildDevelopAttributeCount; n++)
            {
                if (row.Int($"Attribute{n}_Kind") == GuildMemberStatusKind)
                {
                    accumulator.Add(row.Int($"Attribute{n}_Type"), row.Long($"Attribute{n}_Value"));
                }
            }
        }
    }
}
