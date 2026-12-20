namespace Mistgate.Game.World;

/// <summary>
/// HP a player lost to one blow (<see cref="PlayerEntity.TakeDamage"/>): what it took, whether this blow is the one that
/// brought it to 0 HP, and whether the blow would have killed it but its HP floor kept it alive.
/// </summary>
public readonly record struct PlayerHpLoss(long Taken, bool Killed, bool Spared)
{
    /// <summary>
    /// The damage the blow shows: all of <paramref name="damage"/> when it killed, otherwise the HP it took (nothing on
    /// a player already down, down to 1 HP on a spared one).
    /// </summary>
    public long Shown(long damage) => Killed ? damage : Taken;
}
