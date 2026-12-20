using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Party;

/// <summary>The validation steps of party requests; each returns the error to send, or null when the request may go on.</summary>
internal static class PartyChecks
{
    public static PacketError? InviteTargetError(
        PartyRegistry parties,
        PresenceService presence,
        PlayerEntity me,
        long targetId,
        out PlayerEntity? target)
    {
        target = null;

        if (targetId == me.CharacterId)
        {
            return PacketError.PartyInviteMyself;
        }

        target = presence.Online(targetId);
        if (target is null)
        {
            return PacketError.PartyNotFindUser;
        }

        if (parties.Of(targetId) is not null)
        {
            return PacketError.PartyAlreadyInParty;
        }

        return null;
    }

    public static PacketError? EnterError(
        PartyRegistry parties,
        PlayerEntity me,
        long partyUid,
        string? password,
        out PartyGroup? party)
    {
        party = null;

        if (parties.Of(me.CharacterId) is { } current)
        {
            return current.Uid == partyUid ? PacketError.PartyEnterFailSameParty : PacketError.PartyAlreadyInParty;
        }

        party = parties.Get(partyUid);
        if (party is null)
        {
            return PacketError.PartyNotExistParty;
        }

        if (party.Kicked.Contains(me.CharacterId))
        {
            return PacketError.PartyCannotEnterKickedParty;
        }

        // "The Arena match has already begun"
        if (party.ContestUid != 0)
        {
            return PacketError.PartyEnterFailStartDungeon;
        }

        if (party.IsFull)
        {
            return PacketError.PartyNotEnoughMemberSlot;
        }

        if (party.Password.Length > 0 && party.Password != (password ?? ""))
        {
            return PacketError.PartyNotMatchPassword;
        }

        return null;
    }

    /// <summary>Checks shared by leader actions on another member (kick, leader change).</summary>
    public static PacketError? LeaderActionError(
        PartyGroup party,
        PlayerEntity me,
        long targetId,
        PacketError targetIsSelf)
    {
        if (party.LeaderId != me.CharacterId)
        {
            return PacketError.PartyNotPartyLeader;
        }

        if (targetId == me.CharacterId)
        {
            return targetIsSelf;
        }

        if (party.Member(targetId) is null)
        {
            return PacketError.PartyNotInMember;
        }

        return null;
    }
}
