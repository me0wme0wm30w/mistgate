using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_PARTY_INVITE_ALL -> invites nearby players without a party (up to the free slots); each gets
/// GAME_CLIENT_PARTY_INVITE_REQUEST.
/// </summary>
[Packet(PacketType.ClientGamePartyInviteAll)]
public sealed class PartyInviteAllHandler(PartyService party, PresenceService presence)
    : PacketHandler<CLIENT_GAME_PARTY_INVITE_ALL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PARTY_INVITE_ALL req)
    {
        if (presence.Me(ctx) is not { } me) return;

        var myParty = party.Registry.Of(me.CharacterId);
        if (myParty is not null && myParty.LeaderId != me.CharacterId)
        {
            await party.ErrorAsync(me, PacketError.PartyNotPartyLeader);
            return;
        }

        var maxMembers = myParty?.MaxMembers ?? PartyGroup.DefaultMaxMembers;
        var memberCount = myParty?.Snapshot().Length ?? 1;
        var freeSlots = Math.Max(0, maxMembers - memberCount);

        var targets = presence.Nearby(me)
            .Where(other => party.Registry.Of(other.CharacterId) is null)
            .Take(freeSlots)
            .ToList();

        if (targets.Count == 0)
        {
            await party.ErrorAsync(me, PacketError.PartyRecommendListEmpty);
            return;
        }

        foreach (var target in targets)
        {
            await party.InviteAsync(me, target.CharacterId, inviteAll: true, battleTeam: req.BattleTeam);
        }
    }
}
