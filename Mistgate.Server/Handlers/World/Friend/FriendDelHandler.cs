using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Friend;

/// <summary>
/// CLIENT_WORLD_FRIEND_DEL -> removes the friendship both ways; WORLD_CLIENT_FRIEND_DEL, and
/// WORLD_CLIENT_NOTIFY_FRIEND_DEL to the other side.
/// </summary>
[Packet(PacketType.ClientWorldFriendDel)]
public sealed class FriendDelHandler(FriendService friends) : PacketHandler<CLIENT_WORLD_FRIEND_DEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_FRIEND_DEL req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var result = await friends.DeleteAsync(me, (long)req.FriendUid);

        var response = new WORLD_CLIENT_FRIEND_DEL { Result = result, FriendUid = req.FriendUid };
        await ctx.SendAsync(PacketType.WorldClientFriendDel, response);
    }
}
