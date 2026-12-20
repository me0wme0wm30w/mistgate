namespace Mistgate.Game.DeadValley;

/// <summary>
/// The Great Lightning Circle of one battle so far: the battle it belongs to, the battle time left when the schedule first saw the battle and at its
/// last check, the phases begun (by index), the helper standing for a phase whose warning runs, the battle time left
/// when each phase's circles began striking, and the circles standing (monster uid, phase index, placement).
/// </summary>
public sealed class DeadValleyLightningState(DeadValleyBattle battle, long firstRemaining)
{
    public DeadValleyBattle Battle { get; } = battle;

    public long FirstRemaining { get; } = firstRemaining;

    public long LastRemaining { get; set; } = firstRemaining + 1;

    public HashSet<int> Begun { get; } = new();

    public Dictionary<int, ulong> Helpers { get; } = new();

    public Dictionary<int, long> StrikingSince { get; } = new();

    public List<(ulong Uid, int Phase, DeadValleyLightningStriker Striker)> Strikers { get; } = new();
}
