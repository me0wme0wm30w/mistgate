using Mistgate.Protocol;

namespace Mistgate.Game.Party;

/// <summary>A live party. Mutate only under <see cref="Sync"/>; iterate over <see cref="Snapshot"/>.</summary>
public sealed class PartyGroup
{
    public const int DefaultMaxMembers = 5;

    public required long Uid { get; init; }
    public long LeaderId { get; set; }
    public _party_attribute Attribute { get; set; } = new();
    public string Password { get; set; } = "";
    public bool FreeEnter { get; set; }
    public bool Advertised { get; set; }
    public uint BattleTeam { get; set; }
    public int DungeonAutoStart { get; set; }
    public DateTime CreatedAt { get; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public uint TargetEntityType { get; set; }
    public ulong TargetUid { get; set; }
    public ulong TargetZoneUid { get; set; }
    public uint TargetStageId { get; set; }

    public object Sync { get; } = new();
    public List<PartyMember> Members { get; } = [];

    /// <summary>Kicked characters may not re-enter.</summary>
    public HashSet<long> Kicked { get; } = [];

    /// <summary>
    /// Instance uid of the contest (Arena match, Competitive Raid) the party is playing; 0 = none. Teams are fixed while it
    /// runs.
    /// </summary>
    public long ContestUid { get; set; }

    /// <summary>Members the party holds, by its stage type (<see cref="PartyCapacity"/>).</summary>
    public int MaxMembers => PartyCapacity.Of(Attribute.PartyStageType);

    /// <summary>Team (1 or 2) of a member of a contest party, by its slot.</summary>
    public int TeamOf(PartyMember member) => PartyCapacity.TeamOfSlot(member.SlotIndex, MaxMembers);

    public PartyMember[] Snapshot()
    {
        lock (Sync)
        {
            return Members.ToArray();
        }
    }

    public PartyMember? Member(long characterId)
    {
        lock (Sync)
        {
            return Members.FirstOrDefault(m => m.CharacterId == characterId);
        }
    }

    /// <summary>Listed for everyone: not hidden and without a password.</summary>
    public bool IsPublic => !Attribute.IsHiddenMode && Password.Length == 0;

    public bool IsFull
    {
        get
        {
            lock (Sync)
            {
                return Members.Count >= MaxMembers;
            }
        }
    }
}
