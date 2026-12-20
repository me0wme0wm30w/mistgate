using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Game.Achievements;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Protocol;

namespace Mistgate.Game.Party;

/// <summary>
/// All live parties, who is in which, pending invites / enter requests and party alarms. Membership changes
/// (join / leave / disband) notify every member here, so a disconnect (Session.Closed) can leave cleanly too.
/// Restart: transient; parties, invites and alarms end as on a disconnect (members are bound to their connection).
/// </summary>
public sealed class PartyRegistry(WorldService world, PlayDataRecorderRegistry playData, ILogger<PartyRegistry> log)
{
    public const int LeaveReasonLeave = 0;
    public const int LeaveReasonKick = 1;
    public const int LeaveReasonDisband = 2;
    public const int LeaveReasonDisconnect = 3;

    private readonly ConcurrentDictionary<long, PartyGroup> _parties = new();
    private readonly ConcurrentDictionary<long, long> _partyOf = new();
    private readonly ConcurrentDictionary<(long To, long From), PartyInvite> _invites = new();
    private readonly ConcurrentDictionary<long, ConcurrentDictionary<(uint StageType, bool Guild), PartyAlarm>> _alarms =
        new();
    private long _nextUid = DateTimeOffset.UtcNow.ToUnixTimeSeconds() << 12;

    public IEnumerable<PartyGroup> All => _parties.Values;

    public PartyGroup? Get(long partyUid) => _parties.GetValueOrDefault(partyUid);

    public PartyGroup? Of(long characterId) =>
        _partyOf.TryGetValue(characterId, out var partyUid) ? _parties.GetValueOrDefault(partyUid) : null;

    // ---- invites / enter requests --------------------------------------------------------------------------

    public void AddInvite(PartyInvite invite) => _invites[(invite.ToId, invite.FromId)] = invite;

    /// <summary>Remove and return a live invite from <paramref name="fromId"/> to <paramref name="toId"/>.</summary>
    public PartyInvite? TakeInvite(long toId, long fromId) =>
        _invites.TryRemove((toId, fromId), out var invite) && !invite.Expired ? invite : null;

    // ---- alarms --------------------------------------------------------------------------------------------

    public ConcurrentDictionary<(uint StageType, bool Guild), PartyAlarm> AlarmsOf(long characterId) =>
        _alarms.GetOrAdd(characterId, _ => new());

    // ---- membership ----------------------------------------------------------------------------------------

    /// <summary>Create a party with <paramref name="leader"/> as its only member.</summary>
    public PartyGroup? Create(PartyMember leader, _party_attribute attribute, string? password)
    {
        if (Of(leader.CharacterId) is not null)
        {
            return null;
        }

        var party = new PartyGroup
        {
            Uid = Interlocked.Increment(ref _nextUid),
            LeaderId = leader.CharacterId,
            Attribute = attribute?.Clone() ?? new _party_attribute(),
            Password = password ?? "",
        };

        leader.SlotIndex = 0;
        party.Members.Add(leader);
        _parties[party.Uid] = party;
        Track(party, leader);

        RaiseAlarms(party);

        log.LogInformation("party {Uid} created by {Name}", party.Uid, leader.Name);

        return party;
    }

    /// <summary>Flags the party alarms watching the new party's stage type.</summary>
    private void RaiseAlarms(PartyGroup party)
    {
        var watching = _alarms.Values
            .SelectMany(alarms => alarms.Values)
            .Where(alarm => alarm.IsOn && alarm.TargetStageType == party.Attribute.PartyStageType);

        foreach (var alarm in watching)
        {
            alarm.LastPartyUid = (ulong)party.Uid;
            alarm.IsNew = true;
        }
    }

    /// <summary>
    /// Add a member and notify: the joiner gets PARTY_JOIN, everyone else PARTY_MEMBER_ENTER. The join counts on the
    /// joiner's party play-data counter.
    /// </summary>
    public async Task<bool> JoinAsync(PartyGroup party, PartyMember member)
    {
        if (Of(member.CharacterId) is not null)
        {
            return false;
        }

        lock (party.Sync)
        {
            if (party.Members.Count >= party.MaxMembers || !_parties.ContainsKey(party.Uid))
            {
                return false;
            }

            var usedSlots = party.Members.Select(member => member.SlotIndex).ToHashSet();
            member.SlotIndex = Enumerable.Range(0, party.MaxMembers).First(slot => !usedSlots.Contains(slot));
            party.Members.Add(member);
            party.UpdatedAt = DateTime.UtcNow;
        }

        Track(party, member);

        await NotifyJoinAsync(party, member);
        await playData.RecordAsync(member.CharacterId, PlayDataEvents.PartyJoined());

        log.LogInformation("party {Uid}: {Name} joined ({Count})", party.Uid, member.Name, party.Snapshot().Length);

        return true;
    }

    private async Task NotifyJoinAsync(PartyGroup party, PartyMember joiner)
    {
        await SendAsync(joiner.Session, PacketType.GameClientPartyJoin, new _packet_s_party_join
        {
            JoinUserUid = (ulong)joiner.CharacterId,
            JoinPartyUid = (ulong)party.Uid,
            TotalPartyInfo = PartyViews.Total(party, world),
        });

        var joinerInfo = PartyViews.Member(joiner, world);
        var others = party.Snapshot().Where(member => member.CharacterId != joiner.CharacterId);

        foreach (var other in others)
        {
            await SendAsync(other.Session, PacketType.GameClientPartyMemberEnter, new _packet_s_party_member_enter
            {
                ReceiveUserUid = (ulong)other.CharacterId,
                JoinPartyUid = (ulong)party.Uid,
                EnterPartyMemberInfo = joinerInfo,
            });
        }
    }

    /// <summary>Remove a member (leave / kick / disconnect) and notify; hands leadership over and drops empty parties.</summary>
    public async Task LeaveAsync(PartyGroup party, long characterId, int reason)
    {
        PartyMember? leaving;
        var leaderChanged = false;
        PartyMember[] remaining;

        lock (party.Sync)
        {
            leaving = party.Members.FirstOrDefault(member => member.CharacterId == characterId);
            if (leaving is null)
            {
                return;
            }

            party.Members.Remove(leaving);

            if (party.LeaderId == characterId && party.Members.Count > 0)
            {
                party.LeaderId = party.Members.OrderBy(member => member.SlotIndex).First().CharacterId;
                leaderChanged = true;
            }

            if (reason == LeaveReasonKick)
            {
                party.Kicked.Add(characterId);
            }

            party.UpdatedAt = DateTime.UtcNow;
            remaining = party.Members.ToArray();
        }

        Untrack(leaving);

        if (remaining.Length == 0)
        {
            _parties.TryRemove(party.Uid, out _);
        }

        await NotifyLeaveAsync(party, leaving, remaining, reason, leaderChanged);

        log.LogInformation("party {Uid}: {Name} left (reason {Reason}, {Count} left)",
            party.Uid, leaving.Name, reason, remaining.Length);
    }

    private async Task NotifyLeaveAsync(
        PartyGroup party,
        PartyMember leaving,
        PartyMember[] remaining,
        int reason,
        bool leaderChanged)
    {
        await SendAsync(leaving.Session, PacketType.GameClientPartyMemberLeaveResult, new _packet_s_party_member_leave_result
        {
            LeaveUserUid = (ulong)leaving.CharacterId,
            LeaveReason = reason,
        });

        foreach (var other in remaining)
        {
            await SendAsync(other.Session, PacketType.GameClientNotifyPartyMemberLeave, new _packet_s_notify_party_member_leave
            {
                ReceiveUserUid = (ulong)other.CharacterId,
                LeaveUserUid = (ulong)leaving.CharacterId,
                LeavePartyUid = (ulong)party.Uid,
                LeaveReason = reason,
                ChangePartyLeader = leaderChanged,
                NextPartyLeaderUid = (ulong)party.LeaderId,
                DungeonAutoStart = party.DungeonAutoStart,
            });
        }
    }

    /// <summary>Dissolve the party: every member gets a leave result.</summary>
    public async Task DisbandAsync(PartyGroup party)
    {
        PartyMember[] members;
        lock (party.Sync)
        {
            members = party.Members.ToArray();
            party.Members.Clear();
        }

        _parties.TryRemove(party.Uid, out _);

        foreach (var member in members)
        {
            Untrack(member);

            await SendAsync(member.Session, PacketType.GameClientPartyMemberLeaveResult, new _packet_s_party_member_leave_result
            {
                LeaveUserUid = (ulong)member.CharacterId,
                LeaveReason = LeaveReasonDisband,
            });
        }

        log.LogInformation("party {Uid} disbanded", party.Uid);
    }

    /// <summary>Send to every member (optionally except one); <paramref name="make"/> builds the message per receiver.</summary>
    public async Task BroadcastAsync(
        PartyGroup party,
        PacketType id,
        Func<PartyMember, IMessage> make,
        long exceptId = 0)
    {
        foreach (var member in party.Snapshot().Where(member => member.CharacterId != exceptId))
        {
            await SendAsync(member.Session, id, make(member));
        }
    }

    /// <summary>Push the full party info to every member (after attribute / slot / leader changes).</summary>
    public Task RefreshAsync(PartyGroup party) =>
        BroadcastAsync(party, PacketType.GameClientPartyInfo, member => new _packet_s_party_info
        {
            ReceiveUserUid = (ulong)member.CharacterId,
            PartyUid = (ulong)party.Uid,
            TotalPartyInfo = PartyViews.Total(party, world),
        });

    public async Task SendAsync(Session to, PacketType id, IMessage message)
    {
        try
        {
            await to.SendAsync((ushort)id, message.ToByteArray());
        }
        catch (Exception exception)
        {
            log.LogDebug(exception, "party: send {Id} failed", id);
        }
    }

    private void Track(PartyGroup party, PartyMember member)
    {
        _partyOf[member.CharacterId] = party.Uid;

        member.OnClosed = session => { _ = OnDisconnectAsync(member.CharacterId); };
        member.Session.Closed += member.OnClosed;
    }

    private void Untrack(PartyMember member)
    {
        _partyOf.TryRemove(member.CharacterId, out _);

        if (member.OnClosed is not null)
        {
            member.Session.Closed -= member.OnClosed;
        }

        member.OnClosed = null;
    }

    private async Task OnDisconnectAsync(long characterId)
    {
        try
        {
            if (Of(characterId) is { } party)
            {
                await LeaveAsync(party, characterId, LeaveReasonDisconnect);
            }

            var invites = _invites.Keys.Where(key => key.To == characterId || key.From == characterId).ToList();
            foreach (var key in invites)
            {
                _invites.TryRemove(key, out _);
            }
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "party: disconnect cleanup for {Id} failed", characterId);
        }
    }
}
