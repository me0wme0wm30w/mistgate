using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Friend;

/// <summary>
/// CLIENT_WORLD_RECOMMEND_FRIEND_LIST -> WORLD_CLIENT_RECOMMEND_FRIEND_LIST: online players of the world close in level
/// who are not friends, not invited yet and not blocked.
/// </summary>
[Packet(PacketType.ClientWorldRecommendFriendList)]
public sealed class RecommendFriendListHandler(FriendService friends)
    : PacketHandler<CLIENT_WORLD_RECOMMEND_FRIEND_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_RECOMMEND_FRIEND_LIST req)
    {
        var response = new WORLD_CLIENT_RECOMMEND_FRIEND_LIST();

        if (ctx.Session.CharacterId is { } me)
        {
            response.RecommendFriendList.AddRange(await friends.RecommendAsync(me));
        }

        await ctx.SendAsync(PacketType.WorldClientRecommendFriendList, response);
    }
}
