using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Party;

/// <summary>
/// Battle teams of a contest party (Arena: EStageType BattleField, BATTLE_FIELD_INFO; Competitive Raid:
/// COMPETE_DUNGEON_INFO): the party's slots are split into two teams of half its size (<see cref="PartyCapacity"/>:
/// Arena slots 0..4 = team 1, 5..9 = team 2). CLIENT_SERVER_CHANGE_BATTLE_TEAM moves a member to the first free slot of
/// the other team; CLIENT_SERVER_TARGET_CHANGE_BATTLE_TEAM (leader) swaps the occupants of two slots. Every member gets
/// the _NOTIFY. Teams are fixed while the party's match runs. These are CLIENT_SERVER_* requests (client -> Domination
/// server); this process is that server too.
/// </summary>
public sealed class BattleTeamService(PartyRegistry parties, PartyService party, WorldService world)
{
    /// <summary>Members per team of the party.</summary>
    public static int TeamSize(PartyGroup group) => Math.Max(1, group.MaxMembers / 2);

    /// <summary>Team index (0 = team 1, 1 = team 2) of a slot.</summary>
    public static int TeamIndexOf(PartyGroup group, int slot) => slot / TeamSize(group);

    /// <summary>Move <paramref name="userUid"/> (the requester or, for the leader, any member) to the other team.</summary>
    public async Task<SERVER_CLIENT_CHANGE_BATTLE_TEAM> ChangeAsync(PlayerEntity me, ulong userUid)
    {
        var reply = new SERVER_CLIENT_CHANGE_BATTLE_TEAM { RequestUserUid = userUid };
        var targetId = userUid == 0 ? me.CharacterId : (long)userUid;

        var group = parties.Of(me.CharacterId);
        if (group is null)
        {
            reply.Result = (uint)PacketError.PartyNotInParty;
            return reply;
        }

        if (targetId != me.CharacterId && group.LeaderId != me.CharacterId)
        {
            reply.Result = (uint)PacketError.PartyNotPartyLeader;
            return reply;
        }

        if (TeamChangeError(group) is { } refused)
        {
            reply.Result = (uint)refused;
            return reply;
        }

        var (error, before, after) = MoveToOtherTeam(group, targetId);
        if (error != PacketError.None)
        {
            reply.Result = (uint)error;
            return reply;
        }

        var notify = new SERVER_CLIENT_CHANGE_BATTLE_TEAM_NOTIFY
        {
            RequestUserUid = (ulong)targetId,
            BeforSlotNumber = before,
            ChangeSlotNumber = after,
        };
        await parties.BroadcastAsync(group, PacketType.ServerClientChangeBattleTeamNotify, _ => notify);

        return reply;
    }

    /// <summary>Moves the member to the first free slot of the other team. Returns the slots before and after.</summary>
    private (PacketError Error, uint Before, uint After) MoveToOtherTeam(PartyGroup group, long characterId)
    {
        lock (group.Sync)
        {
            var member = group.Members.FirstOrDefault(m => m.CharacterId == characterId);
            if (member is null)
            {
                return (PacketError.PartyNotInMember, 0, 0);
            }

            var teamSize = TeamSize(group);
            var otherTeam = 1 - TeamIndexOf(group, member.SlotIndex);
            var usedSlots = group.Members.Select(m => m.SlotIndex).ToHashSet();
            var freeSlot = Enumerable.Range(otherTeam * teamSize, teamSize)
                .Where(slot => !usedSlots.Contains(slot))
                .Select(slot => (int?)slot)
                .FirstOrDefault();

            if (freeSlot is not { } newSlot)
            {
                return (PacketError.PartyChangeTeamFailNotEmptySlot, 0, 0);
            }

            var oldSlot = member.SlotIndex;
            member.SlotIndex = newSlot;
            group.UpdatedAt = DateTime.UtcNow;

            return (PacketError.None, (uint)oldSlot, (uint)newSlot);
        }
    }

    /// <summary>Leader swaps the occupants of two slots (either may be empty).</summary>
    public async Task<SERVER_CLIENT_TARGET_CHANGE_BATTLE_TEAM> SwapAsync(PlayerEntity me, ulong userUid, uint slotA, uint slotB)
    {
        var reply = new SERVER_CLIENT_TARGET_CHANGE_BATTLE_TEAM
        {
            RequestUserUid = userUid,
            TargetSlotA = slotA,
            TargetSlotB = slotB,
        };

        var group = parties.Of(me.CharacterId);
        if (group is null)
        {
            reply.Result = (uint)PacketError.PartyNotInParty;
            return reply;
        }

        if (group.LeaderId != me.CharacterId)
        {
            reply.Result = (uint)PacketError.PartyNotPartyLeader;
            return reply;
        }

        if (TeamChangeError(group) is { } refused)
        {
            reply.Result = (uint)refused;
            return reply;
        }

        if (slotA >= group.MaxMembers || slotB >= group.MaxMembers || slotA == slotB)
        {
            reply.Result = (uint)PacketError.PartyWrongChagneSlotNum;
            return reply;
        }

        if (!TrySwapSlots(group, slotA, slotB, out var inSlotA, out var inSlotB))
        {
            reply.Result = (uint)PacketError.PartyWrongChagneSlotNum;
            return reply;
        }

        var notify = new SERVER_CLIENT_TARGET_CHANGE_BATTLE_TEAM_NOTIFY
        {
            SlotChangeMemberInfoA = SlotView(inSlotB, slotA),
            SlotChangeMemberInfoB = SlotView(inSlotA, slotB),
        };
        await parties.BroadcastAsync(group, PacketType.ServerClientTargetChangeBattleTeamNotify, _ => notify);

        return reply;
    }

    /// <summary>Swaps the occupants of two slots; fails when both slots are empty.</summary>
    private static bool TrySwapSlots(
        PartyGroup group,
        uint slotA,
        uint slotB,
        out PartyMember? inSlotA,
        out PartyMember? inSlotB)
    {
        lock (group.Sync)
        {
            inSlotA = group.Members.FirstOrDefault(m => m.SlotIndex == slotA);
            inSlotB = group.Members.FirstOrDefault(m => m.SlotIndex == slotB);

            if (inSlotA is null && inSlotB is null)
            {
                return false;
            }

            if (inSlotA is not null)
            {
                inSlotA.SlotIndex = (int)slotB;
            }

            if (inSlotB is not null)
            {
                inSlotB.SlotIndex = (int)slotA;
            }

            group.UpdatedAt = DateTime.UtcNow;
        }

        return true;
    }

    /// <summary>Teams exist only in contest parties, and are fixed once their match has begun.</summary>
    private static PacketError? TeamChangeError(PartyGroup group)
    {
        if (!PartyCapacity.HasTeams(group.Attribute.PartyStageType))
        {
            return PacketError.PartyChangeTeamFailNotBattleField;
        }

        return group.ContestUid != 0 ? PacketError.PartyChangeTeamFailBattleStart : null;
    }

    private _party_member_info SlotView(PartyMember? occupant, uint slot) =>
        occupant is null
            ? new _party_member_info { SlotIndex = (int)slot }
            : PartyViews.Member(occupant, world);

    /// <summary>Party finder across every world (the Domination server sees the parties of all worlds).</summary>
    public List<PartyGroup> FindAcrossWorlds(CLIENT_SERVER_FIND_DUNGEON_PARTY_LIST req, long exceptCharacterId) =>
        party.Find(req.PartyStageType, 0, 0, exceptCharacterId)
            .Where(group => req.TargetStageIdx == 0 || group.Attribute.PartyTargetStageIndex == req.TargetStageIdx)
            .Where(group => req.StageGroup == 0 || group.Attribute.StageGroup == req.StageGroup)
            .Where(group => req.WorldId == 0 || group.Member(group.LeaderId)?.WorldId == (int)req.WorldId)
            .ToList();
}
