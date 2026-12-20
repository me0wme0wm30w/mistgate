using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Items;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Items.Enhancement;

/// <summary>
/// Option change flows (a change rolls a candidate, a get shows it, a decide keeps or drops it). Candidates are kept as
/// <see cref="PendingItemReroll"/>; kept results land in the item's RandomOptions or its <see cref="ItemExtraOption"/> rows.
/// Rolls use the item's ITEM_ATTRIBUTE groups: ITEM_OPTION_RANDOM (+ ITEM_OPTION values), ITEM_PASSIVE_RANDOM,
/// ITEM_HOLE_OPTION_RANDOM, ITEM_MAGICORB_OPTION_GROUP.
/// </summary>
public sealed class RerollService(GameDbContext db, ItemOpsService itemOps)
{
    private const int MaxRandomOptions = 6;
    private const int MaxOptionRollAttempts = 50;
    private const int OptionGrades = 10;
    private const int MaxOptionGradeColumn = 50;
    private const int MaxRandomPassives = 4;
    private const int PassiveLevelColumns = 5;
    private const int FallbackPassiveRows = 20;
    private const int FallbackHoleRows = 30;
    private const int MagicOrbOptionSlots = 4;
    private const int MaxMagicOrbLevel = 15;

    private static readonly string[] MagicOrbGrades = ["C", "B", "A", "S"];

    private DbSet<PendingItemReroll> Pending => db.Set<PendingItemReroll>();

    private DbSet<ItemExtraOption> Extras => db.Set<ItemExtraOption>();

    public Task<PendingItemReroll?> PendingAsync(long characterId, RerollKind kind)
    {
        return Pending.FirstOrDefaultAsync(pending => pending.CharacterId == characterId && pending.Kind == kind);
    }

    public async Task SetPendingAsync(
        long characterId,
        RerollKind kind,
        long itemUid,
        string payload,
        bool special = false)
    {
        var pending = await PendingAsync(characterId, kind);
        if (pending is null)
        {
            pending = new PendingItemReroll { CharacterId = characterId, Kind = kind };
            Pending.Add(pending);
        }

        pending.ItemUid = itemUid;
        pending.Payload = payload;
        pending.IsSpecial = special;
        pending.CreatedAt = DateTime.UtcNow;
    }

    public void Clear(PendingItemReroll reroll) => Pending.Remove(reroll);

    public CsvRow? Attribute(int itemIndex) => itemOps.Table("ITEM_ATTRIBUTE").Find("ItemId", itemIndex);

    /// <summary>Roll options from an ITEM_OPTION_RANDOM group (falls back to <see cref="ItemOpsService.RollOptions"/>).</summary>
    public List<ItemOption> RollOptions(InventoryItem item, int groupId, int count)
    {
        var rows = groupId > 0
            ? itemOps.Table("ITEM_OPTION_RANDOM").Where("RandomOptionGroupId", groupId).ToList()
            : [];

        if (rows.Count == 0)
        {
            return itemOps.RollOptions(item, Math.Max(1, count));
        }

        var wanted = count <= 0 ? Math.Max(1, item.RandomOptions.Count) : count;
        count = Math.Clamp(wanted, 1, MaxRandomOptions);

        var distinctTypes = rows.Select(row => row.Int("AttributeType")).Distinct().Count();
        var options = new List<ItemOption>();

        for (var attempt = 0; options.Count < count && attempt < MaxOptionRollAttempts; attempt++)
        {
            var row = PickWeighted(rows, candidate => candidate.Int("OptionRate"));
            var type = row.Int("AttributeType");

            // Avoid repeating an option type while other types are still available.
            if (options.Any(option => option.Type == type) && distinctTypes > options.Count)
            {
                continue;
            }

            options.Add(new ItemOption { Type = type, Value = OptionValue(row.Int("OptionTypeValue")) });
        }

        return options;
    }

    /// <summary>Value of an ITEM_OPTION row, at a grade picked by the row's grade rates.</summary>
    public int OptionValue(int optionId)
    {
        var option = itemOps.Table("ITEM_OPTION").Find("OptionId", optionId);
        if (option is null)
        {
            return Random.Shared.Next(1, 21);
        }

        var grades = Enumerable.Range(1, OptionGrades)
            .Select(grade => (Grade: grade, Rate: option.Int($"OptionGradeRate{grade:00}")))
            .ToList();

        var grade = PickWeighted(grades, candidate => candidate.Rate).Grade;
        var value = option.Int($"OptionGradeValue{Math.Min(MaxOptionGradeColumn, grade * 5):00}");

        return value > 0 ? value : Math.Max(1, option.Int("OptionGradeValue01"));
    }

    public List<ItemOption> RollRandom(InventoryItem item, bool special)
    {
        var attribute = Attribute(item.ItemIndex);

        if (special)
        {
            return RollOptions(
                item,
                attribute?.Int("SpecialRandomOptionGroupId") ?? 0,
                attribute?.Int("RandomSpecialOptionCountMax") ?? 0);
        }

        return RollOptions(
            item,
            attribute?.Int("RandomOptionGroupId") ?? 0,
            attribute?.Int("RandomOptionCountMax") ?? 0);
    }

    public List<ItemOption> RollStamp(InventoryItem item)
    {
        var stampGroup = Attribute(item.ItemIndex)?.Int("StampOptionGroupId") ?? 0;

        return RollOptions(item, stampGroup, 1);
    }

    public static void ApplyRandom(InventoryItem item, IEnumerable<ItemOption> options)
    {
        item.RandomOptions.Clear();
        item.RandomOptions.AddRange(options);
    }

    public Task<List<ItemExtraOption>> ExtrasAsync(long itemUid, ItemExtraKind kind)
    {
        return Extras.Where(extra => extra.ItemUid == itemUid && extra.Kind == kind).ToListAsync();
    }

    public async Task ReplaceExtrasAsync(long itemUid, ItemExtraKind kind, IEnumerable<ItemExtraOption> rows)
    {
        Extras.RemoveRange(await ExtrasAsync(itemUid, kind));
        await db.SaveChangesAsync();

        foreach (var row in rows)
        {
            row.ItemUid = itemUid;
            row.Kind = kind;
            Extras.Add(row);
        }
    }

    public async Task SetExtraAsync(long itemUid, ItemExtraKind kind, ItemExtraOption row)
    {
        var existing = await Extras.FirstOrDefaultAsync(extra =>
            extra.ItemUid == itemUid && extra.Kind == kind && extra.Slot == row.Slot);

        if (existing is not null)
        {
            existing.Value1 = row.Value1;
            existing.Value2 = row.Value2;
            existing.SubValues = row.SubValues;
            return;
        }

        row.ItemUid = itemUid;
        row.Kind = kind;
        Extras.Add(row);
    }

    public List<RandomPassiveInfo> RollPassives(InventoryItem item)
    {
        var attribute = Attribute(item.ItemIndex);
        var groupId = attribute?.Int("RandomPassiveGroupId") ?? 0;
        var count = Math.Clamp(attribute?.Int("RandomPassiveCount") ?? 1, 1, MaxRandomPassives);

        var passiveTable = itemOps.Table("ITEM_PASSIVE_RANDOM");
        var rows = groupId > 0 ? passiveTable.Where("RandomPassiveGroupId", groupId).ToList() : [];

        if (rows.Count == 0)
        {
            rows = passiveTable.Rows.Take(FallbackPassiveRows).ToList();
        }

        var passives = new List<RandomPassiveInfo>();

        for (var slot = 1; slot <= count && rows.Count > 0; slot++)
        {
            var row = PickWeighted(rows, candidate => candidate.Int("RandomPassiveRate"));

            var levels = Enumerable.Range(1, PassiveLevelColumns)
                .Select(n => (Level: row.Int($"PassiveLv{n:00}"), Rate: row.Int($"PassiveLvRate{n:00}")))
                .Where(candidate => candidate.Level > 0)
                .ToList();

            var level = levels.Count == 0 ? 1 : PickWeighted(levels, candidate => candidate.Rate).Level;

            passives.Add(new RandomPassiveInfo
            {
                Slot = (uint)slot,
                Id = (uint)row.Int("PassiveId01"),
                Level = (uint)level,
            });
        }

        return passives;
    }

    public static string EncodePassives(IEnumerable<RandomPassiveInfo> passives)
    {
        return string.Join(';', passives.Select(passive => $"{passive.Slot}:{passive.Id}:{passive.Level}"));
    }

    public static List<RandomPassiveInfo> DecodePassives(string text)
    {
        return text.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => entry.Split(':'))
            .Where(fields => fields.Length >= 3)
            .Select(fields => new RandomPassiveInfo
            {
                Slot = ParseUInt(fields[0]),
                Id = ParseUInt(fields[1]),
                Level = ParseUInt(fields[2]),
            })
            .ToList();
    }

    public CsvRow? HoleMaterialRow(CsvRow definition, InventoryItem? material)
    {
        var targets = itemOps.Table("ITEM_HOLE_ENCHANT_TARGET").Rows;
        var mainType = definition.Int("MainType");
        var subType = definition.Int("SubType");

        var target = targets.FirstOrDefault(row => row.Int("MainType") == mainType && row.Int("SubType") == subType)
            ?? targets.FirstOrDefault(row => row.Int("MainType") == mainType);

        if (target is null)
        {
            return null;
        }

        var materialRows = itemOps.Table("ITEM_HOLE_ENCHANT_MATERIAL")
            .Where("HoleEnchantMaterialGroupID", target.Int("HoleEnchantMaterialGroupID"))
            .ToList();

        var matching = material is null
            ? null
            : materialRows.FirstOrDefault(row => itemOps.Matches(material, row.Int("NeedItemUseId")));

        return matching ?? materialRows.FirstOrDefault();
    }

    public ItemHoleOptionInfo RollHole(CsvRow? row, uint slot)
    {
        var hole = new ItemHoleOptionInfo { HoleSlot = slot };
        var holeTable = itemOps.Table("ITEM_HOLE_OPTION_RANDOM");

        var mainOptions = row is null ? [] : holeTable.Where("RandomOptionGroupId", row.Int("MainOptionGroupId")).ToList();
        if (mainOptions.Count == 0)
        {
            mainOptions = holeTable.Rows.Take(FallbackHoleRows).ToList();
        }

        if (mainOptions.Count > 0)
        {
            hole.MainHoleOptionIndex = (uint)PickWeighted(mainOptions, option => option.Int("Rate")).Int("UniqueId");
        }

        if (row is not null && ItemOpsService.Roll(row.Int("SubOptionRate")))
        {
            var subOptions = holeTable.Where("RandomOptionGroupId", row.Int("SubOptionGroupId")).ToList();

            if (subOptions.Count > 0)
            {
                hole.SubHoleOptionIndex.Add((uint)PickWeighted(subOptions, option => option.Int("Rate")).Int("UniqueId"));
            }
        }

        return hole;
    }

    public static string EncodeHole(ItemHoleOptionInfo holeOption)
    {
        var subOptions = string.Join(',', holeOption.SubHoleOptionIndex);

        return $"{holeOption.HoleSlot}:{holeOption.MainHoleOptionIndex}:{subOptions}";
    }

    public static ItemHoleOptionInfo DecodeHole(string text)
    {
        var fields = text.Split(':');
        var hole = new ItemHoleOptionInfo();

        if (fields.Length < 2)
        {
            return hole;
        }

        hole.HoleSlot = ParseUInt(fields[0]);
        hole.MainHoleOptionIndex = ParseUInt(fields[1]);

        if (fields.Length > 2)
        {
            var subOptions = fields[2].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(ParseUInt);
            hole.SubHoleOptionIndex.AddRange(subOptions);
        }

        return hole;
    }

    /// <summary>Magic orb options: one ITEM_MAGICORB_OPTION_GROUP roll per option slot the orb's level has opened.</summary>
    public List<ItemOption> RollMagicOrb(InventoryItem item)
    {
        var orb = itemOps.Table("ITEM_MAGICORB").Find("ItemId", item.ItemIndex);
        var groupId = orb?.Int("RandomOptionGroup") ?? 0;
        var openSlots = orb is null ? 1 : OpenOrbSlots(orb, item.Level);

        var rows = itemOps.Table("ITEM_MAGICORB_OPTION_GROUP").Where("OptionGroup", groupId).ToList();
        if (rows.Count == 0)
        {
            return itemOps.RollOptions(item, Math.Max(1, openSlots));
        }

        var options = new List<ItemOption>();

        for (var n = 0; n < Math.Max(1, openSlots); n++)
        {
            var row = PickWeighted(rows, candidate => candidate.Int("AttributeTypeRate"));

            var grades = MagicOrbGrades
                .Select(grade => (Option: row.Int("Option_" + grade), Rate: row.Int("OptionRate_" + grade)))
                .ToList();

            var optionId = PickWeighted(grades, grade => grade.Rate).Option;
            var option = itemOps.Table("ITEM_MAGICORB_OPTION").Find("MagicOrbOptionId", optionId);
            var level = Math.Clamp(Math.Max(1, item.Level), 1, MaxMagicOrbLevel);

            options.Add(new ItemOption
            {
                Type = row.Int("AttributeType"),
                Value = option?.Int($"OptionValue{level:00}") ?? 1,
            });
        }

        return options;
    }

    public Task SaveAsync() => db.SaveChangesAsync();

    private static int OpenOrbSlots(CsvRow orb, int itemLevel)
    {
        var level = Math.Max(1, itemLevel);

        return Enumerable.Range(1, MagicOrbOptionSlots).Count(slotNumber =>
        {
            var openLevel = orb.Int($"RandomOption{slotNumber:00}OpenLv");

            return openLevel <= level && openLevel > 0;
        });
    }

    /// <summary>A weighted pick (the first entry when every weight is zero).</summary>
    private static T PickWeighted<T>(IReadOnlyList<T> candidates, Func<T, int> weight)
    {
        return candidates[Math.Max(0, ItemOpsService.Pick(candidates, weight))];
    }

    private static uint ParseUInt(string text) => uint.Parse(text, CultureInfo.InvariantCulture);
}
