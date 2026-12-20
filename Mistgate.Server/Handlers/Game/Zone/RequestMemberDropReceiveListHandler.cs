using Mistgate.Game.Party;
using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Zone;

/// <summary>
/// CLIENT_GAME_REQUEST_MEMBER_DROP_RECEIVE_LIST -> GAME_CLIENT_MEMBER_ITEM_DROP_RECEIVE_LIST: the items each party member
/// in the requester's zone has received from kills there (the requester alone when it has no party).
/// </summary>
[Packet(PacketType.ClientGameRequestMemberDropReceiveList)]
public sealed class RequestMemberDropReceiveListHandler(WorldService world, PartyRegistry parties, ZoneLootRegistry received)
    : PacketHandler<CLIENT_GAME_REQUEST_MEMBER_DROP_RECEIVE_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQUEST_MEMBER_DROP_RECEIVE_LIST req)
    {
        var reply = new GAME_CLIENT_MEMBER_ITEM_DROP_RECEIVE_LIST();

        if (ctx.Session.CharacterId is { } characterId && world.Find(characterId) is { } me)
        {
            var memberIds = parties.Of(characterId)?.Snapshot().Select(member => member.CharacterId) ?? [characterId];

            var members = memberIds
                .Select(world.Find)
                .OfType<PlayerEntity>()
                .Where(member => member.ZoneUid == me.ZoneUid);

            foreach (var member in members)
            {
                var info = new UserDropReceiveInfo { ReceiveUserUid = (ulong)member.CharacterId };
                info.ItemReceiveInfo.AddRange(received.Items(member.CharacterId, me.ZoneUid));
                reply.DropReceiveInfoList.Add(info);
            }
        }

        await ctx.SendAsync(PacketType.GameClientMemberItemDropReceiveList, reply);
    }
}
