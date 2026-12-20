namespace Mistgate.Game.DeadValley;

/// <summary>The area a Great Lightning Circle strikes (SKILL_ATTACK.ImpactType of its attack).</summary>
public enum DeadValleyLightningShape
{
    /// <summary>ImpactType 2: everything within AttackDistanceMax around the striker.</summary>
    Circle = 2,

    /// <summary>ImpactType 3: a strip AttackDistanceMax long ahead of the striker and AttackWidth wide.</summary>
    Strip = 3,
}
