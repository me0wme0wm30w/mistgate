using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.HuntingSquad;

/// <summary>
/// Hunting squad flows on <see cref="HuntingSquadRegistry"/>. The client ignores every hunting squad server packet, so
/// results are returned (and logged by the handlers) instead of being sent.
/// </summary>
public sealed class HuntingSquadService(HuntingSquadRegistry squads, PresenceService presence)
{
    public HuntingSquadRegistry Registry => squads;

    public async Task<HuntingSquadMember> MemberForAsync(PlayerEntity player)
    {
        var character = await presence.CharacterAsync(player.CharacterId);

        return new HuntingSquadMember
        {
            CharacterId = player.CharacterId,
            Name = player.Name,
            ClassId = player.ClassId,
            Level = player.Level,
            CombatPoint = character?.CombatPoint ?? 0,
        };
    }

    public async Task<(int Result, HuntingSquadGroup? Squad)> CreateAsync(PlayerEntity me, _hunting_squad_attribute? attr)
    {
        if (squads.Of(me.CharacterId) is not null)
        {
            return ((int)PacketError.HuntingSquadAlreadyEnterHuntingSquad, null);
        }

        if (attr is null || attr.TargetDungeonIndex == 0)
        {
            return ((int)PacketError.HuntingSquadNotExistDungeon, null);
        }

        var leader = await MemberForAsync(me);
        var squad = squads.Create(leader, attr.TargetDungeonIndex, attr.LimitCombatPoint, attr.LockedSlotCount);

        return squad is null ? ((int)PacketError.HuntingSquadSystemError, null) : (0, squad);
    }

    public int Invite(PlayerEntity me, long targetId)
    {
        if (squads.Of(me.CharacterId) is not { } squad)
        {
            return (int)PacketError.HuntingSquadNotEnterHuntingSquad;
        }

        if (presence.Online(targetId) is null)
        {
            return (int)PacketError.HuntingSquadNotFoundInviteTargetUser;
        }

        if (squads.Of(targetId) is not null)
        {
            return (int)PacketError.HuntingSquadAlreadyHuntingSquadMember;
        }

        if (squad.OpenSlots <= 0)
        {
            return (int)PacketError.HuntingSquadNotEnoughEmptySlot;
        }

        lock (squad.Sync)
        {
            if (squad.Kicked.Contains(targetId))
            {
                return (int)PacketError.HuntingSquadCannotInviteKickedMember;
            }

            squad.Invites[targetId] = me.CharacterId;
        }

        return 0;
    }

    public async Task<int> ReplyInviteAsync(PlayerEntity me, long squadUid, bool agree)
    {
        if (squads.Get(squadUid) is not { } squad)
        {
            return (int)PacketError.HuntingSquadNotExist;
        }

        bool invited;
        lock (squad.Sync)
        {
            invited = squad.Invites.Remove(me.CharacterId);
        }

        if (!invited)
        {
            return (int)PacketError.HuntingSquadCloseInvite;
        }

        if (!agree)
        {
            return (int)PacketError.HuntingSquadNotAgreeInvite;
        }

        return await JoinAsync(me, squad);
    }

    public async Task<int> RequestEnterAsync(PlayerEntity me, long squadUid)
    {
        if (squads.Get(squadUid) is not { } squad)
        {
            return (int)PacketError.HuntingSquadNotExist;
        }

        return await JoinAsync(me, squad);
    }

    public int Leave(long me)
    {
        if (squads.Of(me) is { } squad && squads.Leave(squad, me))
        {
            return 0;
        }

        return (int)PacketError.HuntingSquadNotMember;
    }

    /// <summary>Leader-only squad lookup.</summary>
    public (int Result, HuntingSquadGroup? Squad) Led(long me, long squadUid)
    {
        if (squads.Get(squadUid) is not { } squad)
        {
            return ((int)PacketError.HuntingSquadNotExist, null);
        }

        return squad.LeaderId == me ? (0, squad) : ((int)PacketError.HuntingSquadNotLeader, null);
    }

    /// <summary>Open squads for a dungeon (0 = any) that still have free slots.</summary>
    public List<HuntingSquadGroup> Open(uint dungeonIndex, long exceptCharacterId = 0)
    {
        return squads.All
            .Where(squad => dungeonIndex == 0 || squad.TargetDungeonIndex == dungeonIndex)
            .Where(squad => squad.OpenSlots > 0)
            .Where(squad => squad.Snapshot().All(member => member.CharacterId != exceptCharacterId))
            .OrderByDescending(squad => squad.Snapshot().Length)
            .ThenBy(squad => squad.CreatedAt)
            .ToList();
    }

    private async Task<int> JoinAsync(PlayerEntity me, HuntingSquadGroup squad)
    {
        if (squads.Of(me.CharacterId) is not null)
        {
            return (int)PacketError.HuntingSquadAlreadyJoined;
        }

        if (squad.Kicked.Contains(me.CharacterId))
        {
            return (int)PacketError.HuntingSquadCannotEnterKickedSquad;
        }

        var member = await MemberForAsync(me);
        if (squad.LimitCombatPoint > 0 && member.CombatPoint < squad.LimitCombatPoint)
        {
            return (int)PacketError.HuntingSquadNotEnoughCombatPoint;
        }

        return squads.Join(squad, member) ? 0 : (int)PacketError.HuntingSquadNotEnoughEmptySlot;
    }
}
