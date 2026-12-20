using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Friend;

/// <summary>
/// CLIENT_WORLD_FRIEND_REQUEST_LIST -> FRIEND_REQUEST_LIST_START + FRIEND_REQUEST_LIST {received (type 0) or sent (type
/// 1) invites} + _END.
/// </summary>
[Packet(PacketType.ClientWorldFriendRequestList)]
public sealed class FriendRequestListHandler(FriendService friends) : PacketHandler<CLIENT_WORLD_FRIEND_REQUEST_LIST>
{
    private const int RequestsPerPacket = 50;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_FRIEND_REQUEST_LIST req)
    {
        var list = ctx.Session.CharacterId is { } me ? await friends.RequestListAsync(me, req.Type) : [];

        var start = new WORLD_CLIENT_FRIEND_REQUEST_LIST_START { Type = req.Type, TotalCnt = (uint)list.Count };
        await ctx.SendAsync(PacketType.WorldClientFriendRequestListStart, start);

        foreach (var chunk in list.Chunk(RequestsPerPacket))
        {
            var page = new WORLD_CLIENT_FRIEND_REQUEST_LIST { Type = req.Type };
            page.FriendRequestList.AddRange(chunk);
            await ctx.SendAsync(PacketType.WorldClientFriendRequestList, page);
        }

        var end = new WORLD_CLIENT_FRIEND_REQUEST_LIST_END { Type = req.Type };
        await ctx.SendAsync(PacketType.WorldClientFriendRequestListEnd, end);
    }
}
