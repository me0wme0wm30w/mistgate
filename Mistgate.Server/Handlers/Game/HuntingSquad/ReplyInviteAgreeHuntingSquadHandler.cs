using Mistgate.Game.Characters;
using Mistgate.Game.HuntingSquad;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HuntingSquad;

/// <summary>
/// CLIENT_GAME_REPLY_INVITE_AGREE_HUNTING_SQUAD -> accepts (joins) or refuses the invite (server state only: the client
/// ignores hunting squad replies).
/// </summary>
[Packet(PacketType.ClientGameReplyInviteAgreeHuntingSquad)]
public sealed class ReplyInviteAgreeHuntingSquadHandler(HuntingSquadService squads, PresenceService presence)
    : PacketHandler<CLIENT_GAME_REPLY_INVITE_AGREE_HUNTING_SQUAD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REPLY_INVITE_AGREE_HUNTING_SQUAD req)
    {
        if (presence.Me(ctx) is not { } player)
        {
            return;
        }

        var result = await squads.ReplyInviteAsync(player, (long)req.InviteHuntingSquadUid, req.AgreeInvite);

        ctx.Log.LogInformation(
            "hunting squad {Uid} invite reply by {Name}: {Result}",
            req.InviteHuntingSquadUid,
            player.Name,
            (PacketError)result);
    }
}
