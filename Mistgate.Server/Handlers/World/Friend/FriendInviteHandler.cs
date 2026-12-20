using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Friend;

/// <summary>
/// CLIENT_WORLD_FRIEND_INVITE -> stores the invite; WORLD_CLIENT_FRIEND_INVITE, and WORLD_CLIENT_NOTIFY_FRIEND_INVITE
/// to the target when online.
/// </summary>
[Packet(PacketType.ClientWorldFriendInvite)]
public sealed class FriendInviteHandler(FriendService friends) : PacketHandler<CLIENT_WORLD_FRIEND_INVITE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_FRIEND_INVITE req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var result = await friends.InviteAsync(me, (long)req.TargetUserUid);

        var response = new WORLD_CLIENT_FRIEND_INVITE { Result = result, TargetUserUid = req.TargetUserUid };
        await ctx.SendAsync(PacketType.WorldClientFriendInvite, response);
    }
}
