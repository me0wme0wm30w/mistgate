namespace Mistgate.Game.HuntingSquad;

/// <summary>A live hunting squad (dungeon squad). Mutate only under <see cref="Sync"/>.</summary>
public sealed class HuntingSquadGroup
{
    public const int MaxSlots = 4;

    public required long Uid { get; init; }

    public long LeaderId { get; set; }

    public uint TargetDungeonIndex { get; set; }

    public uint LimitCombatPoint { get; set; }

    public uint LockedSlotCount { get; set; }

    public DateTime CreatedAt { get; } = DateTime.UtcNow;

    public object Sync { get; } = new();

    public List<HuntingSquadMember> Members { get; } = [];

    public HashSet<long> Kicked { get; } = [];

    /// <summary>Invited character id -> inviter id.</summary>
    public Dictionary<long, long> Invites { get; } = [];

    public int OpenSlots
    {
        get
        {
            lock (Sync)
            {
                return (int)Math.Max(0, MaxSlots - LockedSlotCount) - Members.Count;
            }
        }
    }

    public HuntingSquadMember[] Snapshot()
    {
        lock (Sync)
        {
            return Members.ToArray();
        }
    }
}
