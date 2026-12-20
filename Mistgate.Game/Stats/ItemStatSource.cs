using Mistgate.Domain.Items;
using Mistgate.GameData;

namespace Mistgate.Game.Stats;

/// <summary>
/// What one worn/slotted item gives:
/// ITEM_ATTRIBUTE Attribute1..7 (+ ITEM_SMELTING_ATTRIBUTE at the smelting count, + ITEM_EQUIP_REFINE_ATTRIBUTE at the
/// refine step, both positional), fixed passives PassiveId01..03, random options (InventoryItem.RandomOptions = ITEM_OPTION
/// attribute/value), stamp options, random passives, hole options (ITEM_HOLE_OPTION_RANDOM UniqueId -> attribute),
/// socketed jewels (the jewel item's own ITEM_ATTRIBUTE), trance steps (ITEM_MAGICSTONE_TRANCE / ITEM_MYSTICALPIECE_TRANCE
/// rows of the item's attribute types, ITEM_SP_TREASURE_TRANCE rows of a spirit treasure), magic orbs (ITEM_MAGICORB Option01..03 -> ITEM_MAGICORB_OPTION.OptionValue{level},
/// ITEM_MAGICORB_LEVEL.CombatPoint, pet skill opened at PetSkillOpenLv01).
/// Everything is recorded under the caller's <see cref="StatAccumulator.Source"/>, except that worn gear
/// (<see cref="StatSourceId.Equipment"/>) splits smelting (Enhance), refine (Enchant) and holes/jewels (PrimalForce),
/// and trance steps go to the magic stone / mystical piece / spirit treasure trance ids.
/// </summary>
public sealed class ItemStatSource(StatTableRegistry tables)
{
    /// <summary>ITEM_TYPE main type 8 "Jewel": the magic stones (마석).</summary>
    public const int MainTypeMagicStone = 8;
    public const int MainTypeMysticalPiece = 21;
    public const int MainTypePet = 17;
    public const int MainTypeMagicOrb = 23;

    /// <summary>ITEM_TYPE 17/2 "Sub_Pet_PetEquipItem": spirit treasures.</summary>
    public const int SubTypeSpiritTreasure = 2;

    /// <summary>ITEM_SP_TREASURE_TRANCE.TranceType of a row that raises the treasure's passives.</summary>
    private const int TreasurePassiveTrance = 2;

    private const int FixedPassiveCount = 3;
    private const int MagicOrbOptionCount = 3;
    private const int MagicOrbMaxOptionLevel = 15;
    private const int SetBonusCount = 9;

    public void Apply(
        InventoryItem item,
        IEnumerable<ItemExtraOption> extras,
        IEnumerable<long> jewelIndexes,
        StatAccumulator accumulator)
    {
        int source = accumulator.Source;
        bool wornGear = source == StatSourceId.Equipment;
        var definition = tables.ItemDef(item.ItemIndex);
        var attributeRow = tables.ItemAttribute(item.ItemIndex);
        var baseAttributes = attributeRow is null ? [] : StatTableRegistry.BaseAttributes(attributeRow);

        if (attributeRow is not null)
        {
            ApplyBaseAttributes(item, definition, attributeRow, baseAttributes, wornGear, accumulator);
        }

        foreach (var option in item.RandomOptions)
        {
            accumulator.Add(option.Type, option.Value);
        }

        accumulator.Source = wornGear ? StatSourceId.PrimalForce : source;
        ApplySockets(extras, jewelIndexes, accumulator);
        accumulator.Source = source;

        ApplyStampsAndPassives(extras, accumulator);

        if (definition is null)
        {
            return;
        }

        ApplyTrance(item, definition, baseAttributes, accumulator);
        accumulator.Source = source;

        ApplyMagicOrb(item, definition, accumulator);
    }

    /// <summary>PET_SKILL: PassiveID01/02 at <paramref name="passiveLevel"/> + PETSkillCombatPoint.</summary>
    public void AddPetSkill(int petSkillId, int passiveLevel, StatAccumulator accumulator)
    {
        if (tables.First("PET_SKILL", ("PET_SKILLID", petSkillId)) is not { } petSkill)
        {
            return;
        }

        accumulator.AddPassive(petSkill.Int("PassiveID01"), passiveLevel);
        accumulator.AddPassive(petSkill.Int("PassiveID02"), passiveLevel);
        accumulator.BonusCombatPoint += petSkill.Long("PETSkillCombatPoint");
    }

    /// <summary>
    /// ITEM_SET bonuses for <paramref name="count"/> equipped pieces of a set group (every reached BonusNNCount).
    /// </summary>
    public void ApplySet(int setGroupId, int count, StatAccumulator accumulator)
    {
        if (tables.First("ITEM_SET", ("SetGroupId", setGroupId)) is not { } set)
        {
            return;
        }

        for (var n = 1; n <= SetBonusCount; n++)
        {
            int requiredPieces = set.Int($"Bonus{n:00}Count");
            if (requiredPieces > 0 && count >= requiredPieces)
            {
                accumulator.Add(set.Int($"Bonus{n:00}AttributeType"), set.Long($"Bonus{n:00}Value"));
            }
        }
    }

    /// <summary>ITEM_ATTRIBUTE values plus the positional smelting/refine bonuses and the fixed passives.</summary>
    private void ApplyBaseAttributes(
        InventoryItem item,
        CsvRow? definition,
        CsvRow attributeRow,
        IReadOnlyList<(int Type, long Value)> baseAttributes,
        bool wornGear,
        StatAccumulator accumulator)
    {
        int source = accumulator.Source;
        var smeltingBonus = definition is null ? [] : tables.SmeltingBonus(definition, item.SmeltingLevel);
        var refineBonus = tables.RefineBonus(attributeRow.Int("RefineGroup"), item.RefineStep);

        for (var n = 0; n < baseAttributes.Count; n++)
        {
            var (type, value) = baseAttributes[n];
            accumulator.Add(type, value);

            long smelting = n < smeltingBonus.Length ? smeltingBonus[n] : 0;
            long refine = n < refineBonus.Length ? refineBonus[n] : 0;
            AddTagged(accumulator, wornGear ? StatSourceId.Enhance : source, type, smelting);
            AddTagged(accumulator, wornGear ? StatSourceId.Enchant : source, type, refine);
        }

        for (var n = 1; n <= FixedPassiveCount; n++)
        {
            accumulator.AddPassive(attributeRow.Int($"PassiveId{n:00}"), 1);
        }
    }

    private static void ApplyStampsAndPassives(IEnumerable<ItemExtraOption> extras, StatAccumulator accumulator)
    {
        foreach (var extra in extras)
        {
            switch (extra.Kind)
            {
                case ItemExtraKind.Stamp:
                    accumulator.Add(extra.Value1, extra.Value2);
                    break;

                case ItemExtraKind.Passive:
                    accumulator.AddPassive(extra.Value1, extra.Value2);
                    break;
            }
        }
    }

    /// <summary>Trance steps of magic stones and mystical pieces, per distinct attribute type of the item.</summary>
    private void ApplyTrance(
        InventoryItem item,
        CsvRow definition,
        IReadOnlyList<(int Type, long Value)> baseAttributes,
        StatAccumulator accumulator)
    {
        int mainType = definition.Int("MainType");
        if (mainType == MainTypePet && definition.Int("SubType") == SubTypeSpiritTreasure)
        {
            accumulator.Source = StatSourceId.TreasureTrance;
            AddSpiritTreasureTrance(item, definition, accumulator);

            return;
        }

        accumulator.Source = mainType switch
        {
            MainTypeMagicStone => StatSourceId.MagicStoneTrance,
            MainTypeMysticalPiece => StatSourceId.MysticalPieceTrance,
            _ => accumulator.Source,
        };

        if (item.TranceStep <= 0 || (mainType != MainTypeMagicStone && mainType != MainTypeMysticalPiece))
        {
            return;
        }

        var attributeTypes = baseAttributes
            .Where(attribute => attribute.Type > 0)
            .DistinctBy(attribute => attribute.Type)
            .Select(attribute => attribute.Type);

        foreach (var type in attributeTypes)
        {
            if (mainType == MainTypeMagicStone)
            {
                AddMagicStoneTrance(item, definition, type, accumulator);
            }
            else
            {
                AddMysticalPieceTrance(item, definition, type, accumulator);
            }
        }
    }

    private void AddMagicStoneTrance(InventoryItem item, CsvRow definition, int type, StatAccumulator accumulator)
    {
        var trance = tables.First(
            "ITEM_MAGICSTONE_TRANCE",
            ("Grade", definition.Int("Grade")),
            ("Tier", definition.Int("Tier")),
            ("TranceStep", item.TranceStep),
            ("StatusID", type));

        accumulator.Add(type, trance?.Long("StatusValue") ?? 0);
    }

    private void AddMysticalPieceTrance(InventoryItem item, CsvRow definition, int type, StatAccumulator accumulator)
    {
        var trance = tables.First(
            "ITEM_MYSTICALPIECE_TRANCE",
            ("Grade", definition.Int("Grade")),
            ("TranceStep", item.TranceStep),
            ("AttributeType", type));

        if (trance is null)
        {
            return;
        }

        accumulator.Add(type, trance.Long("StatusValue"));
        accumulator.BonusCombatPoint += trance.Long("BattlePointPerLv");
    }

    /// <summary>
    /// A spirit treasure's special enhancement step: the ITEM_SP_TREASURE_TRANCE row of its use id and step. A status
    /// row adds StatusValue to StatusID (the step's total, TranceEffectValue / 10000 of the treasure's base value); a
    /// passive row (TranceType 2) raises the treasure's own passives to level PassiveLv (inferred: the level itself,
    /// as the magic orb tables give theirs). One row of the tables has TranceType 0 inside a status series and counts
    /// as a status row.
    /// </summary>
    private void AddSpiritTreasureTrance(InventoryItem item, CsvRow definition, StatAccumulator accumulator)
    {
        if (item.TranceStep <= 0)
        {
            return;
        }

        var useId = definition.Int("UseId") > 0 ? definition.Int("UseId") : item.ItemIndex;
        var trance = tables.First("ITEM_SP_TREASURE_TRANCE", ("ItemUseID", useId), ("TranceStep", item.TranceStep));
        if (trance is null)
        {
            return;
        }

        if (trance.Int("TranceType") != TreasurePassiveTrance)
        {
            accumulator.Add(trance.Int("StatusID"), trance.Long("StatusValue"));

            return;
        }

        if (tables.ItemAttribute(item.ItemIndex) is not { } attributes)
        {
            return;
        }

        for (var n = 1; n <= FixedPassiveCount; n++)
        {
            accumulator.AddPassive(attributes.Int($"PassiveId{n:00}"), trance.Int("PassiveLv"));
        }
    }

    /// <summary>ITEM_MAGICORB options by orb level, the level's combat point and the pet skill it opens.</summary>
    private void ApplyMagicOrb(InventoryItem item, CsvRow definition, StatAccumulator accumulator)
    {
        if (tables.First("ITEM_MAGICORB", ("ItemId", item.ItemIndex)) is not { } orb)
        {
            return;
        }

        int level = Math.Max(1, item.Level);
        int optionLevel = Math.Clamp(level, 1, MagicOrbMaxOptionLevel);

        for (var n = 1; n <= MagicOrbOptionCount; n++)
        {
            var option = tables.First("ITEM_MAGICORB_OPTION", ("MagicOrbOptionId", orb.Int($"Option{n:00}")));
            if (option is not null)
            {
                accumulator.Add(option.Int("AttributeType"), option.Long($"OptionValue{optionLevel:00}"));
            }
        }

        var levelRow = tables.First(
            "ITEM_MAGICORB_LEVEL",
            ("MainType", definition.Int("MainType")),
            ("SubType", definition.Int("SubType")),
            ("Grade", definition.Int("Grade")),
            ("Level", level));
        accumulator.BonusCombatPoint += levelRow?.Long("CombatPoint") ?? 0;

        int petSkillId = orb.Int("PetSkillId01");
        if (petSkillId > 0 && level >= orb.Int("PetSkillOpenLv01"))
        {
            AddPetSkill(petSkillId, Math.Max(1, orb.Int("PassiveLv01")), accumulator);
        }
    }

    /// <summary>Hole options (ITEM_HOLE_OPTION_RANDOM) and socketed jewels (the jewel item's own ITEM_ATTRIBUTE).</summary>
    private void ApplySockets(
        IEnumerable<ItemExtraOption> extras,
        IEnumerable<long> jewelIndexes,
        StatAccumulator accumulator)
    {
        foreach (var hole in extras.Where(extra => extra.Kind == ItemExtraKind.Hole))
        {
            AddHole(hole.Value1, accumulator);

            foreach (var subOption in StatTableRegistry.IdList(hole.SubValues))
            {
                AddHole(subOption, accumulator);
            }
        }

        foreach (var jewel in jewelIndexes)
        {
            if (tables.ItemAttribute((int)jewel) is { } jewelAttributes)
            {
                accumulator.Add(StatTableRegistry.BaseAttributes(jewelAttributes));
            }
        }
    }

    private void AddHole(int uniqueId, StatAccumulator accumulator)
    {
        if (uniqueId <= 0)
        {
            return;
        }

        if (tables.First("ITEM_HOLE_OPTION_RANDOM", ("UniqueId", uniqueId)) is { } hole)
        {
            accumulator.Add(hole.Int("AttributeType"), hole.Long("AttributeValue"));
        }
    }

    /// <summary>Adds one value under another source, then restores the current one.</summary>
    private static void AddTagged(StatAccumulator accumulator, int source, int type, long value)
    {
        int previous = accumulator.Source;
        accumulator.Source = source;
        accumulator.Add(type, value);
        accumulator.Source = previous;
    }
}
