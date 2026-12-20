using Mistgate.Game.World;

namespace Mistgate.Game.Instances;

/// <summary>
/// One live private instance: its own <see cref="Zone"/> (own uid, own monsters/objects, own players), who may be in it,
/// its clock (unix seconds, the same clock as every exit/end time sent to the client) and clear state.
/// </summary>
public sealed class InstanceZone
{
    public required Zone Zone { get; init; }

    public required InstanceDef Def { get; init; }

    public long Uid => Zone.Uid;

    public int StageId => Zone.StageId;

    /// <summary>Party that entered (0 = solo).</summary>
    public long PartyUid { get; init; }

    /// <summary>Characters allowed in (they re-enter it after a disconnect while it lives).</summary>
    public HashSet<long> Members { get; } = [];

    public long StartedAt { get; init; }

    /// <summary>Unix seconds when the time limit runs out.</summary>
    public long EndsAt { get; init; }

    public bool Cleared { get; set; }

    /// <summary>Unix seconds when everyone is sent out (after clear / failure). 0 = not scheduled.</summary>
    public long ExitAt { get; set; }

    public bool Failed { get; set; }

    /// <summary>Unix seconds since when nobody is inside (0 = occupied).</summary>
    public long EmptySince { get; set; }

    /// <summary>The contest that runs this instance's clock and end (null = an ordinary dungeon).</summary>
    public IInstanceContest? Contest { get; set; }

    public object Sync { get; } = new();

    public long[] MemberIds()
    {
        lock (Sync)
        {
            return Members.ToArray();
        }
    }
}
