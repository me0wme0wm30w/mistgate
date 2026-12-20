using Mistgate.Game.Social;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Friend;

/// <summary>
/// CLIENT_WORLD_FRIEND_INVITE_AGREE -> accepts / refuses received invites; WORLD_CLIENT_FRIEND_INVITE_AGREE per invite,
/// NOTIFY_FRIEND_INVITE_AGREE to the senders.
/// </summary>
[Packet(PacketType.ClientWorldFriendInviteAgree)]
public sealed class FriendInviteAgreeHandler(FriendService friends) : PacketHandler<CLIENT_WORLD_FRIEND_INVITE_AGREE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_FRIEND_INVITE_AGREE req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var answers = await friends.AnswerAsync(me, (long)req.TargetUserUid, req.All, req.Agree);

        foreach (var (result, friend) in answers)
        {
            var response = new WORLD_CLIENT_FRIEND_INVITE_AGREE { Result = result, Agree = req.Agree };
            if (friend is not null)
            {
                response.FriendInfo = friends.Info(friend, false, card: await friends.CardAsync(friend.Id));
            }

            await ctx.SendAsync(PacketType.WorldClientFriendInviteAgree, response);
        }
    }
}
