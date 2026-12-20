namespace Mistgate.Game.Combat.Pvp;

/// <summary>What about a player victim changes the damage dealt to it: a chaotic PK grade, a bounty on the wanted list.</summary>
public sealed record PvpTargetTraits(bool Chaotic, bool Wanted)
{
    public static PvpTargetTraits None { get; } = new(false, false);
}
