namespace Mistgate.Game.PlayerKill;

/// <summary>
/// What links an attacker to a player it tries to hit: party, guild (same, allied, hostile, on the attacker's non-target
/// list), friendship, the target's aggressor state, PK grade and PK protection, whether the attacker is a visitor here, and where the target comes from relative
/// to the zone's world (native, visitor from the attacker's home world, visitor from another world).
/// </summary>
public sealed record PvpRelation
{
    public bool SameParty { get; init; }
    public bool SameGuild { get; init; }
    public bool AlliedGuild { get; init; }
    public bool EnemyGuild { get; init; }
    public bool ExceptedGuild { get; init; }
    public bool Friend { get; init; }
    public bool TargetAggressor { get; init; }
    public int TargetGrade { get; init; } = PvpRulesRegistry.NeutralGrade;
    public bool TargetProtected { get; init; }
    public bool AttackerVisitor { get; init; }
    public bool TargetNative { get; init; } = true;
    public bool TargetVisitorSameWorld { get; init; }
    public bool TargetVisitorOtherWorld { get; init; }
}
