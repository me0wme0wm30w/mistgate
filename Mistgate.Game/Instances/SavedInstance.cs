namespace Mistgate.Game.Instances;

/// <summary>A live dungeon instance as saved: its uid, dungeon, party, members, clock and clear state.</summary>
public sealed record SavedInstance(
    long Uid,
    int DungeonId,
    long PartyUid,
    List<long> Members,
    long StartedAt,
    long EndsAt,
    bool Cleared,
    bool Failed,
    long ExitAt)
{
    public static SavedInstance Of(InstanceZone instance) => new(
        instance.Uid,
        instance.Def.DungeonId,
        instance.PartyUid,
        instance.MemberIds().ToList(),
        instance.StartedAt,
        instance.EndsAt,
        instance.Cleared,
        instance.Failed,
        instance.ExitAt);
}
