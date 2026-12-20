using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Friend;

/// <summary>
/// CLIENT_WORLD_FRIEND_LIST -> FRIEND_LIST_START {total} + FRIEND_LIST {friends} + FRIEND_LIST_END; first request per
/// login also tells online friends (FRIEND_ENTER_NOTIFY).
/// </summary>
[Packet(PacketType.ClientWorldFriendList)]
public sealed class FriendListHandler(FriendService friends, FriendPresenceRegistry announced)
    : PacketHandler<CLIENT_WORLD_FRIEND_LIST>
{
    private const int FriendsPerPacket = 50;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_FRIEND_LIST req)
    {
        var list = ctx.Session.CharacterId is { } me ? await friends.ListAsync(me) : [];

        var start = new WORLD_CLIENT_FRIEND_LIST_START { TotalCnt = (uint)list.Count };
        await ctx.SendAsync(PacketType.WorldClientFriendListStart, start);

        foreach (var chunk in list.Chunk(FriendsPerPacket))
        {
            var page = new WORLD_CLIENT_FRIEND_LIST();
            page.FriendList.AddRange(chunk);
            await ctx.SendAsync(PacketType.WorldClientFriendList, page);
        }

        await ctx.SendAsync(PacketType.WorldClientFriendListEnd, new WORLD_CLIENT_FRIEND_LIST_END());

        if (ctx.Session.CharacterId is { } id && announced.MarkOnline(id, ctx.Session))
        {
            await friends.AnnounceOnlineAsync(id);
        }
    }
}
