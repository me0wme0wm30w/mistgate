
namespace Mistgate.Game.Combat;

/// <summary>Outcome of one damage roll: the damage (0 on a miss), whether it hit and whether it crit.</summary>
public readonly record struct DamageRoll(long Damage, bool Hit, bool Critical)
{
    public static DamageRoll Miss => new(0, false, false);
}
