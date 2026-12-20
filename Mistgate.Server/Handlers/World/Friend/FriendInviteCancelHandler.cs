using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Friend;

/// <summary>
/// CLIENT_WORLD_FRIEND_INVITE_CANCEL -> withdraws sent invite(s); WORLD_CLIENT_FRIEND_INVITE_CANCEL,
/// NOTIFY_FRIEND_INVITE_CANCEL to the receivers.
/// </summary>
[Packet(PacketType.ClientWorldFriendInviteCancel)]
public sealed class FriendInviteCancelHandler(FriendService friends) : PacketHandler<CLIENT_WORLD_FRIEND_INVITE_CANCEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_FRIEND_INVITE_CANCEL req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var removed = await friends.CancelAsync(me, (long)req.TargetUserUid, req.All);
        var result = removed.Count > 0 ? 0 : (int)PacketError.FriendRequestNotTargetUser;

        var response = new WORLD_CLIENT_FRIEND_INVITE_CANCEL
        {
            Result = result,
            TargetUserUid = req.TargetUserUid,
        };
        await ctx.SendAsync(PacketType.WorldClientFriendInviteCancel, response);
    }
}
