using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Mistgate.Game.HuntingSquad;

/// <summary>
/// Live hunting squads. The client ignores every hunting squad server packet, so this is server-side state only
/// (membership, slots, readiness), used by squad chat and kept consistent.
/// Restart: transient; squads form again (no reward or progress depends on them).
/// </summary>
public sealed class HuntingSquadRegistry(ILogger<HuntingSquadRegistry> log)
{
    /// <summary>Squad uids start from the boot time, shifted to leave room for 1024 squads per second.</summary>
    private const int UidTimeShift = 10;

    private readonly ConcurrentDictionary<long, HuntingSquadGroup> _squads = new();
    private readonly ConcurrentDictionary<long, long> _squadOf = new();
    private long _nextUid = DateTimeOffset.UtcNow.ToUnixTimeSeconds() << UidTimeShift;

    public IEnumerable<HuntingSquadGroup> All => _squads.Values;

    public HuntingSquadGroup? Get(long squadUid) => _squads.GetValueOrDefault(squadUid);

    public HuntingSquadGroup? Of(long characterId)
    {
        return _squadOf.TryGetValue(characterId, out var squadUid) ? _squads.GetValueOrDefault(squadUid) : null;
    }

    public HuntingSquadGroup? Create(
        HuntingSquadMember leader,
        uint dungeonIndex,
        uint limitCombatPoint,
        uint lockedSlots)
    {
        if (Of(leader.CharacterId) is not null)
        {
            return null;
        }

        var squad = new HuntingSquadGroup
        {
            Uid = Interlocked.Increment(ref _nextUid),
            LeaderId = leader.CharacterId,
            TargetDungeonIndex = dungeonIndex,
            LimitCombatPoint = limitCombatPoint,
            LockedSlotCount = Math.Min(lockedSlots, HuntingSquadGroup.MaxSlots - 1),
        };

        leader.SlotIndex = 0;
        squad.Members.Add(leader);
        _squads[squad.Uid] = squad;
        _squadOf[leader.CharacterId] = squad.Uid;

        log.LogInformation("hunting squad {Uid} created by {Name} for dungeon {Dungeon}",
            squad.Uid, leader.Name, dungeonIndex);

        return squad;
    }

    public bool Join(HuntingSquadGroup squad, HuntingSquadMember member)
    {
        if (Of(member.CharacterId) is not null)
        {
            return false;
        }

        lock (squad.Sync)
        {
            if (!_squads.ContainsKey(squad.Uid) || squad.Kicked.Contains(member.CharacterId))
            {
                return false;
            }

            if (squad.Members.Count >= HuntingSquadGroup.MaxSlots - squad.LockedSlotCount)
            {
                return false;
            }

            var usedSlots = squad.Members.Select(member => member.SlotIndex).ToHashSet();
            var freeSlot = Enumerable.Range(0, HuntingSquadGroup.MaxSlots).First(slot => !usedSlots.Contains((uint)slot));
            member.SlotIndex = (uint)freeSlot;

            squad.Members.Add(member);
            squad.Invites.Remove(member.CharacterId);
        }

        _squadOf[member.CharacterId] = squad.Uid;

        return true;
    }

    /// <summary>Remove a member; hands leadership to the next slot and drops empty squads.</summary>
    public bool Leave(HuntingSquadGroup squad, long characterId, bool kicked = false)
    {
        lock (squad.Sync)
        {
            var member = squad.Members.FirstOrDefault(candidate => candidate.CharacterId == characterId);
            if (member is null)
            {
                return false;
            }

            squad.Members.Remove(member);
            if (kicked)
            {
                squad.Kicked.Add(characterId);
            }

            if (squad.LeaderId == characterId && squad.Members.Count > 0)
            {
                squad.LeaderId = squad.Members.OrderBy(remaining => remaining.SlotIndex).First().CharacterId;
            }

            if (squad.Members.Count == 0)
            {
                _squads.TryRemove(squad.Uid, out _);
            }
        }

        _squadOf.TryRemove(characterId, out _);

        return true;
    }
}
