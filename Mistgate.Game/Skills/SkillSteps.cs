using Mistgate.Game.Buffs;
using Mistgate.GameData;

namespace Mistgate.Game.Skills;

/// <summary>
/// The steps of a SKILL row: its AttackLink attacks (one per step, the first is step 1) and the time they take to play
/// (AttackAniTime, or EndCutAniTime when longer).
/// </summary>
public static class SkillSteps
{
    /// <summary>A normal attack step may follow the previous one after half of its share of the animation (jitter).</summary>
    private const double NormalAttackPaceShare = 0.5;

    /// <summary>The SKILL_ATTACK ids of the skill's steps, in order.</summary>
    public static int[] Links(CsvRow definition) =>
        BuffDataRegistry.Ints(definition["AttackLink"]).Where(link => link > 0).ToArray();

    /// <summary>
    /// The step a packet is for: the step number it carries or, when it carries none (the client numbers the steps of a
    /// cast by attack id only), the position of its attack id in the skill's AttackLink (1 when not found).
    /// </summary>
    public static uint StepOf(CsvRow definition, uint step, int attackId)
    {
        if (step > 0)
        {
            return step;
        }

        var index = Array.IndexOf(Links(definition), attackId);

        return index < 0 ? 1u : (uint)(index + 1);
    }

    /// <summary>How many steps a cast of the skill has (at least 1).</summary>
    public static int Count(CsvRow definition) => Math.Max(1, Links(definition).Length);

    /// <summary>How long a cast of the skill plays.</summary>
    public static TimeSpan Animation(CsvRow definition)
    {
        var seconds = Math.Max(definition.Float("AttackAniTime"), definition.Float("EndCutAniTime"));

        return TimeSpan.FromSeconds(Math.Max(0, seconds));
    }

    /// <summary>The shortest time between two normal attack steps: half of one step's share of the animation.</summary>
    public static TimeSpan NormalAttackPace(CsvRow definition) => Animation(definition) / Count(definition) * NormalAttackPaceShare;
}
