using Mistgate.GameData;

namespace Mistgate.Game.Stats;

/// <summary>Max HP / mana per class and level (LEVEL table, RowId = class * 1000 + level).</summary>
public sealed class VitalsService(GameTables data)
{
    private const int ClassRowStride = 1000;
    private const int DefaultMaxHp = 1000;
    private const int DefaultMaxMana = 500;

    public int MaxVigor => 100;

    public int MaxHp(int classId, int level)
    {
        var maxHp = Row(classId, level)?.Int("MaxHP") ?? 0;

        return maxHp > 0 ? maxHp : DefaultMaxHp;
    }

    public int MaxMana(int classId, int level)
    {
        var maxMana = Row(classId, level)?.Int("MaxMana") ?? 0;

        return maxMana > 0 ? maxMana : DefaultMaxMana;
    }

    public long RequiredExp(int classId, int level) => Row(classId, level)?.Long("ReqExp") ?? long.MaxValue;

    private CsvRow? Row(int classId, int level)
    {
        return data.Table("LEVEL").Find("RowId", classId * ClassRowStride + Math.Max(1, level));
    }
}
