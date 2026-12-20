using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Friend;

/// <summary>CLIENT_WORLD_FRIEND_FAVORITES -> sets / clears the favorite flag; WORLD_CLIENT_FRIEND_FAVORITES.</summary>
[Packet(PacketType.ClientWorldFriendFavorites)]
public sealed class FriendFavoritesHandler(FriendService friends) : PacketHandler<CLIENT_WORLD_FRIEND_FAVORITES>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_FRIEND_FAVORITES req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var result = await friends.SetFavoriteAsync(me, (long)req.FriendUid, req.Favorites);

        var response = new WORLD_CLIENT_FRIEND_FAVORITES
        {
            Result = result,
            FriendUid = req.FriendUid,
            Favorites = req.Favorites,
        };
        await ctx.SendAsync(PacketType.WorldClientFriendFavorites, response);
    }
}
