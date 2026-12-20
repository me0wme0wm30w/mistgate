using Mistgate.Game.DeadValley;
using Mistgate.GameData;

namespace Mistgate.Game.Stats;

/// <summary>
/// Dragon rage gauge rules by class: CLASS.MaxRage and CLASS.MaxRagePerRecovery (per 10000 of the maximum recovered every
/// vitals tick, in and out of combat), replaced inside Dead Valley by the class's DEAD_VALLEY_CHARACTER values. The
/// character's AddMaxRage (STATUS 15) and RatioMaxRagePerRecovery (STATUS 16) stats come on top.
/// </summary>
public sealed class RageRulesRegistry(GameTables data, DeadValleyRulesRegistry deadValley)
{
    /// <summary>The gauge of a <paramref name="classId"/> character standing on <paramref name="stageId"/>.</summary>
    public RageRule For(int classId, int stageId, CharacterStats? stats = null)
    {
        var valleyRow = deadValley.IsValley(stageId) ? deadValley.CharacterRow(classId) : null;
        var row = valleyRow ?? data.Table("CLASS").Find("ClassId", classId);

        if (row is null)
        {
            return RageRule.None;
        }

        var maxRage = row.Int("MaxRage") + (int)(stats?.Get(StatusId.AddMaxRage) ?? 0);
        var recovery = row.Int("MaxRagePerRecovery") + (int)(stats?.Get(StatusId.RatioMaxRagePerRecovery) ?? 0);

        return new RageRule(Math.Max(0, maxRage), Math.Max(0, recovery));
    }
}
