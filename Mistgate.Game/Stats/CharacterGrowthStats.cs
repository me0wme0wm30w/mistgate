using Mistgate.Domain.Characters;
using Mistgate.Domain.Growth;
using Mistgate.GameData;

namespace Mistgate.Game.Stats;

/// <summary>
/// Growth-row part of <see cref="CharacterStatSources"/>: potential, holy stuff, dragon gear bless and vehicles. Values of
/// these tables are cumulative per level/grade, so only the current level's row counts.
/// </summary>
internal sealed class CharacterGrowthStats(StatTableRegistry tables)
{
    private const int PotentialStatusCount = 3;
    private const int HolyStuffStatusCount = 4;
    private const int VehicleAttributeCount = 3;
    private const int VehicleSpecialAttributeCount = 2;

    /// <summary>DRAGONGEAR_BLESS_DEFINE equip slot key: SlotType * 100 + SlotNumber.</summary>
    private const int BlessSlotTypeFactor = 100;

    public void Collect(
        Character character,
        List<CharacterGrowth> growth,
        IReadOnlySet<int> equippedSlots,
        StatAccumulator accumulator)
    {
        foreach (var row in growth)
        {
            accumulator.Source = row.Kind switch
            {
                GrowthKind.Potential => StatSourceId.Potential,
                GrowthKind.HolyStuff => StatSourceId.Mystique,
                GrowthKind.DragonBless => StatSourceId.DragonArtifactBenediction,
                _ => 0,
            };

            switch (row.Kind)
            {
                case GrowthKind.Potential when row.Level > 0:
                    AddPotential(character, row, accumulator);
                    break;

                case GrowthKind.HolyStuff when row.Grade > 0:
                    AddHolyStuff(row, accumulator);
                    break;

                case GrowthKind.DragonBless when row.Level > 0:
                    AddDragonBless(character, row, equippedSlots, accumulator);
                    break;

                case GrowthKind.Vehicle when row.Grade > 0:
                    AddVehicle(row, accumulator);
                    break;
            }
        }
    }

    private void AddPotential(Character character, CharacterGrowth potential, StatAccumulator accumulator)
    {
        var training = tables.First(
            "POTENTIAL_TRAINING",
            ("Potential_Id", potential.Key),
            ("Training_Class", character.ClassId),
            ("Training_Level", potential.Level));

        accumulator.Add(StatTableRegistry.Pairs(training, "Status{0:00}_Id", "Status{0:00}_Value", PotentialStatusCount));
    }

    private void AddHolyStuff(CharacterGrowth holyStuff, StatAccumulator accumulator)
    {
        var levelRow = holyStuff.Level > 0
            ? tables.First(
                "HOLYSTUFF_LEVEL",
                ("HolyStuffId", holyStuff.Key),
                ("HolyStuff_Grade", holyStuff.Grade),
                ("HolyStuff_Level", holyStuff.Level))
            : null;
        var gradeRow = tables.First(
            "HOLYSTUFF_GRADE",
            ("HolyStuffId", holyStuff.Key),
            ("HolyStuff_Grade", holyStuff.Grade));

        accumulator.Add(StatTableRegistry.Pairs(
            levelRow ?? gradeRow,
            "Status{0:00}_Id",
            "Status{0:00}_Value",
            HolyStuffStatusCount));
        accumulator.BonusCombatPoint += gradeRow?.Long("Skill_CombatPower") ?? 0;
    }

    private void AddDragonBless(
        Character character,
        CharacterGrowth bless,
        IReadOnlySet<int> equippedSlots,
        StatAccumulator accumulator)
    {
        var option = BlessOption(character.ClassId, bless) ?? BlessOption(0, bless);
        if (option is null)
        {
            return;
        }

        bool needsEquippedSlot = option.Int("Equip_SlotEffect") == 1;
        if (needsEquippedSlot && tables.First("DRAGONGEAR_BLESS_DEFINE", ("RowId", bless.Key)) is { } slot)
        {
            int slotKey = slot.Int("SlotType") * BlessSlotTypeFactor + slot.Int("SlotNumber");
            if (!equippedSlots.Contains(slotKey))
            {
                return;
            }
        }

        accumulator.Add(option.Int("AttributeType"), option.Long("AttributeValue"));
    }

    private CsvRow? BlessOption(int classId, CharacterGrowth bless)
    {
        return tables.First(
            "DRAGONGEAR_BLESS_OPTION",
            ("Class", classId),
            ("BlessId", bless.Key),
            ("Level", bless.Level));
    }

    private void AddVehicle(CharacterGrowth vehicle, StatAccumulator accumulator)
    {
        if (tables.First("VEHICLE", ("VehicleGroupId", vehicle.Key), ("Grade", vehicle.Grade)) is not { } row)
        {
            return;
        }

        int levelsAboveFirst = Math.Max(1, vehicle.Level) - 1;

        accumulator.Add(row.Int("OpenAttributeType"), row.Long("OpenAttributeValue"));

        for (var n = 1; n <= VehicleAttributeCount; n++)
        {
            long value = row.Long($"AttributeValue{n:00}") + row.Long($"AttributeAddValue{n:00}") * levelsAboveFirst;
            accumulator.Add(row.Int($"AttributeType{n:00}"), value);
        }

        for (var n = 1; n <= VehicleSpecialAttributeCount; n++)
        {
            long value = row.Long($"SpecialAttributeValue{n:00}")
                         + row.Long($"SpecialAttributeAddValue{n:00}") * levelsAboveFirst;
            accumulator.Add(row.Int($"SpecialAttributeType{n:00}"), value);
        }
    }
}
