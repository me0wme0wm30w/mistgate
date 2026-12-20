using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>CLIENT_GAME_PARTY_VOTE_RESULT -> records the member's vote on the party's pending vote.</summary>
[Packet(PacketType.ClientGamePartyVoteResult)]
public sealed class PartyVoteResultHandler(PartyService party, PresenceService presence)
    : PacketHandler<_packet_c_party_vote_result>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_party_vote_result req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me) is not { } myParty || myParty.Member(me.CharacterId) is not { } member) return;

        lock (myParty.Sync)
        {
            member.LastVote = req.VoteResult;
        }

        var votes = myParty.Snapshot();
        var yesVotes = votes.Count(voter => voter.LastVote == true);
        ctx.Log.LogInformation(
            "party {Uid}: {Name} voted {Vote} ({Yes}/{Total} yes)",
            myParty.Uid,
            me.Name,
            req.VoteResult,
            yesVotes,
            votes.Length);
    }
}
