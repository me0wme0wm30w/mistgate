using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_REPLY_PARTY_ENTER_AGREE -> leader accepts (requester joins) or refuses (requester gets
/// PARTY_REFUSE_ENTER).
/// </summary>
[Packet(PacketType.ClientWorldReplyPartyEnterAgree)]
public sealed class ReplyPartyEnterAgreeHandler(PartyService party, PresenceService presence)
    : PacketHandler<CLIENT_WORLD_REPLY_PARTY_ENTER_AGREE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REPLY_PARTY_ENTER_AGREE req)
    {
        if (presence.Me(ctx) is not { } me) return;

        await party.ReplyEnterAsync(me, (long)req.RequestUserUid, (long)req.RequestEnterPartyUid, req.RequestResult);
    }
}
