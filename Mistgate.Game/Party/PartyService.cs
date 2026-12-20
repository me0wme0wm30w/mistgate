using Microsoft.Extensions.Logging;
using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Party;

/// <summary>Party flows (create, invite, enter requests, leave, kick, leader change) on top of <see cref="PartyRegistry"/>.</summary>
public sealed class PartyService(
    PartyRegistry parties,
    PresenceService presence,
    WorldService world,
    ILogger<PartyService> log)
{
    public PartyRegistry Registry => parties;

    public async Task<PartyMember> MemberForAsync(PlayerEntity player)
    {
        var character = await presence.CharacterAsync(player.CharacterId);

        return new PartyMember
        {
            CharacterId = player.CharacterId,
            Session = player.Session,
            Name = player.Name,
            ClassId = player.ClassId,
            Level = character?.Level ?? player.Level,
            CombatPoint = character?.CombatPoint ?? 0,
            WorldId = player.WorldId,
        };
    }

    public Task ErrorAsync(PlayerEntity to, PacketError error)
    {
        var packet = new _packet_s_party_error
        {
            ReceiveUserUid = (ulong)to.CharacterId,
            PartyErrorId = (int)error,
        };

        return parties.SendAsync(to.Session, PacketType.GameClientPartyError, packet);
    }

    /// <summary>The caller's party when it is a member and (optionally) the leader; sends the matching error otherwise.</summary>
    public async Task<PartyGroup?> MineAsync(PlayerEntity me, bool leaderOnly = false, long expectedUid = 0)
    {
        var party = parties.Of(me.CharacterId);
        if (party is null || (expectedUid != 0 && party.Uid != expectedUid))
        {
            await ErrorAsync(me, PacketError.PartyNotInParty);
            return null;
        }

        if (leaderOnly && party.LeaderId != me.CharacterId)
        {
            await ErrorAsync(me, PacketError.PartyNotPartyLeader);
            return null;
        }

        return party;
    }

    public async Task<PartyGroup?> CreateAsync(PlayerEntity leader, _party_attribute? attribute, string? password)
    {
        if (parties.Of(leader.CharacterId) is not null)
        {
            await ErrorAsync(leader, PacketError.PartyAlreadyInParty);
            return null;
        }

        var party = parties.Create(await MemberForAsync(leader), attribute ?? new _party_attribute(), password);
        if (party is null)
        {
            await ErrorAsync(leader, PacketError.PartyAlreadyInParty);
            return null;
        }

        var notice = new _packet_s_notify_create_party
        {
            PartyUid = (ulong)party.Uid,
            TotalPartyInfo = PartyViews.Total(party, world),
        };
        await parties.SendAsync(leader.Session, PacketType.GameClientNotifyCreateParty, notice);

        return party;
    }

    /// <summary>Invite <paramref name="targetId"/>; creates a party for the inviter when it has none.</summary>
    public async Task<bool> InviteAsync(
        PlayerEntity me,
        long targetId,
        bool inviteAll = false,
        int dungeonAutoStart = 0,
        uint battleTeam = 0)
    {
        var targetError = PartyChecks.InviteTargetError(parties, presence, me, targetId, out var target);
        if (targetError is { } error)
        {
            await ErrorAsync(me, error);
            return false;
        }

        var party = parties.Of(me.CharacterId) ?? await CreateAsync(me, new _party_attribute(), "");
        if (party is null)
        {
            return false;
        }

        if (party.IsFull)
        {
            await ErrorAsync(me, PacketError.PartyInviteFailNotEnoughMemberSlot);
            return false;
        }

        if (party.Kicked.Contains(targetId))
        {
            await ErrorAsync(me, PacketError.PartyCannotInviteKickedMember);
            return false;
        }

        if (dungeonAutoStart != 0)
        {
            party.DungeonAutoStart = dungeonAutoStart;
        }

        var expires = DateTime.UtcNow + PartyInvite.Lifetime;
        parties.AddInvite(new PartyInvite(me.CharacterId, targetId, party.Uid, expires));

        var request = await InviteRequestAsync(me, targetId, party, expires, inviteAll, battleTeam);
        await parties.SendAsync(target!.Session, PacketType.GameClientPartyInviteRequest, request);

        log.LogInformation("party {Uid}: {Name} invited {Target}", party.Uid, me.Name, target.Name);

        return true;
    }

    /// <summary>Invitee answers: join on accept, tell the inviter on refuse.</summary>
    public async Task ReplyInviteAsync(PlayerEntity me, long requesterId, long partyUid, bool accept)
    {
        var invite = parties.TakeInvite(me.CharacterId, requesterId);
        var requester = presence.Online(requesterId);

        if (!accept)
        {
            if (requester is not null)
            {
                await SendInviteRefusedAsync(requester, me);
            }

            return;
        }

        var party = invite is null ? null : parties.Get(invite.PartyUid);
        if (party is null || (partyUid != 0 && party.Uid != partyUid))
        {
            await ErrorAsync(me, PacketError.PartyNotExistParty);
            return;
        }

        if (parties.Of(me.CharacterId) is not null)
        {
            await ErrorAsync(me, PacketError.PartyAlreadyInParty);
            return;
        }

        await JoinOrFailAsync(party, me);
    }

    /// <summary>Ask to join a party: free-enter parties accept directly, otherwise the leader is asked.</summary>
    public async Task RequestEnterAsync(PlayerEntity me, long partyUid, string? password)
    {
        var enterError = PartyChecks.EnterError(parties, me, partyUid, password, out var party);
        if (enterError is { } error)
        {
            await ErrorAsync(me, error);
            return;
        }

        var character = await presence.CharacterAsync(me.CharacterId);
        var combatPoint = character?.CombatPoint ?? 0;
        var limitCombatPoint = party!.Attribute.LimitCombatPoint;

        if (limitCombatPoint > 0 && combatPoint < limitCombatPoint)
        {
            await ErrorAsync(me, PacketError.PartyNotEnoughCombatPoint);
            return;
        }

        if (party.FreeEnter)
        {
            await JoinOrFailAsync(party, me);
            return;
        }

        if (presence.Online(party.LeaderId) is not { } leader)
        {
            await ErrorAsync(me, PacketError.PartyNotFindUser);
            return;
        }

        var expires = DateTime.UtcNow + PartyInvite.Lifetime;
        parties.AddInvite(new PartyInvite(me.CharacterId, party.LeaderId, party.Uid, expires, IsEnterRequest: true));

        var request = new WORLD_CLIENT_REQUEST_PARTY_ENTER_AGREE
        {
            ReceiveUserUid = (ulong)leader.CharacterId,
            RequestUserUid = (ulong)me.CharacterId,
            RequestUserName = me.Name,
            RequestUserLevel = (uint)me.Level,
            RequestUserClass = (uint)me.ClassId,
            RequestEnterPartyUid = (ulong)party.Uid,
            RequestUserCombatpoint = combatPoint,
            RequestUserGuildName = me.Guild?.GuildName ?? "",
        };
        await parties.SendAsync(leader.Session, PacketType.WorldClientRequestPartyEnterAgree, request);
    }

    /// <summary>Leader answers an enter request.</summary>
    public async Task ReplyEnterAsync(PlayerEntity leader, long requesterId, long partyUid, bool accept)
    {
        var request = parties.TakeInvite(leader.CharacterId, requesterId);
        var requester = presence.Online(requesterId);

        if (request is null || requester is null)
        {
            await ErrorAsync(leader, PacketError.PartyNotFindUser);
            return;
        }

        var party = parties.Get(request.PartyUid);
        if (party is null || party.LeaderId != leader.CharacterId || (partyUid != 0 && party.Uid != partyUid))
        {
            await ErrorAsync(leader, PacketError.PartyNotPartyLeader);
            return;
        }

        if (!accept)
        {
            await ErrorAsync(requester, PacketError.PartyRefuseEnter);
            return;
        }

        await JoinOrFailAsync(party, requester);
    }

    public async Task ChangeLeaderAsync(PartyGroup party, PlayerEntity me, long nextLeaderId)
    {
        var leaderError = PartyChecks.LeaderActionError(party, me, nextLeaderId, PacketError.PartyTargetIsMyself);
        if (leaderError is { } error)
        {
            await ErrorAsync(me, error);
            return;
        }

        var previousLeader = party.Member(me.CharacterId);

        lock (party.Sync)
        {
            party.LeaderId = nextLeaderId;
            party.UpdatedAt = DateTime.UtcNow;
        }

        await parties.BroadcastAsync(
            party,
            PacketType.GameClientChangePartyLeaderResult,
            member => new _packet_s_change_party_leader_result
            {
                ReceiveUserUid = (ulong)member.CharacterId,
                NextLeaderUid = (ulong)nextLeaderId,
                BeforeLeaderUid = (ulong)me.CharacterId,
                BeforeLeaderIsReady = previousLeader?.IsReady ?? false,
                DungeonAutoStart = party.DungeonAutoStart,
            });
    }

    public async Task KickAsync(PartyGroup party, PlayerEntity me, long targetId)
    {
        var leaderError = PartyChecks.LeaderActionError(party, me, targetId, PacketError.PartyKickMyself);
        if (leaderError is { } error)
        {
            await ErrorAsync(me, error);
            return;
        }

        await parties.LeaveAsync(party, targetId, PartyRegistry.LeaveReasonKick);
    }

    /// <summary>Parties visible in the party finder for a stage type (0 = any) and leader level range.</summary>
    public List<PartyGroup> Find(uint stageType, uint minLevel, uint maxLevel, long exceptCharacterId = 0)
    {
        return parties.All
            .Where(party => (stageType == 0 || party.Attribute.PartyStageType == stageType)
                && !party.IsFull
                && !party.Attribute.IsHiddenMode
                && party.Member(exceptCharacterId) is null
                && (maxLevel == 0 || IsLeaderLevelBetween(party, minLevel, maxLevel)))
            .OrderByDescending(party => party.Advertised)
            .ThenByDescending(party => party.UpdatedAt)
            .ToList();
    }

    private bool IsLeaderLevelBetween(PartyGroup party, uint minLevel, uint maxLevel)
    {
        var leaderLevel = LeaderLevel(party);

        return leaderLevel >= minLevel && leaderLevel <= maxLevel;
    }

    private uint LeaderLevel(PartyGroup party)
    {
        var level = world.Find(party.LeaderId)?.Level ?? party.Member(party.LeaderId)?.Level ?? 0;

        return (uint)level;
    }

    private async Task JoinOrFailAsync(PartyGroup party, PlayerEntity player)
    {
        if (!await parties.JoinAsync(party, await MemberForAsync(player)))
        {
            await ErrorAsync(player, PacketError.PartyNotEnoughMemberSlot);
        }
    }

    private async Task<_packet_s_party_invite_request> InviteRequestAsync(
        PlayerEntity me,
        long targetId,
        PartyGroup party,
        DateTime expires,
        bool inviteAll,
        uint battleTeam)
    {
        var character = await presence.CharacterAsync(me.CharacterId);

        return new _packet_s_party_invite_request
        {
            InviteUserUid = (ulong)targetId,
            RequestUserUid = (ulong)me.CharacterId,
            RequestUserName = me.Name,
            RequestPartyUid = (ulong)party.Uid,
            RequestUserLevel = (uint)me.Level,
            RequestUserClass = (uint)me.ClassId,
            RequestUserCombatpoint = character?.CombatPoint ?? 0,
            RequestUserGuildName = me.Guild?.GuildName ?? "",
            PartyStageType = party.Attribute.PartyStageType,
            PartyTargetStageIndex = party.Attribute.PartyTargetStageIndex,
            InviteEndTime = (ulong)new DateTimeOffset(expires).ToUnixTimeSeconds(),
            IsInviteAll = inviteAll,
            PartyNumberType = party.Attribute.PartyNumberType,
            BattleTeam = battleTeam,
            IsHiddenMode = party.Attribute.IsHiddenMode,
        };
    }

    private Task SendInviteRefusedAsync(PlayerEntity requester, PlayerEntity me)
    {
        var notice = new _packet_s_notify_party_invite_refuse
        {
            ReceiveUserUid = (ulong)requester.CharacterId,
            RefuseUserUid = (ulong)me.CharacterId,
            RefuseUserName = me.Name,
            ErrorId = (int)PacketError.PartyRefuseInvite,
        };

        return parties.SendAsync(requester.Session, PacketType.GameClientNotifyPartyInviteRefuse, notice);
    }
}
