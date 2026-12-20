namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// What a defensive passive can react to when an attack reaches a player: whether it landed (a miss is an evade),
/// crit, the damage taken, the player's HP after the hit, whether a character attacked and the buffs the player carries.
/// </summary>
public sealed record DefenseTrigger(bool Hit, bool Critical, long Damage, long Hp, long MaxHp)
{
    public bool ByCharacter { get; init; }

    public IReadOnlyCollection<int> OwnBuffIds { get; init; } = [];
}
