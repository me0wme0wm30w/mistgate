using Mistgate.Game.Characters;
using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Friend;

/// <summary>CLIENT_WORLD_FRIEND_SEARCH -> WORLD_CLIENT_FRIEND_SEARCH: the character with that name.</summary>
[Packet(PacketType.ClientWorldFriendSearch)]
public sealed class FriendSearchHandler(FriendService friends, PresenceService presence)
    : PacketHandler<CLIENT_WORLD_FRIEND_SEARCH>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_FRIEND_SEARCH req)
    {
        var target = await presence.ByNameAsync(req.Name);
        var response = new WORLD_CLIENT_FRIEND_SEARCH { SearchType = req.SearchType };

        if (target is null)
        {
            response.Result = (int)PacketError.FriendSerchNotExistInfo;
        }
        else if (target.Id == ctx.Session.CharacterId)
        {
            response.Result = (int)PacketError.FriendSerchMyself;
        }
        else
        {
            var online = await presence.LocateAsync(target.Id);
            response.FriendInfoBase = friends.Base(target, online, await friends.CardAsync(target.Id));
            response.Online = online is not null;
        }

        await ctx.SendAsync(PacketType.WorldClientFriendSearch, response);
    }
}
