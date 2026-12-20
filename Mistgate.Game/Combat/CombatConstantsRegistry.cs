
using Mistgate.Config;
using Mistgate.GameData;

namespace Mistgate.Game.Combat;

/// <summary>
/// The <see cref="CombatConstants"/> in force: SYSTEM_DATA row 1, then <see cref="ServerConfig.CombatConstantOverrides"/> by
/// column name, plus the operator's <see cref="DeveloperSettings.MonsterDamageFloor"/>. Built once and again whenever
/// either setting is changed at run time.
/// </summary>
public sealed class CombatConstantsRegistry(GameTables data, ServerConfig config)
{
    /// <summary>The constants and the settings they were built from.</summary>
    private Tuple<Dictionary<string, int>, bool, CombatConstants>? _current;

    public CombatConstants Current
    {
        get
        {
            var overrides = config.CombatConstantOverrides;
            var floor = config.Developer.MonsterDamageFloor;
            var cached = _current;
            if (cached is null || !ReferenceEquals(cached.Item1, overrides) || cached.Item2 != floor)
            {
                cached = Tuple.Create(overrides, floor, Load(overrides, floor));
                _current = cached;
            }

            return cached.Item3;
        }
    }

    private CombatConstants Load(Dictionary<string, int> overrides, bool monsterDamageFloor)
    {
        var row = data.Table("SYSTEM_DATA").Rows.FirstOrDefault();

        int? Column(string name)
        {
            if (overrides.TryGetValue(name, out var overridden))
            {
                return overridden;
            }

            if (row is null || row[name].Length == 0)
            {
                return null;
            }

            return (int)Math.Round(row.Float(name));
        }

        return CombatConstants.From(Column) with { MonsterKillFloor = monsterDamageFloor };
    }
}
